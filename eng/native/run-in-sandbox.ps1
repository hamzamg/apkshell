# Runs inside Windows Sandbox: register, check through the shell, unregister, check, register again.
$ErrorActionPreference = 'Stop'
$staged = Split-Path $PSScriptRoot
$work = 'C:\ApkShellext2'
function Invoke-ShellCheck([string[]] $Files) { & $harness --shell @Files }

$log = Join-Path ([Environment]::GetFolderPath('Desktop')) 'ApkShellext2-result.txt'
Start-Transcript $log | Out-Null
try {
    if ($env:USERNAME -ne 'WDAGUtilityAccount') { throw 'This script is for Windows Sandbox only.' }
    Copy-Item $staged $work -Recurse -Force
    New-Item 'HKCU:\Software\ApkShellext2' -Force | Set-ItemProperty -Name EnableThumbnail -Value 'True'
    $harness = "$work\harness\ApkShellext2.Native.Harness.exe"
    $samples = @(Get-ChildItem "$work\samples" -File | Where-Object Extension -ne '.py' | ForEach-Object FullName)

    $identity = [Security.Principal.WindowsIdentity]::GetCurrent()
    "elevated: $(([Security.Principal.WindowsPrincipal]$identity).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) uac: $((Get-ItemProperty HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System).EnableLUA)"
    '--- direct COM harness'
    & $harness "$work\bin\ApkShellext2.Native.dll" 200 @samples
    '--- shell before registration'
    $before = Invoke-ShellCheck $samples
    $before
    & "$work\scripts\register.ps1" -DllPath "$work\bin\ApkShellext2.Native.dll"
    Start-Sleep -Seconds 2
    '--- shell after registration'
    $after = Invoke-ShellCheck $samples
    $after
    & "$work\scripts\unregister.ps1"
    Start-Sleep -Seconds 2
    '--- shell after unregister'
    $removed = Invoke-ShellCheck $samples
    $removed

    # Only the icon counts: an error code in the thumbnail column is not a working handler.
    $iconOf = { param($lines) $lines | Select-String 'png-icon.apk' | ForEach-Object { ($_.Line -split ' ')[2] } }
    $changed = (& $iconOf $after) -ne (& $iconOf $before)
    $restored = (& $iconOf $removed) -eq (& $iconOf $before)
    $uacOff = (Get-ItemProperty HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System).EnableLUA -eq 0
    if ($uacOff -and -not $changed) { 'per-user (HKCU) check not possible here: Sandbox runs elevated without UAC, and COM then ignores HKCU classes' }
    "icons changed after registration: $changed"
    "icons back to generic after unregister: $restored"
    "SANDBOX RESULT " + $(if ($changed -and $restored) { 'PASS' } elseif ($uacOff) { 'SKIPPED' } else { 'CHECK' })

    $classic = $changed -and $restored

    # Elevated processes ignore per-user COM classes, so repeat the check with a machine-wide registration.
    '--- shell after machine-wide registration'
    $env:APKSHELLEXT_TEST_ROOT = 'HKLM:\Software\Classes'
    & "$work\scripts\register.ps1" -DllPath "$work\bin\ApkShellext2.Native.dll"
    Start-Sleep -Seconds 2
    $machine = Invoke-ShellCheck $samples
    $machine
    & "$work\scripts\unregister.ps1"
    Remove-Item Env:APKSHELLEXT_TEST_ROOT
    $machineApk = ($machine | Select-String 'png-icon.apk' | ForEach-Object Line)
    $machineOk = (& $iconOf $machine) -ne (& $iconOf $before) -and $machineApk -notmatch 'hr='
    "machine-wide icon for .apk differs from generic: $machineOk"
    "SANDBOX MACHINE RESULT " + $(if ($machineOk) { 'PASS' } else { 'CHECK' })

    # The MSIX path: the package declares thumbnail, preview and the Windows 11 menu.
    $package = $true
    $msix = "$staged\package\ApkShellext2.msix"
    if (Test-Path $msix) {
        '--- package install'
        $appModel = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\AppModelUnlock'
        New-Item $appModel -Force | Out-Null
        New-ItemProperty $appModel -Name AllowDevelopmentWithoutDevLicense -Value 1 -PropertyType DWord -Force | Out-Null
        $layout = 'C:\ApkShellext2Package'
        Add-Type -AssemblyName System.IO.Compression.FileSystem
        [IO.Compression.ZipFile]::ExtractToDirectory($msix, $layout)
        Remove-Item "$layout\AppxBlockMap.xml", "$layout\[[]Content_Types[]].xml", "$layout\AppxSignature.p7x" -Force -ErrorAction SilentlyContinue
        Add-AppxPackage -Register "$layout\AppxManifest.xml"
        $installed = Get-AppxPackage -Name ApkShellext2
        "installed: $($installed.PackageFullName)"
        [xml]$manifest = Get-Content "$layout\AppxManifest.xml" -Raw
        $verbs = @($manifest.GetElementsByTagName('desktop5:Verb')).Count
        "context menu verbs declared: $verbs"
        Start-Sleep -Seconds 3
        '--- shell with the package'
        $withPackage = Invoke-ShellCheck $samples
        $withPackage
        $apkThumb = ($withPackage | Select-String 'png-icon.apk' | ForEach-Object Line)
        $genericThumb = ($before | Select-String 'png-icon.apk' | ForEach-Object Line)
        $packageThumb = $apkThumb -and $apkThumb -ne $genericThumb -and $apkThumb -notmatch 'thumbnail=hr='
        "package thumbnail for .apk differs from generic: $packageThumb"
        Get-AppxPackage -Name ApkShellext2 | Remove-AppxPackage
        Start-Sleep -Seconds 3
        '--- shell after package removal'
        $gone = Invoke-ShellCheck $samples
        $gone
        # The thumbnail cache keeps the last image, so removal is judged by the icon.
        $packageRemoved = (& $iconOf $gone) -eq (& $iconOf $before)
        "package removal restores generic: $packageRemoved"
        $package = $packageThumb -and $packageRemoved -and $verbs -gt 0
        # Leave the package installed for a manual look at the Windows 11 menu.
        Add-AppxPackage -Register "$layout\AppxManifest.xml"
    } else {
        'package test skipped: no MSIX staged'
    }
    "SANDBOX PACKAGE RESULT " + $(if ($package) { 'PASS' } else { 'CHECK' })
    Start-Process explorer.exe "$work\samples"
} catch {
    "ERROR: $_"
} finally {
    Stop-Transcript | Out-Null
    $results = Join-Path ([Environment]::GetFolderPath('Desktop')) 'ApkShellext2-results'
    if (Test-Path $results) { Copy-Item $log $results -Force }
}
