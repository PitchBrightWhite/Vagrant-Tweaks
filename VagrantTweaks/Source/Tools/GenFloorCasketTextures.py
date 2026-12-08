"""Textures for the floor cryptosleep casket (VT_FloorCryptosleepCasket, 1.7/Patches/FloorCryptosleepCasket.xml).

Style of [FANTA] Floor-Mounted Gravship Extender and Shield Generator (workshop 3815238738): the building's art
under blue-tinted glass inside a chamfered metal deck frame (black outline, light grey, blue stripe, grey, dark
bevel, black line, light glass edge) with a slotted handle plate on the bottom edge. The frame is about 40% of
FANTA's thickness, since the casket is only one cell wide. No bars (user's choice).

Base art: Vanilla Textures Expanded's ShipCryptosleepCasket_{south,north,east}.png (workshop 2016436324), which
replaces the vanilla casket in the user's game (vanilla's .dds.split textures can't be read with PIL). The casket
keeps its proportions and is scaled to cover the glass window; the overflow at the sides goes under the frame
(user's choice, over stretching it to fit). West is east mirrored by the game (Graphic_Multi).

Usage (from the repo root):
    python -I VagrantTweaks/Source/Tools/GenFloorCasketTextures.py "<VTE>/Textures/Things/Building/Ship"
Writes VagrantTweaks/Textures/VagrantTweaks/FloorCasket/FloorCryptosleepCasket_{south,north,east}.png.
"""
import os
import sys
from PIL import Image, ImageDraw

SRC = sys.argv[1]
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Textures", "VagrantTweaks", "FloorCasket")
CELL = 256

# Frame layers, outside in: (thickness px, colour). FANTA at 341 px/cell: 11 black, 26 light grey, 19 blue,
# 17 grey, 6 bevel, 6 black.
LAYERS = [
    (4, (12, 11, 12, 255)),      # black outline
    (10, (163, 161, 163, 255)),  # light grey
    (8, (42, 112, 158, 255)),    # blue stripe
    (7, (152, 150, 152, 255)),   # grey
    (3, (88, 86, 89, 255)),      # dark bevel
    (3, (17, 16, 18, 255)),      # black line
]
MARGIN = 6            # transparent edge, as FANTA's
CHAMFER = 30          # outer corner cut
GLASS_EDGE = (88, 136, 163, 255)
GLASS_BG = (38, 50, 60, 255)
TINT = (70, 128, 165, round(255 * 0.30))


def chamfer_poly(x0, y0, x1, y1, c):
    return [(x0 + c, y0), (x1 - c, y0), (x1, y0 + c), (x1, y1 - c), (x1 - c, y1), (x0 + c, y1), (x0, y1 - c), (x0, y0 + c)]


def glass(base, w, h, inset, c):
    """The casket covering the glass window (same proportions), tinted blue, clipped to the chamfered window."""
    gx0, gy0, gx1, gy1 = inset, inset, w - 1 - inset, h - 1 - inset
    gw, gh = gx1 - gx0 + 1, gy1 - gy0 + 1
    bg = Image.new("RGBA", (w, h), GLASS_BG)
    s = max(gw / base.width, gh / base.height)
    art = base.resize((round(base.width * s), round(base.height * s)), Image.LANCZOS)
    bg.alpha_composite(art, (gx0 + (gw - art.width) // 2, gy0 + (gh - art.height) // 2))
    bg.alpha_composite(Image.new("RGBA", (w, h), TINT))
    mask = Image.new("L", (w, h), 0)
    ImageDraw.Draw(mask).polygon(chamfer_poly(gx0, gy0, gx1, gy1, c), fill=255)
    win = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    win.paste(bg, (0, 0), mask)
    ImageDraw.Draw(win).line(chamfer_poly(gx0, gy0, gx1, gy1, c) + [(gx0 + c, gy0)], fill=GLASS_EDGE, width=4)
    return win


def plate(img, cx, cy, pw, ph):
    d = ImageDraw.Draw(img)
    x0, y0, x1, y1 = cx - pw // 2, cy - ph // 2, cx + pw // 2, cy + ph // 2
    d.rounded_rectangle([x0, y0 + 3, x1, y1 + 3], 4, fill=(70, 69, 71, 255))          # drop edge
    d.rounded_rectangle([x0, y0, x1, y1], 4, fill=(17, 16, 18, 255))
    d.rounded_rectangle([x0 + 2, y0 + 2, x1 - 2, y1 - 2], 3, fill=(146, 145, 147, 255))
    d.rounded_rectangle([x0 + 5, y0 + 5, x1 - 5, y1 - 5], 3, fill=(60, 59, 62, 255))
    d.rounded_rectangle([x0 + 7, y0 + 7, x1 - 7, y1 - 7], 3, fill=(120, 119, 121, 255))
    sx = pw // 6
    d.rounded_rectangle([x0 + sx, cy - 4, x1 - sx, cy + 4], 4, fill=(40, 39, 42, 255))
    d.rounded_rectangle([x0 + sx + 2, cy - 2, x1 - sx - 2, cy + 2], 2, fill=(150, 149, 151, 255))


def make(base, w, h):
    img = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    inset, c = MARGIN, CHAMFER
    for t, col in LAYERS:
        d.polygon(chamfer_poly(inset, inset, w - 1 - inset, h - 1 - inset, max(4, c)), fill=col)
        inset += t
        c -= t * 0.41  # keeps the 45-degree cut parallel
    img.alpha_composite(glass(base, w, h, inset, max(4, round(c))))
    plate(img, w // 2, h - 1 - MARGIN - 17, 110 if w < h else 140, 28)
    return img


os.makedirs(OUT, exist_ok=True)
for side, (w, h) in (("south", (CELL, 2 * CELL)), ("north", (CELL, 2 * CELL)), ("east", (2 * CELL, CELL))):
    base = Image.open(os.path.join(SRC, f"ShipCryptosleepCasket_{side}.png")).convert("RGBA")
    out = os.path.join(OUT, f"FloorCryptosleepCasket_{side}.png")
    make(base, w, h).save(out)
    print(os.path.normpath(out))
