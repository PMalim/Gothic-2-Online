# Gothic Online C# SDK

[![Latest release](https://img.shields.io/github/v/release/PMalim/Gothic-2-Online)](https://github.com/PMalim/Gothic-2-Online/releases/latest)
[![Build and tests](https://github.com/PMalim/Gothic-2-Online/actions/workflows/build.yml/badge.svg?branch=main)](https://github.com/PMalim/Gothic-2-Online/actions/workflows/build.yml)
[![.NET 10](https://img.shields.io/badge/.NET-10-512BD4)](https://dotnet.microsoft.com/download/dotnet/10.0)
[![Windows and Linux](https://img.shields.io/badge/Windows_%7C_Linux-x64-276749)](https://github.com/PMalim/Gothic-2-Online/releases/latest)

Write server-side game modes for **Gothic 2 Online 0.4.2.0** in C#. Handle player events, control NPCs and reload your game mode while players stay connected. You can keep your existing Squirrel scripts and call them from C#.

**[Download the SDK](https://github.com/PMalim/Gothic-2-Online/releases/latest)** · [Create your first game mode](docs/quickstart.md) · [Install on an existing server](docs/install.md)

## Add a chat command

The [HelloGothic example](examples/HelloGothic/) registers commands with `server.Commands.Register(this)` in `Start`. When a player types `/heal`, this method restores their health.

```csharp
[Command("heal")]
private void Heal(Player player)
{
    player.Health = player.MaxHealth;
    player.SendMessage(ColorRgb.Green, "Health restored!");
}
```

## Explore the SDK

- [Game-mode API](docs/gamemode.md) — work with players, events, timers and packets.
- [CefHello](examples/CefHello/) — [run the demo](docs/cef.md) to exchange messages between C# and an in-game browser.
- [Creatures and VDFs](docs/creatures-and-vdf.md) — package custom assets and spawn a creature.
- [API reference](docs/api-coverage.md) — find the C# equivalent of a G2O function.

[All guides](docs/) · [Build from source](docs/build.md) · [Third-party notices](THIRD_PARTY_NOTICES.md)
