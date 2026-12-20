# Installs the unsigned release MSIX next to this script through Developer Mode (no certificate).
# -WithShellHandlers also registers the Explorer handlers. -Uninstall removes the app.
param([switch]$WithShellHandlers, [switch]$Uninstall)
$ErrorActionPreference = 'Stop'
$layout = Join-Path $env:LOCALAPPDATA 'ApkShell\layout'
Get-AppxPackage -Name ApkShell | Remove-AppxPackage
if ($Uninstall) {
    if (Test-Path $layout) { Remove-Item $layout -Recurse -Force }
    'Removed.'
    return
}
$msix = Get-ChildItem $PSScriptRoot -Filter 'ApkShell*.msix' | Sort-Object LastWriteTime | Select-Object -Last 1
if (-not $msix) { throw 'Put the .msix from the release next to this script.' }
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
Get-AppxPackage -Name ApkShell | Select-Object Name, Version, InstallLocation
