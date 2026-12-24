# Gothic Online C# SDK

Write server-side game modes for Gothic 2 Online in C#. The native G2O module hosts .NET 10 and exposes typed players, NPCs, world operations, events, timers and chat commands. It also provides access to Squirrel functions and can generate a Squirrel client script from C# packet types.

[Download Windows and Linux builds](https://github.com/PMalim/Gothic-2-Online/releases/latest) · [Build your first game mode](docs/quickstart.md) · [Install the plugin](docs/install.md) · [Game-mode API guide](docs/gamemode.md) · [Connect a CEF page](docs/cef.md)

The bindings target G2O 0.4.2.0. `server.Api.Sky.Raining` is read-only, and `server.Api.Server.SetServerDescription` accepts up to 8192 bytes on this engine version. Rebuild existing game modes against SDK 0.3 before upgrading. See the [API coverage report](docs/api-coverage.md) for the binding surface.

The JSON UTF-8 bindings convert between UTF-8 JSON and the configured game code page. A Windows-1250 session rejects characters its Squirrel strings cannot represent. The UUID methods are for ordinary identifiers such as game objects and correlation IDs. See the [G2O 0.4.1 changelog](https://docs.gothic-online.com/0.4.1/changelog/).

When a game mode loads, the console reports the SDK version, native bridge ABI, .NET runtime, architecture and binding version. The native bridge probes the G2O event functions required to start the SDK. Game modes can use `server.SupportsG2OFunction("functionName")` for optional functions.

Use `server.Snapshot(...)` and `server.Npcs.Snapshot(...)` for bulk reads. The module fills a typed buffer in one bridge call and the SDK returns a separate copy of the snapshot.

## Repository layout

| Path | Contents |
| --- | --- |
| `src/GothicOnline.Server` | Public C# SDK and typed bindings |
| `src/GothicOnline.Hosting` | .NET entry point and game-mode loading |
| `native` | C++ module and the bridge to G2O's Squirrel VM |
| `server` | XML import and startup script copied into the runtime package |
| `examples` | HelloGothic with chat commands and CefHello with a two-way browser panel |
| `client/cef` | Reusable Squirrel and JavaScript bridge for the G2O CEF module |
| `scripts`, `tools`, `bindings` | Build and test scripts, client protocol generator and binding definitions |
| `tests` | Native/managed integration tests and compile-time API checks |
| `templates` | Project templates installed with `dotnet new install` |

## Build from source

Install the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0), CMake 3.24 or newer and Git. The first native build fetches the pinned G2O module API, Squirrel and Sqrat.

**Windows** requires Visual Studio 2022 or newer with Desktop development with C++ and a Windows SDK. Match the G2O server architecture. For an x86 build, install the x86 .NET 10 host pack as well.

```powershell
.\scripts\build.ps1 -Architecture x64
```

The script writes `dist/gothic-online-csharp-windows-x64.zip` and the unpacked package in `dist/windows-x64`. It builds the SDK, native module and example, then runs the integration and compile-time tests.

**Linux** requires a C++20 compiler, build tools and the .NET SDK for the target architecture. Run the build on x64 or arm64.

```bash
bash scripts/build-linux.sh
```

The archive and unpacked files appear under `dist/`. Use the unpacked files with the corresponding G2O Linux server and follow the same [installation guide](docs/install.md).

For an offline native build, use `-SqApiSource` on Windows or set `SQAPI_SOURCE` on Linux to a local checkout of the pinned dependency with its submodules. Open `GothicOnline.CSharp.slnx` to work on the managed projects separately.

### Test with the official Windows server

Download a Windows x64 server ZIP from the [G2O releases](https://gitlab.com/gothic-online/platform/server/-/releases), then run the test below from the repository root. It stages a private server under `build/`, checks startup and game ticks, and saves the logs.

```powershell
.\scripts\test-g2o-windows.ps1 -ServerZip C:\path\to\server-windows-x64.zip
```

To exercise the bindings as part of the smoke test, add `-BindingTestAssembly build/windows-x64/managed-tests/BridgeTests.dll`. GitHub Actions runs that test on official G2O 0.4.2.0 for Windows and Linux, using both Windows-1250 and UTF-8 sessions. On a Linux host with the required G2O runtime libraries, run `pwsh scripts/test-g2o-release.ps1 -Distribution dist/linux-x64 -BindingTestAssembly build/linux-x64/managed-tests/BridgeTests.dll` after building.

Dependency information is in [Third-party notices](THIRD_PARTY_NOTICES.md).
