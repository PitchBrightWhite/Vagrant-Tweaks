"""Glow overlays for the unsealed Laevateinn stages (LimbusGlowPatches, "Glowing blade"): first seal, second seal
and fully unsealed (the sealed blade has no glowing part).

Reads Limbus Relic Weapons' own LimbusWeapons/Weapons/<stage>.png (512x512, read only) and picks the blade by colour:
its red-orange pixels (red well above blue, green below red), so the dark grey hilt, the dark outline and the grey
casing of the first two stages are left out.
The overlay is a dark red core on the blade plus a soft blurred halo around it, stronger and wider the fewer seals are
left (user's request), written with the colour already
multiplied by the strength, so it works as an additive glow (the game draws it with the MoteGlow shader on top of the
blade). Same canvas and size as the original, so it lines up when drawn with the weapon's own drawSize.

Writes <out>/LaevateinnFirstGlow.png, LaevateinnSecondGlow.png and LaevateinnGlow.png.
Usage: python -I GenLaevateinnGlowTextures.py <Textures/VagrantTweaks/Laevateinn>
"""
import os
import sys
import numpy as np
from PIL import Image, ImageFilter

SRC_DIR = r"C:\Program Files (x86)\Steam\steamapps\workshop\content\294100\3793643834\Textures\LimbusWeapons\Weapons"
# stage: (strength, halo blur in px on the 512 canvas). Fewer seals left = stronger, wider glow.
STAGES = {
    "LaevateinnFirst": (0.45, 14),
    "LaevateinnSecond": (0.7, 20),
    "Laevateinn": (1.0, 28),
}
OUT = sys.argv[1]

GLOW = np.array([200, 30, 0], dtype=np.float32)     # dark red (user's request)
CORE = 0.6         # strength on the blade itself, at full stage strength
HALO = 1.0         # strength of the blurred halo at its peak, at full stage strength

os.makedirs(OUT, exist_ok=True)
for stage, (power, blur) in STAGES.items():
    src = np.asarray(Image.open(os.path.join(SRC_DIR, stage + ".png")).convert("RGBA"), dtype=np.float32) / 255.0
    r, g, b, a = src[..., 0], src[..., 1], src[..., 2], src[..., 3]

    # Blade: saturated red-orange, bright enough not to be the dark outline.
    blade = (r > 0.45) & (r - b > 0.25) & (g < r * 0.8) & (a > 0.5)
    mask = blade.astype(np.float32) * a

    core = mask
    halo_img = Image.fromarray((mask * 255).astype(np.uint8), "L").filter(ImageFilter.GaussianBlur(blur))
    halo = np.asarray(halo_img, dtype=np.float32) / 255.0
    halo = np.clip(halo / max(halo.max(), 1e-6), 0, 1)

    strength = np.clip((core * CORE + halo * HALO) * power, 0, 1)
    out = np.zeros(src.shape, dtype=np.float32)
    out[..., :3] = (GLOW / 255.0)[None, None, :] * strength[..., None]
    out[..., 3] = strength

    Image.fromarray((out * 255 + 0.5).astype(np.uint8), "RGBA").save(os.path.join(OUT, stage + "Glow.png"))
    print(stage, "blade pixels:", int(blade.sum()))
