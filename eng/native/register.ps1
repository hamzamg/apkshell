# Registers ApkShellext2.Native.dll for the current user only (HKCU), under SystemFileAssociations.
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $DllPath,
    [switch] $AllowOutsideSandbox
)
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot\common.ps1"

# Plan rule 3: Explorer registration happens in Windows Sandbox only, unless explicitly overridden.
if ($ClassesRoot -eq $RealClassesRoot -and -not (Test-InSandbox) -and -not $AllowOutsideSandbox) {
    throw 'Refusing to register outside Windows Sandbox. Pass -AllowOutsideSandbox only if the owner agreed.'
}
$dll = (Resolve-Path $DllPath).Path
if (-not (Test-Path (Join-Path (Split-Path $dll) 'libwebp_x64.dll'))) { Write-Warning 'libwebp_x64.dll is not next to the DLL; WebP icons will not decode.' }

foreach ($handler in $Handlers) {
    $clsidKey = "$ClassesRoot\CLSID\$($handler.Clsid)"
    New-OwnedKey $clsidKey $handler.Name
    New-OwnedKey "$clsidKey\InprocServer32" $dll
    Set-ItemProperty "$clsidKey\InprocServer32" -Name ThreadingModel -Value Apartment
    if ($handler.AppId) {
        Set-ItemProperty $clsidKey -Name AppID -Value $handler.AppId
        Set-ItemProperty $clsidKey -Name DisplayName -Value $handler.Name
        if (-not (Test-Path $PreviewList)) { New-Item $PreviewList -Force | Out-Null }
        Set-ItemProperty $PreviewList -Name $handler.Clsid -Value $handler.Name
    }
    foreach ($ext in $handler.Extensions) {
        $sfa = "$ClassesRoot\SystemFileAssociations\$ext"
        New-OwnedKey "$sfa\ShellEx\$($handler.Slot)" $handler.Clsid
        if ($handler.Slot -eq 'IconHandler' -and -not (Test-Path "$sfa\DefaultIcon")) {
            New-OwnedKey "$sfa\DefaultIcon" '%1'
        }
    }
}
Invoke-AssocChanged
Write-Host "Registered $dll for $($Handlers.Count) handlers (current user)."
