"""Builds the Bioticor's textures from Alpha Mechs' geneticor (github.com/juanosarg/AlphaMechs, main branch,
Textures/Things/Pawn/Mechanoid/AM_Geneticor/).

  python -I GenBioticorTextures.py <folder with the geneticor PNGs> <VagrantTweaks/Textures/VagrantTweaks/Bioticor>

The source folder holds AM_Geneticor_Clean_<side>.png, AM_Geneticor_<side>.png and
AllegianceOverlays/AM_Geneticor_Overlay_<side>.png for side in east/north/south.

- Bioticor_<side>: the clean (newly made) geneticor, its light grey shell (about 160-232) lifted to the white of
  vanilla colony mechs (shell 255, shading about 200, matched against Vanilla Textures Expanded's paramedic, the
  same art style). Only neutral grey pixels change; the dark parts (below 140) and outlines stay as they are.
- BioticorAncient_<side>: the geneticor's grimy "ancient" look (mechs over 100 years old), copied unchanged.
- AllegianceOverlays/Bioticor_<side>: the allegiance mask (where the faction colour is painted), clipped to the light
  shell plates: the geneticor's mask also covered dark parts (the shoulder bulbs on the back, the pipes on the front's
  groin armour). It fades out over shell brightness 130-170 of the recoloured body (shell >= ~175, dark parts <= ~120),
  so edges stay soft. The ancient texture has the same shapes, so it uses the same mask.
"""
import os
import shutil
import sys

from PIL import Image

# Tone curve for neutral greys: (input, output) anchors, linear in between.
ANCHORS = [(0, 0), (140, 140), (160, 188), (170, 200), (190, 225), (210, 245), (225, 255), (255, 255)]

# Allegiance mask: full on recoloured shell brighter than 170, none below 130.
MASK_FADE_FROM = 130
MASK_FADE_WIDTH = 40


def curve(v):
    for (x0, y0), (x1, y1) in zip(ANCHORS, ANCHORS[1:]):
        if v <= x1:
            return round(y0 + (y1 - y0) * (v - x0) / (x1 - x0))
    return 255


def main(src, dst):
    lut = [curve(v) for v in range(256)]
    os.makedirs(os.path.join(dst, 'AllegianceOverlays'), exist_ok=True)
    for side in ('east', 'north', 'south'):
        im = Image.open(os.path.join(src, f'AM_Geneticor_Clean_{side}.png')).convert('RGBA')
        im.putdata([(lut[r], lut[g], lut[b], a) if max(r, g, b) - min(r, g, b) <= 8 else (r, g, b, a)
                    for r, g, b, a in im.getdata()])
        im.save(os.path.join(dst, f'Bioticor_{side}.png'), optimize=True)
        shutil.copyfile(os.path.join(src, f'AM_Geneticor_{side}.png'), os.path.join(dst, f'BioticorAncient_{side}.png'))
        mask = Image.open(os.path.join(src, 'AllegianceOverlays', f'AM_Geneticor_Overlay_{side}.png')).convert('RGBA')
        clipped = []
        for (r, g, b, a), (mr, mg, mb, ma) in zip(im.getdata(), mask.getdata()):
            f = min(1.0, max(0.0, ((max(r, g, b) if a > 0 else 0) - MASK_FADE_FROM) / MASK_FADE_WIDTH))
            clipped.append((round(mr * f), round(mg * f), round(mb * f), ma))
        mask.putdata(clipped)
        mask.save(os.path.join(dst, 'AllegianceOverlays', f'Bioticor_{side}.png'), optimize=True)
    print('wrote', dst)


if __name__ == '__main__':
    main(sys.argv[1], sys.argv[2])
