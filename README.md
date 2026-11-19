# Gothic Online C# SDK 0.2

Natywny moduł C++ ładuje .NET 10 wewnątrz serwera Gothic Online. Logikę gry piszesz w C#, używając obiektów `Player` i `Npc`, typowanych zdarzeń oraz danych gry.

Interfejs przygotowano pod G2O **0.3.9.3**. Moduł obsługuje serwer Windows x64/x86 oraz Linux; architektura modułu i .NET Runtime musi odpowiadać procesowi G2O.

## Zawartość repozytorium

- `native/` — moduł C++ (`g2o-csharp`): most Squirrel ↔ .NET, host `nethost`, narzędzia deweloperskie.
- `src/GothicOnline.Server/` — SDK w C#: typowane API, zdarzenia, komendy, encje, timery, protokół klient–serwer.
- `src/GothicOnline.Hosting/` — host .NET ładowany przez moduł natywny.
- `tools/ProtocolGen/` — generator protokołu.
- `bindings/` — opis API G2O używany do generowania kodu.
- `docs/` — dokumentacja (typowane API, tryb gry, debugowanie, Linux).
- `CMakeLists.txt`, `GothicOnline.CSharp.sln`, `Directory.Build.props`, `global.json` — pliki budowania.

Repozytorium nie zawiera serwera G2O, przykładowych trybów gry ani zasobów.

## Wymagania

- .NET SDK 10 (`global.json`),
- CMake 3.24+ i kompilator C++20 (MSVC na Windows, GCC/Clang na Linuksie),
- paczka hosta .NET (`Microsoft.NETCore.App.Host.<rid>`) albo ścieżka w `-DDOTNET_HOST_DIR=...`.

## Budowanie

```powershell
dotnet build GothicOnline.CSharp.sln -c Release
cmake -S . -B build -A x64
cmake --build build --config Release
```

Moduł powstaje jako `g2o-csharp.<arch>.dll` (Windows) lub `g2o-csharp.<arch>.so` (Linux) wraz z `nethost`.

## Pisanie trybu gry

Tryb gry to zwykła biblioteka .NET 10, która odwołuje się do `GothicOnline.Server.dll`.

```csharp
using GothicOnline;

namespace MyServer;

public sealed class Gamemode : IGamemode
{
    public void Start(Server server)
    {
        server.Events.Initialized.Subscribe(() => server.Log("Gotowe."));
        server.Events.PlayerJoined.Subscribe(e =>
        {
            Player player = e.Player;
            player.Instance = NpcInstance.Hero;
            player.MaxHealth = 600;
            player.Health = player.MaxHealth;
            player.World = WorldName.NewWorld;
            player.Position = new Position(0, 200, -1500);
            player.SetRespawnDelay(TimeSpan.FromSeconds(5));
            player.Spawn();
            player.SendMessage(ColorRgb.Gold, "Witaj!");
        });
        server.Events.PlayerCommand.Subscribe(e =>
        {
            if (e.Command.TrimStart('/') == "heal")
                e.Player.Health = e.Player.MaxHealth;
        });
    }
}
```

- [Typowane API, cykl życia obiektów i migracja](docs/typed-api.md)
- [Komendy, timery, `async`, protokół klient–serwer, hot-reload](docs/gamemode-guide.md)
- [Debugowanie w Visual Studio](docs/debugging.md)
- [Linux](docs/linux.md)
- [Pokrycie API](docs/api-coverage.md)

Licencje komponentów zewnętrznych: [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).
