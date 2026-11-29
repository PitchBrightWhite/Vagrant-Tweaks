"""Builds the mirrored compact bench textures from Vanilla Gravship Expanded - Chapter 1's own ones.

  python -I GenCompactMirrorTextures.py <VGE Textures/Things/Structures/Production> <VagrantTweaks/Textures/VagrantTweaks/CompactMirrored>

The mirrored benches (1.7/Patches/CompactBenchMirrors.xml) have their work spot in front of the other half of the
bench, so the art is mirrored along the bench's length. Every view is flipped left-right only, never top-bottom:
the art is drawn in RimWorld's top-down perspective (front faces at the bottom), so a top-bottom flip turns
flasks, the smithy's oven and the like upside down.
- north/south: the same view flipped left-right.
- east/west (the bench upright on screen): the work spot moves to the other end, and VGE's art for the opposite
  side already has its parts in that order, with the front on the wrong side. So the mirrored east view is VGE's
  west view flipped left-right, and the mirrored west view is VGE's east view flipped left-right.
"""
import os
import sys

from PIL import Image

NAMES = [
    "GravshipCookingStove",
    "GravshipDrugLab",
    "GravshipMachiningBench",
    "GravshipSmithy",
    "GravshipTailoringBench",
    "GravshipBiofuelRefinery",
]

# Mirrored side -> VGE side it is made from (always flipped left-right).
SOURCES = {"north": "north", "south": "south", "east": "west", "west": "east"}


def main(src, dst):
    os.makedirs(dst, exist_ok=True)
    for name in NAMES:
        for side, source in SOURCES.items():
            with Image.open(os.path.join(src, f"{name}_{source}.png")) as im:
                im.load()
                im.transpose(Image.Transpose.FLIP_LEFT_RIGHT).save(os.path.join(dst, f"{name}_{side}.png"))
            print(f"{name}_{side}.png <- {name}_{source}.png")


if __name__ == "__main__":
    if len(sys.argv) != 3:
        sys.exit(__doc__)
    main(sys.argv[1], sys.argv[2])
