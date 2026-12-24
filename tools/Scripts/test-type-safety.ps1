param([ValidateSet('Debug','Release')][string]$Configuration = 'Release')
$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$testRoot = Join-Path $projectRoot 'build/type-safety'
$sdkAssembly = Join-Path $projectRoot "src/GothicOnline.Server/bin/$Configuration/net10.0/GothicOnline.Server.dll"
if (!(Test-Path -LiteralPath $sdkAssembly)) { throw 'Build GothicOnline.Server before checking type safety.' }
New-Item -ItemType Directory -Force -Path $testRoot | Out-Null
$escapedAssembly = [System.Security.SecurityElement]::Escape($sdkAssembly)
$testProject = @"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework><EnableDefaultCompileItems>false</EnableDefaultCompileItems>
    <Nullable>enable</Nullable><ImplicitUsings>enable</ImplicitUsings><TreatWarningsAsErrors>true</TreatWarningsAsErrors>
  </PropertyGroup>
  <ItemGroup><Compile Include="Source.cs" /><Reference Include="GothicOnline.Server"><HintPath>$escapedAssembly</HintPath></Reference></ItemGroup>
</Project>
"@
$projectPath = Join-Path $testRoot 'TypeSafety.csproj'
[System.IO.File]::WriteAllText($projectPath, $testProject)
$previousUiLanguage = $env:DOTNET_CLI_UI_LANGUAGE
$env:DOTNET_CLI_UI_LANGUAGE = 'en'
try {
    Copy-Item -LiteralPath (Join-Path $projectRoot 'tests/type-safety/ValidUsage.cs.txt') -Destination (Join-Path $testRoot 'Source.cs')
    $positiveOutput = & dotnet build $projectPath -c $Configuration -p:UseSharedCompilation=false -m:1 -nr:false 2>&1 | Out-String
    $positiveExit = $LASTEXITCODE
    [System.IO.File]::WriteAllText((Join-Path $testRoot 'valid-build.log'), $positiveOutput)
    if ($positiveExit -ne 0) { throw "Valid typed API code did not compile. $positiveOutput" }
    $invalidSource = [System.IO.File]::ReadAllText((Join-Path $projectRoot 'tests/type-safety/InvalidUsage.cs.txt'))
    [System.IO.File]::WriteAllText((Join-Path $testRoot 'Source.cs'), $invalidSource)
    $negativeOutput = & dotnet build $projectPath -c $Configuration --no-restore -p:UseSharedCompilation=false -m:1 -nr:false 2>&1 | Out-String
    $negativeExit = $LASTEXITCODE
    [System.IO.File]::WriteAllText((Join-Path $testRoot 'invalid-build.log'), $negativeOutput)
    if ($negativeExit -eq 0) { throw 'Compiler accepted invalid typed API code.' }
    $lines = $invalidSource -split "`r?`n"
    $rejected = 0
    for ($index = 0; $index -lt $lines.Length; $index++) {
        if ($lines[$index].Contains('// REJECT:')) {
            $pattern = 'Source\.cs\(' + ($index + 1) + ',\d+\): error CS\d+'
            if ($negativeOutput -notmatch $pattern) { throw "Missing compiler rejection on line $($index + 1). See build/type-safety/invalid-build.log" }
            $rejected++
        }
    }
    Write-Host "PASS: valid SDK code compiled; $rejected invalid API uses were rejected by the C# compiler."
} finally { $env:DOTNET_CLI_UI_LANGUAGE = $previousUiLanguage }
