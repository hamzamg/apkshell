#!/usr/bin/env bash
# Builds all spike variants and runs the harness measurements.
set -euo pipefail
cd "$(dirname "$0")"
export PATH="$PATH:/c/Program Files (x86)/Microsoft Visual Studio/Installer"
python samples/make_samples.py
for p in H1.ComHost H1.ComHost.Net8 H2.Aot H3.Shim H3.Worker Harness; do
  dotnet publish "$p/$p.csproj" -c Release -o "out/$p" -nologo -v q
done
H=out/Harness/ApkSpike.Harness.exe
export APKSPIKE_WORKER="$(cygpath -w out/H3.Worker/ApkSpike.Worker.exe)"
for f in small large empty truncated garbage; do
  n=200; [ "$f" = large ] && n=20
  $H --label "H2-$f" --dll out/H2.Aot/ApkSpike.H2.dll --clsid 6a1f3c52-8d0e-4b7a-9f61-2c4d8e7b0a01 --file "samples/$f.apk" --n $n --cmd 6a1f3c52-8d0e-4b7a-9f61-2c4d8e7b0a02
  $H --label "H1-$f" --dll out/H1.ComHost/ApkSpike.H1.comhost.dll --clsid 6a1f3c52-8d0e-4b7a-9f61-2c4d8e7b0a11 --file "samples/$f.apk" --n $n
  $H --label "H3-$f" --dll out/H3.Shim/ApkSpike.H3.dll --clsid 6a1f3c52-8d0e-4b7a-9f61-2c4d8e7b0a31 --file "samples/$f.apk" --n $n
done
$H --label "H1net10+H1net8" --dll out/H1.ComHost/ApkSpike.H1.comhost.dll --clsid 6a1f3c52-8d0e-4b7a-9f61-2c4d8e7b0a11 --file samples/small.apk --n 1 --dll2 out/H1.ComHost.Net8/ApkSpike.H1n8.comhost.dll --clsid2 6a1f3c52-8d0e-4b7a-9f61-2c4d8e7b0a11
$H --label "H1net8+H2" --dll out/H1.ComHost.Net8/ApkSpike.H1n8.comhost.dll --clsid 6a1f3c52-8d0e-4b7a-9f61-2c4d8e7b0a11 --file samples/small.apk --n 1 --dll2 out/H2.Aot/ApkSpike.H2.dll --clsid2 6a1f3c52-8d0e-4b7a-9f61-2c4d8e7b0a01
