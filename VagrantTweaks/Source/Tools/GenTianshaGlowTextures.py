"""Glow overlay for the unsheathed Tiansha Star's Blade (Arayashiki; LimbusGlowPatches, its own "Glowing blade"
toggle): a pale blue glow, the user's pick from the preview, made brighter (user's request), and since in-game
testing a white glow on the blade itself (the user: it "should be glowing white"; with only a light sheen the blade
still looked grey in hand).

Reads Limbus Relic Weapons' own LimbusWeapons/Weapons/TianshaStarBladeUnsheathed.png (512x512, read only) and picks
the blade by colour: its bright, nearly grey (silver) pixels, limited to the blade end of the diagonal so the
blue/white hilt and the guard are left out. The glow is mostly a soft blurred halo where the sword itself is
transparent, plus a white core on the blade that is a little stronger on its brighter parts, so the edge line still
shows. Written with the colour already multiplied by the strength, so it works as an additive glow
(the game draws it with the MoteGlow shader on top of the blade). Same canvas and size as the original.

Writes <out>/TianshaStarBladeUnsheathedGlow.png.
Usage: python -I GenTianshaGlowTextures.py <Textures/VagrantTweaks/Tiansha>
"""
import os
import sys
import numpy as np
from PIL import Image, ImageFilter

SRC = r"C:\Program Files (x86)\Steam\steamapps\workshop\content\294100\3793643834\Textures\LimbusWeapons\Weapons\TianshaStarBladeUnsheathed.png"
OUT = sys.argv[1]

GLOW = np.array([130, 180, 255], dtype=np.float32)  # pale blue (brighter than the preview's 90,150,255)
BLUR = 22          # halo blur in px on the 512 canvas
POWER = 1.7        # overall strength (the preview was 1.0)
INSIDE = 0.3       # halo kept on the sword's own non-blade pixels (hilt edge, outline)
WHITE = np.array([235, 242, 255], dtype=np.float32)  # the blade's own glow: near white
CORE = 0.55        # white core strength on the blade (final, not scaled by POWER)
CORE_LUM = 0.15    # extra core on the blade's brighter parts (keeps the edge line visible)

os.makedirs(OUT, exist_ok=True)
src = np.asarray(Image.open(SRC).convert("RGBA"), dtype=np.float32) / 255.0
r, g, b, a = src[..., 0], src[..., 1], src[..., 2], src[..., 3]
mx, mn = src[..., :3].max(-1), src[..., :3].min(-1)
y, x = np.mgrid[0:src.shape[0], 0:src.shape[1]]

# Blade: bright, unsaturated (silver), opaque, on the blade side of the diagonal (excludes the hilt and guard).
blade = ((mx > 0.5) & ((mx - mn) < 0.12) & (a > 0.5) & ((x - y) > -250)).astype(np.float32) * a

halo = np.asarray(Image.fromarray((blade * 255).astype(np.uint8), "L").filter(ImageFilter.GaussianBlur(BLUR)),
                  dtype=np.float32) / 255.0
halo = np.clip(halo / max(halo.max(), 1e-6), 0, 1)
lum = np.clip(((r + g + b) / 3 - 0.45) / 0.5, 0, 1) ** 1.5

halo_s = np.clip((halo * (1 - a) + halo * a * (1 - blade) * INSIDE) * POWER, 0, 1)
core_s = np.clip(blade * (CORE + lum * CORE_LUM), 0, 1)
out = np.zeros(src.shape, dtype=np.float32)
out[..., :3] = np.clip((GLOW / 255.0)[None, None, :] * halo_s[..., None]
                       + (WHITE / 255.0)[None, None, :] * core_s[..., None], 0, 1)
out[..., 3] = np.clip(halo_s + core_s, 0, 1)

Image.fromarray((out * 255 + 0.5).astype(np.uint8), "RGBA").save(os.path.join(OUT, "TianshaStarBladeUnsheathedGlow.png"))
print("blade pixels:", int((blade > 0).sum()))
