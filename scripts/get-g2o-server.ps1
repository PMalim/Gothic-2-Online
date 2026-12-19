param(
    [Parameter(Mandatory)][string]$Destination,
    [ValidatePattern('^[0-9]+(\.[0-9]+){3}$')][string]$Version = '0.4.2.0'
)

$ErrorActionPreference = 'Stop'
if (!$IsWindows -and !$IsLinux) { throw 'The G2O x64 server is available for Windows and Linux.' }
$platform = if ($IsWindows) { 'windows' } else { 'linux' }
$release = Invoke-RestMethod -Uri "https://gitlab.com/api/v4/projects/34553745/releases/$Version"
$asset = @($release.assets.links | Where-Object name -eq "server-$platform-x64")
if ($asset.Count -ne 1) { throw "Missing $platform x64 asset in the G2O $Version release." }
$uri = if ($asset[0].direct_asset_url) { $asset[0].direct_asset_url } else { $asset[0].url }
Invoke-WebRequest -Uri $uri -OutFile $Destination
