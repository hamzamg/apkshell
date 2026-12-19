# Shared definitions for register.ps1 and unregister.ps1.
# A test root keeps script tests away from keys Explorer reads.
$RealClassesRoot = 'HKCU:\Software\Classes'
$ClassesRoot = if ($env:APKSHELLEXT_TEST_ROOT) { $env:APKSHELLEXT_TEST_ROOT } else { $RealClassesRoot }
$OwnerName = 'ApkShellext2.Owner'
$OwnerValue = 'ApkShellext2.Native'
# 64-bit prevhost.exe surrogate AppID, from Microsoft's "How to Register a Preview Handler".
$PrevhostAppId = '{6d2b5079-2f0b-48dd-ab7f-97cec514d30b}'
$PreviewList = if ($env:APKSHELLEXT_TEST_ROOT) { "$ClassesRoot\PreviewHandlers" } else { 'HKCU:\Software\Microsoft\Windows\CurrentVersion\PreviewHandlers' }
$AllExtensions = '.apk', '.ipa', '.aab', '.appx', '.appxbundle', '.apks', '.apkm', '.xapk'

# CLSIDs and slots match the net48 build (ADR-006): no info tip for .aab, thumbnails for .apk only.
$Handlers = @(
    @{ Name = 'ApkShellext2 icon handler'; Clsid = '{1F869CEE-4FDA-35D9-896F-43975A87D1F6}'; Slot = 'IconHandler'; Extensions = $AllExtensions },
    @{ Name = 'ApkShellext2 info tip handler'; Clsid = '{946435A5-FE96-416D-99DB-E94EE9FB46C8}'; Slot = '{00021500-0000-0000-C000-000000000046}'; Extensions = @($AllExtensions | Where-Object { $_ -ne '.aab' }) },
    @{ Name = 'ApkShellext2 thumbnail handler'; Clsid = '{D747C5A7-2F66-4B7D-8301-8531838E4ED3}'; Slot = '{e357fccd-a995-4576-b01f-234630154e96}'; Extensions = @('.apk') },
    @{ Name = 'ApkShellext2 preview handler'; Clsid = '{3E468362-BB85-4A2C-8045-B7FE66954FDB}'; Slot = '{8895b1c6-b41f-4c1c-a562-0d564250836f}'; Extensions = $AllExtensions; AppId = $PrevhostAppId },
    @{ Name = 'ApkShellext2 context menu'; Clsid = '{DCB629FC-F86F-456F-8E24-98B9B2643A9B}'; Slot = 'ContextMenuHandlers\ApkShellext2'; Extensions = $AllExtensions }
)

function Test-InSandbox { $env:USERNAME -eq 'WDAGUtilityAccount' }

function New-OwnedKey([string] $Path, [string] $Default) {
    if (-not (Test-Path $Path)) { New-Item $Path -Force | Out-Null }
    Set-ItemProperty $Path -Name '(default)' -Value $Default
    Set-ItemProperty $Path -Name $OwnerName -Value $OwnerValue
}

function Remove-OwnedKey([string] $Path) {
    if (-not (Test-Path $Path)) { return 0 }
    if ((Get-ItemProperty $Path -Name $OwnerName -ErrorAction SilentlyContinue).$OwnerName -ne $OwnerValue) {
        Write-Warning "Left $Path alone: it was not written by register.ps1."
        return 0
    }
    Remove-Item $Path -Recurse -Force
    return 1
}

function Remove-EmptyKey([string] $Path) {
    if ((Test-Path $Path) -and -not (Get-ChildItem $Path) -and -not (Get-Item $Path).Property) { Remove-Item $Path }
}

function Invoke-AssocChanged {
    if ($ClassesRoot -ne $RealClassesRoot) { return }
    if (-not ('ApkShellext2.ShellNotify' -as [type])) {
        Add-Type -Namespace ApkShellext2 -Name ShellNotify -MemberDefinition '[DllImport("shell32.dll")] public static extern void SHChangeNotify(int eventId, uint flags, System.IntPtr item1, System.IntPtr item2);'
    }
    [ApkShellext2.ShellNotify]::SHChangeNotify(0x08000000, 0, [IntPtr]::Zero, [IntPtr]::Zero)
}
