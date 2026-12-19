# Removes only what register.ps1 wrote; works even when the DLL is already gone.
[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot\common.ps1"

$removed = 0
foreach ($handler in $Handlers) {
    foreach ($ext in $handler.Extensions) {
        $sfa = "$ClassesRoot\SystemFileAssociations\$ext"
        $removed += Remove-OwnedKey "$sfa\ShellEx\$($handler.Slot)"
        if ($handler.Slot -eq 'IconHandler') { $removed += Remove-OwnedKey "$sfa\DefaultIcon" }
        Remove-EmptyKey "$sfa\ShellEx\ContextMenuHandlers"
        Remove-EmptyKey "$sfa\ShellEx"
        Remove-EmptyKey $sfa
    }
    $removed += Remove-OwnedKey "$ClassesRoot\CLSID\$($handler.Clsid)"
    if ($handler.AppId -and (Test-Path $PreviewList) -and (Get-ItemProperty $PreviewList -Name $handler.Clsid -ErrorAction SilentlyContinue).($handler.Clsid) -eq $handler.Name) {
        Remove-ItemProperty $PreviewList -Name $handler.Clsid
        $removed++
    }
}
Invoke-AssocChanged
Write-Host "Removed $removed keys."
