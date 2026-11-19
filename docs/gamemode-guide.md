# Pisanie trybu gry: komendy, timery, async, protokół, hot-reload, baza danych

Uzupełnienie [kontraktu typowanego API](typed-api.md). Wszystko poniżej działa na wątku gry; przykłady pochodzą z `examples/BotArena` i `examples/PersistentRpg`.

## Komendy czatu (`server.Commands`)

```csharp
using GothicOnline.Commands;

public void Start(Server server)
{
    server.Commands.Permissions = (player, permission) => admins.Contains(player.Name); // bez tego komendy z Permission są zablokowane
    server.Commands.Register(this);
}

[Command("heal", Description = "leczy gracza", Permission = "admin", Aliases = ["h"])]
private string Heal(Player caller, Player target, int amount = 50)
{
    target.Health = Math.Min(target.Health + amount, target.MaxHealth);
    return $"{target.Name}: +{amount} HP"; // zwrócony string trafia na czat wywołującego
}

[Command("ogloszenie")]
private void Announce(Player caller, [Rest] string text) => server.Chat.Broadcast(ColorRgb.Gold, text);
```

- Pierwszy parametr to zawsze wywołujący `Player`. Kolejne są parsowane: `string`, `int`, `long`, `float`, `double`, `bool` (tak/nie, 1/0, true/false), dowolny `enum` (po nazwie), `Player` (id, dokładny nick albo jednoznaczny prefiks nicku), `ItemInstance`, `NpcInstance`, `AnimationName`, `WorldName`, `TimeSpan` (`30s`, `5m`, `2h`, `1d`). Tekst w cudzysłowie jest jednym argumentem.
- Parametry z wartością domyślną i typy nullable są opcjonalne. `[Rest] string` przyjmuje resztę linii.
- Zwracany typ: `void`, `string` (wiadomość dla gracza) albo `Task` (praca asynchroniczna, wyjątki są logowane).
- Błędny argument → komunikat z nazwą parametru i linia „Użycie: /heal <target> [amount=50]”. Wyjątek w komendzie jest logowany, gracz dostaje krótką informację.
- `/help` wypisuje komendy dostępne dla danego gracza, `/help heal` szczegóły. Teksty można zmienić w `server.Commands.Messages`, nazwę pomocy w `HelpCommand` (null wyłącza).
- Nieznane komendy nie są obsługiwane przez framework — inne subskrypcje `PlayerCommand` (lub skrypty `.nut`) mogą je przejąć.

## Timery i async

```csharp
server.Timers.Every(TimeSpan.FromMinutes(2), SaveAll);          // ServerTimer: Dispose/Cancel zatrzymuje
server.Timers.After(TimeSpan.FromSeconds(10), () => npc.Destroy());

server.Run(async () =>
{
    await server.NextTick();                                    // następny tick
    await server.Delay(TimeSpan.FromSeconds(3));                // zegar serwera
    var record = await store.LoadAsync(player.Name);            // I/O w tle...
    if (player.IsValid) player.Health = record.Health;          // ...a tu znów wątek gry
});
```

- Timery są liczone zegarem ticków (`server.Clock`), bez natywnych wywołań; dokładność = okres ticka G2O. Spóźniony serwer nie nadrabia każdego pominiętego interwału.
- Na wątku gry działa kontekst synchronizacji SDK: kod po każdym `await` wraca na wątek gry w kolejnym ticku. `server.Run` uruchamia asynchroniczną pracę i loguje jej wyjątki.
- Handlery zdarzeń nadal muszą być synchroniczne (anulowanie i obiekty zdarzenia są ważne tylko w trakcie callbacku); asynchroniczną resztę zleć przez `server.Run`.
- Przy zatrzymaniu/przeładowaniu trybu timery i oczekujące `NextTick`/`Delay` są anulowane, a zaległe kontynuacje odrzucane. Zapisz dane synchronicznie w `IGamemode.Stop` (tak robi PersistentRpg).

## Typowany protokół serwer ↔ klient

Wiadomość to zwykły typ C#:

```csharp
using GothicOnline.Network;

[Message(1)]
public sealed record ArenaStatusMessage(int AliveBots, int TotalBots);

server.Network.Broadcast(new ArenaStatusMessage(alive, total));
server.Network.Send(player, message);
server.Network.On<ChatRequest>((player, request) => { ... });
```

Kod klienta generuje narzędzie z tych samych typów:

```powershell
dotnet run --project tools/ProtocolGen -c Release -- path\to\Gamemode.dll path\to\protocol.g.nut
```

`protocol.g.nut` (dodaj w `scripts.xml` jako `type="client"` przed własnymi skryptami klienta) zawiera klasy wiadomości z `serialize`/`deserialize`, enumy oraz:

```squirrel
CSharpProtocol.on(ArenaStatusMessage, function(message) { Chat.print(255, 220, 120, "Boty: " + message.aliveBots); });
CSharpProtocol.send(ChatRequest("tekst"));
```

- Pola: `bool`, `sbyte`, `byte`, `short`, `ushort`, `int`, `uint`, `float`, `string`, `enum` (int), `Position` (`{x,y,z}`), `ColorRgb` (`{r,g,b}`), `ItemInstance`/`NpcInstance`/`AnimationName`/`WorldName` (string) oraz tablice/`List<T>` tych typów. Nazwy pól w Squirrelu: pierwsza litera mała.
- Format: `UInt8` kanał (`server.Network.Channel`, domyślnie 250) + `UInt16` id wiadomości + pola w kolejności deklaracji. Pakiety z innym pierwszym bajtem są ignorowane, więc protokół współistnieje ze skryptami używającymi własnych identyfikatorów pakietów.
- Nagłówek pliku zawiera skrót schematu (`// Schema: ...`); zmiana pól wymaga ponownego wygenerowania klienta. `deploy-bot-arena.ps1` robi to automatycznie.

## Wywoływanie C# ze skryptów .nut (`csharpCall`)

Pozwala przenosić logikę stopniowo: istniejące skrypty `.nut` wołają metody C# oznaczone `[ScriptExport]`.

```csharp
public sealed class Exports(HashSet<string> admins)
{
    [ScriptExport("isAdmin")]
    public bool IsAdmin(Player player) => admins.Contains(player.Name);

    [ScriptExport("reward")]
    public int Reward(Player player, ItemInstance item, int amount = 1) { player.Inventory.Give(item, amount); return amount; }
}
// w Start: server.Exports.Register(new Exports(admins));
```

```squirrel
if (csharpCall("isAdmin", pid)) { ... }
csharpCall("reward", pid, "ITMI_GOLD", 50);
```

- Argumenty: `bool`, `int`, `long`, `float`, `double`, `string`, enum (nazwa albo liczba), `Player`/`Npc`/`Character` (id; niepodłączony gracz to błąd), `PlayerId`, `NpcId`, `ItemInstance`, `NpcInstance`, `AnimationName`, `WorldName`, `Position` (`Vec3` albo tabela z `x, y, z`). Parametry z wartością domyślną można pominąć.
- Wynik: wartości proste, enum (liczba), postać (id), `Position`/`ColorRgb` (tabela), tablice i listy, słowniki (tabela).
- Typy parametrów są sprawdzane przy `Register`, nie przy pierwszym wywołaniu. Metoda `async`/`Task` jest odrzucana — `csharpCall` jest synchroniczny; długą pracę uruchom przez `server.Run` i zwróć od razu.
- Wyjątek w C# (oraz zła liczba/typ argumentów, nieznana nazwa) staje się błędem Squirrel z komunikatem, który `.nut` może złapać przez `try/catch`. Przy nieznanej nazwie komunikat wymienia dostępne eksporty.
- Wywołania są mierzone przez watchdog i `csharpStats()` ([debugowanie](debugging.md)).

## Filtry zdarzeń w module C++ (`EventFilter`)

Zdarzenia z postacią jako pierwszym argumentem można filtrować po stronie C++ — odrzucone zdarzenie nie przechodzi do .NET.

```csharp
// tylko zdrowie gracza 3
server.Events.HealthChanged.Subscribe(e => ..., filter: EventFilter.For(player3));
// najwyżej raz na sekundę na postać
server.Events.HealthChanged.Subscribe(e => ..., filter: EventFilter.Throttle(TimeSpan.FromSeconds(1)));
// Tick też można dławić; filtry łączą się
server.Events.Tick.Subscribe(_ => ..., filter: EventFilter.Throttle(TimeSpan.FromMilliseconds(500)));
var bossFilter = EventFilter.For(boss).AndThrottle(TimeSpan.FromMilliseconds(200));
```

- Throttle działa osobno dla każdej postaci (dla zdarzeń bez postaci — globalnie) i używa `getTickCount()` serwera.
- Filtr po postaci jest odrzucany (`ArgumentException`) dla zdarzeń bez postaci (`Tick`, `GameTimeChanged`, bany).
- Subskrypcje z tym samym filtrem dzielą handler natywny; z różnymi filtrami mają osobne.
- Filtr działa wewnątrz handlera G2O, więc nie zmienia kolejności względem handlerów `.nut` ani priorytetów.

## Hot-reload trybu C#

```squirrel
// bootstrap.nut
csharpStart("gamemodes/MyMode/MyMode.dll", "MyMode.Gamemode", 1250, true); // true = obserwuj DLL
```

- Z `hotReload = true` DLL trybu jest wczytywana do pamięci (plik nie jest blokowany). Po `dotnet publish` do tego katalogu serwer odczekuje 500 ms ciszy i przeładowuje tryb na końcu ticka: `Stop` starej wersji, zwolnienie jej `AssemblyLoadContext`, `Start` nowej. Gracze pozostają połączeni.
- Ręcznie: `csharpReload()` w Squirrelu albo `server.RequestReload()` w C# (np. komenda admina).
- W `Start` sprawdź `server.IsHotReload`: `onInit` i `onPlayerJoin` już minęły, więc przejdź po `server.Players` i odtwórz stan (BotArena tworzy wtedy boty od razu).
- Stan w pamięci starej wersji przepada — zapisz go w `Stop`. Jeśli stara wersja nie zostanie zwolniona (statyczne pola, wątki, zewnętrzne callbacki), host loguje ostrzeżenie o wycieku.
- Nieudane wczytanie nowej wersji zostawia C# zatrzymany; kolejna zmiana pliku ponawia próbę. Zmiana hosta/SDK/modułu natywnego nadal wymaga restartu serwera.

## Baza danych: PersistentRpg (MySQL + Dapper)

`examples/PersistentRpg` zapisuje postać (świat, pozycja, kąt, HP, mana, siła, zręczność, krąg, umiejętności broni, czas gry):

- wczytanie przy wejściu (`PlayerJoined` → `server.Run(LoadAsync)`), zapis przy wyjściu, autozapis co 2 minuty (`Timers.Every`), zapis synchroniczny w `Stop`/`Exiting`;
- komendy `/save` i `/stats`;
- konfiguracja: `config/mysql.env` w katalogu serwera (`MYSQL_USER`, `MYSQL_PASSWORD`, `MYSQL_DATABASE`, opcjonalnie `MYSQL_HOST`, `MYSQL_PORT`; zmienne środowiskowe mają pierwszeństwo). Bez konfiguracji — magazyn w pamięci z ostrzeżeniem w logu;
- migracje: `server/persistent-rpg/migrations/*.sql`, wykonywane raz w kolejności nazw (tabela `schema_migrations`). Nowa zmiana schematu = nowy plik. Te same pliki trafiają do `runtime/.../migrations`, które `docker-compose.yml` montuje jako skrypty startowe MySQL;
- identyfikatorem postaci jest nick — w prawdziwym serwerze dodaj logowanie.

```powershell
.\scripts\deploy-persistent-rpg.ps1 -Activate
```

Skrypt publikuje tryb do `runtime/server-windows-x64/gamemodes/PersistentRpg`, kopiuje migracje i (z `-Activate`) przełącza import w `config.xml`, zostawiając kopię poprzedniego pliku. Baza: `docker compose up -d mysql-server` w katalogu serwera.

Testy:

- `persistent-rpg` (w zwykłym `build.ps1`) — logika trybu z magazynem w pamięci.
- `.\scripts\test-mysql.ps1` — prawdziwy MySQL 9.1.0 (ten sam obraz co w `docker-compose.yml`) w tymczasowym kontenerze z losowym hasłem, bez wolumenu; po teście kontener jest usuwany (`-Keep` zostawia go). Sprawdza migracje (także ponowne uruchomienie), zapis/odczyt, upsert bez duplikatów, nazwy z polskimi znakami i porównanie bez wielkości liter (`utf8mb4_polish_ci`), 50 równoległych zapisów, a potem cały tryb przez most natywny w trzech sesjach (asynchroniczne wczytanie, zapis w `Stop`, zapis przy wyjściu). Ostrzeżenie o niezwolnionej wersji trybu jest traktowane jako błąd.

Upsert używa aliasu wiersza (`INSERT ... AS new ON DUPLICATE KEY UPDATE x = new.x`, MySQL 8.0.19+), bo `VALUES(kolumna)` MySQL 9 zgłasza jako przestarzałe. `MYSQL_POOLING=false` wyłącza pulę połączeń.

### Biblioteki z globalnym stanem a hot-reload

MySqlConnector rejestruje się w globalnym stanie diagnostyki .NET. Załadowany w kontekście trybu blokował jego zwolnienie — każdy restart lub hot-reload zostawiał w pamięci poprzednią wersję (wykrył to test na MySQL; wyłączenie puli nie pomagało). PersistentRpg oznacza go więc jako współdzielony:

```csharp
[assembly: SharedDependency("MySqlConnector")]
```

Host ładuje taką bibliotekę (i jej zależności) raz, do wspólnego kontekstu; reszta trybu jest nadal przeładowywana. Nie oznaczaj tak bibliotek, które cache'ują typy trybu (np. Dapper). Aktualizacja wersji współdzielonej biblioteki wymaga restartu serwera. Gdy host zaloguje „previous gamemode version is still referenced”, sprawdź, czy któraś zależność nie potrzebuje tego atrybutu.
