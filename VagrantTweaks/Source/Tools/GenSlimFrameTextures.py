# Builds the "slim frame" agrocell and gravship capacitor textures from Vanilla Gravship Expanded's originals:
# the light grey surround (112,114,122) is made transparent so the floor shows through, and the dark grey border
# (92,93,100) right inside it becomes the standard black outline.
# Usage: python GenSlimFrameTextures.py <VGE Textures/Things/Structures folder> <output folder>
import sys
from collections import deque
from PIL import Image

SRC, OUT = sys.argv[1], sys.argv[2]
FILES = {
    "Agrocell/Agrocell_east.png": "Agrocell_east.png",
    "Agrocell/Agrocell_north.png": "Agrocell_north.png",
    "Power/GravshipHighDensityBattery_east.png": "GravshipCapacitor_east.png",
    "Power/GravshipHighDensityBattery_north.png": "GravshipCapacitor_north.png",
}
SURROUND = (112, 114, 122)
BORDER = (92, 93, 100)
BORDER_WIDTH = 4  # the dark border is exactly 4 px inside the surround (its anti-aliased pixel counts as surround)


def near(c, ref, tol):
    return all(abs(a - b) <= tol for a, b in zip(c[:3], ref))


for src, dst in FILES.items():
    im = Image.open(f"{SRC}/{src}").convert("RGBA")
    w, h = im.size
    px = im.load()

    # 1) Surround: flood fill from the image edge through light grey (incl. its anti-aliased edge).
    outside = [[False] * h for _ in range(w)]
    q = deque()
    for x in range(w):
        q.extend([(x, 0), (x, h - 1)])
    for y in range(h):
        q.extend([(0, y), (w - 1, y)])
    while q:
        x, y = q.popleft()
        if not (0 <= x < w and 0 <= y < h) or outside[x][y] or not near(px[x, y], SURROUND, 8):
            continue
        outside[x][y] = True
        q.extend([(x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)])

    # 2) Border: dark grey pixels within BORDER_WIDTH of the surround.
    dist = [[99] * h for _ in range(w)]
    q = deque()
    for x in range(w):
        for y in range(h):
            if outside[x][y]:
                dist[x][y] = 0
                q.append((x, y))
    while q:
        x, y = q.popleft()
        d = dist[x][y] + 1
        if d > BORDER_WIDTH:
            continue
        for nx in (x - 1, x, x + 1):
            for ny in (y - 1, y, y + 1):
                if 0 <= nx < w and 0 <= ny < h and dist[nx][ny] > d:
                    dist[nx][ny] = d
                    q.append((nx, ny))

    for x in range(w):
        for y in range(h):
            if outside[x][y]:
                px[x, y] = (0, 0, 0, 0)
            elif dist[x][y] <= BORDER_WIDTH and near(px[x, y], BORDER, 6):
                px[x, y] = (0, 0, 0, 255)
    im.save(f"{OUT}/{dst}")
    print("wrote", dst)
