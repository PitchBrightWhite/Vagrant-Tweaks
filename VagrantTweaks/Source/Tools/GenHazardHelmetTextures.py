"""Textures and colour masks for the retextured hazard warcasket helmet (Vanilla Factions Expanded - Pirates'
VFEP_WarcasketHelmet_Hazard; HazardHelmetPatches.cs swaps them in).

Source art: Source/Art/HazardHelmet/HazardHelmet_{south,east,north}.svg, the user's own design (front, side and back
views), touched up in the style of VFE Pirates' warcasket helmets. Each SVG is one 256x256 texture. West is east
mirrored by the game (Graphic_Multi). The south texture is also the helmet's item icon, as in VFE Pirates.

Colour masks follow VFE Pirates' helmets: the whole canvas red (takes the warcasket colour), black where a part keeps
its own colour. Black, by the user's choice: glass (eye lenses, the respirator's filter opening and its dots), the
side filters, the cheek guards (on the back: the band, i.e. the lower bulge, the bottom lip and the band's upper
corners), the rear bolts and the bottom collar (on the side: the feed tube under the respirator). Everything
else is red.
The mask is rendered from a copy of each SVG in which every visible fill and stroke is recoloured solid red or black
(fill:none and stroke:none kept), so its edges follow the shapes exactly. Soft-shadow overlays are hidden, since the
part under them decides. Parts are picked by element id: renaming or redrawing a part in Inkscape may need the lists
below updated (the script stops if an id is missing).

Needs Inkscape (1.x) and Python with numpy and PIL.
Usage (from the repo root):
    python -I VagrantTweaks/Source/Tools/GenHazardHelmetTextures.py ["<path to inkscape.exe>"]
Writes VagrantTweaks/Textures/VagrantTweaks/HazardHelmet/HazardHelmet_{south,east,north}.png and ..._{side}m.png.
"""
import os
import re
import subprocess
import sys
import tempfile

import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
ART = os.path.join(HERE, "..", "Art", "HazardHelmet")
OUT = os.path.join(HERE, "..", "..", "Textures", "VagrantTweaks", "HazardHelmet")
INK = sys.argv[1] if len(sys.argv) > 1 else r"C:\Program Files\Inkscape\bin\inkscape.exe"
NAME = "HazardHelmet"

# Parts that keep their own colour (black in the mask), by element id.
BLACK = {
    "south": {"path40", "path42",                                  # eye lenses
              "path47", "circle47", "circle48", "circle49",        # respirator filter opening and dots
              "path28", "path29",                                  # cheek guards
              "path43", "path44", "ellipse65-4", "ellipse84",      # side filters
              "path45", "line44", "line45", "line46"},             # collar and its ribs
    "east": {"path66",                                             # eye lens
             "path63",                                             # cheek guard
             "ellipse64", "ellipse65", "ellipse86",                # side filter
             "path56",                                             # feed tube (the collar)
             "ellipse62", "ellipse85", "path86"},                  # rear bolt
    "north": {"path75", "path76",                                  # band: lower bulge, bottom lip
              "ellipse80", "ellipse81", "ellipse87",               # left bolt
              "ellipse88", "ellipse89", "path89"},                 # right bolt
}
# Soft-shadow overlays, left out of the mask (the part under them decides).
HIDE = {"south": set(), "east": set(), "north": {"path74", "path79"}}
# Back: the band's upper corners are part of the head shape (path73), so a black box covers the head below the
# crown line, right after it (the bulge, spine and bolts drawn later cover it again).
EXTRA_AFTER = {"north": ("path73", '<rect x="500" y="117.402" width="170" height="90" style="fill:#000000" '
                                   'clip-path="url(#vtBackClipHead)"/>')}


def prop(tag, name):
    m = re.search(r'style="(?:[^"]*?;)?\s*%s\s*:\s*([^;"]+)' % name, tag)
    if m:
        return m.group(1).strip()
    m = re.search(r'\s%s="([^"]*)"' % name, tag)
    return m.group(1).strip() if m else None


def mask_svg(src, side):
    """The SVG with every visible fill/stroke solid red, or black for the parts in BLACK."""
    cut = src.index("</defs>")
    head, body = src[:cut], src[cut:]
    seen = set()
    black, hide = BLACK[side], HIDE[side]
    extra = EXTRA_AFTER.get(side)

    def recolour(m):
        tag = m.group(0)
        idm = re.search(r'\sid="([^"]+)"', tag)
        i = idm.group(1) if idm else None
        if i in hide:
            seen.add(i)
            add = "display:none"
        else:
            c = "#000000" if i in black else "#ff0000"
            if i in black:
                seen.add(i)
            parts = ["opacity:1"]
            if (prop(tag, "fill") or "black") != "none":
                parts += [f"fill:{c}", "fill-opacity:1"]
            if (prop(tag, "stroke") or "none") != "none":
                parts += [f"stroke:{c}", "stroke-opacity:1"]
            add = ";".join(parts)
        if 'style="' in tag:
            tag = re.sub(r'style="([^"]*)"', lambda s: f'style="{s.group(1).rstrip(";")};{add}"', tag, 1)
        else:
            tag = re.sub(r"\s*(/?)>$", lambda s: f' style="{add}" {s.group(1)}>', tag)
        if extra and i == extra[0]:
            seen.add(i)
            tag += extra[1]
        return tag

    body = re.sub(r"<(path|ellipse|circle|line|rect)\b[^>]*?>", recolour, body, flags=re.S)
    missing = (black | hide | ({extra[0]} if extra else set())) - seen
    if missing:
        raise SystemExit(f"{side}: element ids not found in the SVG: " + ", ".join(sorted(missing)))
    return head + body


def render(svg, png, bg=None):
    cmd = [INK, svg, "--export-area-page", "--export-width=256", "--export-height=256",
           "--export-type=png", f"--export-filename={png}"]
    if bg:
        cmd += [f"--export-background={bg}", "--export-background-opacity=1"]
    subprocess.run(cmd, check=True, capture_output=True)


os.makedirs(OUT, exist_ok=True)
with tempfile.TemporaryDirectory() as tmp:
    for side in ("south", "east", "north"):
        svg = os.path.join(ART, f"{NAME}_{side}.svg")
        render(svg, os.path.join(OUT, f"{NAME}_{side}.png"))
        msvg = os.path.join(tmp, f"mask_{side}.svg")
        open(msvg, "w", encoding="utf-8").write(mask_svg(open(svg, encoding="utf-8").read(), side))
        mpng = os.path.join(tmp, f"mask_{side}.png")
        render(msvg, mpng, "#ff0000")
        mask = np.zeros((256, 256, 4), np.uint8)
        mask[..., 0] = np.asarray(Image.open(mpng).convert("RGB"))[..., 0]
        mask[..., 3] = 255
        Image.fromarray(mask, "RGBA").save(os.path.join(OUT, f"{NAME}_{side}m.png"))
        print(f"{side}: texture and mask written")
