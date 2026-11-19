# Debugowanie trybu C# na działającym serwerze

.NET działa w procesie `G2O_Server.x64.exe` (moduł `g2o-csharp.dll` ładuje CoreCLR). Visual Studio debuguje ten proces jak zwykłą aplikację .NET: pułapki w C#, stos wywołań, wątki (TID), zmienne, pamięć; z trybem mieszanym także moduł C++.

Wymaganie: na serwerze w `runtime/server-windows-x64` musi być aktualny moduł, host i SDK — po zmianach w `src/` lub `native/` uruchom raz `.\scripts\deploy-bot-arena.ps1` (lub `deploy-persistent-rpg.ps1`).

## 0. Dlaczego gracza wyrzuca podczas debugowania

Gdy debugger się zatrzymuje, Windows wstrzymuje **cały proces** serwera — także wątki sieciowe G2O. Klient po kilku sekundach bez odpowiedzi uznaje połączenie za zerwane. G2O nie ma ustawienia wydłużającego ten czas, a moduł nie może odpowiadać za zamrożony proces. Proces stoi, gdy:

| Sytuacja | Jak uniknąć |
| --- | --- |
| Pułapka (breakpoint), krok F10/F11, „Break All” | Na serwerze z graczami używaj **tracepointów**: pułapka → *Actions* → *Show a message in the Output Window* (np. `{player.Name} HP={player.Health}`) i zaznaczone *Continue code execution* — log bez zatrzymania. Klasyczne pułapki stawiaj w **Symulacji G2O** (niżej) albo na serwerze bez graczy. |
| Podłączanie debuggera i wczytywanie symboli (każdy moduł DLL wstrzymuje proces, a pobieranie PDB z serwerów symboli trwa sekundy) | **Tools > Options > Debugging > Symbols**: wyłącz *Microsoft Symbol Servers* albo wybierz *Load only specified modules* (BotArena, GothicOnline.*). Do C# wystarczy profil **G2O server (C#)** — tryb mieszany C# + C++ ładuje znacznie więcej modułów. |
| Zatrzymanie na wyjątku (*Exception Settings*) | Na serwerze z graczami zostaw domyślne ustawienia; wyjątki z handlerów i tak trafiają do logu ze stosem. |
| `csharpDump()` / `WriteDump()` | Zapis zrzutu wstrzymuje proces na czas zapisu (~1 s na 100 MB). Używaj przy zawieszeniu/wycieku, nie na żywym serwerze bez potrzeby. |
| `G2O_CSHARP_WAIT_DEBUGGER` | Czeka tylko przy pierwszym starcie (zanim ktoś się połączy), nigdy przy hot-reloadzie. |

**Symulacja G2O (bez klienta)** — trzeci profil w BotArena i PersistentRpg. Uruchamia tryb z buildu Debug w tej samej maszynie Squirrel i tym samym module natywnym co testy, ze scenariuszem gracza i botów (`tests/native/bot-arena.nut`, `persistent-rpg.nut`). Nie ma sieci ani klienta, więc pułapki, kroki i podgląd zmiennych działają bez limitu czasu. Wymaga wcześniejszego `.\scripts\build.ps1 -Architecture x64` (plik `build/windows-x64/Release/bridge-tests.exe`). Własny scenariusz: skopiuj plik `.nut`, dopisz zdarzenia (`emit("onPlayerJoin", 0)`, `tick()`) i podmień ścieżkę w profilu.

## 1. F5 — serwer uruchamiany przez Visual Studio

1. W Solution Explorer ustaw **BotArena** (lub **PersistentRpg**) jako projekt startowy.
2. Wybierz profil przy przycisku Start:
   - **G2O server (C#)** — tylko kod .NET (szybszy start debuggera),
   - **G2O server (C# + C++)** — tryb mieszany, widać też ramki natywne (`g2o-csharp.dll`, G2O); dłuższe wczytywanie symboli = większe ryzyko rozłączenia graczy,
   - **Symulacja G2O (bez klienta)** — pułapki bez rozłączeń (sekcja 0).
3. F5. Build w konfiguracji **Debug** kopiuje tryb do `runtime/server-windows-x64/gamemodes/<Tryb>` (`Directory.Build.targets`), potem startuje serwer pod debuggerem. Pułapki w `Start`, zdarzeniach, komendach i AI działają od pierwszego ticka.
4. W trakcie sesji: zmień kod i **Ctrl+Shift+B** — nowy build trafia na serwer, a hot-reload (`csharpStart(..., true)` w `bootstrap.nut`) przeładowuje tryb bez restartu. Debugger ładuje nowy moduł z symbolami (PDB jest wczytywany razem z DLL).

Aktywny tryb wybiera `config.xml` serwera (`<import src="gamemodes/.../scripts.xml" />`); PersistentRpg włącza `deploy-persistent-rpg.ps1 -Activate`. Inny serwer: `-p:G2OServerDirectory=...`; bez kopiowania: `-p:G2OCopyToServer=false`.

## 2. Podłączenie do już działającego serwera

**Debug > Attach to Process** (Ctrl+Alt+P) → `G2O_Server.x64.exe`, **Code type: Managed (.NET Core, .NET 5+)** (opcjonalnie też **Native**). PID i TID wątku gry są w logu startu:

```
[C#] Loaded BotArena.Gamemode from BotArena.dll; PID 12508, game thread TID 47728.
```

Żeby trafić pułapkę w `IGamemode.Start`, uruchom serwer z oczekiwaniem na debugger:

```powershell
$env:G2O_CSHARP_WAIT_DEBUGGER = "60"   # sekundy; potem start bez debuggera
.\start-server.cmd
```

Log pokaże `Waiting up to 60 s for a debugger: ... PID ...`; po podłączeniu tryb startuje dalej.

## 3. Co oglądać w Visual Studio

| Okno | Do czego |
| --- | --- |
| **Threads** (Ctrl+Alt+H) | Wątek gry ma TID z logu — cały kod trybu (zdarzenia, timery, kontynuacje `await`) działa na nim. Inne wątki to pula .NET (np. zapytania do bazy), GC, sieć G2O. |
| **Parallel Stacks** | Stosy wszystkich wątków naraz; w trybie mieszanym widać przejście G2O → `g2o-csharp.dll` → C#. |
| **Call Stack** | Ramki `GothicOnline.Server.Dispatch` / `ApiRuntime.Subscribe` oznaczają wywołanie ze zdarzenia G2O. |
| **Diagnostic Tools → Memory Usage** | Migawki sterty .NET i porównanie (rosnąca liczba obiektów = wyciek). |
| **Exception Settings** | Zaznacz *Common Language Runtime Exceptions*, żeby zatrzymać się na wyjątku, zanim SDK go zaloguje i odizoluje. |

## 4. Diagnostyka bez debuggera

Z konsoli serwera / skryptu Squirrel:

```squirrel
csharpDiagnostics();   // log: PID, TID wątku gry, wątki, pamięć, GC, subskrypcje, timery, kolejka Post
csharpDump();          // pełny zrzut pamięci: dumps/csharp-RRRRMMDD-GGMMSS.dmp (Linux: rdzeń ELF przez createdump, zob. linux.md)
```

Z C# (np. komenda admina):

```csharp
[Command("diag", Permission = "admin")]
private string Diag(Player caller) => server.Diagnostics.Snapshot().ToString();

[Command("dump", Permission = "admin")]
private string Dump(Player caller) => "Zapisano " + server.Diagnostics.WriteDump();
```

Zrzut `.dmp` otwórz w Visual Studio (**File > Open > File**): **Debug with Mixed** pokazuje stosy C#/C++ wszystkich wątków i wartości zmiennych w chwili zrzutu, **Debug Managed Memory** — zawartość sterty .NET (typy, liczby obiektów, kto je trzyma). Zrzut zawiera całą pamięć procesu (~100+ MB), a serwer jest wstrzymany na czas zapisu — używaj przy zawieszeniach, wyciekach i dziwnych stanach, nie co tick.

## 5. Watchdog i statystyki (moduł C++)

Moduł mierzy każde wywołanie C# (zdarzenie, `csharpCall`, funkcja zarejestrowana z C#) na wątku gry. Osobny wątek natywny co 100 ms sprawdza, czy trwające wywołanie nie przekroczyło limitu. Nie dotyka maszyny Squirrel, więc działa także wtedy, gdy C# zablokował wątek gry.

```squirrel
csharpWatchdog(100, 10000, true); // domyślnie: wolne > 100 ms, zawieszenie > 10 s, zrzut przy zawieszeniu (0 = wyłączone)
local s = csharpStats();          // csharpStats(true) zeruje liczniki
print(s.ticks + " ticków, " + s.bridgeCalls + " przejść C#→Squirrel, " + s.managedCalls + " wywołań C# (" + s.managedMs + " ms)");
foreach (e in s.slowest) print(e.name + ": " + e.calls + "x, max " + e.maxMs + " ms, razem " + e.totalMs + " ms");
// s.slowCalls, s.hangs, s.lastDump (ścieżka ostatniego zrzutu albo null)
```

- **Wolne wywołanie** (np. `onPlayerHit` trwał 140 ms) trafia do logu serwera: nazwa zdarzenia, czas, maksimum i liczba wywołań. Najwyżej jeden wpis na zdarzenie co 5 s, więc wolny `onTick` nie zaleje logu.
- **Zawieszenie** (wywołanie trwa dłużej niż `hangMs`) jest zgłaszane *w trakcie*: na stderr, do `logs/csharp-watchdog.log` i (po odblokowaniu) do logu serwera, z TID wątku gry. Przy `dumpOnHang` watchdog zapisuje `dumps/hang-RRRRMMDD-GGMMSS.dmp` (Linux: przez `createdump`) — po otwarciu w Visual Studio wątek gry pokazuje linię, w której C# utknął (pętla, `Task.Result`, blokada, zapytanie SQL). Po zakończeniu wywołania log dostaje „finished after … s”.
- Gdy podłączony jest debugger, wolne wywołania i zawieszenia nie są zgłaszane — zatrzymanie na pułapce to nie zawieszenie.
- `slowest` to 10 zdarzeń/funkcji o największym czasie pojedynczego wywołania od ostatniego zerowania; `managedMs` to łączny czas C# na wątku gry (porównaj z liczbą ticków, żeby ocenić obciążenie).

## 6. Błędy

- Wyjątki w zdarzeniach, komendach, timerach i `server.Run` są logowane ze stosem i nie przerywają serwera.
- Nieobsłużony wyjątek na wątku tła (np. w `Task.Run` bez `await`) kończy proces .NET; zanim to nastąpi, host zapisuje go ze stosem i TID do konsoli i `logs/csharp-errors.log`. Tam trafiają też nieobserwowane wyjątki zadań.
- Awarię całego procesu (np. w kodzie natywnym) przechwytuje crashpad z dystrybucji G2O.
