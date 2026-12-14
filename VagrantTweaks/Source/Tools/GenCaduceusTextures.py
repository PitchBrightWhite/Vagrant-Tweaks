"""Textures for Caduceus (Vagrant Tweaks - Additions; 1.7/Patches/Caduceus.xml, Source/Caduceus/).

Source art: Source/Art/Caduceus/*.svg, the user's finished weapon art (copied from their CompleteWeapons folder,
2026-12-12): the nine forms and the vial. Each texture is the whole SVG canvas, as drawn, at 512 px per tile with
300 SVG units per tile (the user's 2.00x scale from the pose tool, so the vial is the same size on every form). The
poses in Source/Caduceus/CaduceusMath.cs are relative to these canvases: don't crop or pad them.

VialGround.png is the vial alone, the vial's ground graphic: Vial.svg rendered at 3x, cropped to its opaque pixels
plus a small margin, then centred on a square transparent canvas (user, 2026-12-12: the inventory icon came out
squished, since the game fits icons to the graphic's drawSize; square, it can't be). It is drawn 0.8 tiles wide on
the ground (the size Limbus Relic Weapons uses for its relic items; at the true 0.277 tiles it would be hard to see),
so drawSize (0.8, 0.8). Icon_Vial.png, its inventory icon (uiIconPath), is the cropped vial turned 50 degrees like
the forms' icons.
Resolution doubled on 2026-12-12 (user's request; was 256 px per tile): sizes in tiles are unchanged.

FuriosoIcon.png is Furioso replica's ability icon: VialGround turned 45 degrees (user's request), centred on a square
256x256 canvas so it isn't stretched.

Icon_<Form>.png are the forms' inventory and info card graphics (user, 2026-12-12: the long art was squeezed into a
thin strip): each form's art cropped to its opaque pixels, turned 50 degrees (user's angle) with the weapon's head up
and to the right (Rapier and Scythe have the head on the left of the canvas, so they turn 180 degrees further), and
fitted on a square 256x256 canvas. The forms' graphicData uses them at drawSize 1x1; the poses in hand
(CaduceusDraw) still use the full canvases.

Needs Inkscape (1.x) and Python with PIL.
Usage (from the repo root):
    python -I VagrantTweaks/Source/Tools/GenCaduceusTextures.py ["<path to inkscape.com>"]
Writes VagrantTweaks/Textures/VagrantTweaks/Caduceus/<Name>.png, VialGround.png, FuriosoIcon.png and
Icon_<Form>.png.
"""
import os
import re
import subprocess
import sys

from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
ART = os.path.join(HERE, "..", "Art", "Caduceus")
OUT = os.path.join(HERE, "..", "..", "Textures", "VagrantTweaks", "Caduceus")
INK = sys.argv[1] if len(sys.argv) > 1 else r"C:\Program Files\Inkscape\bin\inkscape.com"

NAMES = ["Hatchet", "Stiletto", "BastardSword", "Rapier", "Hammer", "Greatsword", "Lance", "Whip", "Scythe", "Vial"]
UNITS_PER_TILE = 300.0
PX_PER_TILE = 512
PAD = 24
GROUND_SCALE = 3
ICON_SIZE = 256
ICON_MARGIN = 0.06
ICON_ANGLE = 45
FORM_ICON_ANGLE = 50
HEAD_LEFT = {"Rapier", "Scythe"}
GROUND_WIDTH = 0.8


def view_box(svg):
    with open(svg, encoding="utf-8") as f:
        text = f.read()
    m = re.search(r'viewBox="\s*([-\d.eE]+)[\s,]+([-\d.eE]+)[\s,]+([-\d.eE]+)[\s,]+([-\d.eE]+)\s*"', text)
    if not m:
        sys.exit(f"{svg}: no viewBox")
    return float(m.group(3)), float(m.group(4))


def render(name, scale=1, out_name=None):
    svg = os.path.join(ART, name + ".svg")
    w, h = view_box(svg)
    pw = round(w / UNITS_PER_TILE * PX_PER_TILE * scale)
    ph = round(h / UNITS_PER_TILE * PX_PER_TILE * scale)
    png = os.path.join(OUT, (out_name or name) + ".png")
    subprocess.run([INK, svg, "--export-area-page", f"--export-width={pw}", f"--export-height={ph}",
                    "--export-type=png", f"--export-filename={png}"], check=True, capture_output=True)
    print(f"{out_name or name}.png {pw}x{ph}")
    return png


def main():
    os.makedirs(OUT, exist_ok=True)
    for name in NAMES:
        render(name)
    ground = render("Vial", GROUND_SCALE, "VialGround")
    img = Image.open(ground).convert("RGBA")
    box = img.getchannel("A").getbbox()
    if box is None:
        sys.exit("the vial render is empty")
    l, t, r, b = box
    box = (max(0, l - PAD), max(0, t - PAD), min(img.width, r + PAD), min(img.height, b + PAD))
    crop = img.crop(box)
    side = max(crop.width, crop.height)
    square = Image.new("RGBA", (side, side), (0, 0, 0, 0))
    square.alpha_composite(crop, ((side - crop.width) // 2, (side - crop.height) // 2))
    square.save(ground)
    print(f"VialGround.png {side}x{side} (vial {crop.width}x{crop.height}); drawSize ({GROUND_WIDTH:.3f}, {GROUND_WIDTH:.3f})")
    square_icon(crop, FORM_ICON_ANGLE).save(os.path.join(OUT, "Icon_Vial.png"))
    print(f"Icon_Vial.png {ICON_SIZE}x{ICON_SIZE}")

    square_icon(crop, ICON_ANGLE).save(os.path.join(OUT, "FuriosoIcon.png"))
    print(f"FuriosoIcon.png {ICON_SIZE}x{ICON_SIZE}")

    for name in NAMES[:-1]:
        art = Image.open(os.path.join(OUT, name + ".png")).convert("RGBA")
        art = art.crop(art.getchannel("A").getbbox())
        angle = FORM_ICON_ANGLE + (180 if name in HEAD_LEFT else 0)
        square_icon(art, angle).save(os.path.join(OUT, "Icon_" + name + ".png"))
        print(f"Icon_{name}.png {ICON_SIZE}x{ICON_SIZE}")


def square_icon(img, angle):
    """img turned angle degrees counter-clockwise, cropped, and fitted (with a margin) on a square canvas."""
    turned = img.rotate(angle, resample=Image.BICUBIC, expand=True)
    turned = turned.crop(turned.getchannel("A").getbbox())
    inner = round(ICON_SIZE * (1 - 2 * ICON_MARGIN))
    k = inner / max(turned.width, turned.height)
    turned = turned.resize((max(1, round(turned.width * k)), max(1, round(turned.height * k))), Image.LANCZOS)
    icon = Image.new("RGBA", (ICON_SIZE, ICON_SIZE), (0, 0, 0, 0))
    icon.alpha_composite(turned, ((ICON_SIZE - turned.width) // 2, (ICON_SIZE - turned.height) // 2))
    return icon


if __name__ == "__main__":
    main()
