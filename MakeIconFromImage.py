"""Turn a square artwork on a black field into a multi-size Windows .ico.

usage: python MakeIconFromImage.py <source-image> <output.ico>

Requires Pillow. The black field is mapped to alpha so the rounded shape keeps a
soft edge, then the result is squared, trimmed and written as 16-256px icons.
"""
from PIL import Image, ImageChops
import os
import sys

if len(sys.argv) < 3:
    print(__doc__.strip())
    raise SystemExit(2)

SRC, DST = sys.argv[1], sys.argv[2]
if not os.path.isfile(SRC):
    raise SystemExit("source image not found: " + SRC)

im = Image.open(SRC).convert("RGBA")
r, g, b, _ = im.split()

# Map brightness to alpha so the black field becomes transparent while the glow around the
# shape keeps a soft edge.
brightest = ImageChops.lighter(ImageChops.lighter(r, g), b)
alpha = brightest.point(lambda v: 0 if v <= 10 else (255 if v >= 36 else int((v - 10) * 255 / 26)))
im.putalpha(alpha)

box = im.getbbox()
if box is None:
    raise SystemExit("image is fully transparent")
icon = im.crop(box)

w, h = icon.size
side = max(w, h)
square = Image.new("RGBA", (side, side), (0, 0, 0, 0))
square.paste(icon, ((side - w) // 2, (side - h) // 2))

square.save(DST, format="ICO",
            sizes=[(16, 16), (24, 24), (32, 32), (48, 48), (64, 64), (128, 128), (256, 256)])

preview = square.resize((256, 256), Image.LANCZOS)
preview_path = os.path.join(os.path.dirname(os.path.abspath(DST)), "icon-preview.png")
preview.save(preview_path, optimize=True)

print("cropped:", box, "->", square.size)
print("ico:", DST, os.path.getsize(DST), "bytes")
print("preview:", preview_path)
