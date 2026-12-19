# Builds the download for a release into .\dist: HaoLogProbTokenWidget-win-x64.zip (the app, LICENSE and third-party notices) and its SHA-256.
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$dist = Join-Path $root "dist"
$stage = Join-Path $dist "stage"
if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
New-Item -ItemType Directory -Force $stage | Out-Null

& (Join-Path $PSScriptRoot "publish.ps1") -Out $stage
if ($LASTEXITCODE) { exit $LASTEXITCODE }
Copy-Item (Join-Path $root "LICENSE") (Join-Path $stage "LICENSE.txt")

# The notices come from the exact package versions this build restored.
$assets = Get-Content (Join-Path $root "src\TokenWidget.App\obj\project.assets.json") -Raw | ConvertFrom-Json
$packages = @($assets.packageFolders.PSObject.Properties.Name)[0]
$notices = [ordered]@{
    'ANGLE'                                = @('Avalonia.Angle.Windows.Natives', 'LICENSE')
    'Skia, HarfBuzz and what they contain' = @('SkiaSharp.NativeAssets.Win32', 'THIRD-PARTY-NOTICES.txt')
    'What the .NET runtime contains'       = @('runtime.win-x64.Microsoft.DotNet.ILCompiler', 'THIRD-PARTY-NOTICES.TXT')
}
$utf8 = New-Object Text.UTF8Encoding $false
$text = New-Object Text.StringBuilder
[void]$text.AppendLine([IO.File]::ReadAllText((Join-Path $PSScriptRoot "licenses\header.txt")))
foreach ($name in $notices.Keys) {
    $id, $file = $notices[$name]
    $lib = @($assets.libraries.PSObject.Properties | Where-Object { $_.Name -like "$id/*" })[0]
    if (-not $lib) { throw "package $id isn't part of this build; update tools\package.ps1" }
    $line = '-' * 80
    [void]$text.AppendLine("$line`r`n$name`r`n$line`r`n")
    [void]$text.AppendLine([IO.File]::ReadAllText((Join-Path (Join-Path $packages $lib.Value.path) $file)))
}
[IO.File]::WriteAllText((Join-Path $stage "THIRD-PARTY-NOTICES.txt"), ($text.ToString() -replace "`r?`n", "`r`n"), $utf8)

$zip = Join-Path $dist "HaoLogProbTokenWidget-win-x64.zip"
if (Test-Path $zip) { Remove-Item $zip }
Compress-Archive -Path (Join-Path $stage "*") -DestinationPath $zip
Remove-Item $stage -Recurse -Force
$hash = (Get-FileHash $zip -Algorithm SHA256).Hash.ToLowerInvariant()
[IO.File]::WriteAllText("$zip.sha256", "$hash  HaoLogProbTokenWidget-win-x64.zip`n", $utf8)
"packaged $zip"
"sha256 $hash"
