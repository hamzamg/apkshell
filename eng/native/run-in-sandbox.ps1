# Runs inside Windows Sandbox: register, check through the shell, unregister, check, register again.
$ErrorActionPreference = 'Stop'
$staged = Split-Path $PSScriptRoot
$work = 'C:\ApkShellext2'
$log = Join-Path ([Environment]::GetFolderPath('Desktop')) 'ApkShellext2-result.txt'
Start-Transcript $log | Out-Null
try {
    if ($env:USERNAME -ne 'WDAGUtilityAccount') { throw 'This script is for Windows Sandbox only.' }
    Copy-Item $staged $work -Recurse -Force
    New-Item 'HKCU:\Software\ApkShellext2' -Force | Set-ItemProperty -Name EnableThumbnail -Value 'True'
    $harness = "$work\harness\ApkShellext2.Native.Harness.exe"
    $samples = @(Get-ChildItem "$work\samples" -File | Where-Object Extension -ne '.py' | ForEach-Object FullName)

    '--- direct COM harness'
    & $harness "$work\bin\ApkShellext2.Native.dll" 200 @samples
    '--- shell before registration'
    $before = & $harness --shell @samples
    $before
    & "$work\scripts\register.ps1" -DllPath "$work\bin\ApkShellext2.Native.dll"
    Start-Sleep -Seconds 2
    '--- shell after registration'
    $after = & $harness --shell @samples
    $after
    & "$work\scripts\unregister.ps1"
    Start-Sleep -Seconds 2
    '--- shell after unregister'
    $removed = & $harness --shell @samples
    $removed

    $changed = @(Compare-Object $before $after).Count -gt 0
    $restored = @(Compare-Object $before $removed).Count -eq 0
    "icons changed after registration: $changed"
    "icons back to generic after unregister: $restored"
    "SANDBOX RESULT " + $(if ($changed -and $restored) { 'PASS' } else { 'CHECK' })

    & "$work\scripts\register.ps1" -DllPath "$work\bin\ApkShellext2.Native.dll"
    Start-Process explorer.exe "$work\samples"
} catch {
    "ERROR: $_"
} finally {
    Stop-Transcript | Out-Null
}
