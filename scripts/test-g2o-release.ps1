param(
    [Parameter(Mandatory)][string]$Distribution,
    [string]$BindingTestAssembly,
    [ValidatePattern('^[0-9]+(\.[0-9]+){3}$')][string]$Version = '0.4.2.0'
)

$ErrorActionPreference = 'Stop'
$platform = if ($IsWindows) { 'windows' } else { 'linux' }
$projectRoot = Split-Path -Parent $PSScriptRoot
$downloads = Join-Path $projectRoot 'build/official-releases'
New-Item -ItemType Directory -Path $downloads -Force | Out-Null
$release = Invoke-RestMethod -Uri "https://gitlab.com/api/v4/projects/34553745/releases/$Version"
$asset = @($release.assets.links | Where-Object name -eq "server-$platform-x64")
if ($asset.Count -ne 1) { throw "Missing $platform x64 asset in the G2O $Version release." }
$uri = if ($asset[0].direct_asset_url) { $asset[0].direct_asset_url } else { $asset[0].url }
$zip = Join-Path $downloads "server-$platform-x64-$Version.zip"
Invoke-WebRequest -Uri $uri -OutFile $zip
& (Join-Path $PSScriptRoot 'test-g2o.ps1') -ServerZip $zip -Distribution $Distribution -BindingTestAssembly $BindingTestAssembly
