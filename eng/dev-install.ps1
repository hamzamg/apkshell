# Installs the built MSIX for testing through Developer Mode (no certificate), by registering its unpacked layout.
# By default the shell handlers are removed from the manifest, so only the app is installed. -Uninstall removes it.
param([switch]$WithShellHandlers, [switch]$Uninstall)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$layout = Join-Path $root 'artifacts\dev-install'
Get-AppxPackage -Name ApkShellext2 | Remove-AppxPackage
if ($Uninstall) {
    if (Test-Path $layout) { Remove-Item $layout -Recurse -Force }
    'Removed.'
    return
}
$msix = Get-ChildItem (Join-Path $root 'artifacts\msix') -Recurse -Filter *.msix | Sort-Object LastWriteTime | Select-Object -Last 1
if (-not $msix) { throw 'Run eng\build-package.ps1 first.' }
if (Test-Path $layout) { Remove-Item $layout -Recurse -Force }
Add-Type -AssemblyName System.IO.Compression.FileSystem
[IO.Compression.ZipFile]::ExtractToDirectory($msix.FullName, $layout)
Remove-Item (Join-Path $layout 'AppxBlockMap.xml'), (Join-Path $layout '[Content_Types].xml') -Force -ErrorAction SilentlyContinue
$manifestPath = Join-Path $layout 'AppxManifest.xml'
[xml]$manifest = Get-Content $manifestPath -Raw
if (-not $WithShellHandlers) {
    foreach ($node in @($manifest.GetElementsByTagName('Extensions'))) { [void]$node.ParentNode.RemoveChild($node) }
}
$manifest.Save($manifestPath)
Add-AppxPackage -Register $manifestPath
Get-AppxPackage -Name ApkShellext2 | Select-Object Name, Version, InstallLocation
