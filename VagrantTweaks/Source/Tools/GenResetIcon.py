# Draws Textures/VagrantTweaks/UI/ResetField.png: a white counter-clockwise arrow (reset) on transparent background.
# Supersampled 4x then downscaled for smooth edges. Usage: python GenResetIcon.py <output.png>
import math, sys
from PIL import Image, ImageDraw
S = 4; N = 64 * S
img = Image.new("RGBA", (N, N), (0, 0, 0, 0))
d = ImageDraw.Draw(img)
c = N / 2; r = N * 0.30; w = int(N * 0.11)
# Arc from 60 deg to 330 deg (PIL angles are clockwise from +x), leaving a gap at the top-right for the arrowhead.
d.arc([c - r, c - r, c + r, c + r], start=-30, end=240, fill=(255, 255, 255, 255), width=w)
# Drawn clockwise, then mirrored at the end so the final icon turns counter-clockwise.
a = math.radians(-30)
tip_base = (c + r * math.cos(a), c + r * math.sin(a))
t = (math.sin(a), -math.cos(a))       # tangent pointing counter-clockwise on screen
n = (math.cos(a), math.sin(a))        # outward normal
L = N * 0.17; H = N * 0.15
tip = (tip_base[0] + t[0] * L, tip_base[1] + t[1] * L)
p1 = (tip_base[0] + n[0] * H, tip_base[1] + n[1] * H)
p2 = (tip_base[0] - n[0] * H, tip_base[1] - n[1] * H)
d.polygon([tip, p1, p2], fill=(255, 255, 255, 255))
img.transpose(Image.FLIP_LEFT_RIGHT).resize((64, 64), Image.LANCZOS).save(sys.argv[1])  # mirrored: counter-clockwise
