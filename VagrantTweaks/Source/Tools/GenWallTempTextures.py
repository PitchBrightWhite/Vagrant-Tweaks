"""Builds the textures of the over-the-wall industrial cooler and the wall-mounted industrial heater (Vagrant Tweaks -
Additions) from Vanilla Temperature Expanded's one-cell wall-mounted cooler and heater (workshop 3202046258,
Textures/Things/Building/).

  python -I GenWallTempTextures.py <VTE Textures/Things/Building folder> <VagrantTweaks/Textures/VagrantTweaks/WallTemp>

Both buildings are two cells wide, so every texture is the one-cell texture made twice as long along the wall
(256x128 for north/south, 128x256 for east/west), keeping VTE's trapezoid outline that makes it sit on the wall:

- OverWallIndustrialCooler/OverWallIndustrialCooler_<north|south|east> and _MenuIcon, from WallMountedCooler: the
  part with the arrows is kept as is and repeated one cell further along, so there is one pair of arrows per cell
  (like VTE's industrial cooler). The gap between the two copies is filled with the clean panel next to the arrows,
  tiled at the grille's period so the grille stays even. West is east mirrored by the game, as for VTE's cooler.
  Before that, the blue chevron gets the bar VTE's industrial cooler draws on its flat side (IndustrialCooler_<side>,
  north for the icon): the bar is copied from there, at the same gap from the chevron, centred on it and resized
  across to the chevron's width.
- WallMountedIndustrialHeater/WallMountedIndustrialHeater_<north|south|west> and _MenuIcon, from
  WallMountedHeater's WallMountedHeaterM_* (the textures VTE draws) and WallMountedHeater_MenuIcon: the middle of the
  heater (inside the slanted ends) is stretched to the new length, so the glowing bars keep their gradient. East is
  west mirrored by the game, as for VTE's heater.
"""
import os
import sys

from PIL import Image

COOLER = ("WallMountedCooler", "WallMountedCooler", "OverWallIndustrialCooler")
INDUSTRIAL_COOLER = ("IndustrialCooler", "IndustrialCooler")
HEATER = ("WallMountedHeater", "WallMountedHeaterM", "WallMountedIndustrialHeater")


def is_arrow(p):
    """Red or blue arrow pixel (the cooler's panel is neutral grey)."""
    r, g, b, a = p
    return a > 40 and (r - max(g, b) > 50 or b - max(r, g) > 35)


def is_blue(p):
    r, g, b, a = p
    return a > 40 and b - max(r, g) > 35


def blue_groups(img, flow, limit=128):
    """Blue shapes in the first cell, split along the flow axis (1: rows, 0: columns) where a line has no blue:
    [start, end, cross_min, cross_max] each, in order."""
    w, h = img.size
    n, m = (h, min(w, limit)) if flow == 1 else (w, min(h, limit))
    out, cur = [], None
    for i in range(n):
        hit = [j for j in range(m) if is_blue(img.getpixel((j, i) if flow == 1 else (i, j)))]
        if hit:
            if cur is None:
                cur = [i, i, min(hit), max(hit)]
            else:
                cur[1], cur[2], cur[3] = i, min(cur[2], min(hit)), max(cur[3], max(hit))
        elif cur:
            out.append(cur)
            cur = None
    if cur:
        out.append(cur)
    return out


def add_chevron_bar(img, industrial, flow):
    """Draws the industrial cooler's bar on the flat side of img's blue chevron. flow is the axis the chevron and its
    bar are stacked on (1: rows, for north/south; 0: columns, for east)."""
    groups = blue_groups(industrial, flow)
    if len(groups) != 2:
        raise SystemExit("industrial cooler: expected a blue chevron and a bar, found %d shapes" % len(groups))
    bar, tri = sorted(groups, key=lambda g: g[1] - g[0])
    mine = blue_groups(img, flow)
    if len(mine) != 1:
        raise SystemExit("wall-mounted cooler: expected one blue chevron, found %d shapes" % len(mine))
    own = mine[0]
    thick = bar[1] - bar[0]
    if bar[0] < tri[0]:  # bar before the chevron along the flow axis
        start = own[0] - (tri[0] - bar[1]) - thick
    else:
        start = own[1] + (bar[0] - tri[1])
    # Across: as much wider than the chevron as VTE's bar is, centred on it the same way.
    width = (own[3] - own[2]) + (bar[3] - bar[2]) - (tri[3] - tri[2]) + 1
    centre = (own[2] + own[3]) / 2 + ((bar[2] + bar[3]) - (tri[2] + tri[3])) / 2
    cross0 = round(centre - (width - 1) / 2)
    m = 2  # margin for the bar's faint anti-aliased edge
    box = (bar[2] - m, bar[0] - m, bar[3] + 1 + m, bar[1] + 1 + m) if flow == 1 else \
        (bar[0] - m, bar[2] - m, bar[1] + 1 + m, bar[3] + 1 + m)
    tpl = industrial.crop(box)
    # Keep only the bar (bluish pixels); the panel and the white band around it stay ours.
    tpl.putdata([p if p[2] - p[0] >= 4 else (0, 0, 0, 0) for p in tpl.getdata()])
    size = (width + 2 * m, tpl.size[1]) if flow == 1 else (tpl.size[0], width + 2 * m)
    if size != tpl.size:
        tpl = tpl.resize(size, Image.LANCZOS)
    img.alpha_composite(tpl, (cross0 - m, start - m) if flow == 1 else (start - m, cross0 - m))
    return img


def lines(img, axis):
    """Columns (axis 0) or rows (axis 1) of the image as images 1 pixel thick."""
    w, h = img.size
    n = w if axis == 0 else h
    return [img.crop((i, 0, i + 1, h)) if axis == 0 else img.crop((0, i, w, i + 1)) for i in range(n)]


def line_diff(a, b):
    pa, pb = list(a.getdata()), list(b.getdata())
    return sum(abs(x - y) for p, q in zip(pa, pb) for x, y in zip(p, q)) / len(pa)


def paste_lines(parts, img, axis):
    w, h = img.size
    n = len(parts)
    out = Image.new("RGBA", (n, h) if axis == 0 else (w, n), (0, 0, 0, 0))
    for i, part in enumerate(parts):
        out.paste(part, (i, 0) if axis == 0 else (0, i))
    return out


def repeat_arrows(img, axis):
    """Twice as long along the axis: one cell of clean panel (tiled) is inserted right after the arrows, then the
    arrow area alone (not the frame or side vents around it) is copied one cell further on."""
    size = img.size[axis]
    ls = lines(img, axis)
    hits = [i for i, l in enumerate(ls) if any(is_arrow(p) for p in l.getdata())]
    if not hits:
        raise SystemExit("no arrows found")
    a = max(hits) + 3  # first clean line after the arrows
    b = min(hits) - 2  # first line of the arrow area
    # Grille period: the shift with the smallest difference over the clean panel after the arrows.
    period = min(range(1, 9), key=lambda p: (sum(line_diff(ls[a + i], ls[a + i + p]) for i in range(p)) / p, p))
    tile = ls[a:a + period]
    out = paste_lines(ls[:a] + [tile[i % period] for i in range(size)] + ls[a:], img, axis)
    # Across the axis, the arrow area spans the arrows plus a small margin (the panel there matches the filler).
    across = [j for i in hits for j, p in enumerate(ls[i].getdata()) if is_arrow(p)]
    c0, c1 = min(across) - 3, max(across) + 4
    box = (b, c0, a, c1) if axis == 0 else (c0, b, c1, a)
    out.paste(img.crop(box), (b + size, c0) if axis == 0 else (c0, b + size))
    return out, (min(hits), max(hits), period)


def stretch_middle(img, axis, lo, hi):
    """Twice as long along the axis: the lines [lo, hi) are resampled to fill the extra cell, the ends are kept."""
    w, h = img.size
    size = img.size[axis]
    if axis == 0:
        mid = img.crop((lo, 0, hi, h)).resize((hi - lo + size, h), Image.LANCZOS)
        out = Image.new("RGBA", (2 * size, h), (0, 0, 0, 0))
        out.paste(img.crop((0, 0, lo, h)), (0, 0))
        out.paste(mid, (lo, 0))
        out.paste(img.crop((hi, 0, size, h)), (hi + size, 0))
    else:
        mid = img.crop((0, lo, w, hi)).resize((w, hi - lo + size), Image.LANCZOS)
        out = Image.new("RGBA", (w, 2 * size), (0, 0, 0, 0))
        out.paste(img.crop((0, 0, w, lo)), (0, 0))
        out.paste(mid, (0, lo))
        out.paste(img.crop((0, hi, w, size)), (0, hi + size))
    return out


def load(src, folder, name):
    return Image.open(os.path.join(src, folder, name + ".png")).convert("RGBA")


def save(img, dst, folder, name):
    os.makedirs(os.path.join(dst, folder), exist_ok=True)
    path = os.path.join(dst, folder, name + ".png")
    img.save(path)
    print(path, img.size)


def main(src, dst):
    folder, base, out = COOLER
    ind_folder, ind_base = INDUSTRIAL_COOLER
    for side, axis in (("north", 0), ("south", 0), ("east", 1)):
        one = add_chevron_bar(load(src, folder, base + "_" + side), load(src, ind_folder, ind_base + "_" + side), 1 - axis)
        img, info = repeat_arrows(one, axis)
        print("cooler", side, "arrows", info[:2], "period", info[2])
        save(img, dst, out, out + "_" + side)
    one = add_chevron_bar(load(src, folder, base + "_MenuIcon"), load(src, ind_folder, ind_base + "_north"), 1)
    img, info = repeat_arrows(one, 0)
    save(img, dst, out, out + "_MenuIcon")

    folder, base, out = HEATER
    # The slanted ends lie outside 40..88 on the long axis of every heater texture.
    for side, axis in (("north", 0), ("south", 0), ("west", 1)):
        lo, hi = (40, 88) if axis == 0 else (24, 70)
        save(stretch_middle(load(src, folder, base + "_" + side), axis, lo, hi), dst, out, out + "_" + side)
    save(stretch_middle(load(src, folder, "WallMountedHeater_MenuIcon"), 0, 40, 88), dst, out, out + "_MenuIcon")


if __name__ == "__main__":
    if len(sys.argv) != 3:
        raise SystemExit(__doc__)
    main(sys.argv[1], sys.argv[2])
