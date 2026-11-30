"""Draw the Undermound app icon: a black garden ant on her mound inside a soil cross-section.

    python3 tools/make_icon.py        -> godot/icon.png (512 x 512)
"""
import math
from pathlib import Path
from PIL import Image, ImageDraw, ImageFilter

S = 512
SS = 4  # draw large, then shrink, for smooth edges
W = S * SS
img = Image.new("RGBA", (W, W), (0, 0, 0, 0))
d = ImageDraw.Draw(img)

def sc(v):
    return int(v * SS)

# Rounded tile: sky over soil.
tile = Image.new("RGBA", (W, W), (0, 0, 0, 0))
td = ImageDraw.Draw(tile)
td.rounded_rectangle([0, 0, W - 1, W - 1], radius=sc(96), fill=(92, 150, 210, 255))
ground = sc(250)
for y in range(ground, W):
    t = (y - ground) / (W - ground)
    r = int(150 - 70 * t); g = int(86 - 46 * t); b = int(48 - 28 * t)
    td.line([(0, y), (W, y)], fill=(r, g, b, 255))
# Strata and pebbles.
for k, yy in enumerate([330, 395, 455]):
    td.arc([sc(-80), sc(yy - 20), sc(600), sc(yy + 40)], 180, 360, fill=(70, 38, 20, 255), width=sc(4))
for (x, y, r) in [(90, 360, 14), (400, 420, 18), (300, 470, 10), (150, 450, 9), (450, 330, 8)]:
    td.ellipse([sc(x - r), sc(y - r * 0.8), sc(x + r), sc(y + r * 0.8)], fill=(110, 102, 96, 255))
# A tunnel winding down to a chamber.
pts = [(256, 250), (256, 300), (230, 330), (200, 360), (200, 395)]
td.line([(sc(x), sc(y)) for x, y in pts], fill=(40, 22, 12, 255), width=sc(26), joint="curve")
td.ellipse([sc(150), sc(380), sc(290), sc(430)], fill=(40, 22, 12, 255))
for (x, y) in [(185, 405), (205, 410), (225, 404)]:
    td.ellipse([sc(x - 9), sc(y - 6), sc(x + 9), sc(y + 6)], fill=(245, 238, 215, 255))
# The mound.
td.pieslice([sc(130), sc(190), sc(382), sc(310)], 180, 360, fill=(120, 72, 40, 255))
mask = Image.new("L", (W, W), 0)
ImageDraw.Draw(mask).rounded_rectangle([0, 0, W - 1, W - 1], radius=sc(96), fill=255)
img.paste(tile, (0, 0), mask)

# The ant, standing on the mound, facing right.
ant = (20, 12, 9, 255)
cx, cy = 256, 168
def ell(x, y, rx, ry, rot=0):
    pts = []
    for i in range(48):
        a = 2 * math.pi * i / 48
        px, py = rx * math.cos(a), ry * math.sin(a)
        c, s = math.cos(rot), math.sin(rot)
        pts.append((sc(x + px * c - py * s), sc(y + px * s + py * c)))
    d.polygon(pts, fill=ant)
legs = [((236, 175), (205, 205), (190, 232)), ((252, 178), (250, 210), (238, 236)),
        ((266, 176), (292, 205), (312, 230))]
for a, b, c in legs:
    d.line([(sc(a[0]), sc(a[1])), (sc(b[0]), sc(b[1])), (sc(c[0]), sc(c[1]))], fill=ant, width=sc(7), joint="curve")
ell(cx - 58, cy + 2, 46, 32, -0.15)        # abdomen
ell(cx, cy - 2, 26, 15, 0.05)              # thorax
ell(cx + 48, cy - 14, 22, 19, 0.2)         # head
d.line([(sc(cx + 60), sc(cy - 30)), (sc(cx + 80), sc(cy - 70)), (sc(cx + 110), sc(cy - 82))], fill=ant, width=sc(5), joint="curve")
d.line([(sc(cx + 50), sc(cy - 32)), (sc(cx + 58), sc(cy - 78)), (sc(cx + 82), sc(cy - 100))], fill=ant, width=sc(5), joint="curve")
# A highlight on the abdomen.
hl = Image.new("RGBA", (W, W), (0, 0, 0, 0))
ImageDraw.Draw(hl).ellipse([sc(cx - 85), sc(cy - 22), sc(cx - 50), sc(cy - 6)], fill=(255, 255, 255, 70))
img = Image.alpha_composite(img, hl.filter(ImageFilter.GaussianBlur(sc(3))))

out = Path(__file__).resolve().parent.parent / "godot" / "icon.png"
img.resize((S, S), Image.LANCZOS).save(out)
print(out)
