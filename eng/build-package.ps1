# Builds the MSIX: publishes the NativeAOT shell DLL, then packages the app around it (unsigned).
param(
    [string]$OutDir = (Join-Path $PSScriptRoot '..\artifacts\msix'),
    # ARM64 needs the MSVC ARM64 build tools in Visual Studio (see docs/building.md).
    [ValidateSet('x64', 'ARM64')][string]$Platform = 'x64'
)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$env:PATH += ';C:\Program Files (x86)\Microsoft Visual Studio\Installer'
$nativeOut = Join-Path $root 'src\ApkShell.Native\out'
# One architecture at a time: a DLL left from the other one must not end up in the package.
if (Test-Path $nativeOut) { Remove-Item $nativeOut -Recurse -Force }
dotnet publish (Join-Path $root 'src\ApkShell.Native') -c Release "-p:Platform=$Platform" -o $nativeOut
if ($LASTEXITCODE -ne 0) { throw 'native publish failed' }
$dir = [IO.Path]::GetFullPath($OutDir) + '\'
dotnet build (Join-Path $root 'src\ApkShell.App') -c Release "-p:Platform=$Platform" -p:GenerateAppxPackageOnBuild=true "-p:AppxPackageDir=$dir"
if ($LASTEXITCODE -ne 0) { throw 'package build failed' }
Get-ChildItem $dir -Recurse -Filter *.msix | Select-Object FullName, Length
