# Installs the unsigned release MSIX next to this script through Developer Mode (no certificate).
# -WithShellHandlers also registers the Explorer handlers. -Uninstall removes the app.
param([switch]$WithShellHandlers, [switch]$Uninstall)
$ErrorActionPreference = 'Stop'
$layout = Join-Path $env:LOCALAPPDATA 'ApkShell\layout'
# Explorer may still have the old shell DLL loaded: it cannot be deleted, but it can be moved aside.
function Clear-Layout {
    Get-ChildItem (Split-Path $layout) -Directory -Filter "$(Split-Path $layout -Leaf)-old-*" -ErrorAction SilentlyContinue |
        Remove-Item -Recurse -Force -ErrorAction SilentlyContinue
    if (-not (Test-Path $layout)) { return }
    Remove-Item $layout -Recurse -Force -ErrorAction SilentlyContinue
    $locked = @(Get-ChildItem $layout -Recurse -File -ErrorAction SilentlyContinue)
    if ($locked) {
        $aside = New-Item -ItemType Directory "$layout-old-$([guid]::NewGuid().ToString('N'))"
        foreach ($file in $locked) { Move-Item -LiteralPath $file.FullName (Join-Path $aside $file.Name) }
    }
    if (Test-Path $layout) { Remove-Item $layout -Recurse -Force }
}
Get-AppxPackage -Name ApkShell | Remove-AppxPackage
if ($Uninstall) {
    Clear-Layout
    'Removed.'
    return
}
$msix = Get-ChildItem $PSScriptRoot -Filter 'ApkShell*.msix' | Sort-Object LastWriteTime | Select-Object -Last 1
if (-not $msix) { throw 'Put the .msix from the release next to this script.' }
Clear-Layout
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
