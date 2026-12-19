# Builds HaoLogProb Token Widget into .\publish: HaoLogProbTokenWidget.exe (Native AOT).
param([string]$Out = (Join-Path $PSScriptRoot "..\publish"))
$ErrorActionPreference = 'Stop'
$dotnet = Join-Path $env:USERPROFILE ".dotnet\dotnet.exe"
if (-not (Test-Path $dotnet)) { $dotnet = "dotnet" }
$env:PATH += ";C:\Program Files (x86)\Microsoft Visual Studio\Installer"   # vswhere, for the AOT linker
$root = Join-Path $PSScriptRoot ".."
& $dotnet publish (Join-Path $root "src\TokenWidget.App") -c Release -r win-x64 -o $Out
if ($LASTEXITCODE) { exit $LASTEXITCODE }
Get-ChildItem $Out -Recurse -Include *.pdb, *.xml | Remove-Item
"published to $((Resolve-Path $Out).Path)"
