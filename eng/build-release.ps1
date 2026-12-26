# Builds the release files for x64 and ARM64: the zips, their hashes and the notes.
param([string]$OutDir = (Join-Path $PSScriptRoot '..\artifacts\release'))
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$env:PATH += ';C:\Program Files (x86)\Microsoft Visual Studio\Installer'
$version = (Get-Content (Join-Path $root 'version.txt') -Raw).Trim() -replace '\.0$', ''
$out = [IO.Path]::GetFullPath($OutDir)
$assets = Join-Path $out 'assets'
$work = Join-Path $out 'work'
# Files left from another version must not end up in a release.
if (Test-Path $out) { Remove-Item $out -Recurse -Force }
New-Item -ItemType Directory $assets, $work | Out-Null

foreach ($platform in 'x64', 'ARM64') {
    $arch = $platform.ToLowerInvariant()
    & (Join-Path $PSScriptRoot 'build-package.ps1') -Platform $platform -OutDir "$work\msix-$arch" | Out-Host
    dotnet publish (Join-Path $root 'src\ApkShell.Cli') -c Release "-p:Platform=$platform" -o "$work\cli-$arch" | Out-Host
    if ($LASTEXITCODE -ne 0) { throw "publishing the $platform command line tool failed" }
    $package = @(Get-ChildItem "$work\msix-$arch" -Recurse -Filter "ApkShell.App_$version.0_$arch.msix")
    if ($package.Count -ne 1) { throw "expected one $arch package, found $($package.Count)" }
    $stage = New-Item -ItemType Directory "$work\stage-$arch"
    Copy-Item $package[0].FullName $stage
    Copy-Item (Join-Path $PSScriptRoot 'install-release.ps1') "$stage\install.ps1"
    Compress-Archive "$stage\*" "$assets\ApkShell-$version-$arch.zip"
    Compress-Archive "$work\cli-$arch\apkshellext.exe", "$work\cli-$arch\libwebp_x64.dll" "$assets\apkshellext-cli-$version-$arch.zip"
}

$log = (Get-Content (Join-Path $root 'CHANGELOG.md') -Raw) -replace "`r", ''
$section = [regex]::Match($log, "(?s)## \[$([regex]::Escape($version))\][^\n]*\n(.*?)(?=\n## \[)").Groups[1].Value.Trim()
if (-not $section) { throw "CHANGELOG.md has no section for $version" }
$hashes = Get-ChildItem $assets | ForEach-Object { "- ``$($_.Name)``: ``$((Get-FileHash $_).Hash)``" }
@"
$section

## Install

Extract ``ApkShell-$version-x64.zip`` (or ``-arm64``) and run ``.\install.ps1 -WithShellHandlers`` in PowerShell with Developer Mode on.

## SHA-256

$($hashes -join "`n")

GitHub built these files from the source code. ``gh attestation verify <file> --repo hamzamg/apkshell`` checks that.
"@ | Set-Content (Join-Path $out 'notes.md') -Encoding utf8
Remove-Item $work -Recurse -Force
Get-ChildItem $assets | Select-Object Name, Length
