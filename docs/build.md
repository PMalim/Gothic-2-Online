# Build the SDK from source

Run the commands below from the repository root.

Install the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0), CMake 3.24 or newer and Git. The first native build fetches the pinned G2O module API, Squirrel and Sqrat.

**Windows** requires Visual Studio 2022 or newer with Desktop development with C++ and a Windows SDK. Match the G2O server architecture. For an x86 build, install the x86 .NET 10 host pack as well.

```powershell
.\tools\Scripts\build.ps1 -Architecture x64
```

The script writes `dist/gothic-online-csharp-windows-x64.zip` and the unpacked package in `dist/windows-x64`. It builds the SDK, native module and example, then runs the integration and compile-time tests.

**Linux** requires a C++20 compiler, build tools and the .NET SDK for the target architecture. Run the build on x64 or arm64.

```bash
bash tools/Scripts/build-linux.sh
```

The archive and unpacked files appear under `dist/`. Use the unpacked files with the corresponding G2O Linux server and follow the same [installation guide](install.md).

For an offline native build, use `-SqApiSource` on Windows or set `SQAPI_SOURCE` on Linux to a local checkout of the pinned dependency with its submodules. Open `GothicOnline.CSharp.slnx` to work on the managed projects separately.

## Test with the official Windows server

Download a Windows x64 server ZIP from the [G2O releases](https://gitlab.com/gothic-online/platform/server/-/releases), then run the test below from the repository root. It stages a private server under `build/`, checks startup and game ticks, and saves the logs.

```powershell
.\tools\Scripts\test-g2o-windows.ps1 -ServerZip C:\path\to\server-windows-x64.zip
```

To exercise the bindings as part of the smoke test, add `-BindingTestAssembly build/windows-x64/managed-tests/BridgeTests.dll`. GitHub Actions runs that test on official G2O 0.4.2.0 for Windows and Linux, using both Windows-1250 and UTF-8 sessions. On a Linux host with the required G2O runtime libraries, run `pwsh tools/Scripts/test-g2o-release.ps1 -Distribution dist/linux-x64 -BindingTestAssembly build/linux-x64/managed-tests/BridgeTests.dll` after building.

Dependency information is in [Third-party notices](../THIRD_PARTY_NOTICES.md).

## Test the browser bridge

With Node.js installed, run `node --test tests/cef-client.test.cjs`. The tests run without a game client.

## Regenerate the API

The SDK includes generated bindings, so a normal build skips this step. After updating the API definition in [src/Bindings](../src/Bindings/), run `node tools/Scripts/generate-api.mjs`. Review the generated C# files, native header, coverage JSON and [API report](api-coverage.md) together.

## Source layout

| Directory | Contents |
| --- | --- |
| [src/GothicOnline.Server](../src/GothicOnline.Server/) | C# API for game modes |
| [src/GothicOnline.Hosting](../src/GothicOnline.Hosting/) | .NET entry point and game-mode loader |
| [src/Native](../src/Native/) | C++ module that connects .NET to G2O |
| [src/Bindings](../src/Bindings/) | API definition and coverage data |
| [src/Server](../src/Server/) | Server configuration and startup scripts |
| [src/Client](../src/Client/) | Squirrel and JavaScript for the CEF bridge |
| [tools](../tools/) | Build scripts, project templates and protocol generator |
| [tests](../tests/) | Integration tests and API checks |

The build copies scripts and templates into `scripts/` and `templates/` in the SDK package. Use those paths when following the installation guides.
