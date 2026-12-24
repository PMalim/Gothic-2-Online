param(
    [ValidateSet('x64', 'x86')][string]$Architecture = 'x64',
    [ValidateSet('Release', 'Debug')][string]$Configuration = 'Release',
    [string]$SqApiSource,
    [switch]$SkipTests
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$localSqApi = if ($SqApiSource) { (Resolve-Path -LiteralPath $SqApiSource).Path }

function Invoke-Checked([string]$Command, [string[]]$Arguments) {
    & $Command @Arguments
    if ($LASTEXITCODE -ne 0) { throw "$Command exited with code $LASTEXITCODE." }
}

$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio/Installer/vswhere.exe'
if (!(Test-Path -LiteralPath $vswhere)) { throw 'Install Visual Studio with Desktop development with C++ first.' }
$installations = & $vswhere -all -prerelease -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -format json | ConvertFrom-Json
$visualStudio = $installations | Sort-Object isPrerelease, @{ Expression = { [version]$_.installationVersion }; Descending = $true } | Select-Object -First 1
if (!$visualStudio) { throw 'Install the Visual Studio C++ toolchain and a Windows SDK first.' }
$cmake = (Get-Command cmake -ErrorAction SilentlyContinue).Source
if (!$cmake) { $cmake = Join-Path $visualStudio.installationPath 'Common7/IDE/CommonExtensions/Microsoft/CMake/CMake/bin/cmake.exe' }
if (!(Test-Path -LiteralPath $cmake)) { throw 'Install CMake 3.24 or newer and add it to PATH.' }
$ctest = Join-Path (Split-Path -Parent $cmake) 'ctest.exe'

$generator = if (([version]$visualStudio.installationVersion).Major -ge 18) { 'Visual Studio 18 2026' } else { 'Visual Studio 17 2022' }
$platform = if ($Architecture -eq 'x64') { 'x64' } else { 'Win32' }
$testFlag = if ($SkipTests) { 'OFF' } else { 'ON' }
$build = Join-Path $root "build/windows-$Architecture"
$dist = Join-Path $root "dist/windows-$Architecture"
$configure = @('-S', $root, '-B', $build, '-G', $generator, '-A', $platform,
    "-DCMAKE_GENERATOR_INSTANCE=$($visualStudio.installationPath)", "-DBUILD_TESTING=$testFlag", "-DG2O_DIST_DIR=$dist")
if ($localSqApi) { $configure += "-DFETCHCONTENT_SOURCE_DIR_SQAPI=$localSqApi" }

Push-Location -LiteralPath $root
try {
    Invoke-Checked $cmake $configure
    Invoke-Checked $cmake @('--build', $build, '--config', $Configuration, '--parallel', '1', '--', '/nr:false')
    Invoke-Checked $cmake @('--install', $build, '--config', $Configuration, '--prefix', $dist)
    Invoke-Checked dotnet @('publish', 'src/GothicOnline.Hosting', '-c', $Configuration, '-o', "$dist/modules/csharp", '-m:1', '-p:DebugType=none')
    Invoke-Checked dotnet @('publish', 'examples/HelloGothic', '-c', $Configuration, '-o', "$dist/gamemodes", '-m:1', '-p:DebugType=none')
    Invoke-Checked dotnet @('publish', 'examples/CefHello', '-c', $Configuration, '-o', "$dist/gamemodes/CefHello", '-m:1',
        '-p:DebugType=none', "-p:CefTemplateDirectory=$dist/scripts/cef-example")
    Invoke-Checked dotnet @('publish', 'tools/ProtocolGen', '-c', $Configuration, '-o', "$dist/tools/ProtocolGen", '-p:UseAppHost=false', '-p:DebugType=none', '-m:1')
    Invoke-Checked dotnet @("$dist/tools/ProtocolGen/ProtocolGen.dll",
        "$dist/gamemodes/CefHello/CefHello.dll", "$dist/scripts/cef-example/protocol.g.nut", '--cef')
    if (!$SkipTests) {
        Invoke-Checked dotnet @('publish', 'tests/BridgeTests', '-c', $Configuration, '-o', "$build/managed-tests", '-m:1')
        Invoke-Checked $ctest @('--test-dir', $build, '-C', $Configuration, '--output-on-failure')
        & (Join-Path $PSScriptRoot 'test-type-safety.ps1') -Configuration $Configuration
        & (Join-Path $PSScriptRoot 'test-template.ps1') -Distribution $dist -Configuration $Configuration
    }
    $archive = Join-Path $root "dist/gothic-online-csharp-windows-$Architecture.zip"
    Compress-Archive -Path "$dist/*" -DestinationPath $archive -Force
    Write-Host "Package: $archive"
} finally {
    Pop-Location
}
