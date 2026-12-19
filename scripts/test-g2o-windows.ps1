param(
    [Parameter(Mandatory)][string]$ServerZip,
    [string]$Distribution = 'dist/windows-x64',
    [string]$BindingTestAssembly,
    [ValidateRange(1024, 65535)][int]$Port = 28974
)

& (Join-Path $PSScriptRoot 'test-g2o.ps1') -ServerZip $ServerZip -Distribution $Distribution -Port $Port -BindingTestAssembly $BindingTestAssembly
