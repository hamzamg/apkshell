# Generates synthetic spike packages; no real app data is used.
import os, random, struct, zipfile, zlib


def png(w, h):
    raw = b"".join(b"\x00" + b"".join(struct.pack("BBBB", x * 255 // w, y * 255 // h, (x + y) * 255 // (w + h), 255) for x in range(w)) for y in range(h))

    def chunk(t, d):
        return struct.pack(">I", len(d)) + t + d + struct.pack(">I", zlib.crc32(t + d) & 0xFFFFFFFF)

    return b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 6, 0, 0, 0)) + chunk(b"IDAT", zlib.compress(raw, 9)) + chunk(b"IEND", b"")


here = os.path.dirname(os.path.abspath(__file__))
icon = png(512, 512)
random.seed(1)
for name, pad in (("small.apk", 0), ("large.apk", 60 * 1024 * 1024)):
    with zipfile.ZipFile(os.path.join(here, name), "w", zipfile.ZIP_DEFLATED) as z:
        z.writestr("AndroidManifest.xml", bytes(random.getrandbits(8) for _ in range(4096)))
        z.writestr("res/icon.png", icon, compress_type=zipfile.ZIP_STORED)
        if pad:
            z.writestr("assets/blob.bin", os.urandom(pad), compress_type=zipfile.ZIP_STORED)
open(os.path.join(here, "empty.apk"), "wb").close()
with open(os.path.join(here, "small.apk"), "rb") as f:
    open(os.path.join(here, "truncated.apk"), "wb").write(f.read(100000))
open(os.path.join(here, "garbage.apk"), "wb").write(os.urandom(300000))
