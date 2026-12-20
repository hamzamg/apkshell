# Builds the MSIX: publishes the NativeAOT shell DLL, then packages the app around it (unsigned).
param([string]$OutDir = (Join-Path $PSScriptRoot '..\artifacts\msix'))
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$env:PATH += ';C:\Program Files (x86)\Microsoft Visual Studio\Installer'
dotnet publish (Join-Path $root 'ApkShell.Native') -c Release -o (Join-Path $root 'ApkShell.Native\out')
if ($LASTEXITCODE -ne 0) { throw 'native publish failed' }
$dir = [IO.Path]::GetFullPath($OutDir) + '\'
dotnet build (Join-Path $root 'ApkShell.App') -c Release -p:GenerateAppxPackageOnBuild=true "-p:AppxPackageDir=$dir"
if ($LASTEXITCODE -ne 0) { throw 'package build failed' }
Get-ChildItem $dir -Recurse -Filter *.msix | Select-Object FullName, Length
