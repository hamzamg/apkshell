"""Draws the app icon and writes every MSIX asset size. Run: python eng/icons/make_icons.py"""
import math
import os
import sys
from PIL import Image, ImageDraw, ImageFilter

S = 1024
HERE = os.path.dirname(os.path.abspath(__file__))
ASSETS = os.path.join(HERE, '..', '..', 'src', 'ApkShell.App', 'Assets')


def lerp(a, b, t):
    return tuple(int(round(a[i] + (b[i] - a[i]) * t)) for i in range(len(a)))


def squircle_mask(size, n=5.0, inset=0):
    mask = Image.new('L', (size, size), 0)
    r = size / 2 - inset
    c = size / 2
    pts = []
    for i in range(720):
        a = 2 * math.pi * i / 720
        ca, sa = math.cos(a), math.sin(a)
        x = c + r * math.copysign(abs(ca) ** (2 / n), ca)
        y = c + r * math.copysign(abs(sa) ** (2 / n), sa)
        pts.append((x, y))
    ImageDraw.Draw(mask).polygon(pts, fill=255)
    return mask


def gradient(size, top, bottom):
    g = Image.new('RGBA', (size, size))
    px = g.load()
    for y in range(size):
        for x in range(size):
            t = (x * 0.35 + y * 0.65) / size
            px[x, y] = lerp(top, bottom, min(1, max(0, t))) + (255,)
    return g


def box_glyph(size):
    """An isometric parcel: the package that the app opens."""
    layer = Image.new('RGBA', (size, size), (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)
    c = size / 2
    w = size * 0.30
    h = size * 0.17
    depth = size * 0.30
    top_y = size * 0.30
    top = [(c, top_y), (c + w, top_y + h), (c, top_y + 2 * h), (c - w, top_y + h)]
    left = [(c - w, top_y + h), (c, top_y + 2 * h), (c, top_y + 2 * h + depth), (c - w, top_y + h + depth)]
    right = [(c + w, top_y + h), (c, top_y + 2 * h), (c, top_y + 2 * h + depth), (c + w, top_y + h + depth)]
    d.polygon(left, fill=(236, 247, 255, 255))
    d.polygon(right, fill=(196, 226, 250, 255))
    d.polygon(top, fill=(255, 255, 255, 255))
    # Tape across the lid and down the front edge.
    tape = (32, 201, 151, 255)
    tw = size * 0.035
    d.polygon([(c - w / 2 - tw, top_y + h / 2 + tw * 0.55), (c - w / 2 + tw, top_y + h / 2 - tw * 0.55),
               (c + w / 2 + tw, top_y + 1.5 * h - tw * 0.55), (c + w / 2 - tw, top_y + 1.5 * h + tw * 0.55)], fill=tape)
    d.polygon([(c + w / 2 - tw, top_y + 1.5 * h + tw * 0.55), (c + w / 2 + tw, top_y + 1.5 * h - tw * 0.55),
               (c + w / 2 + tw, top_y + 1.5 * h - tw * 0.55 + depth * 0.42), (c + w / 2 - tw, top_y + 1.5 * h + tw * 0.55 + depth * 0.42)], fill=tape)
    return layer


def badge(size):
    """A small magnifier: the inspector."""
    layer = Image.new('RGBA', (size, size), (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)
    cx, cy, r = size * 0.69, size * 0.69, size * 0.1
    d.ellipse([cx - r * 1.6, cy - r * 1.6, cx + r * 1.6, cy + r * 1.6], fill=(18, 38, 74, 255))
    cx, cy = cx - r * 0.25, cy - r * 0.25
    d.ellipse([cx - r, cy - r, cx + r, cy + r], outline=(255, 255, 255, 255), width=int(size * 0.03))
    a = math.radians(45)
    x0, y0 = cx + r * math.cos(a), cy + r * math.sin(a)
    x1, y1 = cx + r * 1.85 * math.cos(a), cy + r * 1.85 * math.sin(a)
    d.line([(x0, y0), (x1, y1)], fill=(255, 255, 255, 255), width=int(size * 0.042))
    d.ellipse([x1 - size * 0.021, y1 - size * 0.021, x1 + size * 0.021, y1 + size * 0.021], fill=(255, 255, 255, 255))
    return layer


def shadow(layer, blur, offset, alpha):
    a = layer.split()[3].point(lambda v: v * alpha // 255)
    sh = Image.new('RGBA', layer.size, (8, 24, 48, 0))
    sh.putalpha(a)
    sh = sh.filter(ImageFilter.GaussianBlur(blur))
    out = Image.new('RGBA', layer.size, (0, 0, 0, 0))
    out.alpha_composite(sh, (0, offset))
    return out


def icon(with_badge=True):
    bg = gradient(S, (34, 197, 134), (28, 100, 214))
    mask = squircle_mask(S, inset=S * 0.04)
    plate = Image.new('RGBA', (S, S), (0, 0, 0, 0))
    plate.paste(bg, (0, 0), mask)
    # Soft highlight on the upper half.
    hl = Image.new('RGBA', (S, S), (255, 255, 255, 0))
    ImageDraw.Draw(hl).ellipse([-S * 0.2, -S * 0.75, S * 1.2, S * 0.45], fill=(255, 255, 255, 30))
    hl = hl.filter(ImageFilter.GaussianBlur(S * 0.04))
    hl.putalpha(Image.composite(hl.split()[3], Image.new('L', (S, S), 0), mask))
    plate.alpha_composite(hl)
    glyph = box_glyph(S)
    plate.alpha_composite(shadow(glyph, S * 0.02, int(S * 0.025), 110))
    plate.alpha_composite(glyph)
    if with_badge:
        b = badge(S)
        plate.alpha_composite(shadow(b, S * 0.015, int(S * 0.015), 120))
        plate.alpha_composite(b)
    plate.putalpha(Image.composite(plate.split()[3], Image.new('L', (S, S), 0), mask))
    return plate


def fit(img, w, h, scale_of_height):
    canvas = Image.new('RGBA', (w, h), (0, 0, 0, 0))
    side = max(1, int(round(h * scale_of_height)))
    small = img.resize((side, side), Image.LANCZOS)
    canvas.alpha_composite(small, ((w - side) // 2, (h - side) // 2))
    return canvas


def main():
    os.makedirs(ASSETS, exist_ok=True)
    for f in os.listdir(ASSETS):
        if f.endswith('.png'):
            os.remove(os.path.join(ASSETS, f))
    art = icon()
    plain = icon(with_badge=False)  # the badge turns to noise at 24 px and below
    art.save(os.path.join(HERE, 'icon-1024.png'))
    scales = [100, 125, 150, 200, 400]
    for name, (w, h), fill in [('Square44x44Logo', (44, 44), 1.0), ('Square150x150Logo', (150, 150), 0.66),
                               ('Wide310x150Logo', (310, 150), 0.66), ('SplashScreen', (620, 300), 0.6),
                               ('StoreLogo', (50, 50), 1.0)]:
        for s in scales:
            fit(art, w * s // 100, h * s // 100, fill).save(os.path.join(ASSETS, f'{name}.scale-{s}.png'))
    for t in [16, 20, 24, 30, 32, 36, 40, 48, 60, 64, 72, 80, 96, 256]:
        small = (plain if t <= 24 else art).resize((t, t), Image.LANCZOS)
        small.save(os.path.join(ASSETS, f'Square44x44Logo.targetsize-{t}.png'))
        small.save(os.path.join(ASSETS, f'Square44x44Logo.targetsize-{t}_altform-unplated.png'))
        small.save(os.path.join(ASSETS, f'Square44x44Logo.targetsize-{t}_altform-lightunplated.png'))
    art.resize((256, 256), Image.LANCZOS).save(os.path.join(ASSETS, '..', 'AppIcon.ico'),
                                                 sizes=[(32, 32), (48, 48), (64, 64), (256, 256)])
    print('assets:', len(os.listdir(ASSETS)))


if __name__ == '__main__':
    sys.exit(main())
