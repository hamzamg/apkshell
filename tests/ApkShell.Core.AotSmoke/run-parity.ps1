# Runs the readers under JIT and NativeAOT; fails if they differ or drift from golden.txt.
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$env:PATH += ';C:\Program Files (x86)\Microsoft Visual Studio\Installer'
python samples/make_samples.py ../ApkShell.Core.Tests/fixtures samples
if ($LASTEXITCODE) { throw 'the samples could not be made; this script needs Python 3 with Pillow' }
$inputs = @(Get-ChildItem samples -File | Where-Object Extension -ne '.py' | ForEach-Object FullName)
dotnet build -c Release | Out-Null
if ($LASTEXITCODE) { throw 'build failed' }
dotnet run -c Release --no-build -- @inputs | Set-Content jit.txt
dotnet publish -c Release -o out | Out-Null
if ($LASTEXITCODE) { throw 'publish failed' }
& .\out\ApkShell.Core.AotSmoke.exe @inputs | Set-Content aot.txt
if (Compare-Object (Get-Content jit.txt) (Get-Content aot.txt)) { throw 'JIT and AOT output differ' }
if (Compare-Object (Get-Content golden.txt) (Get-Content jit.txt)) { throw 'output differs from golden.txt; review and update it on purpose' }
'JIT and AOT output are identical and match golden.txt'
