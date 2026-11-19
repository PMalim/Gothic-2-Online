# Kontrakt SDK 0.2

SDK opisuje używany interfejs serwera G2O 0.3.9.3. Publiczne obiekty gry i zdarzenia mają konkretne typy C#. Dynamiczny protokół z natywną maszyną Squirrel jest szczegółem implementacji; do rozszerzeń można wejść jawnie przez `Server.Scripting`.

## Tożsamość i cykl życia

| Typ | Znaczenie |
| --- | --- |
| `Player` | Konkretne połączenie gracza z konkretną sesją SDK. |
| `Npc` | Konkretna generacja zdalnego NPC. |
| `Character` | Wspólne właściwości i operacje gracza oraz NPC. |
| `PlayerId` | Nieujemny identyfikator slotu gracza. |
| `NpcId` | Nieujemny identyfikator NPC. |
| `VirtualWorldId` | Nieujemny identyfikator wymiaru świata. |

Do długotrwałego przechowywania i jako cele ataku używaj `Player` / `Npc`. G2O może ponownie przydzielić numeryczne id. Po rozłączeniu gracza lub zniszczeniu NPC stary obiekt otrzymuje `IsValid == false`; jego operacje zgłaszają `ObjectDisposedException`. Nowy obiekt o tym samym id ma odrębną tożsamość. Po zatrzymaniu hosta wszystkie obiekty poprzedniej sesji tracą ważność. Przekazanie postaci do operacji innej sesji jest odrzucane.

`Player.Id` i `Npc.Id` mają różne typy, bez niejawnych konwersji do `int` lub między sobą. Jawne `.Value` jest dostępne do logowania i integracji. Samo id nie koduje generacji obiektu.

```csharp
Player? player = server.Players.Find(new PlayerId(0));
Npc npc = server.Npcs.Create("Bandyta", new NpcInstance("BDT_10309_ADDON_RANGERBANDIT_L"));
npc.Destroy();
bool valid = npc.IsValid; // false
```

`Players` enumeruje migawkę aktualnie połączonych graczy. `Npcs` zawiera obiekty poznane przez `Create`, `Find` lub zdarzenia G2O. `Find` zwraca `null`, a `Get` zgłasza `KeyNotFoundException` przy braku obiektu. Niszczenie NPC odbywa się jawnie przez `Npc.Destroy`; host nie przejmuje własności każdego NPC utworzonego przez inne moduły.

## Dane gry i jednostki

| Typ | Kontrakt |
| --- | --- |
| `Position` | Trzy skończone `float`, w centymetrach. |
| `Distance` | Nieujemna, skończona liczba centymetrów. `FromMeters` wykonuje jawną konwersję. |
| `Angle` | Skończone stopnie, normalizowane do `[0,360)`. |
| `ColorRgb` | Trzy składowe `byte` 0–255. `FromRgb(int,...)` sprawdza zakres. |
| `Proficiency` | Procent 0–100. |
| `GameTime` | Godzina 0–23 i minuta 0–59. |
| `TimeSpan` | Czasy rzeczywiste i opóźnienia, bez domyślnego znaczenia „sekundy lub milisekundy”. |
| `ItemInstance` | Nazwa instancji przedmiotu, normalizowana do wielkich liter. |
| `NpcInstance` | Nazwa instancji postaci; osobny typ od przedmiotu. |
| `AnimationName` | Identyfikator animacji. |
| `WorldName` | Niepusta nazwa świata, normalizowana do wielkich liter i separatorów `\`. |

Identyfikatory instancji i animacji dopuszczają litery ASCII, cyfry i podkreślenia. Konstruktor sprawdza format. Istnienie konkretnej instancji zależy od `GOTHIC.DAT` i `data.xml`; nie jest własnością systemu typów C#. `default(ItemInstance)`, `default(NpcInstance)`, `default(AnimationName)` i `default(WorldName)` są niezainicjalizowane i nie mogą zostać wysłane do G2O.

Do instancji znanych z `data.xml` BotArena udostępnia wygenerowane `GameItems` i `GameNpcs` w przestrzeni `BotArena.GameData`. Pola mają odpowiednio typ `ItemInstance` i `NpcInstance`. Katalog zawiera hash danych wejściowych i jest regenerowany przez `scripts/generate-game-catalog.ps1`; wdrażanie uruchamia generator przed kompilacją. Usunięcie instancji z danych, do której kod nadal się odwołuje, powoduje błąd kompilacji po regeneracji. Generator sprawdza nazwy i nie przetwarza DTD ani zewnętrznych encji XML.

`SetRespawnDelay(null)` wyłącza automatyczne odradzanie. Inne wartości muszą być całkowitą liczbą milisekund od 1001 do `int.MaxValue`, zgodnie z kontraktem G2O. Zdrowie i siła są nieujemne, maksymalne zdrowie dodatnie, a liczba dodawanych przedmiotów dodatnia.

`WeaponMode`, `WeaponSkill`, `MeleeAttack` i `DisconnectReason` mają odrębne typy. Wartości C# są mapowane na stałe pobrane z serwera; nie zakładają zgodności numeracji z konkretnym buildem G2O. Nieznany tryb broni powoduje `GothicApiContractException`. Nieznany kod rozłączenia jest reprezentowany jako `DisconnectReason.Unknown` wraz z `NativeReasonCode`.

## Obsługiwana powierzchnia API

Typowana warstwa obiektowa pokrywa wszystkie funkcje serwera z dokumentacji G2O 0.3.9 (`server-functions`: chat, game, npc, player, streamer, waypoint) oraz wszystkie 50 zdarzeń serwera. Nowe elementy wywołują wygenerowane, sprawdzone bindingi `server.Api.Server`, więc typy argumentów i wyników są kontrolowane po obu stronach. Część typów pomocniczych pochodzi z przestrzeni `GothicOnline.Api` (`Talent`, `DamageType`, `Hand`, `PlayerContext`, `PlayerVisual`, `Scale3`, `MdsName`, `WaypointName`, `BanInfo`, `Packet`, `PacketReliability`, `Sky`) — dodaj `using GothicOnline.Api;`.

| Obiekt | Operacje |
| --- | --- |
| `Server` | `Players`, `Npcs`, `Events`, `Clock`, `Chat`, `MaxSlots`, `SetTime`, `Log`, `Post`, `Description`, `DefaultWorld`, `IsPublic`, `Hostname`, `Time`, `Day`, `SetTime(GameTime,int)`, `DayLength`, `Exit`, `Sky`, `Bans`, `Waypoints`, `GroundItems`, `FindNearby`, `Snapshot(postacie)` → `CharacterState` (zbiorczo, jedno przejście), `Broadcast(Packet)`. |
| `Character` — stan | `Name`, `Health`, `MaxHealth`, `Mana`, `MaxMana`, `Strength`, `Dexterity`, `MagicLevel`, `IsDead`, `IsUnconscious`, `IsSpawned`, `IsInvisible`, `Collision`, `GetRespawnDelay`, `GetWeaponSkill`, `GetProtection`, `Get/SetTalent`, `Get/SetContext`. |
| `Character` — świat | `Position`, `Angle`, `Facing`, `CameraPosition`, `Chunk`, `World`, `ChangeWorld`, `VirtualWorld`, `StreamRadius`, `Focus`, `StreamedCharacters`, `SpawnedCharacters`. |
| `Character` — wygląd | `Instance`, `NameColor`, `Visual`, `SetVisual`, `Fatness`, `Scale`, `Overlays`, `ApplyOverlay`, `RemoveOverlay`. |
| `Character` — akcje | `SetRespawnDelay`, `SetWeaponSkill`, `Spawn`, `Unspawn`, `Respawn`, `WeaponMode` (get/set), `DrawWeapon`, `RemoveWeapon`, `ReadySpell`, `UnreadySpell`, `Hit`, `PlayAnimation`, `StopAnimation`, `FadeOutAnimation`, `CurrentAnimation(Id)`, `Play/StopFaceAnimation`, `FaceAnimations`, `SetAngle`, `TurnTowards`. |
| `Player` | `PlayerId Id`, `IsConnected`, `SendMessage`, `SendPlayerMessage`, `Ping`, `IpAddress`, `MacAddress`, `Serial`, `Uid`, `Kick`, `Ban(TimeSpan?,string)`, `Send(Packet)`, `SendToStreamed(Packet)`. |
| `Npc` | `NpcId Id`, `Player? Host`, `SetHost`, `Actions`, `AttackMelee`, `AttackRanged`, `CastSpell`, `UseClosestMob`, `Destroy`. |
| `Inventory` | `Give`, `Remove`, `Equip(ItemInstance[,slot])`, `Unequip`, `Use`, `UseToState`. |
| `Equipment` | `Armor`, `MeleeWeapon`, `RangedWeapon`, `Helmet`, `Shield`, `Amulet`, `Belt`, `GetRing(Hand)`, `GetSpell(slot)`. |
| `NpcActionQueue` | `Count`, `Clear`, `Push(NpcAction)`, `LastId`, `IsFinished`, `IsQueued`, `this[index]`, `Entries`; `server.Npcs.ActionTypeOf(action)`. |
| `NpcCollection` | `Create`, `Find`, `Get`, `Snapshot(npcs?)` → `NpcState` (śmierć, host, pozycja, kolejka akcji, tryb broni, zdrowie; jedno przejście przez most dla wszystkich NPC). |
| `Chat` | `Broadcast`, `BroadcastPlayerMessage`. |
| `BanList` | `GetAll`, `Add(BanInfo)`, `Remove(BanInfo,single)`. |
| `WaypointService` | `GetPosition`, `FindNearest`, `FindPath` (klasa `Way`). |
| `GroundItemCollection` / `GroundItem` | `Create`, `Find`; uchwyt po id: `Instance`, `Amount`, `World`, `Position`, `Rotation`, `VirtualWorld`, `PhysicsEnabled`, `Snapshot`, `Exists`, `Destroy`. |

Gettery zwracające w G2O `null` dla nieistniejącej postaci zgłaszają `GothicApiException`. Instancje natywne (`Vec3`, `Color`, `Vec2i`) są kopiowane do wartości C# (`Position`, `ColorRgb`, `ChunkIndex`) i od razu zwalniane. `GroundItem` nie trzyma referencji Squirrel — każda operacja wyszukuje przedmiot po id, więc po jego podniesieniu zgłasza `GothicApiException`, a po `Destroy` — `ObjectDisposedException`. `Ban(null)` oznacza ban permanentny, inaczej pełne minuty. `StreamRadius` ma limit G2O 15000 cm.

Świadomie bez osobnego odpowiednika: `serverLog` (zastępuje go `Server.Log`) i `isPlayer` (zastępują go `Players.Find`/`Npcs.Find`). Funkcje współdzielone bez kontekstu gry (hashe, timery, własne zdarzenia, `sscanf`) pozostają w `server.Api.Shared`; w C# zwykle wygodniej użyć odpowiedników .NET.

## Typowane zdarzenia

Każda właściwość `server.Events` udostępnia `Subscribe`. Wynik jest `IDisposable`; jego usunięcie odpina natywny handler. Priorytet ma domyślnie wartość 9999; mniejsza liczba oznacza wcześniejsze wykonanie.

`int.MinValue` i `int.MaxValue` są zarezerwowane dla ewidencji cyklu życia SDK. Wszystkie subskrypcje użytkownika wykonują się między tymi fazami. Payload rozłączenia lub zniszczenia zachowuje tę samą tożsamość obiektu dla kolejnych subskrybentów, także gdy wcześniejszy handler sprawdzi już nieistniejący obiekt przez `Find`.

| Zdarzenie SDK | Payload / nazwa natywna |
| --- | --- |
| `Initialized` | Brak argumentów; `onInit`. |
| `Exiting` | Brak argumentów; `onExit`. |
| `Tick` | `TickEvent(Elapsed, Delta)`; `onTick` bez argumentów. |
| `PlayerJoined` | `PlayerJoinedEvent(Player)`; `onPlayerJoin`. |
| `PlayerDisconnected` | `PlayerDisconnectedEvent(Player,Reason,NativeReasonCode)`; `onPlayerDisconnect`. |
| `PlayerCommand` | `PlayerCommandEvent(Player,Command,Parameters)`; `onPlayerCommand`. |
| `PlayerMessage` | `PlayerMessageEvent(Player,Message)`; `onPlayerMessage`. |
| `CharacterRespawned` | `CharacterRespawnedEvent(Character)`; `onPlayerRespawn`, także dla NPC. |
| `CharacterDamaged` | `CharacterDamagedEvent(Victim,Attacker,Description)`; `onPlayerDamage`. |
| `NpcCreated` | `NpcCreatedEvent(Npc)`; `onNpcCreated`. |
| `NpcDestroyed` | `NpcDestroyedEvent(Npc)`; `onNpcDestroyed`. |
| `CharacterDied` | `CharacterDiedEvent(Victim,Killer?)`; `onPlayerDead`. |
| `HealthChanged`, `MaxHealthChanged`, `ManaChanged`, `MaxManaChanged` | `StatChangedEvent(Character,Previous,Current)`; `onPlayerChange(Max)Health/Mana`. |
| `WeaponModeChanged` | `WeaponModeChangedEvent(Character,Previous,Current)`; `onPlayerChangeWeaponMode`. |
| `EquipmentChanged` | `EquipmentChangedEvent(Character,Slot,Item?,Hand?,SpellSlot?)`; wszystkie 10 `onPlayerEquip*`. |
| `FaceAnimationToggled` | `FaceAnimationToggledEvent(Character,Animation,Playing)`; `onPlayerToggleFaceAni`. |
| `FocusChanged` | `FocusChangedEvent(Character,Previous?,Current?)`; `onPlayerChangeFocus`. |
| `NameColorChanged` | `NameColorChangedEvent(Character,ColorRgb)`; `onPlayerChangeColor`. |
| `ChunkChanged` | `ChunkChangedEvent(Character,ChunkIndex)`; `onPlayerChangeChunk`. |
| `WorldEntered` | `WorldEnteredEvent(Character,World)`; `onPlayerEnterWorld`. |
| `WorldChanging` | `WorldChangingEvent(Character,World,StartPoint)`, `Cancel()`; `onPlayerChangeWorld`. |
| `ItemTaken`, `ItemDropped` | `ItemTakenEvent`/`ItemDroppedEvent(Character,GroundItemInfo)`, `Cancel()`; `onPlayerTakeItem`/`onPlayerDropItem`. |
| `SpellSetup`, `SpellCast` | `SpellSetupEvent(Character,Spell?)`, `SpellCastEvent(Character,Spell?,Level)`. |
| `MobInteraction` | `MobInteractionEvent(Character,PreviousState,CurrentState)`; `onPlayerMobInteract`. |
| `Shot` | `ShotEvent(Character,Munition?)`; `onPlayerShot`. |
| `Teleported` | `TeleportedEvent(Character,VobName)`; `onPlayerTeleport`. |
| `CheatDetected` | `CheatDetectedEvent(Player,CheatType,NativeType)`; `onPlayerUseCheat`. |
| `CharacterSpawningForPlayer` | `CharacterSpawningForPlayerEvent(Observer,Character)`, `Cancel()`; `onPlayerSpawnForPlayer`. |
| `CharacterUnspawnedForPlayer` | `CharacterUnspawnedForPlayerEvent(Observer,Character)`; `onPlayerUnspawnForPlayer`. |
| `PacketReceived` | `PacketReceivedEvent(Player,Packet)`; `onPacket`. `Packet` ważny tylko w callbacku. |
| `BanAdding`, `BanRemoving` | `BanAddingEvent`/`BanRemovingEvent(BanInfo)`, `Cancel()`; `onBan`/`onUnban`. |
| `GameTimeChanged` | `GameTimeChangedEvent(Day,GameTime)`; `onTime`. |
| `NpcHostChanged` | `NpcHostChangedEvent(Npc,Current?,Previous?)`; `onNpcChangeHostPlayer`. |
| `NpcActionDispatched` | `NpcActionDispatchedEvent(Npc,Type,Action)`; `onNpcActionSent`. |
| `NpcActionCompleted` | `NpcActionCompletedEvent(Npc,Type,Action,Success)`; `onNpcActionFinished`. W handlerze nie zmieniaj kolejki akcji NPC ani nie niszcz NPC (G2O ją właśnie przetwarza, serwer pada) — reaguj przez `server.Post(...)`. |

Zdarzenia z `Cancel()` dziedziczą po `CancellableEvent`; anulowanie działa tylko w trakcie callbacku, później zgłasza `InvalidOperationException`. Natywne obiekty w payloadzie (`Packet`, `BanInfo.Meta`) są ważne wyłącznie podczas callbacku; dane przedmiotu na ziemi są kopiowane do `GroundItemInfo`. Nazwy `NpcActionDispatched/Completed` celowo różnią się od klas w `GothicOnline.Api`, aby uniknąć niejednoznaczności przy obu `using`.

Liczba i typy argumentów natywnych są sprawdzane przed wywołaniem handlera użytkownika. `CharacterRespawned` ma wspólną postać, ponieważ G2O używa tego samego zdarzenia dla gracza i NPC. Źródło obrażeń `Attacker` jest `null` dla natywnego id `-1`, np. upadku. Gracz o id 0 jest zwykłym prawidłowym obiektem, także jako host NPC.

`TickEvent.Elapsed` i `Delta` to wartości `TimeSpan` zegara sesji. Zegar odczytuje licznik G2O raz na tick i obsługuje jego przepełnienie 32-bitowe. Migawki eventów i pozycji można przechowywać; operacje na zawartych w nich postaciach nadal sprawdzają cykl życia tych obiektów.

```csharp
server.Events.PlayerCommand.Subscribe(e =>
{
    if (e.Command.TrimStart('/') == "heal")
        e.Player.Health = e.Player.MaxHealth;
});
```

### Obrażenia i czas życia callbacku

```csharp
server.Events.CharacterDamaged.Subscribe(e =>
{
    e.Amount /= 2; // zapisuje zmianę do natywnego DamageDescription
    if (e.Victim is Player && e.Attacker is Npc)
        e.Cancel();
});
```

`Description` jest migawką `DamageInfo`: ilość obrażeń, maska `DamageFlags`, opcjonalny przedmiot, dystans w centymetrach, opcjonalny id czaru, poziom czaru i nazwa trafionego węzła. `DamageFlags` zachowuje surową maskę bitową, również bity nieznane SDK. To pole nie przyjmuje `WeaponMode` ani `MeleeAttack`.

`Amount` i `Cancel()` można zmieniać/wywoływać wyłącznie podczas tego callbacku, na wątku gry. Próba użycia po zakończeniu albo w zagnieżdżonym innym zdarzeniu jest odrzucana. Natywna referencja opisu jest zwalniana automatycznie, a migawka pozostaje dostępna. W zdarzeniach, których dokumentacja G2O nie oznacza jako anulowalne, SDK nie udostępnia `Cancel`.

## Wątek i błędy

Wszystkie wywołania G2O odbywają się na wątku serwera. `Server.Post` przyjmuje pracę z wątku tła i wykonuje ją w kolejnym ticku. Callbacki są synchroniczne; SDK odrzuca delegaty `async void`, także w `Post`. Przykład:

```csharp
_ = Task.Run(() =>
{
    string result = "wynik operacji poza wątkiem gry";
    server.Post(s => s.Log(result));
});
```

Zatrzymuj własne zadania w `IGamemode.Stop`. Po zatrzymaniu `Post` zgłasza `ObjectDisposedException`; kolejka jest opróżniana z oczekujących zleceń. Na tick wykonywanych jest maksymalnie 1000 zleceń. Właścicielem `Server` jest host; tryb gry implementuje `Stop`, a nie wywołuje `Server.Dispose`.

| Sytuacja | Wynik |
| --- | --- |
| Niewłaściwy typ parametru / payloadu C# | Błąd kompilacji. |
| Niepoprawny zakres wartości | `ArgumentException` / `ArgumentOutOfRangeException` przed wywołaniem natywnym. |
| Usunięta postać / zatrzymana sesja | `ObjectDisposedException`. |
| Wywołanie API z wątku tła | `InvalidOperationException`. |
| Błąd funkcji natywnej | `GothicApiException`. |
| Nieoczekiwany typ zwracany, przepełnienie lub schemat zdarzenia | `GothicApiContractException`. |

Wyjątki z handlerów są logowane i izolowane na granicy .NET; kolejne handlery mogą się wykonać. Kontrolowana konwersja liczb całkowitych sprawdza zakres. `double` → `float` wymaga wartości skończonej i mieszczącej się w typie. Ciągi, wartości logiczne, liczby całkowite i zmiennoprzecinkowe nie są wzajemnie zgadywane ani zaokrąglane. Natywna część dodatkowo sprawdza zakres `SQInteger` i `SQFloat` właściwy dla architektury.

## Jawnie dynamiczne rozszerzenia

```csharp
using GothicOnline.Scripting;

int custom = server.Scripting.Call<int>("myCustomFunction", 123);
using GameObject instance = server.Scripting.Create("MyCustomClass");
```

Ta warstwa jest przeznaczona do niestandardowych modułów i jeszcze nieopisanych bindingów. Nazwa i sygnatura funkcji są w niej sprawdzane podczas wykonania. `GameObject` ma jawny cykl życia `Dispose`; zwalnianie z finalizera lub innego wątku jest przekazywane do wątku serwera. Argumenty będące enumami wymagają świadomego mapowania; dynamiczne wywołanie nie wysyła automatycznie wartości logicznych enumów SDK.

## Migracja 0.1 → 0.2

| Dawniej | SDK 0.2 |
| --- | --- |
| `server.On("onPlayerJoin", e => e.Get<int>(0))` | `server.Events.PlayerJoined.Subscribe(e => e.Player...)` |
| `server.SetPlayerHealth(id,100)` | `player.Health = 100` |
| `server.GetPlayerPosition(id)` | `player.Position` |
| `server.CreateNpc(name,string)` | `server.Npcs.Create(name,new NpcInstance(...))` |
| `server.AttackMelee(npcId,playerId,int)` | `npc.AttackMelee(player,MeleeAttack.Forward)` |
| `getNpcHostPlayer(...) == -1` | `npc.Host is null` |
| Milisekundy w `int` | `TimeSpan` |
| Dynamiczne `server.Call<T>` | `server.Scripting.Call<T>` dla rozszerzeń |

SDK 0.2 jest zmianą publicznego kontraktu. Przebuduj tryb gry i wdróż host oraz `GothicOnline.Server.dll` razem. Host odrzuca biblioteki skompilowane przeciw innej wersji major/minor kontraktu z komunikatem o konieczności przebudowy.

## Most natywny i wydajność

Najdroższe jest przejście C# → C++ → Squirrel, a nie samo sprawdzanie typów (benchmark na mocku: wywołanie funkcji w Squirrelu ~0,15 µs, jedno przejście przez most ~0,7 µs). Dlatego pracę na danych Squirrel wykonuje moduł C++:

- **Projekcje rekordów.** Wyniki `Vec3`, `Vec2i`, `Color` oraz tabele `{x,y,z}`, `{day,hour,min}`, `{hour,min}`, `{name,index}`, `PlayerVisual`, `WaypointInfo`, `NpcActionInfo` i tablice `FaceAnimation`/`NpcActionEntry` są czytane pole po polu w C++ i wracają jako jedna tablica prymitywów — jedno przejście, bez uchwytu Squirrel do zwolnienia. Funkcje zwracające `Vec3`/`Vec2i`/`Color` mają w `server.Api` bliźniacze metody `...Value` (np. `GetPlayerPositionValue` → `Vec3Value`); typowana warstwa (`Position`, `Facing`, `Chunk`, `NameColor`, `GroundItem`, `Waypoints`) używa wyłącznie ich.
- **Kontrola klasy wyniku.** Deskryptor bindingu zna oczekiwaną klasę; instancja innej klasy jest odrzucana w C++ (`sq_instanceof`) z komunikatem „unexpected class”. Rekord bez wymaganego pola zgłasza „Record field is missing”. Klasa nieobecna w tablicy root danej wersji G2O nie jest traktowana jako błąd.
- **Klucze tworzone raz.** Nazwy funkcji, właścicieli (`ItemsGround`, `Sky`), klas i pól są konwertowane do kodowania Gothic i zapamiętywane jako stringi Squirrel przy pierwszym użyciu (do 4096 nazw dynamicznych); cache jest czyszczony przy `csharpStop`, bo kolejny start może użyć innej strony kodowej.
- **Wyniki obiektowe bez klonowania.** Świeży obiekt zwrócony przez binding jest opakowywany bez dodatkowego przejścia `Identity`.
- **Zdarzenia: jeden handler natywny na grupę.** Subskrypcje o tym samym zdarzeniu, priorytecie i kształcie argumentów dzielą jeden handler G2O. Argumenty są czytane w C++ raz, a C# rozsyła je do subskrybentów w kolejności subskrypcji (każdy dostaje własne obiekty; wyjątek jednego nie zatrzymuje kolejnych; odpięty w trakcie emisji nie jest już wywoływany). Priorytet jest częścią klucza grupy, więc kolejność względem handlerów `.nut` się nie zmienia. Ostatni `Dispose` w grupie usuwa handler natywny.
- **Argumenty zdarzeń czytane w C++.** Zdarzenia z argumentem-rekordem mają wygenerowany kształt (`api_event_shapes`); `ChunkChanged` dostaje `Vec2i` jako `[x, y]` bez uchwytu Squirrel. Kształt jest opcjonalny dla subskrypcji, więc `server.Api.Events.OnPlayerChangeChunk` nadal dostaje instancję `Vec2i`.
- **Wywołania zbiorcze.** `Operation.Batch` wykonuje M getterów (funkcje root z jednym id) dla N postaci w C++ i zwraca jedną tablicę. Korzystają z tego `server.Snapshot(postacie)` → `CharacterState` (spawn, śmierć, zdrowie, max. zdrowie, pozycja, świat, wirtualny świat) oraz wyliczanie `server.Players` (wszystkie sloty w jednym przejściu). BotArena czyta stan graczy przez `Snapshot`. Dla AI NPC: `server.Npcs.Snapshot()` → `NpcState`; pomiar `npc-load` (100 NPC, 7 wartości na NPC): ~127 µs zamiast ~330 µs przy osobnych wywołaniach. Enumy są dekodowane przez zapamiętaną mapę kod → wartość.
- **Argumenty zdarzeń** czytane w C++ zostały tylko dla `ChunkChanged`: pozostałe zdarzenia z obiektami to rzadkie akcje (podniesienie/wyrzucenie przedmiotu, ban) albo obiekty, które muszą pozostać instancją (opis obrażeń do modyfikacji, pakiet do odczytu) — pomiar nie uzasadnia dalszych zmian.
- **Mniej pracy w C# na wywołanie.** Bufory argumentów są w puli i używają alokatora przyrostowego (zamiast alokacji pamięci natywnej i list przy każdym wywołaniu), kodowanie argumentów nie używa LINQ, cechy typów są liczone raz, a `Decode<T>` ma szybkie ścieżki dla `int`, `bool`, `float`, `string`, `WorldName`, `VirtualWorldId` i `Vec3Value`. Teksty ASCII nie są konwertowane między CP1250 a UTF-8.

Pomiar: `ctest -C Release -V -R "bridge-(benchmark|profile)"` w `build/windows-x64` (wypisuje µs/op, nigdy nie kończy się błędem z powodu czasu; `bridge-profile` rozbija jedno wywołanie na etapy). Wyniki na mocku:

| Operacja | Przed przebudową | Projekcje + cache | Zdarzenia, batch, C# |
| --- | --- | --- | --- |
| wywołanie zwracające `int` (`GetMaxSlots`) | 0,85 µs | 0,73 µs | 0,27 µs |
| `player.Health` | 0,84 µs | 0,68 µs | 0,45 µs |
| `player.Position` | 2,7 µs | 1,35 µs | 0,81 µs |
| `player.NameColor` | 3,6 µs | 1,4 µs | 0,88 µs |
| `server.Time` | 2,7 µs | 1,05 µs | 0,59 µs |
| stan 16 graczy (pętla, 6 odczytów każdy) | — | 91 µs | 57 µs |
| stan 16 graczy (`server.Snapshot`) | — | — | 31 µs |
| zdarzenie, 4 subskrybentów | — | 2,3 µs | 1,4 µs |
| zdarzenie z `Vec2i`, 4 subskrybentów | — | 9,5 µs | 1,95 µs |

W `Snapshot` ~22 µs to same 112 wywołań funkcji Squirrel (ok. 0,2 µs każde przez C API); most dokłada już niewiele. Na prawdziwym serwerze funkcje G2O mogą kosztować więcej lub mniej niż w mocku.

- **Filtry zdarzeń w C++.** `EventFilter.For(postacie)` i `EventFilter.Throttle(odstęp)` są sprawdzane w handlerze natywnym przed wejściem do .NET ([przewodnik](gamemode-guide.md)).
- **Kolejka zapisów — zmierzona i odrzucona.** Sprawdzono odkładanie zapisów `void` (pozycja, kąt, animacja) do jednej paczki wykonywanej w C++ na końcu wywołania. Pomiar `npc-load` (100 NPC × 3 zapisy): ~226 µs przy osobnych wywołaniach, ~255 µs z kolejką. Samo przejście przez most to ~0,1–0,15 µs z ~0,75 µs na zapis — reszta to funkcje Squirrel i kodowanie argumentów, których kolejka nie usuwa, a dokłada kopiowanie. Funkcji nie dodano.

Numery bindingów, projekcje i kształty zdarzeń są generowane wspólnie dla C++ i C# (`scripts/generate-api.mjs`). ABI mostu ma wersję 4 (`NativeApi`; host odrzuca inną), więc `modules/g2o-csharp.dll`, host i `GothicOnline.Server.dll` trzeba wdrażać razem, z jednego builda.

## Rozwijanie SDK

Układ `src/GothicOnline.Server` (foldery to obszary odpowiedzialności; przestrzenie nazw publicznego API się nie zmieniają):

| Folder | Zawartość |
| --- | --- |
| `Core/` | `Server` — fasada trybu: usługi, async, log (`Server.cs`) oraz stan gry i świata (`Server.Game.cs`); `IGamemode`, `Chat`, `ServerClock`, wyjątki, `Validate` |
| `Bridge/` | wewnętrzny most do C++: `NativeBridge` (wywołania, odczyt wyników, referencje Squirrel, handlery G2O), `BridgeValues` (ścisła konwersja), `ValueBuffer`, struktury ABI (`NativeTypes.cs`), stałe G2O |
| `Entities/` | `Character`, `Player`, `Npc`, `Inventory`, `Equipment`, `NpcActionQueue`, kolekcje graczy/NPC, migawki stanu |
| `Events/` | `ServerEvents`, `ServerEvent<T>`, `EventFilter`, `EventRouter` (wspólne handlery natywne i rozsyłanie), `Payloads/` — rekordy zdarzeń |
| `World/` | bany, waypointy, przedmioty na ziemi |
| `Threading/` | timery SDK, `AsyncScheduler` (NextTick, Delay, Run, kontekst synchronizacji), `GameThreadQueue` (`Post`) |
| `Scripting/` | dynamiczne `ScriptingApi`, `GameObject`, `GameEvent`, `[ScriptExport]`/`csharpCall`, `FunctionRegistry` (funkcje C# widoczne w Squirrel) |
| `Commands/`, `Network/`, `Diagnostics/` | komendy czatu, typowany protokół, diagnostyka i zrzuty |
| `Types/` | identyfikatory, nazwy, miary (`Position`, `Distance`, `GameTime`…), enumy |
| `Api/` | pełne API z dokumentacji: `GothicApi`, `ApiEvent`, `Values/`, `Runtime/ApiRuntime*.cs` (kodowanie, dekodowanie, obiekty, callbacki), `Generated/` — pliki z `scripts/generate-api.mjs` (nie edytować ręcznie) |

Każdy kolejny binding powinien określać nazwy i sygnatury z dokumentacji docelowej wersji G2O, jednostki, nullowalność, zasady własności referencji oraz zakres ważności w zdarzeniu. Dla nowego enumu należy dodać mapowanie nazw stałych. Typowane tryby nie powinny zależeć od `GameObject` lub od indeksów argumentów zdarzenia.

Testy uruchamiane przez `build.ps1` obejmują interop, logikę BotArena, kontrakty i rzeczywiste odrzucenie niepoprawnych programów przez kompilator. Fixtures są w `tests/type-safety`, a scenariusze z rzeczywistą maszyną Squirrel w `tests/native`. Ruch, kolizje i trafienia końcowo sprawdza się z klientem Gothic.
