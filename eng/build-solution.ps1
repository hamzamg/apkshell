# Builds the whole solution for x64 the way the pre-push hook and the docs expect.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$env:PATH += ';C:\Program Files (x86)\Microsoft Visual Studio\Installer'
dotnet build (Join-Path $root 'ApkShellext2.sln') -c Release -p:Platform=x64 -p:SignAssembly=false -nologo -v:q
exit $LASTEXITCODE
