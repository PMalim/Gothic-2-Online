param(
    [Parameter(Mandatory)][string]$ServerZip,
    [Parameter(Mandatory)][string]$Distribution,
    [string]$BindingTestAssembly,
    [ValidateRange(1024, 65535)][int]$Port = 28974
)

$ErrorActionPreference = 'Stop'
$package = (Resolve-Path -LiteralPath $ServerZip).Path
$distributionPath = (Resolve-Path -LiteralPath $Distribution).Path
$projectRoot = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$stage = Join-Path $projectRoot ("build/g2o-smoke-" + [Guid]::NewGuid().ToString('N'))
Expand-Archive -LiteralPath $package -DestinationPath $stage
$binaryName = if ($IsWindows) { 'G2O_Server.x64.exe' } else { 'G2O_Server.x64' }
$binary = @(Get-ChildItem -LiteralPath $stage -Recurse -Filter $binaryName -File)
if ($binary.Count -ne 1) { throw "Expected a single $binaryName binary." }
$serverDirectory = $binary[0].Directory.FullName
if (!$IsWindows) {
    & chmod +x $binary[0].FullName
    if ($LASTEXITCODE -ne 0) { throw "Could not make $binaryName executable." }
    $crashpad = Join-Path $serverDirectory "crashpad_handler"
    if (Test-Path -LiteralPath $crashpad) {
        & chmod +x $crashpad
        if ($LASTEXITCODE -ne 0) { throw "Could not make the G2O crash handler executable." }
    }
}

Copy-Item -LiteralPath (Join-Path $distributionPath 'modules') -Destination $serverDirectory -Recurse -Force
Copy-Item -LiteralPath (Join-Path $distributionPath 'scripts') -Destination $serverDirectory -Recurse -Force
$gamemode = Join-Path $serverDirectory 'gamemodes'
New-Item -ItemType Directory -Path $gamemode -Force | Out-Null
foreach ($file in 'HelloGothic.dll', 'HelloGothic.deps.json', 'HelloGothic.messages.json') {
    Copy-Item -LiteralPath (Join-Path $distributionPath "gamemodes/$file") -Destination $gamemode
}

$bindingsCheck = ''
if ($BindingTestAssembly) {
    $assembly = (Resolve-Path -LiteralPath $BindingTestAssembly).Path
    Copy-Item -LiteralPath $assembly -Destination (Join-Path $gamemode 'BridgeTests.dll')
    Copy-Item -LiteralPath ([IO.Path]::ChangeExtension($assembly, '.deps.json')) -Destination (Join-Path $gamemode 'BridgeTests.deps.json')
    $bindingsCheck = @'
    csharpStop();
    foreach (codePage in [1250, 65001]) {
        try {
            if (!csharpStart("gamemodes/BridgeTests.dll", "BridgeTests.G2OBindingsGamemode", codePage))
                throw "Could not start the binding test game mode";
        } catch (error) {
            print("G2O bindings failed at code page " + codePage + ": " + error);
            exit();
            return;
        }
        csharpStop();
    }
'@
}

@"
<server>
  <config public="false" host_name="G2O C# smoke" max_slots="2" port="$Port" />
  <master url="https://api.gothic-online.com" />
  <version build="0" />
  <world name="NEWWORLD\NEWWORLD.ZEN" />
  <mds src="mds.xml" />
  <faceani src="faceani.xml" />
  <import src="scripts/csharp.xml" />
  <script src="smoke.nut" type="server" />
</server>
"@ | Set-Content -LiteralPath (Join-Path $serverDirectory 'config.xml') -Encoding ascii

@"
local ticks = 0;
addEventHandler("onTick", function() {
    if (++ticks != 3) return;
    csharpDiagnostics();
$bindingsCheck
    print("G2O_CSHARP_SMOKE_OK");
    exit();
});
"@ | Set-Content -LiteralPath (Join-Path $serverDirectory 'smoke.nut') -Encoding ascii

$stdout = Join-Path $stage 'stdout.log'
$stderr = Join-Path $stage 'stderr.log'
$launch = @{
    FilePath = $binary[0].FullName
    WorkingDirectory = $serverDirectory
    RedirectStandardOutput = $stdout
    RedirectStandardError = $stderr
    PassThru = $true
}
if ($IsWindows) { $launch.WindowStyle = 'Hidden' }
$process = Start-Process @launch
try {
    if (!$process.WaitForExit(20000)) { throw "G2O did not complete the smoke test. Logs: $stage" }
    $log = Get-Content -LiteralPath $stdout -Raw
    if ($process.ExitCode -ne 0 -or $log -notmatch 'G2O_CSHARP_SMOKE_OK' -or $log -notmatch 'Loaded HelloGothic.Gamemode' -or
        $log -notmatch 'C# game mode is ready' -or $log -notmatch 'core functions verified') {
        throw "C# gamemode smoke test failed (exit $($process.ExitCode)). Logs: $stage"
    }
    if ($BindingTestAssembly -and [regex]::Matches($log, 'G2O_BINDINGS_OK').Count -ne 2) {
        throw "Expected successful binding tests for Windows-1250 and UTF-8. Logs: $stage"
    }
    Write-Host "PASS: G2O x64, native module, .NET host and game ticks. Logs: $stage"
} finally {
    if (!$process.HasExited) { Stop-Process -Id $process.Id }
    $process.Dispose()
}
