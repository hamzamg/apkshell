# Builds synthetic packages for the JIT/AOT comparison; no real apps are used.
import io, re, sys, zipfile
from PIL import Image, ImageDraw

fixtures = sys.argv[1]
out = sys.argv[2]

def icon(fmt, size=192):
    img = Image.new('RGBA', (size, size), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    for i in range(size):
        d.line([(i, 0), (i, size)], fill=(i, 255 - i, (i * 3) % 256, 255))
    d.ellipse([20, 20, size - 20, size - 20], fill=(30, 144, 255, 200))
    buf = io.BytesIO()
    img.save(buf, fmt)
    return buf.getvalue()

manifest = open(fixtures + '/spectroid-manifest.bin', 'rb').read()
arsc = open(fixtures + '/spectroid-resources.arsc', 'rb').read()

def apk(name, data):
    with zipfile.ZipFile(f'{out}/{name}', 'w', zipfile.ZIP_DEFLATED) as z:
        z.writestr('AndroidManifest.xml', manifest)
        z.writestr('resources.arsc', arsc)
        for path in re.findall(rb'res/[A-Za-z0-9_]+\.png', arsc):
            z.writestr(path.decode(), data)

apk('png-icon.apk', icon('PNG'))
apk('webp-icon.apk', icon('WEBP'))

plist = '''<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0"><dict>
<key>CFBundleDisplayName</key><string>Sample App</string>
<key>CFBundleIdentifier</key><string>com.example.sample</string>
<key>CFBundleShortVersionString</key><string>2.3.4</string>
<key>CFBundleVersion</key><string>77</string>
<key>CFBundleIconFiles</key><array><string>AppIcon60x60</string></array>
</dict></plist>'''
with zipfile.ZipFile(f'{out}/sample.ipa', 'w', zipfile.ZIP_DEFLATED) as z:
    z.writestr('Payload/Sample.app/Info.plist', plist)
    z.writestr('Payload/Sample.app/AppIcon60x60@3x.png', icon('PNG', 180))

appx = '''<?xml version="1.0" encoding="utf-8"?>
<Package xmlns="http://schemas.microsoft.com/appx/manifest/foundation/windows10" xmlns:uap="http://schemas.microsoft.com/appx/manifest/uap/windows10">
  <Identity Name="Example.Sample" Publisher="CN=Example Corp" Version="1.2.3.4" ProcessorArchitecture="x64" />
  <Properties><DisplayName>Sample Appx</DisplayName><PublisherDisplayName>Example Corp</PublisherDisplayName><Logo>Assets\\StoreLogo.png</Logo></Properties>
  <Applications><Application Id="App"><uap:VisualElements DisplayName="Sample Appx" Square150x150Logo="Assets\\Square150x150Logo.png" Square44x44Logo="Assets\\Square44x44Logo.png" Description="d" BackgroundColor="transparent" /></Application></Applications>
</Package>'''
with zipfile.ZipFile(f'{out}/sample.appx', 'w', zipfile.ZIP_DEFLATED) as z:
    z.writestr('AppxManifest.xml', appx)
    z.writestr('Assets/StoreLogo.png', icon('PNG', 50))
    z.writestr('Assets/Square150x150Logo.png', icon('PNG', 150))
    z.writestr('Assets/Square44x44Logo.png', icon('PNG', 44))

open(f'{out}/icon.webp', 'wb').write(icon('WEBP', 300))
open(f'{out}/garbage.apk', 'wb').write(b'PK\x03\x04' + bytes(range(256)) * 8)
open(f'{out}/empty.ipa', 'wb').write(b'')

# aapt2 protobuf bundle: field numbers from AOSP tools/aapt2/Resources.proto
def vint(v):
    b = bytearray()
    while v >= 0x80:
        b.append((v & 0x7F) | 0x80)
        v >>= 7
    b.append(v)
    return bytes(b)

def fv(n, v): return vint(n << 3) + vint(v)
def fb(n, data):
    if isinstance(data, str): data = data.encode()
    return vint(n << 3 | 2) + vint(len(data)) + data

NS = 'http://schemas.android.com/apk/res/android'
def attr(name, value, compiled=b''):
    return fb(1, NS) + fb(2, name) + fb(3, value) + (fb(6, compiled) if compiled else b'')
def ref(i): return fb(1, fv(2, i))
def prim_int(i): return fb(7, fv(6, i))
def elem(name, attrs, children=()):
    return fb(3, name) + b''.join(fb(4, a) for a in attrs) + b''.join(fb(5, fb(1, c)) for c in children)

pb_manifest = fb(1, elem('manifest',
    [fb(2, 'package') + fb(3, 'com.example.bundle'), attr('versionCode', '7', prim_int(7)), attr('versionName', '1.0')],
    [elem('uses-sdk', [attr('minSdkVersion', '24', prim_int(24)), attr('targetSdkVersion', '35', prim_int(35))]),
     elem('application', [attr('label', '@string/app_name', ref(0x7F010000)), attr('icon', '@mipmap/ic_launcher', ref(0x7F020000))])]))

def value(config, item): return fb(1, config) + fb(2, fb(4, item))
def entry(eid, *values): return fb(1, fv(1, eid)) + b''.join(fb(6, v) for v in values)
def rtype(tid, name, *entries): return fb(1, fv(1, tid)) + fb(2, name) + b''.join(fb(3, e) for e in entries)
pb_res = fb(2, fb(1, fv(1, 0x7F)) + fb(2, 'com.example.bundle')
    + fb(3, rtype(1, 'string', entry(0, value(b'', fb(2, fb(1, 'Bundle Sample'))))))
    + fb(3, rtype(2, 'mipmap', entry(0, value(fv(18, 640), fb(5, fb(1, 'res/mipmap-xxxhdpi/ic_launcher.png') + fv(2, 1)))))))

with zipfile.ZipFile(f'{out}/sample.aab', 'w', zipfile.ZIP_DEFLATED) as z:
    z.writestr('base/manifest/AndroidManifest.xml', pb_manifest)
    z.writestr('base/resources.pb', pb_res)
    z.writestr('base/res/mipmap-xxxhdpi/ic_launcher.png', icon('PNG'))
