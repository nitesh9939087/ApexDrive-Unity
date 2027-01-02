"""Draws the map of the open world that the player sees (small one in the corner, large one to tap on).   python3 map.py OUT.png [size=2048]
North is up. The picture shows 2200 by 2200 metres round the middle; the game knows this number (RoamMap.Wide). Needs the program in dump/ (see see.py)."""
import os, subprocess, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter
HERE = os.path.dirname(os.path.abspath(__file__)); OPEN = os.environ.get('OPEN', HERE + '/../../Assets/ApexDrive/World/open.bytes'); HALF = 1100
def main(out, size=2048):
    n = 1024; tmp = f'/tmp/openmap{os.getpid()}'; subprocess.run(['dotnet', '/tmp/openw/dump.dll', OPEN, 'map', tmp, str(n), str(HALF)], check=True); raw = np.fromfile(tmp, dtype=[('y', '<f4'), ('c', 'u1'), ('w', 'u1'), ('t', 'u1'), ('_', 'u1')]).reshape(n, n)[::-1]; text = open(tmp + '.txt').read().split('\n'); os.remove(tmp); os.remove(tmp + '.txt')
    y = raw['y'].astype(float); sea = (y < -1.6) & ~(raw['w'] > 0); tones = np.array([[74, 98, 62], [116, 94, 66], [92, 68, 46], [196, 174, 126], [122, 118, 112], [130, 124, 112], [92, 96, 102], [70, 90, 54]], float); col = tones[np.minimum(raw['c'], 7)]
    k = (raw['t'] / 255.)[..., None]; col = col * (1 - .55 * k) + np.array([38, 66, 42.]) * .55 * k; gx = np.gradient(y, axis=1) / (2 * HALF / n); gy = np.gradient(y, axis=0) / (2 * HALF / n); light = np.clip(1 + (gx * -.75 + gy * .75) * 1.5, .45, 1.6); rise = np.clip(y / 160, 0, 1)[..., None]; col = col * (1 + .35 * rise) * light[..., None] * .82
    deep = np.clip((-1.6 - y) / 7, 0, 1)[..., None]; water = np.array([40, 98, 124.]) * (1 - deep) + np.array([16, 44, 70.]) * deep; wet = (sea | (raw['w'] > 0))[..., None]; soft = np.asarray(Image.fromarray((wet[..., 0] * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(.8))) / 255.; col = col * (1 - soft[..., None]) + water * soft[..., None]
    S = size * 2; im = Image.fromarray(np.clip(col, 0, 255).astype(np.uint8)).resize((S, S), Image.BICUBIC); d = ImageDraw.Draw(im); q = S / (2 * HALF); P = lambda x, z: ((x + HALF) * q, (HALF - z) * q)
    roads, pads, houses, pits, river = [], [], [], [], []; i = 0
    while i < len(text):
        w = text[i].split(); i += 1
        if not w: continue
        if w[0] == 'road': m = int(w[5]); roads.append((w[1], w[2], w[3] == '1', float(w[4]), [tuple(float(v) for v in text[i + j].split()) for j in range(m)])); i += m
        elif w[0] == 'pad': pads.append((w[1], *map(float, w[2:])))
        elif w[0] == 'house': houses.append(tuple(map(float, w[1:])))
        elif w[0] == 'pit': pits.append(tuple(map(float, w[1:])))
        elif w[0] == 'river': river.append(tuple(map(float, w[1:])))
    for a, b in zip(river, river[1:]): d.line([P(a[0], a[1]), P(b[0], b[1])], fill=(44, 108, 134), width=max(6, int((a[2] + b[2]) * q)), joint='curve')
    def box(x, z, way, a, b, fill, edge=None):
        c, s = np.cos(way), np.sin(way); f = np.array([s, c]); r = np.array([c, -s]); o = np.array([x, z]); d.polygon([P(*(o + r * u * a + f * v * b)) for u, v in ((-1, -1), (1, -1), (1, 1), (-1, 1))], fill=fill, outline=edge)
    for x, z, a, b, turn in pits: box(x, z, turn, a, b, (70, 48, 32))
    for name, x, z, a, b in pads: box(x, z, 0, a + 2, b + 2, (150, 156, 164) if name != 'summit' else (150, 134, 108)); box(x, z, 0, a, b, (66, 71, 80) if name != 'summit' else (124, 106, 82))
    def line(pts, wide, fill, closed):
        # A strip of quads between both edges: smooth however many points there are.
        p = np.array([(a[0], a[1]) for a in pts]); p = np.vstack([p, p[:2]]) if closed else p; h = np.gradient(p, axis=0); h /= np.linalg.norm(h, axis=1, keepdims=True) + 1e-9; r = np.stack([h[:, 1], -h[:, 0]], 1) * max(wide / 2, 1.2 / q); a, b = p + r, p - r
        for j in range(0, len(p) - 1, 3): k = min(j + 4, len(p)); d.polygon([P(*v) for v in a[j:k]] + [P(*v) for v in b[j:k][::-1]], fill=fill)
        if not closed: u = max(wide / 2, 1.2 / q) * q; [d.ellipse([c[0] - u, c[1] - u, c[0] + u, c[1] + u], fill=fill) for c in (P(*p[0]), P(*p[-1]))]
    order = {'Trail': 0, 'Gravel': 1, 'Street': 2, 'Highway': 3}
    for name, kind, closed, half, pts in sorted(roads, key=lambda r: order[r[1]]):
        if kind in ('Trail', 'Gravel'): line(pts, half * 2 + 5, (44, 34, 26), closed); line(pts, half * 2 + 1, (214, 178, 122) if kind == 'Trail' else (196, 188, 172), closed)
    for name, kind, closed, half, pts in sorted(roads, key=lambda r: order[r[1]]):
        if kind == 'Street': line(pts, half * 2 + 10, (24, 27, 33), closed)
    for name, kind, closed, half, pts in roads:
        if kind == 'Street': line(pts, half * 2 + 4, (226, 230, 236), closed)
    for name, kind, closed, half, pts in roads:
        if kind == 'Highway': line(pts, half * 2 + 13, (24, 27, 33), closed); line(pts, half * 2 + 6, (255, 200, 48), closed); line(pts, 1.6, (120, 86, 8), closed)
    # The tunnel: the road goes on under the hill, dashed.
    for name, kind, closed, half, pts in roads:
        ins = [j for j, a in enumerate(pts) if abs(a[4]) < 151]
        for j in ins:
            if (j // 5) % 2 == 0 and j + 1 < len(pts): d.line([P(pts[j][0], pts[j][1]), P(pts[j + 1][0], pts[j + 1][1])], fill=(74, 60, 40), width=int((half * 2 + 6) * q))
    for name, x, z, a, b in pads:
        if name == 'runway':
            for u in np.arange(-a + 30, a - 20, 26): box(x + u, z, 0, 7, .9, (235, 238, 242))
        if name == 'drift':
            for u in (.30, .52, .74): r = min(a, b) * u * q; c = P(x, z); d.ellipse([c[0] - r, c[1] - r, c[0] + r, c[1] + r], outline=(255, 120, 60), width=int(2.2 * q))
    for x, z, way, wide, dep, kind in houses: box(x + 3, z - 3, way, wide / 2, dep / 2, (18, 22, 28)); box(x, z, way, wide / 2, dep / 2, (198, 206, 216), (90, 98, 110))
    im = im.resize((size, size), Image.LANCZOS).filter(ImageFilter.UnsharpMask(1.2, 60, 0)); im.save(out, quality=93) if out.endswith('.jpg') else im.save(out)
if __name__ == '__main__': main(sys.argv[1], int(sys.argv[2]) if len(sys.argv) > 2 else 2048)
