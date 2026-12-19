# Builds the samples, runs the readers under JIT and NativeAOT, and fails on any difference.
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$env:PATH += ';C:\Program Files (x86)\Microsoft Visual Studio\Installer'
python samples/make_samples.py ../ApkShellext2.Tests/fixtures samples
$inputs = @(Get-ChildItem samples -File | Where-Object Extension -ne '.py' | ForEach-Object FullName)
dotnet run -c Release -- @inputs | Set-Content jit.txt
dotnet publish -c Release -o out | Out-Null
& .\out\ApkShellext2.Core.AotSmoke.exe @inputs | Set-Content aot.txt
if (Compare-Object (Get-Content jit.txt) (Get-Content aot.txt)) { throw 'JIT and AOT output differ' }
'JIT and AOT output are identical'
