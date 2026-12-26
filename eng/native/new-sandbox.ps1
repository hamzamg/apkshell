# Publishes the native DLL and harness, stages them with samples and scripts, and writes a .wsb file.
$ErrorActionPreference = 'Stop'
$repo = Resolve-Path "$PSScriptRoot\..\.."
# A fresh folder per run: a Sandbox that is still closing keeps the previous one locked.
$run = Join-Path $repo ('artifacts\sandbox-runs\' + (Get-Date -Format 'yyyyMMdd-HHmmss'))
$stage = Join-Path $run 'stage'
$env:PATH += ';C:\Program Files (x86)\Microsoft Visual Studio\Installer'

New-Item "$stage\bin", "$stage\harness", "$stage\samples", "$stage\scripts", "$stage\package" -ItemType Directory | Out-Null
$results = Join-Path $run 'results'
New-Item $results -ItemType Directory | Out-Null

dotnet publish "$repo\src\ApkShell.Native" -c Release -o "$stage\bin" | Out-Null
if ($LASTEXITCODE) { throw 'publish ApkShell.Native failed' }
dotnet publish "$repo\tests\ApkShell.Native.Harness" -c Release -o "$stage\harness" | Out-Null
if ($LASTEXITCODE) { throw 'publish harness failed' }
Get-ChildItem $stage -Recurse -Filter *.pdb | Remove-Item

$msix = Get-ChildItem "$repo\artifacts\msix" -Recurse -Filter *.msix -ErrorAction SilentlyContinue | Sort-Object LastWriteTime | Select-Object -Last 1
if ($msix) { Copy-Item $msix.FullName "$stage\package\ApkShell.msix" } else { Write-Warning 'No MSIX; run eng\build-package.ps1 to include the package test.' }

python "$repo\tests\ApkShell.Core.AotSmoke\samples\make_samples.py" "$repo\tests\ApkShell.Core.Tests\fixtures" "$stage\samples"
Copy-Item "$PSScriptRoot\common.ps1", "$PSScriptRoot\register.ps1", "$PSScriptRoot\unregister.ps1", "$PSScriptRoot\run-in-sandbox.ps1" "$stage\scripts"

$sandboxDir = 'C:\Users\WDAGUtilityAccount\Desktop\ApkShell-staged'
$resultsDir = 'C:\Users\WDAGUtilityAccount\Desktop\ApkShell-results'
$wsb = @"
<Configuration>
  <Networking>Disable</Networking>
  <ClipboardRedirection>Disable</ClipboardRedirection>
  <MappedFolders>
    <MappedFolder>
      <HostFolder>$stage</HostFolder>
      <SandboxFolder>$sandboxDir</SandboxFolder>
      <ReadOnly>true</ReadOnly>
    </MappedFolder>
    <MappedFolder>
      <HostFolder>$results</HostFolder>
      <SandboxFolder>$resultsDir</SandboxFolder>
      <ReadOnly>false</ReadOnly>
    </MappedFolder>
  </MappedFolders>
  <LogonCommand>
    <Command>powershell.exe -NoProfile -ExecutionPolicy Bypass -File $sandboxDir\scripts\run-in-sandbox.ps1</Command>
  </LogonCommand>
</Configuration>
"@
Set-Content (Join-Path $stage 'ApkShell.wsb') $wsb -Encoding UTF8
"Staged in $stage"
"Open $stage\ApkShell.wsb to start Windows Sandbox."
