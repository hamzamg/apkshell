# Runs register.ps1 and unregister.ps1 against a scratch registry root and checks nothing is left.
$ErrorActionPreference = 'Stop'
$root = 'HKCU:\Software\ApkShellext2ScriptTest\Classes'
$env:APKSHELLEXT_TEST_ROOT = $root
try {
    New-Item "$root\SystemFileAssociations\.apk\ShellEx\ContextMenuHandlers\Other" -Force | Out-Null
    New-Item "$root\SystemFileAssociations\.ipa\DefaultIcon" -Force | Set-ItemProperty -Name '(default)' -Value 'foreign.ico'
    $dll = Join-Path $PSScriptRoot 'common.ps1'
    & "$PSScriptRoot\register.ps1" -DllPath $dll
    $icon = (Get-ItemProperty "$root\SystemFileAssociations\.apk\ShellEx\IconHandler").'(default)'
    if ($icon -ne '{1F869CEE-4FDA-35D9-896F-43975A87D1F6}') { throw "icon slot missing: $icon" }
    if ((Get-ItemProperty "$root\SystemFileAssociations\.ipa\DefaultIcon").'(default)' -ne 'foreign.ico') { throw 'foreign DefaultIcon was overwritten' }
    if ((Get-ItemProperty "$root\SystemFileAssociations\.xapk\ShellEx\ContextMenuHandlers\ApkShellext2").'(default)' -ne '{DCB629FC-F86F-456F-8E24-98B9B2643A9B}') { throw 'menu slot missing' }
    $preview = '{3E468362-BB85-4A2C-8045-B7FE66954FDB}'
    if ((Get-ItemProperty "$root\CLSID\$preview").AppID -ne '{6d2b5079-2f0b-48dd-ab7f-97cec514d30b}') { throw 'preview AppID missing' }
    if (-not (Get-ItemProperty "$root\PreviewHandlers" -Name $preview -ErrorAction SilentlyContinue)) { throw 'preview list entry missing' }
    Set-ItemProperty "$root\PreviewHandlers" -Name '{00000000-0000-0000-0000-000000000001}' -Value 'Foreign preview'
    & "$PSScriptRoot\register.ps1" -DllPath $dll
    & "$PSScriptRoot\unregister.ps1"
    $left = @(Get-ChildItem $root -Recurse | ForEach-Object Name)
    $expected = @('ShellEx', 'ContextMenuHandlers', 'Other', '.apk', '.ipa', 'DefaultIcon', 'SystemFileAssociations')
    if (Test-Path "$root\CLSID\{1F869CEE-4FDA-35D9-896F-43975A87D1F6}") { throw 'CLSID key left behind' }
    if (Test-Path "$root\SystemFileAssociations\.aab") { throw '.aab association left behind' }
    if (-not (Test-Path "$root\SystemFileAssociations\.apk\ShellEx\ContextMenuHandlers\Other")) { throw 'foreign handler removed' }
    if ((Get-ItemProperty "$root\SystemFileAssociations\.ipa\DefaultIcon").'(default)' -ne 'foreign.ico') { throw 'foreign DefaultIcon removed' }
    if (Get-ItemProperty "$root\PreviewHandlers" -Name $preview -ErrorAction SilentlyContinue) { throw 'preview list entry left behind' }
    if (-not (Get-ItemProperty "$root\PreviewHandlers" -Name '{00000000-0000-0000-0000-000000000001}' -ErrorAction SilentlyContinue)) { throw 'foreign preview entry removed' }
    'left after unregister: ' + ($left -replace '^.*ApkShellext2ScriptTest\\', '' -join '; ')
    'SCRIPT TEST PASS'
} finally {
    Remove-Item 'HKCU:\Software\ApkShellext2ScriptTest' -Recurse -Force -ErrorAction SilentlyContinue
    Remove-Item Env:\APKSHELLEXT_TEST_ROOT
}
