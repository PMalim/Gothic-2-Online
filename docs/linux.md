# Serwer Linux (Docker)

Moduł C# działa na linuksowym serwerze G2O 0.3.9 tak samo jak na Windows: ten sam host .NET, SDK, tryby gry i `scripts.xml`. Sprawdzone na oficjalnym `server-linux-x64` 0.3.9.3 w Dockerze (BotArena: moduł, tryb C#, 4 boty, skrypty klienta).

## Jedna konfiguracja na Windows i Linux

Moduł ma nazwę jak w oficjalnym szablonie G2O: `g2o-csharp.<arch>.<dll|so>` (`g2o-csharp.x64.dll`, `g2o-csharp.x64.so`). W `scripts.xml` podaj źródło **bez rozszerzenia** — G2O sam dobiera plik dla platformy i architektury:

```xml
<module src="../../modules/g2o-csharp" type="server" />
```

Sprawdzone na obu serwerach: Windows ładuje `g2o-csharp.x64.dll`, Linux `g2o-csharp.x64.so`. Starą nazwę `g2o-csharp.dll` skrypty wdrożenia usuwają.

## Build na Linuksie

```powershell
.\scripts\build.ps1 -Architecture x64        # raz, na Windows (pakiety NuGet trafiają do lokalnego cache)
.\scripts\build-linux.ps1 -OfflinePackages   # build i 11 testów w kontenerze (docker/linux-build.Dockerfile)
```

Wynik: `dist-linux/` (`modules/g2o-csharp.x64.so`, `modules/libnethost.so`, `modules/csharp/`, `gamemodes/`, `scripts/`). Na samym Linuksie (z .NET 10 SDK, CMake, g++, git): `bash scripts/build-linux.sh`.

`-OfflinePackages` przenosi do kontenera pakiety NuGet z lokalnego cache zamiast pobierać je z nuget.org. Jest potrzebne na tym komputerze, bo Avast Web Shield przechwytuje HTTPS własnym certyfikatem, któremu kontener nie ufa (`PartialChain`). Certyfikat Avasta celowo nie jest dodawany do obrazu. Bez przechwytywania HTTPS opcja jest zbędna.

## Obraz serwera

```powershell
.\scripts\build-linux-server.ps1 -SmokeTest                       # BotArena
.\scripts\build-linux-server.ps1 -Gamemode PersistentRpg -SmokeTest
```

Skrypt pobiera (i zapamiętuje w `build/`) oficjalny `server-linux-x64` z wydań G2O na GitLabie, składa serwer w `build/linux-server` (binarka Linux + dane gry z `runtime/server-windows-x64` + `dist-linux` + wybrany tryb, protokół klienta z `tools/ProtocolGen`) i buduje obraz `g2o-csharp-server` (`docker/server.Dockerfile`). `-SmokeTest` uruchamia go raz i sprawdza, że tryb C# się wczytał.

- Bazą jest **Debian 13 „trixie”**: G2O 0.3.9.3 wymaga `GLIBC_2.38+` (changelog: 2.41). Sprawdzone: na Debian 12 „bookworm” — bazie starego `runtime/server-windows-x64/Dockerfile` — serwer nie startuje (`GLIBC_2.38 not found`).
- Obraz zawiera .NET 10 Runtime (z `mcr.microsoft.com/dotnet/runtime:10.0`), `libcurl`, `libssl3`, ICU i klienta MySQL.
- `config/mysql.env` (hasła bazy) trafia do obrazu tylko dla PersistentRpg. Nie wypychaj takiego obrazu do publicznego rejestru.

Uruchomienie:

```powershell
docker run --rm -p 28970:28970/tcp -p 28970:28970/udp g2o-csharp-server
```

Serwer z bazą (PersistentRpg + MySQL 9.1.0):

```powershell
.\scripts\build-linux-server.ps1 -Gamemode PersistentRpg
docker compose -f docker/docker-compose.yml up -d
```

`docker/docker-compose.yml` uruchamia MySQL z migracjami (`docker-entrypoint-initdb.d`) i serwer; `MYSQL_HOST=mysql-server` w środowisku kontenera wskazuje bazę zamiast `127.0.0.1` z pliku.

## Różnice Windows / Linux

| | Windows | Linux |
| --- | --- | --- |
| Moduł | `g2o-csharp.x64.dll` + `nethost.dll` | `g2o-csharp.x64.so` + `libnethost.so` |
| Kodowanie VM | CP1250 / UTF-8 | to samo (własny konwerter w `native/text.cpp`, bez WinAPI) |
| TID w logu i diagnostyce | `GetCurrentThreadId` | `gettid` (jak w `top -H`, `/proc`) |
| Zrzut `csharpDump()` | minidump `.dmp` (dbghelp) | rdzeń ELF przez `createdump` z runtime .NET; w kontenerze może wymagać `--cap-add=SYS_PTRACE` |
| Hot-reload | `FileSystemWatcher` | to samo (inotify) |
| Debugowanie | Visual Studio (F5 / Attach) | `dotnet-dump analyze` na zrzucie, VS Code / Rider przez zdalne podłączenie |
