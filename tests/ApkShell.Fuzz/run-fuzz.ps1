# Runs the fuzzer in rounds; a crash ends the process, so the input that caused it is kept from "current".
param([int]$Seconds = 60, [int]$Rounds = 5, [int]$Seed = 1)
$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot
$samples = Join-Path $here '..\ApkShell.Core.AotSmoke\samples'
$env:PATH += ';C:\Program Files (x86)\Microsoft Visual Studio\Installer'
dotnet publish $here -c Release -o (Join-Path $here 'out') | Out-Null
if ($LASTEXITCODE) { throw 'publish failed' }
$work = Join-Path $here 'work'
New-Item -ItemType Directory -Force $work | Out-Null
$files = 'png-icon.apk', 'webp-icon.apk', 'sample.aab', 'sample.ipa', 'sample.appx' | ForEach-Object { Join-Path $samples $_ }
$failed = 0
for ($i = 0; $i -lt $Rounds; $i++) {
    & (Join-Path $here 'out\ApkShell.Fuzz.exe') $Seconds ($Seed + $i) $work @files
    if ($LASTEXITCODE -ne 0) {
        $failed++
        Get-ChildItem $work -Filter 'current.*' | ForEach-Object {
            Copy-Item $_.FullName (Join-Path $work "findings\crash-seed$($Seed + $i)-exit$LASTEXITCODE$($_.Extension)") -Force
        }
    }
}
if ($failed -gt 0) { throw "$failed round(s) failed; see $work\findings" }
'FUZZ PASS'
