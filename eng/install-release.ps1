# Installs the unsigned release MSIX next to this script through Developer Mode (no certificate).
# -WithShellHandlers also registers the Explorer handlers. -Uninstall removes the app.
# -Update is how the app itself calls this script: it opens the app again and leaves a note on failure.
param([switch]$WithShellHandlers, [switch]$Uninstall, [switch]$Update)
$ErrorActionPreference = 'Stop'
$layout = Join-Path $env:LOCALAPPDATA 'ApkShell\layout'
$staging = "$layout-new"
$backup = "$layout-backup"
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
function Remove-Folder($path) { if (Test-Path $path) { Remove-Item $path -Recurse -Force } }
# Unpacks the package next to the current one, so a damaged file cannot leave the PC without the app.
function New-Staging {
    $msix = Get-ChildItem $PSScriptRoot -Filter 'ApkShell*.msix' | Sort-Object LastWriteTime | Select-Object -Last 1
    if (-not $msix) { throw 'Put the .msix from the release next to this script.' }
    Remove-Folder $staging
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [IO.Compression.ZipFile]::ExtractToDirectory($msix.FullName, $staging)
    Remove-Item (Join-Path $staging 'AppxBlockMap.xml') -Force -ErrorAction SilentlyContinue
    Remove-Item -LiteralPath (Join-Path $staging '[Content_Types].xml') -Force -ErrorAction SilentlyContinue
    $manifestPath = Join-Path $staging 'AppxManifest.xml'
    [xml]$manifest = Get-Content $manifestPath -Raw
    if (-not $WithShellHandlers) {
        foreach ($node in @($manifest.GetElementsByTagName('Extensions'))) { [void]$node.ParentNode.RemoveChild($node) }
    }
    $manifest.Save($manifestPath)
}
function Register-Layout { Add-AppxPackage -Register (Join-Path $layout 'AppxManifest.xml') }
function Install-Staging {
    $installed = @(Get-AppxPackage -Name ApkShell).Count -gt 0
    Remove-Folder $backup
    if ($installed -and (Test-Path $layout)) { Copy-Item $layout $backup -Recurse }
    try {
        Get-AppxPackage -Name ApkShell | Remove-AppxPackage
        Clear-Layout
        Move-Item $staging $layout
        Register-Layout
    } catch {
        $reason = $_
        if (Test-Path $backup) {
            Get-AppxPackage -Name ApkShell | Remove-AppxPackage
            Clear-Layout
            Move-Item $backup $layout
            Register-Layout
        }
        throw $reason
    }
    Remove-Folder $backup
}
if ($Uninstall) {
    Get-AppxPackage -Name ApkShell | Remove-AppxPackage
    Clear-Layout
    'Removed.'
    return
}
try {
    New-Staging
    Install-Staging
} catch {
    if (-not $Update) { throw }
    # The innermost error says what is wrong; the outer ones repeat whole files.
    $reason = $_.Exception
    while ($reason.InnerException) { $reason = $reason.InnerException }
    $text = $reason.Message.Trim()
    if ($text.Length -gt 400) { $text = $text.Substring(0, 400) + '...' }
    Set-Content (Join-Path $env:LOCALAPPDATA 'ApkShell\update\failed.txt') $text -Encoding UTF8
} finally {
    Remove-Folder $staging
}
if ($Update) {
    $family = (Get-AppxPackage -Name ApkShell).PackageFamilyName
    if ($family) { Start-Process "shell:AppsFolder\$family!App" }
    return
}
Get-AppxPackage -Name ApkShell | Select-Object Name, Version, InstallLocation
