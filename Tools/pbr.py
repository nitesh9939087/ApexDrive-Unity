"""Surfaces with real relief, for physically based light (Shaders/Apex.hlsl, ApexGlint and ApexShine). Worked out, but for the asphalt: photos/ holds a photographed one of Poly Haven (CC0).

    pip install numpy pillow scipy opencv-python-headless
    python3 pbr.py [asphalt] [wide] [ground] [side]        writes to Assets/ApexDrive/Textures

asphalt_grain.png    1024 x 1024 for 3.2 m, Poly Haven's asphalt_02: lean of the stones to the right and ahead, how bright they are (hollows are dark), and in alpha how rough (0.85 to 1, never a shine)
asphalt_streaks.png  the same seen at speed
asphalt_wide.png     16 m x 160 m: paving with seams, repairs, cracks and tar; rubber of the tyres; low and high places
ground.jpg           its grass is painted here, blade by blade, the other seven tiles stay as they are; lawn.jpg is the same grass
ground_n.jpg         for the eight tiles of ground.jpg: lean to the right and up, how open a spot is to the sky
trackside_n.png      for trackside.jpg: lean to the right and up, roughness, and in alpha how much it is bare metal
"""
import os, sys
import cv2, numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter
from scipy.spatial import cKDTree
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '../Assets/ApexDrive/Textures')
smooth = lambda a, b, x: (lambda t: t * t * (3 - 2 * t))(np.clip((x - a) / (b - a), 0, 1))
def save(name, *c): Image.fromarray(np.clip(np.stack(c, -1) * 255 + .5, 0, 255).astype(np.uint8)).save(f'{OUT}/{name}.png', optimize=True); print(name, c[0].shape, os.path.getsize(f'{OUT}/{name}.png') // 1024, 'KB')
def noise(rng, h, w, fy, fx=None, steps=5, fall=.5):
    """Clouds without a seam, about 0 +- 1. fy, fx: how often the biggest ones fit in."""
    fx = fx or fy; o = np.zeros((h, w)); y, x = np.meshgrid(np.arange(h) / h, np.arange(w) / w, indexing='ij'); a = 1.
    for i in range(steps):
        gy, gx = min(fy << i, h), min(fx << i, w); g = np.pad(rng.standard_normal((gy, gx)), 3, mode='wrap').astype(np.float32); o += a * cv2.remap(g, (x * gx + 3).astype(np.float32), (y * gy + 3).astype(np.float32), cv2.INTER_CUBIC); a *= fall
    return o / o.std()
def slopes(h, metres):
    """Lean of a relief (in metres) without a seam."""
    k = h.shape[0] / metres; return (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * k / 2, (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * k / 2
def cells(rng, n, seeds):
    """Nearest and second nearest of many points on a square without a seam."""
    p = rng.random((seeds, 2)); t = cKDTree(p, boxsize=1); q = (np.stack(np.meshgrid(np.arange(n), np.arange(n), indexing='ij'), -1).reshape(-1, 2) + .5) / n; d, i = t.query(q, k=2); return d[:, 0].reshape(n, n), d[:, 1].reshape(n, n), i[:, 0].reshape(n, n)

def asphalt():
    """The stones are those of "Asphalt 02" of Poly Haven (CC0, polyhaven.com/a/asphalt_02), its 1K pictures: colour, roughness, height. Its cracks would come back
    every three metres, so they are covered with pieces from its clean middle; cracks are in asphalt_wide.png, where they do not repeat."""
    n, metres = 1024, 3.2; read = lambda f: np.asarray(Image.open(f'{os.path.dirname(os.path.abspath(__file__))}/photos/asphalt_02_{f}').convert('RGB'), float).mean(2) / 255
    def even(a): return a - gaussian_filter(a, 60, mode='wrap')                                                 # no clouds: they are in asphalt_wide.png too
    def clean(a):
        """A seamless square out of the columns 200 to 530, that have no cracks: four strips next to each other, each moved up by another way, with soft seams."""
        out, much = np.zeros((n, n)), np.zeros((n, n)); wide_, soft = 330, 50; edge = np.clip(np.minimum(np.arange(wide_), np.arange(wide_)[::-1]) / soft, 0, 1); edge = edge * edge * (3 - 2 * edge) + 1e-4
        for k, up in enumerate((0, 377, 691, 190)): piece = np.roll(a[:, 200:530], up, 0); piece = piece[:, ::-1] if k % 2 else piece; x = (np.arange(wide_) + k * 256 + 11) % n; out[:, x] += piece * edge ** 2; much[:, x] += edge ** 2
        return out / much
    colour, rough, high = clean(even(read('diff_1k.jpg'))), clean(even(read('rough_1k.jpg'))), clean(even(read('disp_1k.png'))); tone = .5 + colour * 1.55
    # How rough: its map, pressed into what fresh matt asphalt has. Stones a little smoother, bitumen between them like chalk.
    dull = np.clip(.62 + rough * 1.5, 0, 1); x, y = slopes(gaussian_filter(high, .7, mode='wrap') * .004 + gaussian_filter(colour, .7, mode='wrap') * .003, metres)
    k = .34 / np.sqrt((x * x + y * y).mean() / 2) * .5; x, y = np.clip(.5 + x * k * .5, 0, 1), np.clip(.5 + y * k * .5, 0, 1); save('asphalt_grain', x, 1 - y, tone[::1], dull)
    # At speed the stones run together to lines. The lean is what is left across them.
    f = np.fft.rfft(tone, axis=0); m = int(n * .55 / metres); box = np.zeros(n); box[:m] = 1. / m; box = np.roll(box, -m // 2); s = np.fft.irfft(f * np.fft.rfft(box)[:, None], n, axis=0); s = (s - s.mean()) * 2.6; lx = np.roll(s, -1, 1) - np.roll(s, 1, 1)
    shrink = lambda a: np.asarray(Image.fromarray(a.astype(np.float32)).resize((n, 256), Image.BOX)); s -= gaussian_filter(s, (0, 40), mode='wrap'); save('asphalt_streaks', shrink(.5 + lx * .5), shrink(.5 + 0 * s), shrink(.5 + s), shrink(np.repeat(dull.mean(0)[None], n, 0)))

def wide():
    rng = np.random.default_rng(23); h, w = 4096, 1024; mx, my = 16. / w, 160. / h; X, Y = np.meshgrid((np.arange(w) + .5) * mx, (np.arange(h) + .5) * my); wrap = lambda a, b: (a + b / 2) % b - b / 2
    # Clouds of light and dark at three sizes, lightly drawn out along the road as the paver went.
    tone = .5 + .032 * noise(rng, h, w, 14, 3, 5) + .028 * noise(rng, h, w, 80, 24, 5, .6) + .028 * noise(rng, h, w, 40, 96, 4, .7)
    # Lanes of the paver, each a little different, with a joint between them; every now and then a cross joint.
    lanes = [0, 3.9, 8.05, 12.1, 16]; wob = .03 * noise(rng, h, 1, 12, 1, 4)
    for j in range(4):
        cuts = np.sort(rng.random(3)) * 160
        for a, b in zip(cuts, np.append(cuts[1:], cuts[0] + 160)): inside = (X + wob > lanes[j]) & (X + wob <= lanes[j + 1]) & ((Y - a) % 160 < b - a); tone += inside * rng.normal(0, .035)
        for c in cuts: line = np.exp(-(wrap(Y - c, 160) / .035) ** 2) * ((X > lanes[j]) & (X <= lanes[j + 1])); tone -= .13 * line
    joint = np.zeros_like(tone); part = smooth(-.6, .6, noise(rng, h, 1, 9, 1, 3))
    for x in lanes[:4]: joint = np.maximum(joint, np.exp(-(wrap(X + wob - x, 16) / .016) ** 2) * (.35 + .65 * part))
    tone -= .17 * joint
    # Repairs: newer, darker, cut straight, with tar along their rim.
    tar = np.zeros_like(tone)
    for _ in range(11):
        a, b = rng.uniform(.6, 2.6), rng.choice([rng.uniform(1.2, 4), rng.uniform(5, 13)]); cx, cy = rng.uniform(1.5, 14.5), rng.uniform(0, 160); dx, dy = np.abs(X - cx) - a / 2, np.abs(wrap(Y - cy, 160)) - b / 2; out = np.maximum(dx, dy); rag = .012 * noise(rng, h, w, 200, 60, 2)
        body = smooth(.012, -.012, out + rag); deep = rng.uniform(.07, .14); tone -= body * deep; tar = np.maximum(tar, np.exp(-((out + rag) / .022) ** 2) * (deep * 5 - .25) * smooth(-1.2, .6, noise(rng, h, w, 60, 8, 2)))
    # Cracks that were filled with tar, wandering along and across, and thin open ones.
    def crack(x, y, way, length, wide_, deep, into):
        step, pts = .06, []; bend = 0.
        for _ in range(int(length / step)): bend = bend * .93 + rng.normal(0, .1); way += bend * .12; x += np.sin(way) * step; y += np.cos(way) * step; pts.append((x, y))
        for x, y in pts:
            if not .2 < x < 15.8: continue
            r = max(4 * wide_, .06); ix, iy = np.arange(int((x - r) / mx), int((x + r) / mx) + 2), np.arange(int((y - r) / my) - 1, int((y + r) / my) + 2); ix = ix[(ix >= 0) & (ix < w)]; gx, gy = (ix + .5) * mx - x, (iy + .5) * my - y; into[np.ix_(iy % h, ix)] = np.maximum(into[np.ix_(iy % h, ix)], deep * np.exp(-(gx[None] / wide_) ** 2) * np.exp(-(np.maximum(0, np.abs(gy[:, None]) - my * .5) / max(wide_, my * .6)) ** 2))
    thin = np.zeros_like(tone)
    for _ in range(13): crack(rng.uniform(1, 15), rng.uniform(0, 160), rng.choice([0, 0, np.pi / 2]) + rng.normal(0, .3), rng.uniform(3, 14), rng.uniform(.016, .026), rng.uniform(.5, 1), tar)
    for _ in range(46): crack(rng.uniform(1, 15), rng.uniform(0, 160), rng.uniform(0, 6.28), rng.uniform(1, 5), .011, rng.uniform(.3, .8), thin)
    tone -= .15 * thin * (1 - tar); tone = np.clip(tone, .22, 1); tone = tone * (1 - tar) + .08 * tar
    # Rubber: many fine lines, and the skid marks of hard braking above one half.
    lines = np.zeros((1, w)); fine = noise(rng, h, w, 5, 90, 3, .7) * .5 + noise(rng, h, w, 3, 34, 2) * .6; rub = np.clip(.2 + .085 * fine + .05 * noise(rng, h, w, 6, 8, 3), 0, .47)
    torn = np.clip(.66 + .34 * noise(rng, h, w, 7, 170, 2), .15, 1)
    for _ in range(64):
        x, y, l, wide_, bend, dark = rng.uniform(3.2, 12.8), rng.uniform(0, 160), rng.uniform(7, 40), rng.uniform(.09, .15), rng.normal(0, .0007), rng.uniform(.12, .85) ** 1.4
        for off in ((0, 1.62) if rng.random() < .8 else (0,)):
            t = (Y - y) % 160; near = t < l; on = smooth(0, l * .5, t) * smooth(l, l * .7, t); c = x + off - .8 + bend * t * t + .05 * np.sin(t * .35 + x); edge = smooth(wide_ + .03, wide_ - .05, np.abs(X - c)) * (.8 + .2 * smooth(.02, .06, np.abs(X - c))); q = on * edge * dark * torn; rub = np.where(near, np.maximum(rub, np.minimum(1, (.5 + .5 * q) * smooth(.0, .06, q))), rub)
    low = noise(rng, h, w, 26, 4, 5, .5); low = .5 + .5 * np.tanh(low * .95); save('asphalt_wide', tone, rub, low)

def picture(name): return np.asarray(Image.open(f'{OUT}/{name}').convert('RGB'), float) / 255
light = lambda a: a @ np.array([.3, .59, .11])
blur = lambda a, s: gaussian_filter(a, s, mode='wrap')
def relief(l, fine, broad, deep):
    """Height from how bright a photograph is: dark is low. Big differences of colour do not count."""
    return (blur(l, fine) - blur(l, broad)) / deep
def tufts(rng, c, high, many, hues, long_, wide, where=None, up0=0., lean=1.):
    """Blades of grass on c (linear light, drawn twice as large as it is needed). hues: colour and how often. where: how dense, 0 to 1."""
    big = c.shape[0]; lay = noise(rng, 64, 64, 3, steps=2); tone = noise(rng, 64, 64, 5, steps=4); hue = np.array([h for h, _ in hues]); often = np.cumsum([o for _, o in hues]); often = often / often[-1]
    at = rng.random((many, 2)) * big; roll, pick, size, turn, bright = rng.random(many), rng.random(many), rng.uniform(*long_, many), rng.normal(0, .9, many), rng.uniform(.82, 1.18, many); t = np.arange(4) / 3
    for k in range(many):
        x, y = at[k]; i, j = int(y / big * 64) % 64, int(x / big * 64) % 64
        if where is not None and roll[k] > where[int(y), int(x)]: continue
        up = up0 + (1 - up0) * k / many; way = lay[i, j] * lean + turn[k]; l = size[k]; bend = roll[k] - .5; a = way + bend * t; p = np.stack([x + np.cos(a) * l * t, y + np.sin(a) * l * t], -1); col = hue[np.searchsorted(often, pick[k])] * ((.42 + .70 * up) * bright[k] * (1 + .16 * tone[i, j]))
        for ox in (0, -big) if p[:, 0].max() > big - 4 else (0, big) if p[:, 0].min() < 4 else (0,):
            for oy in (0, -big) if p[:, 1].max() > big - 4 else (0, big) if p[:, 1].min() < 4 else (0,):
                q = np.round((p + (ox, oy)) * 8).astype(np.int32).reshape(-1, 1, 2); w = wide if k % 3 else wide + 1; cv2.polylines(c, [q], False, col.tolist(), w, cv2.LINE_AA, 3); cv2.polylines(high, [q], False, float(.25 + .75 * up), w, cv2.LINE_AA, 3)
def dot(c, high, x, y, r, s, turn, col, h):
    """A small round thing without a seam at the edges of the picture: its shadow, itself, its light side."""
    big = c.shape[0]
    for ox in (0, -big) if x > big - 40 else (0, big) if x < 40 else (0,):
        for oy in (0, -big) if y > big - 40 else (0, big) if y < 40 else (0,):
            at = lambda dx, dy: (int((x + ox + dx) * 8), int((y + oy + dy) * 8)); size = lambda f: (max(4, int(r * f * 8)), max(4, int(r * s * f * 8)))
            cv2.ellipse(c, at(r * .22, r * .3), size(1.12), turn, 0, 360, (col * .28).tolist(), -1, cv2.LINE_AA, 3)
            cv2.ellipse(c, at(0, 0), size(1), turn, 0, 360, col.tolist(), -1, cv2.LINE_AA, 3); cv2.ellipse(c, at(-r * .18, -r * .2), size(.6), turn, 0, 360, (col * 1.22).tolist(), -1, cv2.LINE_AA, 3); cv2.ellipse(high, at(0, 0), size(1), turn, 0, 360, h, -1, cv2.LINE_AA, 3); cv2.ellipse(high, at(-r * .1, -r * .1), size(.55), turn, 0, 360, h * 1.25, -1, cv2.LINE_AA, 3)
GREENS = [(np.array(c), o) for c, o in (((.092, .128, .034), 5), ((.066, .094, .028), 5), ((.120, .138, .040), 3), ((.235, .205, .098), .8))]
def earth(rng, big):
    """Brown soil with small stones: linear light, height."""
    a, d, f = noise(rng, big, big, 5, steps=6), noise(rng, big, big, 24, steps=5, fall=.65), noise(rng, big, big, 160, steps=3, fall=.8); v = np.clip(.5 + .16 * a + .16 * d + .10 * f, 0, 1)[..., None]
    c = (np.array([.062, .044, .027]) * (1 - v) + np.array([.225, .172, .112]) * v).astype(np.float32); high = (.28 + .10 * d + .07 * f).astype(np.float32); x = rng.random((5200, 2)) * big; r = 1.6 + 8.5 * rng.random(5200) ** 5
    for k in np.argsort(r): g = rng.uniform(.6, 1.3); dot(c, high, *x[k], r[k], rng.uniform(.6, .95), rng.uniform(0, 180), np.array([.205, .185, .158]) * g + rng.normal(0, .008, 3), .62)
    return c, high
def halved(c, high): return cv2.resize(c, None, fx=.5, fy=.5, interpolation=cv2.INTER_AREA), cv2.resize(high, None, fx=.5, fy=.5, interpolation=cv2.INTER_AREA)
def grass(n=1024):
    """A square of cut grass seen from above: blades of three ages over dark earth."""
    rng = np.random.default_rng(3); c = np.zeros((2 * n, 2 * n, 3), np.float32); c[:] = (.030, .034, .014); high = np.zeros((2 * n, 2 * n), np.float32); tufts(rng, c, high, 62000, GREENS, (20, 52), 3); return halved(c, high)
def soil(n=1024): rng = np.random.default_rng(8); c, high = earth(rng, 2 * n); w = np.clip(noise(rng, 2 * n, 2 * n, 5, steps=3) * .35 - .25, 0, .5); tufts(rng, c, high, 15000, GREENS, (12, 34), 2, w, .5); return halved(c, high)
def verge(n=1024):
    """What grows by itself next to a road: tufts, weeds with round leaves, straw, and the earth between them."""
    rng = np.random.default_rng(11); c, high = earth(rng, 2 * n); w = np.clip(.72 + .42 * noise(rng, 2 * n, 2 * n, 6, steps=4), 0, 1); tufts(rng, c, high, 42000, GREENS, (18, 60), 3, w, 0, .6); x = rng.random((60, 2)) * 2 * n
    for q in x:
        for _ in range(26): a, r = rng.uniform(0, 6.28), rng.uniform(0, 34); dot(c, high, *((q + [np.cos(a) * r, np.sin(a) * r]) % (2 * n)), rng.uniform(3.4, 6), .8, rng.uniform(0, 180), np.array([.070, .118, .036]) * rng.uniform(.8, 1.35), .9)
    tufts(rng, c, high, 14000, GREENS, (24, 70), 2, w * .9, .8, .6); return halved(c, high)
def ground():
    """ground.jpg: 1024 x 1024 each. Paving, slabs, concrete, sand, grass, rock, scrub, tarmac, soil with gravel, wild grass."""
    a = picture('ground.jpg'); n = 1024; old = a.shape[1]; a = a.reshape(-1, old, old, 3)[:8]; dress = lambda c: np.where(c <= .0031308, c * 12.92, 1.055 * np.power(np.maximum(c, 1e-6), 1 / 2.4) - .055); big = lambda q: np.clip(cv2.resize(np.pad(q, ((8, 8), (8, 8), (0, 0)), mode='wrap').astype(np.float32), None, fx=n / old, fy=n / old, interpolation=cv2.INTER_CUBIC)[8 * n // old:-8 * n // old, 8 * n // old:-8 * n // old], 0, 1) if old < n else q
    from concurrent.futures import ProcessPoolExecutor
    with ProcessPoolExecutor(3) as pool: made = dict(zip((4, 8, 9), pool.map(call, ('grass', 'soil', 'verge'))))
    a = [dress(np.clip(made[i][0], 0, 1)) if i in made else big(a[i]) for i in range(10)]; pic = lambda q, f: Image.fromarray(np.clip(q * 255 + .5, 0, 255).astype(np.uint8)).save(f'{OUT}/{f}.jpg', quality=90, subsampling=0); pic(np.concatenate(a), 'ground'); pic(cv2.resize(a[4].astype(np.float32), (512, 512), interpolation=cv2.INTER_AREA), 'lawn')
    out = []; strong = [1.1, 1.0, .8, 1.5, 1.3, 1.5, 1.6, .7, 1.4, 1.35]
    for i in range(10):
        l = light(a[i]) if i not in made else made[i][1] * .5; h = relief(l, 1.2, 48, .30) if i in (5, 6) else relief(l, .9, 18, .30) + .5 * relief(l, 5, 60, .3); x, y = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) / 2, (np.roll(h, -1, 0) - np.roll(h, 1, 0)) / 2; k = strong[i] * .30 / max(1e-4, np.sqrt((x * x + y * y).mean())) * .62
        hollow = np.clip(1 + 1.5 * np.minimum(0, relief(l, 2, 28, .3)) - .5 * np.maximum(0, .4 - l), .25, 1); out.append(np.stack([.5 + np.clip(x * k, -1, 1) * .5, .5 - np.clip(y * k, -1, 1) * .5, hollow], -1))
    Image.fromarray(np.clip(np.concatenate(out) * 255 + .5, 0, 255).astype(np.uint8)).save(f'{OUT}/ground_n.jpg', quality=88, subsampling=0); print('ground, ground_n')
def call(name): return globals()[name]()
def blades(w=1024, h=128):
    """A row of grass that goes on without an end: red how much light a blade gets, alpha where there is one. Drawn four times as large."""
    from PIL import ImageDraw
    rng = np.random.default_rng(12); k = 4; light = Image.new('L', (w * k, h * k), 110); mask = Image.new('L', (w * k, h * k), 0); a, b = ImageDraw.Draw(light), ImageDraw.Draw(mask)
    for i in np.argsort(rng.random(330)):
        x = rng.integers(22) * w / 22 + rng.normal(0, 13); tall = h * rng.uniform(.25, .98); lean = rng.normal(0, .42) * tall; wide = rng.uniform(2.6, 4.8); t = np.linspace(0, 1, 7); shade = rng.uniform(.72, 1.05)
        mx = x + lean * t ** 2; my = h - tall * t; half = wide * (1 - t ** 1.6) * .5 + .15
        for j in range(6):
            q = np.array([[mx[j] - half[j], my[j]], [mx[j] + half[j], my[j]], [mx[j + 1] + half[j + 1], my[j + 1]], [mx[j + 1] - half[j + 1], my[j + 1]]]); up = (h - my[j]) / h; c = int(255 * np.clip((.30 + .66 * up ** .8) * shade, 0, 1))
            for off in (-w, 0, w): p = [tuple(v) for v in (q + [off, 0]) * k]; a.polygon(p, fill=c); b.polygon(p, fill=255)
    small = lambda m: np.asarray(m.resize((w, h), Image.BOX), float) / 255
    r, m = small(light), small(mask); save('blades', r, r, r, m)

def side():
    a = picture('trackside.jpg'); n = 2048; l = light(a); x, y, rough, metal = np.zeros((n, n)), np.zeros((n, n)), np.full((n, n), .6), np.zeros((n, n)); lean = lambda h: ((np.roll(h, -1, 1) - np.roll(h, 1, 1)) / 2, -(np.roll(h, -1, 0) - np.roll(h, 1, 0)) / 2)
    def row(a_, b_): return slice(a_, b_)
    # Raw and painted concrete: pores, drips and joints.
    for q, k, r in ((row(0, 151), 3.2, .82), (row(151, 251), 2.2, .55), (row(251, 351), 2.2, .55)): h = relief(l[q], .7, 12, .25); x[q], y[q] = [v * k for v in lean(h)]; rough[q] = np.clip(r - .5 * relief(l[q], 1.5, 40, .3), .3, .95)
    # Rails: the picture is lit from above, so bright means that the steel looks up.
    q = row(351, 463); m = cv2.blur(l[q], (401, 1)); y[q] = -np.clip((m - m.mean()) * 5.5, -1.1, 1.1); hx, hy = lean(relief(l[q], .6, 3, .4)); x[q] += hx * 1.5; y[q] += hy * 1.2; metal[q] = .85; rough[q] = np.clip(.36 - .8 * relief(l[q], 3, 60, .5), .24, .62)
    # Plastic barriers and tyres.
    q = row(463, 580); h = relief(a[q].max(2), 1.2, 14, .5); x[q], y[q] = [v * 5 for v in lean(h)]; rough[q] = .38
    q = row(580, 697); u, v = np.meshgrid((np.arange(n) / 81.92) % 1 * 2 - 1, (np.arange(117) / 29.25) % 1 * 2 - 1); x[q], y[q] = -np.clip(u * 1.1, -1, 1) * .9, np.clip(v, -1, 1) ** 3 * .9; rough[q] = .72
    q = row(697, 752); x[q], y[q] = [v * 3 for v in lean(relief(a[q].max(2), 1.5, 10, .4))]; rough[q] = .72
    # Boards: smooth foil, a little wavy, screwed on in fields.
    q = row(752, 1846); rng = np.random.default_rng(4); w = noise(rng, 1094, n, 34, 20, 3) * .5; x[q], y[q] = [np.clip(v * 1.1, -.12, .12) for v in lean(w)]; rough[q] = .33 + .03 * noise(rng, 1094, n, 40, 40, 4)
    # Small things in the last rows.
    q = row(1846, n); h = relief(l[q], .8, 8, .5); x[q], y[q] = [v * 2.2 for v in lean(h)]; rough[q] = .5; grey = (a[q].max(2) - a[q].min(2) < .12) & (l[q] > .25) & (l[q] < .8); metal[q] = blur(grey * .7, 1); rough[q] = np.where(grey, .42, .5)
    im = np.stack([.5 + np.clip(x, -1.2, 1.2) / 2.4, .5 + np.clip(y, -1.2, 1.2) / 2.4, np.clip(rough, 0, 1), np.clip(metal, 0, 1)], -1); Image.fromarray((im.reshape(1024, 2, 1024, 2, 4).mean((1, 3)) * 255 + .5).astype(np.uint8)).save(f'{OUT}/trackside_n.png', optimize=True); print('trackside_n', os.path.getsize(f'{OUT}/trackside_n.png') // 1024, 'KB')

if __name__ == '__main__':
    for k in sys.argv[1:] or ('asphalt', 'wide', 'ground', 'side'): globals()[k]()
