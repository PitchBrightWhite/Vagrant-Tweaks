"""Textures for the 1x2 nutrient paste grinder (VT_NutrientPasteGrinderCompact, Patches/PasteGrinder1x2.xml).

Built from slices of Vanilla Nutrient Paste Expanded's own NutrientPasteGrinder.png (3x3, 384x384, 128 px per cell):
- the outer steel frame is a full-scale 9-slice, so the outline matches other buildings; along the long axis the
  margins are as deep as the original's plating around its window (44 px at the sides of the 2-wide view; 40 at the
  top and 64 at the bottom of the rotated one), so those ends are the original's own plating;
- the green-rimmed window is a 45% 9-slice, cleared outside the rounded rim so the body's plating shows behind it;
- the spiked rollers come from a 50% copy and are lengthened by repeating one stud period, not stretched;
- the feed and output pipes are pasted as a shading layer (the original divided by the pipe-free plating), so they
  take on the body's own gradient.

Writes <out>/NutrientPasteGrinder1x2_north.png and _south.png (2 wide) and _east.png (1 wide, 2 tall); the game
mirrors east for west. Usage: python -I GenPasteGrinderTextures.py <Textures/VagrantTweaks/PasteGrinder>
"""
import sys
from collections import deque
import numpy as np
from PIL import Image

SRC = r"C:\Program Files (x86)\Steam\steamapps\workshop\content\294100\2920385763\Textures\Things\Building\NutrientPasteGrinder.png"
OUT = sys.argv[1]
CELL = 128
S = 0.5

orig = Image.open(SRC).convert("RGBA")
src = orig.copy()
# paint the pipes out: bottom pipes x 105..185 (y 270..384) <- columns 200..280; top pipes x 225..305 (y 0..48) <- 120..200
src.paste(orig.crop((200, 270, 280, 384)), (105, 270))
src.paste(orig.crop((120, 0, 200, 48)), (225, 0))


def tile(img, w, h):
    """Repeat img to fill w x h."""
    out = Image.new("RGBA", (w, h))
    for y in range(0, h, img.height):
        for x in range(0, w, img.width):
            out.paste(img, (x, y))
    return out


def nine(img, box, b, size):
    """9-slice img's box (l,t,r,b) with borders b=(l,t,r,b) into size; edges and middle are tiled."""
    L, T, R, B = box
    bl, bt, br, bb = b
    W, H = size
    out = Image.new("RGBA", size, (0, 0, 0, 0))
    mw, mh = W - bl - br, H - bt - bb
    xs = [(L, L + bl, 0, bl), (L + bl, R - br, bl, mw), (R - br, R, W - br, br)]
    ys = [(T, T + bt, 0, bt), (T + bt, B - bb, bt, mh), (B - bb, B, H - bb, bb)]
    for (sx0, sx1, dx, dw) in xs:
        for (sy0, sy1, dy, dh) in ys:
            if dw <= 0 or dh <= 0:
                continue
            piece = img.crop((sx0, sy0, sx1, sy1))
            if piece.size != (dw, dh):
                # middle/edges: take a crop of the needed size if the source is big enough, else tile it
                if piece.width >= dw and piece.height >= dh:
                    ox, oy = (piece.width - dw) // 2, (piece.height - dh) // 2
                    piece = piece.crop((ox, oy, ox + dw, oy + dh))
                else:
                    piece = tile(piece, dw, dh)
            out.alpha_composite(piece, (dx, dy))
    return out


STEEL = (144, 144, 144)
RIM = (126, 137, 107)
RIM_SHADOW = (62, 67, 53)


def clear_outside_rim(win):
    """Make the plating that the window's 9-slice corners carried transparent, so the body's own plating shows
    behind the rounded rim. Flood-fills neutral (grey) pixels from the window's border; the rim encloses the
    interior, so the flood can't get inside. Pixels on the rim's edge get alpha from how green they are."""
    a = np.array(win).astype(int)
    h, w = a.shape[:2]
    r, g, b = a[..., 0], a[..., 1], a[..., 2]
    neutral = (abs(r - g) < 8) & (abs(g - b) < 8) & (g > 90)
    seen = np.zeros((h, w), bool)
    q = deque()
    for x in range(w):
        for y in (0, h - 1):
            if neutral[y, x] and not seen[y, x]:
                seen[y, x] = True; q.append((y, x))
    for y in range(h):
        for x in (0, w - 1):
            if neutral[y, x] and not seen[y, x]:
                seen[y, x] = True; q.append((y, x))
    while q:
        y, x = q.popleft()
        for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            ny, nx = y + dy, x + dx
            if 0 <= ny < h and 0 <= nx < w and not seen[ny, nx] and neutral[ny, nx]:
                seen[ny, nx] = True; q.append((ny, nx))
    a[seen, 3] = 0
    # anti-aliased edge: neighbours of the cleared area that are a steel/rim (or steel/shadow) mix
    edge = np.zeros_like(seen)
    edge[1:, :] |= seen[:-1, :]; edge[:-1, :] |= seen[1:, :]; edge[:, 1:] |= seen[:, :-1]; edge[:, :-1] |= seen[:, 1:]
    edge &= ~seen
    for y, x in zip(*np.nonzero(edge)):
        ref = RIM if a[y, x, 1] > 95 else RIM_SHADOW
        sat_ref = ref[1] - ref[2]
        sat = max(0, a[y, x, 1] - a[y, x, 2])
        alpha = min(1.0, sat / sat_ref)
        if alpha < 0.999:
            a[y, x, :3] = ref
            a[y, x, 3] = round(255 * alpha)
    return Image.fromarray(a.clip(0, 255).astype(np.uint8), "RGBA")


def shading_layer(box, size):
    """A greeble (the pipes) as a shading layer: the original divided by the pipe-free plating under it, so it
    takes on the target's own gradient. Where the pipes stick out past the plating (above the outline, or over
    the outline itself) the original pixels are kept as an overlay instead. Returns (ratio HxWx3, overlay RGBA),
    resized to size."""
    o = np.array(orig.crop(box)).astype(float)
    c = np.array(src.crop(box)).astype(float)
    lum_c = c[..., :3].mean(axis=2)
    over_mask = ((c[..., 3] < 128) | (lum_c < 40)) & (o[..., 3] > 0)
    ratio = np.ones(o.shape[:2] + (3,))
    plate = ~over_mask & (o[..., 3] > 0) & (c[..., 3] >= 128)
    ratio[plate] = (o[..., :3][plate] / np.maximum(c[..., :3][plate], 1)).clip(0, 2)
    overlay = np.zeros_like(o)
    overlay[over_mask] = o[over_mask]
    rs = np.stack([np.array(Image.fromarray(ratio[..., i].astype(np.float32), "F").resize(size, Image.BILINEAR))
                   for i in range(3)], axis=2)
    ov = Image.fromarray(overlay.astype(np.uint8), "RGBA").resize(size, Image.LANCZOS)
    return rs, ov


def apply_shading(img, layer, pos):
    ratio, overlay = layer
    a = np.array(img).astype(float)
    x, y = pos
    h, w = ratio.shape[:2]
    a[y:y + h, x:x + w, :3] *= ratio
    out = Image.fromarray(a.clip(0, 255).astype(np.uint8), "RGBA")
    out.alpha_composite(overlay, (x, y))
    return out


def scaled(box):
    """Crop box (in original px) from the 50% copy."""
    return small.crop(tuple(round(v * S) for v in box))


small = src.resize((round(384 * S), round(384 * S)), Image.LANCZOS)
SR = 0.45
rim = src.resize((round(384 * SR), round(384 * SR)), Image.LANCZOS)

# Roller 1 in the original: x 74..124; top cap y 96..142, one stud period 142..188, bottom cap 188..262.
ROLLER_X = (72, 126)
roller_top = scaled((ROLLER_X[0], 96, ROLLER_X[1], 142))
roller_mid = scaled((ROLLER_X[0], 142, ROLLER_X[1], 188))
roller_bot = scaled((ROLLER_X[0], 188, ROLLER_X[1], 262))


def roller(length):
    """A vertical roller of the given length (px), lengthened by repeating the stud period."""
    w = roller_top.width
    out = Image.new("RGBA", (w, length), (0, 0, 0, 0))
    mid = length - roller_top.height - roller_bot.height
    out.alpha_composite(roller_top, (0, 0))
    y = roller_top.height
    while mid > 0:
        piece = roller_mid if mid >= roller_mid.height else roller_mid.crop((0, 0, w, mid))
        out.alpha_composite(piece, (0, y))
        y += piece.height
        mid -= piece.height
    out.alpha_composite(roller_bot, (0, length - roller_bot.height))
    return out


# Paste bed between rollers (olive, with the neighbours' side studs): original x 124..136, one stud period.
bed = scaled((124, 142, 137, 188))
# Back wall gradient at the top of the window interior: original x 66..340, y 68..110 (one column, tiled).
back = scaled((150, 66, 151, 110))


def window(w, h, vertical):
    """The green-rimmed window, w x h, with two rollers along its long axis."""
    # window in original: (44,38)-(340,292); rim+shadow borders l 30, t 34, r 30, b 34.
    win = nine(rim, tuple(round(v * SR) for v in (44, 38, 340, 292)),
               tuple(round(v * SR) for v in (30, 34, 30, 34)), (w, h))
    il, it, ir, ib = (round(v * SR) for v in (30, 34, 30, 34))
    iw, ih = w - il - ir, h - it - ib
    inner = Image.new("RGBA", (iw, ih))
    if vertical:
        inner.alpha_composite(tile(bed, iw, ih), (0, 0))
        inner.alpha_composite(tile(back, iw, back.height).resize((iw, back.height)), (0, 0))
        length = ih - round(6 * S)
        r = roller(length)
        gap = (iw - 2 * r.width) // 3
        for i in range(2):
            inner.alpha_composite(r, (gap + i * (r.width + gap), ih - length))
    else:
        # rollers lie along x: build them vertical, then rotate; the back wall stays along the top.
        bed_h = bed.rotate(90, expand=True)
        inner.alpha_composite(tile(bed_h, iw, ih), (0, 0))
        backstrip = back.resize((1, back.height // 2))
        inner.alpha_composite(tile(backstrip, iw, backstrip.height), (0, 0))
        length = iw - round(8 * S)
        r = roller(length).rotate(90, expand=True)
        top = max(0, (ih - 2 * r.height - 2) // 2)
        gap = 1
        for i in range(2):
            inner.alpha_composite(r, ((iw - length) // 2, top + i * (r.height + gap)))
    win.alpha_composite(inner, (il, it))
    return clear_outside_rim(win)


def building(cw, ch):
    W, H = cw * CELL, ch * CELL
    vertical = ch > cw
    # Window margins (left, top, right, bottom). Along the long axis they are as deep as the original's plating
    # around its window (44 px at the sides; 40 at the top and 64 at the bottom for the pipes), so the opening is
    # shorter and more of the riveted plating shows.
    ml, mt, mr, mb = (20, 40, 20, 64) if vertical else (44, 20, 44, 20)
    # Frame: full-scale 9-slice of the (pipe-free) texture with those margins as borders, so the exposed ends are
    # the original's own plating, outline and corners. The middle is under the window.
    out = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    bl, bt, br, bb = (30, 40, 30, 64) if vertical else (44, 30, 44, 30)
    out.alpha_composite(nine(src, (0, 0, 384, 384), (bl, bt, br, bb), (W, H)))
    # the 9-slice middle is the original's window; under ours it must be plain plating (it shows at the rim corners)
    out.paste(Image.new("RGBA", (W - bl - br, H - bt - bb), STEEL + (255,)), (bl, bt))
    win = window(W - ml - mr, H - mt - mb, vertical)
    pw = round(80 * S)
    # three output pipes, from under the window down to the bottom outline (left end), as in the original;
    # their tops tuck under the rim. Stretched only along their length.
    y0 = H - mb  # the window's bottom edge (its rim shadow); the pipes come out from under it
    run = H - y0
    src_rows = round(run / S) if not vertical else 80  # rotated: the whole pipe run, stretched to fit
    out = apply_shading(out, shading_layer((105, 292, 185, 292 + src_rows), (pw, run)), (ml + (10 if vertical else 16), y0))
    out.alpha_composite(win, (ml, mt))
    # three feed pipes on the top edge near the right end, as in the original: the caps above the outline at
    # scale, the shaft stretched down to the rim
    tw = round(78 * S)
    tx = W - mr - tw - (6 if vertical else 14)
    cap_h = round(14 * S)
    out = apply_shading(out, shading_layer((226, 0, 304, 14), (tw, cap_h)), (tx, 0))
    out = apply_shading(out, shading_layer((226, 14, 304, 38), (tw, mt + 4 - cap_h)), (tx, cap_h))
    out.alpha_composite(win.crop((0, 0, win.width, 6)), (ml, mt))  # keep the rim's top edge over the pipe ends
    return out


horiz = building(2, 1)
vert = building(1, 2)
horiz.save(OUT + "/NutrientPasteGrinder1x2_north.png")
horiz.save(OUT + "/NutrientPasteGrinder1x2_south.png")
vert.save(OUT + "/NutrientPasteGrinder1x2_east.png")
print("ok", horiz.size, vert.size)
