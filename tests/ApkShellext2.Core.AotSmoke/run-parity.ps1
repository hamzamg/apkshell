# Runs the readers under JIT and NativeAOT; fails if they differ or drift from golden.txt.
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$env:PATH += ';C:\Program Files (x86)\Microsoft Visual Studio\Installer'
python samples/make_samples.py ../ApkShellext2.Tests/fixtures samples
$inputs = @(Get-ChildItem samples -File | Where-Object Extension -ne '.py' | ForEach-Object FullName)
dotnet build -c Release | Out-Null
dotnet run -c Release --no-build -- @inputs | Set-Content jit.txt
dotnet publish -c Release -o out | Out-Null
& .\out\ApkShellext2.Core.AotSmoke.exe @inputs | Set-Content aot.txt
if (Compare-Object (Get-Content jit.txt) (Get-Content aot.txt)) { throw 'JIT and AOT output differ' }
if (Compare-Object (Get-Content golden.txt) (Get-Content jit.txt)) { throw 'output differs from golden.txt; review and update it on purpose' }
'JIT and AOT output are identical and match golden.txt'
