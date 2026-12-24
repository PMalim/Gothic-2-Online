#Requires -Version 7.0
param(
    [Parameter(Mandatory)][string]$DataXml,
    [string]$ServerDirectory = 'cef-example-server',
    [string]$ServerZip,
    [ValidateRange(1024, 65535)][int]$Port = 28970
)

$ErrorActionPreference = 'Stop'
if (!$IsWindows -and !$IsLinux) { throw 'The CEF example server supports Windows and Linux x64.' }
$data = Get-Item -LiteralPath $DataXml
if ($data.PSIsContainer) { throw 'Pass the path to the data.xml file from your Gothic II installation.' }
$archive = if ($ServerZip) { (Resolve-Path -LiteralPath $ServerZip).Path }
$destination = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($ServerDirectory)
if (Test-Path -LiteralPath $destination) { throw "Choose a new server directory. The path already exists: $destination" }

$distribution = Split-Path -Parent $PSScriptRoot
$configPath = Join-Path $PSScriptRoot 'cef-example/config.xml'
$binaryName = if ($IsWindows) { 'G2O_Server.x64.exe' } else { 'G2O_Server.x64' }
$moduleName = if ($IsWindows) { 'g2o-csharp.x64.dll' } else { 'g2o-csharp.x64.so' }
foreach ($file in "modules/$moduleName", 'gamemodes/CefHello/CefHello.dll', 'scripts/cef-example/resources/CEF_HELLO.ZIP') {
    if (!(Test-Path -LiteralPath (Join-Path $distribution $file) -PathType Leaf)) {
        throw "Run this script from the unpacked SDK x64 package for your operating system. Missing $file."
    }
}
$config = [xml](Get-Content -LiteralPath $configPath -Raw)
$config.server.config.SetAttribute('port', $Port.ToString())

New-Item -ItemType Directory -Path (Split-Path -Parent $destination) -Force | Out-Null
$staging = (New-Item -ItemType Directory -Path "$destination.staging-$([Guid]::NewGuid().ToString('N'))").FullName
try {
    if (!$archive) {
        $archive = Join-Path $staging 'g2o-server.zip'
        & (Join-Path $PSScriptRoot 'get-g2o-server.ps1') -Destination $archive
    }
    $extracted = Join-Path $staging 'server'
    Expand-Archive -LiteralPath $archive -DestinationPath $extracted
    $binaries = @(Get-ChildItem -LiteralPath $extracted -Recurse -Filter $binaryName -File)
    if ($binaries.Count -ne 1) { throw "Expected a single $binaryName in the G2O server ZIP." }
    $server = $binaries[0].Directory.FullName

    foreach ($directory in 'modules', 'scripts', 'gamemodes') {
        Copy-Item -LiteralPath (Join-Path $distribution $directory) -Destination $server -Recurse -Force
    }
    Copy-Item -LiteralPath $data.FullName -Destination (Join-Path $server 'data.xml') -Force
    $config.Save((Join-Path $server 'config.xml'))
    if ($IsLinux) {
        $executables = Get-ChildItem -LiteralPath $server -File | Where-Object { $_.Name -in $binaryName, 'crashpad_handler' }
        & chmod +x $executables.FullName
        if ($LASTEXITCODE -ne 0) { throw 'Could not make the G2O server executables runnable.' }
    }
    [IO.Directory]::Move($server, $destination)
} finally {
    Remove-Item -LiteralPath $staging -Recurse -Force
}

Write-Host "CEF example server in $destination. Connect to 127.0.0.1:$Port."
Push-Location -LiteralPath $destination
try {
    & (Join-Path $destination $binaryName)
    if ($LASTEXITCODE -ne 0) { throw "The G2O server exited with code $LASTEXITCODE." }
} finally {
    Pop-Location
}
