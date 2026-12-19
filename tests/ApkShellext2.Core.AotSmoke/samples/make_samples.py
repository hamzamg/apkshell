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
