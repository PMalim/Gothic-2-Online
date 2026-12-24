param(
    [Parameter(Mandatory)][string]$Distribution,
    [ValidateSet('Debug', 'Release')][string]$Configuration = 'Release'
)

$ErrorActionPreference = 'Stop'
$package = (Resolve-Path -LiteralPath $Distribution).Path
$quickstart = Join-Path $package 'quickstart.md'
$readme = Get-Content -LiteralPath (Join-Path $package 'README.md') -Raw
if (!(Test-Path -LiteralPath $quickstart -PathType Leaf) -or !$readme.Contains('(quickstart.md)')) {
    throw 'The SDK package must include the first game-mode guide and link to it from README.md.'
}
$projectRoot = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$stage = Join-Path $projectRoot ("build/template-test-" + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $stage | Out-Null
$hive = Join-Path $stage 'hive'

$exampleManifest = [xml](Get-Content -LiteralPath (Join-Path $package 'scripts/cef-example/example.xml') -Raw)
if ($exampleManifest.SelectSingleNode('/server/module[@type="client"]')) {
    throw 'Declare client modules in the root server configuration so G2O uses the client modules directory.'
}
$exampleConfig = [xml](Get-Content -LiteralPath (Join-Path $package 'scripts/cef-example/config.xml') -Raw)
if (!$exampleConfig.SelectSingleNode('/server/module[@type="client" and @src="CEF.dll"]') -or
    !$exampleConfig.SelectSingleNode('/server/import[@src="scripts/cef-example/example.xml"]')) {
    throw 'The standalone CEF server configuration must load CEF from the standard client modules directory.'
}
foreach ($file in 'scripts/run-cef-example.ps1', 'scripts/get-g2o-server.ps1', $exampleConfig.server.script.src) {
    if (!$file -or !(Test-Path -LiteralPath (Join-Path $package $file) -PathType Leaf)) {
        throw "The standalone CEF example server is missing $file."
    }
}

function Invoke-Dotnet([string[]]$Arguments) {
    & dotnet @Arguments
    if ($LASTEXITCODE -ne 0) { throw "dotnet exited with $LASTEXITCODE." }
}

Invoke-Dotnet @('new', 'install', (Join-Path $package 'templates/gamemode'), '--debug:custom-hive', $hive)
foreach ($cef in $false, $true) {
    $name = if ($cef) { 'TemplateCef' } else { 'TemplateBase' }
    $project = Join-Path $stage $name
    $arguments = @('new', 'g2o-gamemode', '-n', $name, '-o', $project, '--debug:custom-hive', $hive)
    if ($cef) { $arguments += '--cef' }
    Invoke-Dotnet $arguments
    $published = Join-Path $stage "published/$name"
    Invoke-Dotnet @('publish', "$project/$name.csproj", '-c', $Configuration, '-o', $published, "-p:G2OHome=$package")

    foreach ($file in "$name.dll", 'gamemode.json', 'bootstrap.nut', 'scripts.xml', 'protocol.g.nut') {
        if (!(Test-Path -LiteralPath (Join-Path $published $file))) { throw "$name is missing $file." }
    }
    $protocol = Get-Content -LiteralPath (Join-Path $published 'protocol.g.nut') -Raw
    $bootstrap = Get-Content -LiteralPath (Join-Path $published 'bootstrap.nut') -Raw
    $xmlFile = Join-Path $published 'scripts.xml'
    $manifest = [xml](Get-Content -LiteralPath $xmlFile -Raw)
    if (!$bootstrap.Contains("gamemodes/$name/$name.dll") -or !$bootstrap.Contains("$name.Gamemode")) {
        throw "The generated bootstrap still points at the template name."
    }
    if ($cef) {
        if ($protocol -notmatch 'CSharpCefClientMessage' -or $manifest.server.resource.zip -ne 'Cef/PANEL.ZIP') {
            throw 'The CEF protocol or resource reference is missing.'
        }
        if ($manifest.SelectSingleNode('/server/module[@type="client"]')) {
            throw 'The template import must leave the CEF module declaration to the root server configuration.'
        }
        $panel = [IO.Compression.ZipFile]::OpenRead((Join-Path $published 'Cef/PANEL.ZIP'))
        try {
            foreach ($asset in 'PANEL.HTML', 'PANEL.JS', 'PANEL-TEXTS.JS', 'CSHARP-CEF.JS') {
                if ($panel.Entries.FullName.Replace([char]92, [char]47) -cnotcontains "_WORK/DATA/WEB/$asset") {
                    throw "The CEF resource is missing $asset."
                }
            }
        } finally { $panel.Dispose() }
    } elseif ($protocol -match 'CSharpCefClientMessage' -or $manifest.server.resource) {
        throw 'The standard project includes opt-in CEF files.'
    }
}
Write-Host "PASS: published both dotnet new variants, including generated client protocol and CEF assets. Stage: $stage"
