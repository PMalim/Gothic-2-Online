param(
    [Parameter(Mandatory)][string]$Distribution,
    [string]$BindingTestAssembly,
    [ValidatePattern('^[0-9]+(\.[0-9]+){3}$')][string]$Version = '0.4.2.0'
)

$ErrorActionPreference = 'Stop'
$platform = if ($IsWindows) { 'windows' } else { 'linux' }
$projectRoot = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$downloads = Join-Path $projectRoot 'build/official-releases'
New-Item -ItemType Directory -Path $downloads -Force | Out-Null
$zip = Join-Path $downloads "server-$platform-x64-$Version.zip"
& (Join-Path $PSScriptRoot 'get-g2o-server.ps1') -Destination $zip -Version $Version
& (Join-Path $PSScriptRoot 'test-g2o.ps1') -ServerZip $zip -Distribution $Distribution -BindingTestAssembly $BindingTestAssembly
