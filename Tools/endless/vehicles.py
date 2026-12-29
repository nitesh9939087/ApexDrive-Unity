"""Makes the trucks, buses, tankers, vans and rickshaws of the endless road: shapes (World/Traffic.apx) and their paint (Textures/traffic.jpg).
python3 vehicles.py [everyday] [ASSETS]      ASSETS: Assets/ApexDrive. everyday: only the cars of Car Studio. The places of the wheels and the sizes are those of Rides in Scripts/Core/Traffic.cs.
All companies are made up. The Hindi words are drawn with Noto Sans Devanagari (OFL): apt install fonts-noto-core.
The sedans, SUVs, sports cars, vans and trucks without a picture come from Car Studio by unitycoder.com (carstudio/, cars.bin.gz): they wear any paint.
Shapes are called "truck 0 near": kind, coat, near or far. Their layout is that of the closed cars with a picture (Racer.shader, APEX_SKIN)."""
import math, os, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE + '/..'); import apx
FONTS = HERE + '/../../Assets/ApexDrive/Fonts/BarlowCondensed-'; HINDI = '/usr/share/fonts/truetype/noto/NotoSansDevanagari-Bold.ttf'; rng = np.random.default_rng(11); SS = 2; WIDE, HIGH = 2048, 2816; SHARP = .94

# --- Paint: every pane is a view of one side, drawn in metres --------------------------------------------------
class Pane:
    all = []
    def __init__(self, h0, h1, v0, v1, ppm, base=(200, 200, 200), old=.07):
        self.h0, self.h1, self.v0, self.v1, self.k, self.old = h0, h1, v0, v1, ppm * SHARP * SS, old; self.im = Image.new('RGB', (round((h1 - h0) * self.k), round((v1 - v0) * self.k)), base); self.d = ImageDraw.Draw(self.im); Pane.all.append(self)
    def p(self, h, v): return ((h - self.h0) * self.k, (self.v1 - v) * self.k)
    def box(self, h0, v0, h1, v1, c, r=0, line=None, wide=.01):
        a, b = self.p(min(h0, h1), max(v0, v1)); e, f = self.p(max(h0, h1), min(v0, v1)); self.d.rounded_rectangle((a, b, max(a, e - 1), max(b, f - 1)), r * self.k, fill=c, outline=line, width=max(1, round(wide * self.k)) if line else 0)
    def poly(self, pts, c): self.d.polygon([self.p(*q) for q in pts], fill=c)
    def line(self, pts, c, wide): self.d.line([self.p(*q) for q in pts], fill=c, width=max(1, round(wide * self.k)), joint='curve')
    def disc(self, h, v, r, c, r2=None): x, y = self.p(h, v); r2 = r2 or r; self.d.ellipse((x - r * self.k, y - r2 * self.k, x + r * self.k, y + r2 * self.k), fill=c)
    def text(self, h, v, high, t, c, kind='BoldItalic', wide=None, edge=None, anchor='mm'):
        """high: of the letters in metres."""
        path = HINDI if any(ord(q) > 0x900 for q in t) else FONTS + kind + '.ttf'; s = max(6, round(high * self.k * (1.42 if path != HINDI else 1.25))); f = ImageFont.truetype(path, s)
        while wide and self.d.textlength(t, font=f) > wide * self.k and s > 6: s -= 1; f = ImageFont.truetype(path, s)
        self.d.text(self.p(h, v), t, font=f, fill=c, anchor=anchor, stroke_width=round(edge[1] * self.k) if edge else 0, stroke_fill=edge[0] if edge else None)
    def fade(self, h0, v0, h1, v1, top, low):
        x0, y0 = map(round, self.p(h0, v1)); x1, y1 = map(round, self.p(h1, v0)); x0, y0, x1, y1 = max(0, x0), max(0, y0), min(self.im.width, x1), min(self.im.height, y1)
        if x1 <= x0 or y1 <= y0: return
        t = np.linspace(0, 1, y1 - y0)[:, None, None]; self.im.paste(Image.fromarray((np.array(top) * (1 - t) + np.array(low) * t).repeat(x1 - x0, 1).astype(np.uint8)), (x0, y0))
    def glass(self, h0, v0, h1, v1, r=.03, frame=(18, 18, 20), wide=.03, people=0):
        """A window: dark, brighter where the sky lies in it."""
        self.box(h0 - wide, v0 - wide, h1 + wide, v1 + wide, frame, r + wide); mask = Image.new('L', self.im.size, 0); a, b = self.p(h0, v1); e, f = self.p(h1, v0); ImageDraw.Draw(mask).rounded_rectangle((a, b, e, f), r * self.k, fill=255); keep = self.im.copy(); self.fade(h0, v0, h1, v1, (92, 110, 124), (22, 27, 32)); w, u = h1 - h0, v1 - v0
        for k in range(people): c = h0 + w * (k + .5 + rng.uniform(-.1, .1)) / people; s = min(u * .2, .12); self.disc(c, v0 + u * .42, s, (16, 14, 14), s * 1.15); self.disc(c, v0, s * 2, (24, 20, 22), u * .27)
        over = Image.new('L', self.im.size, 0); q = ImageDraw.Draw(over); q.polygon([self.p(h0 + w * .12, v1), self.p(h0 + w * .34, v1), self.p(h0 + w * .16, v0), self.p(h0 - w * .06, v0)], fill=34); q.polygon([self.p(h0 + w * .42, v1), self.p(h0 + w * .5, v1), self.p(h0 + w * .32, v0), self.p(h0 + w * .24, v0)], fill=26); self.im.paste(Image.new('RGB', self.im.size, (200, 215, 225)), mask=over); keep.paste(self.im, mask=mask); self.im.paste(keep); self.d = ImageDraw.Draw(self.im)
    def plate(self, h, v, t, w=.52, back=(244, 196, 20)): self.box(h - w / 2, v - .065, h + w / 2, v + .065, back, .015, (20, 20, 20), .008); self.text(h, v, .078, t, (16, 16, 16), 'SemiBold', w * .9)
    def lamp(self, h, v, r): self.disc(h, v, r * 1.18, (70, 72, 76)); self.disc(h, v, r, (212, 218, 224)); self.disc(h, v - r * .1, r * .74, (246, 248, 250)); self.disc(h, v, r * .3, (190, 200, 210))
    def tail(self, h, v, w=.13, u=.24): self.box(h - w / 2, v - u / 2, h + w / 2, v + u / 2, (30, 8, 8), .02); self.box(h - w * .42, v - u * .46, h + w * .42, v + u * .05, (176, 14, 14), .012); self.box(h - w * .42, v + u * .08, h + w * .42, v + u * .46, (232, 120, 10), .012)
    def teeth(self, h0, h1, v, u, a, b, n):
        """A row of triangles, as painters of trucks love them."""
        self.box(h0, v, h1, v + u, a); w = (h1 - h0) / n; [self.poly([(h0 + k * w, v), (h0 + (k + 1) * w, v), (h0 + (k + .5) * w, v + u)], b) for k in range(n)]
    def flower(self, h, v, r, c, mid=(250, 220, 60), n=8): [self.disc(h + math.cos(k * 2 * math.pi / n) * r * .62, v + math.sin(k * 2 * math.pi / n) * r * .62, r * .36, c) for k in range(n)]; self.disc(h, v, r * .42, mid); self.disc(h, v, r * .2, c)
    def lotus(self, h, v, r, c=(236, 90, 140)):
        for a in (-64, -34, 0, 34, 64): t = math.radians(a); x, y = math.sin(t), math.cos(t); self.poly([(h, v), (h + x * r * .55 - y * r * .2, v + y * r * .55 + x * r * .2), (h + x * r, v + y * r), (h + x * r * .55 + y * r * .2, v + y * r * .55 - x * r * .2)], c if a % 68 == 0 else tuple(min(255, int(q * 1.18 + 18)) for q in c))
        self.poly([(h - r, v), (h - r * .5, v - r * .22), (h + r * .5, v - r * .22), (h + r, v)], (40, 130, 70))
    def stripes(self, h0, v0, h1, v1, a, b, w=.16):
        keep = self.im.copy(); self.box(h0, v0, h1, v1, a); u = v1 - v0; k = h0 - u
        while k < h1: self.poly([(k, v0), (k + w / 2, v0), (k + w / 2 + u, v1), (k + u, v1)], b); k += w
        m = Image.new('L', self.im.size, 0); x0, y0 = self.p(h0, v1); x1, y1 = self.p(h1, v0); ImageDraw.Draw(m).rectangle((x0, y0, x1, y1), fill=255); keep.paste(self.im, mask=m); self.im.paste(keep); self.d = ImageDraw.Draw(self.im)
    def planks(self, h0, v0, h1, v1, n, dark=.86):
        x0, y0 = map(int, self.p(h0, v1)); x1, y1 = map(int, self.p(h1, v0)); a = np.asarray(self.im).astype(float).copy(); u = (np.arange(a.shape[0]) - y0) / max(1, y1 - y0) * n; line = np.where(abs(u - np.round(u)) < .045, .55, 1) * (1 - (1 - dark) * (np.floor(u) % 2)); inside = (np.arange(a.shape[0]) >= y0) & (np.arange(a.shape[0]) < y1); a[inside, x0:x1] *= line[inside][:, None, None]; self.im.paste(Image.fromarray(a.astype(np.uint8))); self.d = ImageDraw.Draw(self.im)
    def done(self):
        im = self.im.resize((self.im.width // SS, self.im.height // SS), Image.LANCZOS); w, h = im.size; a = np.asarray(im).astype(float); low = lambda n, m: np.asarray(Image.fromarray((rng.random((n, m)) * 255).astype(np.uint8)).resize((w, h), Image.BICUBIC)).astype(float)[..., None] / 255
        a *= 1 - self.old * low(max(2, h // 26), max(2, w // 26)); a *= 1 - self.old * .9 * np.clip((low(3, w // 2) - .55) * 3, 0, 1); v = self.v1 - (np.arange(h) + .5) / h * (self.v1 - self.v0); dust = np.clip((1.25 - v) / 1.1, 0, 1)[:, None, None] ** 1.4 * (.5 + .7 * low(5, max(2, w // 18))) * self.old * 4.2; a = a * (1 - dust) + np.array([126, 108, 84]) * dust; return Image.fromarray(np.clip(a + rng.normal(0, 1.4, (h, w, 1)), 0, 255).astype(np.uint8))
    def uv(self, h, v): x, y, w, u = self.spot; a = np.clip((np.asarray(h) - self.h0) / (self.h1 - self.h0), 0, 1); b = np.clip((self.v1 - np.asarray(v)) / (self.v1 - self.v0), 0, 1); return np.stack([(x + a * w) / WIDE, 1 - (y + b * u) / HIGH], -1)

def sheet():
    """Puts all panes on one picture: the largest first, each where it reaches least high."""
    out = np.zeros((HIGH, WIDE, 3), np.uint8) + 90; gap = 6; sky = np.zeros(WIDE, int)
    for q in sorted(Pane.all, key=lambda q: -(q.im.height * 2 + q.im.width)):
        a = np.asarray(q.done()); u, w = a.shape[:2]; W = w + 2 * gap; tops = [(sky[x:x + W].max(), x) for x in range(0, WIDE - W + 1, 4)]; y, x = min(tops)
        assert y + u + 2 * gap <= HIGH, 'the picture is full'; out[y:y + u + 2 * gap, x:x + W] = np.pad(a, ((gap, gap), (gap, gap), (0, 0)), 'edge'); q.spot = (x + gap, y + gap, w, u); sky[x:x + W] = y + u + 2 * gap
    print('picture', sky.max(), 'of', HIGH); return Image.fromarray(out)

# --- Shapes ----------------------------------------------------------------------------------------------------
def tone(c): return np.sqrt(np.where(np.array(c) / 255 <= .04045, np.array(c) / 255 / 12.92, ((np.array(c) / 255 + .055) / 1.055) ** 2.4))
WHITE = (255, 255, 255)
class Shape:
    def __init__(self): self.v, self.n, self.c, self.l, self.uv, self.t = [], [], [], [], [], []; self.many = 0
    def faces(self, P, F, crease=38, panes=None, colour=(120, 120, 120), rough=.45, metal=0., coat=.5, kind=0, mirror=True, dark=1., paint=False):
        """P: points, F: corners of flat faces, clockwise seen from outside. panes: pictures for front, rear, side, top."""
        P = np.asarray(P, float); N = []
        for f in F:
            q = P[list(f)]; n = sum(np.cross(q[i] - q[0], q[i + 1] - q[0]) for i in range(1, len(f) - 1)); N.append(n)
        N = np.array(N); size = np.linalg.norm(N, axis=1); U = N / np.maximum(size, 1e-12)[:, None]; at = {}; [at.setdefault(tuple(np.round(P[i], 4)), []).append(k) for k, f in enumerate(F) for i in f]; limit = math.cos(math.radians(crease))
        for k, f in enumerate(F):
            if size[k] < 1e-7: continue
            u = U[k]; name = 'front' if u[2] > .36 else 'rear' if u[2] < -.36 else 'top' if u[1] > .72 else 'low' if u[1] < -.6 else 'side'; pane = (panes or {}).get(name); base = len(self.v)
            for i in f:
                p = P[i]; near = [j for j in at[tuple(np.round(p, 4))] if U[j] @ u > limit]; n = sum(N[j] for j in near); n = n / np.linalg.norm(n); open_ = (.42 + .58 * np.clip(p[1] / 1.5, 0, 1)) * (.62 + .38 * np.clip(n[1] * 1.4 + 1, 0, 1)) * dark
                h, v = (-p[0] if name == 'front' else p[0] if name == 'rear' else p[2] if u[0] > 0 or mirror else -p[2]), p[1]
                self.v.append(p); self.n.append([*n, open_]); self.c.append([*(tone(WHITE) if pane or paint else tone(colour)), rough]); self.l.append([metal, coat, 1. if pane or paint else 0., kind / 16]); self.uv.append((pane, h, v))
            self.t += [(base, base + i, base + i + 1) for i in range(1, len(f) - 1)]
    def loft(self, rings, round_=2, caps=(True, True), **k):
        """rings: (z, half width below, half width above, low, high, radius). From the rear to the front."""
        P, F = [], []; m = 4 * (round_ + 1)
        for z, wb, wt, lo, hi, r in rings:
            r = min(r, (hi - lo) / 2 - 1e-4, wb - 1e-4)
            for q, (sx, sy) in enumerate(((1, 1), (1, -1), (-1, -1), (-1, 1))):     # seen from behind, clockwise: right above, right below, ...
                for j in range(round_ + 1):
                    a = math.pi / 2 * (j / round_ if round_ else .5); a = math.pi / 2 - a if q in (0, 2) else a; a = a if q in (0, 2) else a; cx, cy = math.cos(a), math.sin(a); y = (hi - r if sy > 0 else lo + r) + sy * r * cy; w = wb + (wt - wb) * (y - lo) / (hi - lo); P.append((sx * (w - r + r * cx), y, z))
        for i in range(len(rings) - 1): F += [(i * m + j, (i + 1) * m + j, (i + 1) * m + (j + 1) % m, i * m + (j + 1) % m) for j in range(m)]
        if caps[0]: F.append(tuple(range(m)))
        if caps[1]: F.append(tuple((len(rings) - 1) * m + j for j in reversed(range(m))))
        self.faces(P, F, **k)
    def box(self, x0, x1, y0, y1, z0, z1, **k):
        P = [(x, y, z) for z in (z0, z1) for y in (y0, y1) for x in (x0, x1)]; self.faces(P, [(0, 2, 3, 1), (5, 7, 6, 4), (4, 6, 2, 0), (1, 3, 7, 5), (2, 6, 7, 3), (0, 1, 5, 4)], **k)
    def both(self, x0, x1, *a, **k): self.box(x0, x1, *a, **k); self.box(-x1, -x0, *a, **k)
    def wall(self, pts, **k): self.faces(pts, [tuple(range(len(pts)))], **k)
    def lamp(self, x, y, z, w, u, kind, colour, way):
        """A lamp of its own light: way +1 looks ahead, -1 to the rear."""
        q = [(x - w / 2, y - u / 2, z), (x - w / 2, y + u / 2, z), (x + w / 2, y + u / 2, z), (x + w / 2, y - u / 2, z)]; self.wall(q if way < 0 else q[::-1], colour=colour, rough=.2, coat=.8, kind=kind)
    def disc(self, x, y, z, r, kind, colour, way, n=10): q = [(x + r * math.sin(a), y + r * math.cos(a), z) for a in np.arange(n) * 2 * math.pi / n]; self.wall(q if way < 0 else q[::-1], colour=colour, rough=.2, coat=.8, kind=kind)
    def wheel(self, kind, x, y, z, r, wide, rim, n, twin=False):
        """Outer side to the right for the wheels on the right."""
        s = 1 if kind & 1 or x > 0 else -1; o = wide / 2; rows = [(r * .93, -o), (r, -o * .7), (r, o * .7), (r * .93, o), (r * .62, o * .98), (r * .58, o * (.35 if twin else .7)), (r * .3, o * (.2 if twin else .8)), (r * .24, o * (.75 if twin else .95)), (0, o * (.75 if twin else .95))]; P = [(x + s * h, y + q * math.cos(a), z + q * math.sin(a)) for q, h in rows for a in np.arange(n) * 2 * math.pi / n]
        for lo, hi, c, rough in ((0, 4, (26, 26, 28), .9), (4, 5, tuple(int(v * .5) for v in rim), .6), (5, 8, rim, .45)):
            F = [(i * n + j, i * n + (j + 1) % n, (i + 1) * n + (j + 1) % n, (i + 1) * n + j) for i in range(lo, hi) for j in range(n)]; F = [f if s > 0 else f[::-1] for f in F]; self.faces(P, F, crease=50, colour=c, rough=rough, coat=.0 if lo == 0 else .3, kind=kind)
    def put(self, file, name):
        uv = np.array([p.uv(h, v) if p else (0, 0) for p, h, v in self.uv]); tri = np.array(self.t); attrs = [('Position', 'f4', self.v), ('Normal', 's1', self.n), ('Color', 'u1', self.c), ('TexCoord0', 'u1', self.l), ('TexCoord1', 'f4', uv)]
        rows = np.concatenate([np.round(np.asarray(a, float), 4) for _, _, a in attrs], 1); _, first, back = np.unique(rows, axis=0, return_index=True, return_inverse=True); tri = back.reshape(-1)[tri]; tri = tri[(tri[:, 0] != tri[:, 1]) & (tri[:, 1] != tri[:, 2]) & (tri[:, 0] != tri[:, 2])]; file.mesh(name, [(a, k, np.asarray(v, float)[first]) for a, k, v in attrs], tri, grow=.05); return len(tri)

def wheels(s, near, ride, rims, wide=(.26, .26), twin=False):
    n = 16 if near else 9; fx, fz, rx, rz, r = ride
    if fx: s.wheel(9, fx, r, fz, r, wide[0], rims, n); s.wheel(8, -fx, r, fz, r, wide[0], rims, n)
    else: s.wheel(8, 0, r, fz, r, wide[0], rims, n)
    s.wheel(11, rx, r, rz, r, wide[1], rims, n, twin); s.wheel(10, -rx, r, rz, r, wide[1], rims, n, twin)

# --- Trucks and tankers -------------------------------------------------------------------------------------------
DARK = (24, 25, 27); LAMP, RED = (238, 240, 244), (190, 16, 14); GLASS = (20, 24, 28)
def cab_paint(c, trim, board, words, number):
    """The face of a truck and the side of its cab."""
    f = Pane(-1.17, 1.17, .42, 2.80, 140, c); f.fade(-1.17, .42, 1.17, 2.8, tuple(min(255, int(q * 1.08)) for q in c), tuple(int(q * .82) for q in c)); f.box(-1.17, 2.36, 1.17, 2.8, board); f.teeth(-1.17, 1.17, 2.36, .06, trim, c, 22); f.text(0, 2.60, .20, words, (255, 240, 170), wide=2.05, edge=((60, 10, 10), .012))
    f.glass(-1.02, 1.52, -.03, 2.26, .05); f.glass(.03, 1.52, 1.02, 2.26, .05); f.line([(-.9, 1.54), (-.35, 1.86)], (14, 14, 14), .018); f.line([(.15, 1.54), (.7, 1.86)], (14, 14, 14), .018)
    [f.flower(-1.0 + k * .222, 1.50 - .10 * math.sin(math.pi * k / 9), .062, (250, 140, 10) if k % 2 else (250, 214, 40), (180, 40, 10), 6) for k in range(10)]                                                                    # a garland under the glass
    f.box(-.62, .86, .62, 1.36, (22, 22, 24), .05); [f.box(-.58, .89 + k * .078, .58, .925 + k * .078, (150, 154, 160)) for k in range(6)]; f.disc(0, 1.12, .12, trim); f.lotus(0, 1.08, .10, (250, 250, 250)); [f.box(q * .74, .86, q * 1.10, 1.22, (40, 42, 46), .04) for q in (-1, 1)]; [f.lamp(q * .92, 1.04, .135) for q in (-1, 1)]; [f.box(q * .78, 1.25, q * 1.06, 1.33, (240, 140, 20), .02) for q in (-1, 1)]
    f.stripes(-1.17, .46, 1.17, .76, (238, 190, 20), (18, 18, 18), .22); f.plate(0, .61, number); [f.disc(q * .62, .61, .07, (240, 236, 200)) for q in (-1, 1)]
    s = Pane(2.55, 4.30, .5, 2.80, 105, c); s.fade(2.55, .5, 4.3, 2.8, tuple(min(255, int(q * 1.06)) for q in c), tuple(int(q * .82) for q in c)); s.box(2.55, 2.36, 4.3, 2.8, board); s.teeth(2.55, 4.3, 2.36, .06, trim, c, 16); s.glass(3.10, 1.58, 4.02, 2.24, .05, people=1); s.line([(3.02, .66), (3.02, 2.32), (4.1, 2.32), (4.1, 1.2), (3.96, .66)], tuple(int(q * .5) for q in c), .014); s.box(2.55, 1.30, 4.3, 1.44, trim); s.teeth(2.55, 4.3, 1.44, .05, c, trim, 18); s.box(3.12, 1.16, 3.28, 1.2, (30, 30, 30)); s.flower(3.6, 1.0, .16, (250, 250, 250), trim); s.disc(2.95, .5, .01, c); return f, s

def cab(s, near, front, side, c, board):
    """A cab over the engine, somewhat round, as thousands of them drive in India."""
    k = dict(panes=dict(front=front, side=side), colour=c, coat=.55, rough=.42); r = 2 if near else 1
    s.loft([(2.55, 1.16, 1.14, .55, 2.74, .10), (3.98, 1.16, 1.14, .55, 2.78, .12), (4.20, 1.14, 1.10, .50, 2.72, .14), (4.29, 1.06, 1.00, .50, 2.56, .16)], r, **k); s.box(-1.17, 1.17, .44, .78, 4.18, 4.36, panes=dict(front=front), colour=DARK, coat=.2)
    s.disc(.92, 1.04, 4.305, .125, 1, LAMP, 1, 12 if near else 6); s.disc(-.92, 1.04, 4.305, .125, 1, LAMP, 1, 12 if near else 6)
    if near:
        s.both(1.17, 1.40, 2.02, 2.06, 4.12, 4.16, colour=DARK, coat=0.); s.both(1.30, 1.46, 1.62, 2.10, 4.08, 4.14, colour=DARK, coat=.4); s.wall([(-1.02, 2.30, 4.26), (-1.06, 2.36, 4.52), (1.06, 2.36, 4.52), (1.02, 2.30, 4.26)], colour=board, coat=.3); s.wall([(1.02, 2.30, 4.26), (1.06, 2.36, 4.52), (-1.06, 2.36, 4.52), (-1.02, 2.30, 4.26)], colour=(30, 30, 30), coat=0.)
        for i in range(5): s.box(-.9 + i * .45 - .04, -.9 + i * .45 + .04, 2.78, 2.84, 4.02, 4.1, colour=(240, 150, 20), coat=.6)

def under(s, near, z0, z1):
    s.box(-.46, .46, .62, .98, z0, z1, colour=DARK, coat=0., rough=.8, dark=.7); s.box(-.95, .95, .44, .56, -2.43, -2.27, colour=DARK, coat=0., rough=.8, dark=.5)
    if near: s.both(.62, 1.12, .50, .92, .55, 1.55, colour=(120, 124, 128), coat=.3, metal=.4); s.both(1.08, 1.14, .55, .60, -1.4, .5, colour=(200, 200, 60), coat=.1); s.both(1.08, 1.14, .80, .85, -1.4, .5, colour=(200, 200, 60), coat=.1)

def rear_board(p, number, words, c=(20, 20, 22)):
    """Below the load: lamps, number, warning."""
    p.box(-1.24, .42, 1.24, .97, c); p.stripes(-1.24, .42, 1.24, .53, (240, 60, 30), (244, 244, 240), .18); p.plate(0, .76, number, .60); [p.tail(q * 1.0, .75, .18, .28) for q in (-1, 1)]; p.text(-.60, .76, .10, words[0], (255, 220, 60), 'SemiBold', .5); p.text(.60, .76, .10, words[1], (255, 220, 60), 'SemiBold', .5)

def flaps(s, near):
    s.lamp(1.0, .75, -4.312, .15, .13, 2, RED, -1); s.lamp(-1.0, .75, -4.312, .15, .13, 2, RED, -1)
    if near: s.wall([(.72, .14, -3.05), (.72, .60, -3.05), (1.24, .60, -3.05), (1.24, .14, -3.05)], colour=(30, 30, 32), coat=0.); s.wall([(-1.24, .14, -3.05), (-1.24, .60, -3.05), (-.72, .60, -3.05), (-.72, .14, -3.05)], colour=(30, 30, 32), coat=0.)

def truck(coat):
    hub = (1.02, 2.90, 1.02, -2.35, .50); zc = -.95
    if coat == 0:
        c, trim, board, load = (222, 92, 18), (250, 200, 30), (150, 22, 22), (92, 96, 58); front, side = cab_paint(c, trim, board, 'JAI MATA DI', 'MH 12 AX 4071')
        b = Pane(-1.24, 1.24, .42, 2.42, 190, (236, 184, 26)); b.planks(-1.24, .97, 1.24, 2.42, 7); rear_board(b, 'MH 12 AX 4071', ('STOP', 'STOP')); b.teeth(-1.24, 1.24, 2.30, .12, (30, 120, 60), (240, 60, 30), 20); b.teeth(-1.24, 1.24, .97, .10, (30, 60, 150), (250, 220, 60), 20)
        b.box(-1.18, 1.72, 1.18, 2.24, (176, 18, 22), .04, (250, 224, 80), .018); b.text(-.76, 1.98, .30, 'HORN', (255, 236, 90), wide=.66, edge=((40, 0, 0), .014)); b.text(.76, 1.98, .30, 'PLEASE', (255, 236, 90), wide=.70, edge=((40, 0, 0), .014)); b.disc(0, 1.98, .23, (250, 246, 235)); b.text(0, 1.98, .24, 'OK', (20, 90, 50), wide=.36)
        [(b.box(q * .62, 1.14, q * 1.18, 1.66, (24, 92, 70), .03, (250, 224, 80), .014), b.lotus(q * .90, 1.34, .20)) for q in (-1, 1)]; b.box(-.56, 1.14, .56, 1.66, (24, 50, 130), .03, (250, 224, 80), .014); b.text(0, 1.52, .13, 'शुभ यात्रा', (255, 255, 255), wide=.9); b.text(0, 1.30, .11, 'USE DIPPER AT NIGHT', (255, 220, 90), 'SemiBold', 1.0)
        l = Pane(-3.30, 3.30, .97, 2.42, 92, (236, 184, 26)); l.planks(-3.3, .97, 3.3, 2.42, 7); l.teeth(-3.3, 3.3, 2.28, .14, (30, 120, 60), (240, 60, 30), 44); l.teeth(-3.3, 3.3, .97, .12, (30, 60, 150), (250, 220, 60), 44); [l.box(-3.3 + k * 1.1 - .05, .97, -3.3 + k * 1.1 + .05, 2.42, (150, 26, 24)) for k in range(7)]; [l.flower(-2.75 + k * 1.1, 1.69, .26, (200, 30, 40) if k % 2 else (30, 90, 160)) for k in range(6) if k not in (2, 3)]; l.box(-1.0, 1.42, 1.0, 1.98, (176, 18, 22), .04, (250, 224, 80), .02); l.text(0, 1.70, .26, 'ALL INDIA PERMIT', (255, 236, 90), wide=1.8)
    elif coat == 1:
        c, trim, board, load = (28, 78, 160), (250, 246, 235), (236, 120, 24), (40, 84, 120); front, side = cab_paint(c, trim, board, 'RAJA ROADLINES', 'RJ 14 GB 2580')
        b = Pane(-1.24, 1.24, .42, 2.42, 190, (32, 104, 150)); b.planks(-1.24, .97, 1.24, 2.42, 7); rear_board(b, 'RJ 14 GB 2580', ('KEEP', 'DISTANCE')); b.teeth(-1.24, 1.24, 2.30, .12, (240, 130, 20), (250, 246, 235), 18); b.teeth(-1.24, 1.24, .97, .10, (240, 130, 20), (20, 120, 60), 18)
        b.box(-1.14, 1.78, 1.14, 2.24, (250, 246, 235), .04, (200, 40, 30), .02); b.text(0, 2.01, .32, 'BLOW HORN', (200, 24, 24), wide=2.1, edge=((60, 6, 6), .006)); b.poly([(-1.14, 1.72), (1.14, 1.72), (1.14, 1.66), (-1.14, 1.66)], (244, 136, 30)); b.box(-1.14, 1.60, 1.14, 1.66, (250, 250, 250)); b.box(-1.14, 1.54, 1.14, 1.60, (20, 130, 60))
        b.text(0, 1.38, .15, 'बुरी नज़र वाले तेरा मुँह काला', (255, 232, 80), wide=2.1, edge=((10, 20, 50), .012)); [b.flower(q * .98, 1.20, .10, (250, 250, 250), (240, 130, 20)) for q in (-1, 1)]; b.text(0, 1.18, .11, 'INDIA IS GREAT', (255, 255, 255), wide=1.3)
        l = Pane(-3.30, 3.30, .97, 2.42, 92, (32, 104, 150)); l.planks(-3.3, .97, 3.3, 2.42, 7); l.teeth(-3.3, 3.3, 2.28, .14, (240, 130, 20), (250, 246, 235), 40); l.teeth(-3.3, 3.3, .97, .12, (240, 130, 20), (20, 120, 60), 40); [l.box(-3.3 + k * 1.1 - .05, .97, -3.3 + k * 1.1 + .05, 2.42, (20, 60, 96)) for k in range(7)]; [l.lotus(-2.75 + k * 1.1, 1.62, .26) for k in range(6) if k not in (2, 3)]; l.box(-1.0, 1.44, 1.0, 1.96, (250, 246, 235), .04, (200, 40, 30), .02); l.text(0, 1.70, .24, 'RAJA ROADLINES', (200, 24, 24), wide=1.8)
    else:
        c, trim, board, load = (232, 234, 236), (226, 40, 36), (24, 40, 84), None; front, side = cab_paint(c, trim, board, 'APEX CARGO', 'HR 55 T 9031')
        b = Pane(-1.24, 1.24, .42, 3.28, 170, (238, 240, 240)); rear_board(b, 'HR 55 T 9031', ('KEEP', 'DISTANCE')); b.box(-1.24, .97, 1.24, 1.02, (120, 124, 128)); b.box(-.012, 1.0, .012, 3.24, (60, 62, 66)); [b.box(h - .02, 1.04, h + .02, 3.2, (150, 154, 160)) for h in (-.72, -.30, .30, .72)]; [b.box(h - .06, 1.60, h + .06, 1.68, (70, 74, 80)) for h in (-.72, -.30, .30, .72)]; [b.box(q * 1.2, v, q * 1.08, v + .1, (90, 94, 100)) for q in (-1, 1) for v in (1.2, 2.0, 2.8)]
        b.poly([(-1.1, 2.18), (1.1, 2.46), (1.1, 2.98), (-1.1, 2.70)], (226, 40, 36)); b.text(0, 2.58, .26, 'APEX CARGO', (255, 255, 255), wide=1.9); b.text(-.60, 1.36, .13, 'BLOW HORN', (24, 40, 84), 'SemiBold', .9); b.disc(.62, 1.36, .15, (210, 20, 24)); b.disc(.62, 1.36, .115, (250, 250, 250)); b.text(.62, 1.36, .12, '80', (20, 20, 20), 'SemiBold')
        l = Pane(-3.30, 3.30, .97, 3.28, 88, (238, 240, 240)); [l.box(-3.3 + k * .3, 1.0, -3.3 + k * .3 + .02, 3.24, (204, 208, 210)) for k in range(23)]; l.box(-3.3, .97, 3.3, 1.08, (120, 124, 128)); l.poly([(-3.3, 1.35), (3.3, 2.25), (3.3, 2.62), (-3.3, 1.72)], (226, 40, 36)); l.poly([(-3.3, 1.72), (3.3, 2.62), (3.3, 2.72), (-3.3, 1.82)], (24, 40, 84)); l.box(-1.7, 1.62, 1.7, 2.62, (238, 240, 240)); l.text(0, 2.22, .52, 'APEX CARGO', (24, 40, 84), wide=3.2); l.text(0, 1.78, .16, 'DIN RAAT AAPKE SAATH', (226, 40, 36), 'SemiBold', 2.6)
    crown = None
    if coat < 2: crown = Pane(-1.24, 1.24, 2.30, 3.05, 110, board); crown.teeth(-1.24, 1.24, 2.92, .13, trim, board, 16); crown.text(0, 2.62, .30, 'GOODS CARRIER', (255, 236, 120), wide=2.2, edge=((40, 8, 8), .012))
    def make(near):
        s = Shape(); cab(s, near, front, side, c, board); wheels(s, near, hub, (232, 180, 30) if coat == 0 else (200, 40, 34) if coat == 1 else (190, 194, 198), (.28, .52), True); under(s, near, -4.2, 4.1); flaps(s, near); s.box(-1.24, 1.24, .42, .97, -4.30, -4.22, panes=dict(rear=b), colour=DARK, coat=.2)
        sh = lambda *a, **k: s.loft([(z - zc, *q) for z, *q in a], **k); r = dict(panes=dict(rear=b), colour=(110, 70, 40), rough=.6, coat=.25)
        # The side of the load box is drawn around its own middle, so its words read well from both sides.
        def crate(top): P = lambda z: [(1.24, .97, z), (1.24, top, z), (-1.24, top, z), (-1.24, .97, z)]; z0, z1 = -4.28, 2.38; a, e = P(z0), P(z1); s.faces([a[0], a[1], a[2], a[3]], [(3, 2, 1, 0)], **r); shift = np.array([0, 0, zc]); q = Shape(); q.faces([np.array(v) - shift for v in (*a, *e)], [(0, 1, 5, 4), (7, 6, 2, 3)], panes=dict(side=l), rough=.6, coat=.25, mirror=False); s.take(q, (0, 0, zc)); s.faces(e, [(0, 1, 2, 3)], colour=c if coat == 2 else (120, 76, 40), coat=.2); s.faces([*a, *e], [(1, 2, 6, 5)] if coat == 2 else [(1, 2, 6, 5)], colour=(226, 228, 228) if coat == 2 else (60, 48, 36), coat=.2); s.faces([*a, *e], [(3, 0, 4, 7)], colour=DARK, coat=0., dark=.4)
        crate(3.26 if coat == 2 else 2.42)
        if coat < 2:
            s.box(-1.24, 1.24, 2.30, 3.05, 2.38, 2.46, panes=dict(front=crown), colour=(120, 76, 40), coat=.3); s.loft([(-4.20, 1.10, .80, 2.36, 2.74, .2), (-3.7, 1.18, .98, 2.36, 3.04, .3), (-1.4, 1.18, 1.02, 2.36, 3.20, .34), (.8, 1.18, 1.02, 2.36, 3.16, .34), (2.0, 1.18, .98, 2.36, 3.04, .3), (2.36, 1.14, .92, 2.36, 2.94, .2)], 2 if near else 1, colour=load, rough=.8, coat=.05, crease=60)
            if near: [s.loft([(z - .02, 1.20, 1.03 if abs(z) < 3 else .96, 2.36, h + .02, .34), (z + .02, 1.20, 1.03 if abs(z) < 3 else .96, 2.36, h + .02, .34)], 2, caps=(False, False), colour=(214, 204, 170), rough=.9, coat=0., crease=60) for z, h in ((-2.6, 3.13), (-1.4, 3.20), (-.2, 3.18), (1.0, 3.15))]
        elif near: s.both(1.16, 1.25, 3.18, 3.28, -4.28, 2.38, colour=(150, 154, 158), coat=.3); s.box(-1.24, 1.24, 3.18, 3.28, -4.30, -4.24, colour=(150, 154, 158), coat=.3)
        return s
    return make

def take(self, o, move): b = len(self.v); self.v += [np.asarray(p) + move for p in o.v]; self.n += o.n; self.c += o.c; self.l += o.l; self.uv += o.uv; self.t += [(i + b, j + b, k + b) for i, j, k in o.t]
Shape.take = take

def tanker(coat):
    hub = (1.02, 3.45, 1.02, -2.95, .50); c, trim, board = ((228, 230, 232), (214, 30, 30), (190, 24, 28)) if coat == 0 else ((30, 96, 168), (240, 244, 248), (18, 60, 120)); front, side = cab_paint(c, trim, board, 'BHARAT TANKERS' if coat == 0 else 'TAZA DOODH', 'GJ 05 BX 7714' if coat == 0 else 'HR 38 M 1126')
    b = Pane(-1.24, 1.24, .42, 3.24, 170, (222, 226, 228)); rear_board(b, 'GJ 05 BX 7714' if coat == 0 else 'HR 38 M 1126', ('KEEP', 'DISTANCE')); b.fade(-1.24, .97, 1.24, 3.24, (238, 240, 242), (186, 190, 194)); l = Pane(-3.55, 3.55, .97, 3.24, 84, (222, 226, 228)); l.fade(-3.55, .97, 3.55, 3.24, (246, 248, 250), (170, 174, 178)); [l.box(-3.55 + k * 1.42 - .03, .97, -3.55 + k * 1.42 + .03, 3.24, (176, 180, 184)) for k in range(6)]
    if coat == 0:
        b.box(-1.24, 1.92, 1.24, 2.30, (206, 26, 28)); b.text(0, 2.11, .24, 'HIGHLY INFLAMMABLE', (255, 255, 255), wide=2.0); b.poly([(0, 1.86), (.36, 1.50), (0, 1.14), (-.36, 1.50)], (240, 110, 20)); b.poly([(0, 1.80), (.30, 1.50), (0, 1.20), (-.30, 1.50)], (250, 250, 250)); b.poly([(0, 1.76), (.26, 1.50), (0, 1.24), (-.26, 1.50)], (226, 60, 20)); b.disc(0, 1.46, .09, (20, 20, 20), .10); b.poly([(-.08, 1.50), (.01, 1.68), (.08, 1.48)], (20, 20, 20)); b.text(-.80, 1.50, .16, 'DANGER', (206, 26, 28), wide=.62); b.text(.80, 1.50, .16, 'KHATRA', (206, 26, 28), wide=.62); b.text(0, 2.62, .13, 'NO SMOKING WITHIN 30 m', (40, 40, 44), 'SemiBold', 1.5)
        l.box(-3.55, 1.90, 3.55, 2.28, (206, 26, 28)); l.text(-1.4, 2.09, .24, 'HIGHLY INFLAMMABLE', (255, 255, 255), wide=2.6); l.text(1.75, 2.09, .24, 'PETROL & DIESEL', (255, 255, 255), wide=2.6)
    else:
        b.box(-1.24, 1.30, 1.24, 1.62, (30, 96, 168)); b.text(0, 1.46, .20, 'TAZA DOODH', (255, 255, 255), wide=2.0); b.disc(0, 2.24, .44, (30, 96, 168)); b.disc(0, 2.24, .38, (250, 252, 255)); b.poly([(-.16, 1.96), (.16, 1.96), (.20, 2.34), (.10, 2.48), (-.10, 2.48), (-.20, 2.34)], (30, 96, 168)); b.box(-.09, 2.49, .09, 2.56, (30, 96, 168)); b.text(0, 2.18, .16, 'दूध', (255, 255, 255), wide=.28)
        l.poly([(-3.55, 1.30), (3.55, 1.30), (3.55, 1.80), (1.2, 1.62), (-1.2, 1.80), (-3.55, 1.60)], (30, 96, 168)); l.text(0, 2.22, .46, 'TAZA DOODH', (30, 96, 168), wide=3.2); l.text(0, 1.48, .16, 'GAON SE SEEDHA GHAR TAK', (255, 255, 255), 'SemiBold', 2.8)
    zc = -1.32
    def make(near):
        s = Shape(); q = Shape(); cab(q, near, front, side, c, board); s.take(q, (0, 0, .58)); wheels(s, near, hub, (200, 202, 206), (.28, .52), True); s.box(-.46, .46, .62, .98, -4.8, 4.7, colour=DARK, coat=0., rough=.8, dark=.7); s.box(-1.24, 1.24, .42, .97, -4.90, -4.82, panes=dict(rear=b), colour=DARK, coat=.2); [s.lamp(x, .75, -4.912, .15, .13, 2, RED, -1) for x in (1., -1.)]
        q = Shape(); k = dict(panes=dict(rear=b, side=l, top=l), colour=(220, 224, 226), rough=.32, coat=.6, mirror=False, crease=50); r = 4 if near else 2; q.loft([(-3.55, .80, .80, 1.30, 2.86, .68), (-3.47, 1.08, 1.08, 1.08, 3.10, .86), (-3.28, 1.20, 1.20, .98, 3.22, .96), (3.18, 1.20, 1.20, .98, 3.22, .96), (3.36, 1.08, 1.08, 1.08, 3.10, .86), (3.44, .80, .80, 1.30, 2.86, .68)], r, **k); s.take(q, (0, 0, zc))
        if near: s.box(-.30, .30, 3.20, 3.24, -4.4, 1.7, colour=(150, 154, 158), coat=.2); [s.loft([(z - .22, .22, .22, 3.2, 3.36, .1), (z + .22, .22, .22, 3.2, 3.36, .1)], 2, colour=(170, 174, 178), coat=.3) for z in (-3., -1.3, .4)]; s.both(.30, .34, .95, 3.24, -4.92, -4.88, colour=(170, 174, 178), coat=.3); [s.box(-.30, .30, v, v + .03, -4.92, -4.88, colour=(170, 174, 178), coat=.3) for v in (1.2, 2.45, 2.8, 3.1)] if coat else None; s.both(.9, 1.2, .55, .95, -1.5, .5, colour=(90, 94, 98), coat=.2); s.both(.74, 1.24, .14, .6, -3.66, -3.64, colour=(30, 30, 32), coat=0.)
        s.both(.86, 1.0, .9, 1.25, -4.6, 1.9, colour=DARK, coat=0., rough=.8); return s
    return make

# --- Buses ------------------------------------------------------------------------------------------------------------
def bus(coat):
    hub = (1.05, 3.35, 1.05, -2.75, .50); c, low, wave, name, to, number = [((206, 34, 30), (150, 16, 18), (250, 214, 60), 'RAJYA PARIVAHAN', 'PUNE  -  NASHIK', 'MH 14 BT 3302'), ((240, 242, 244), (200, 206, 212), (24, 92, 190), 'NEELKAMAL TRAVELS', 'MUMBAI  -  GOA', 'GA 07 F 5150'), ((92, 32, 128), (56, 16, 84), (250, 150, 30), 'RAAT RANI SLEEPER', 'DELHI  -  MANALI', 'HP 66 A 8080')][coat]; ink = (24, 60, 130) if coat == 1 else (255, 244, 214)
    f = Pane(-1.27, 1.27, .32, 3.22, 135, c); f.box(-1.27, .32, 1.27, .95, low); f.glass(-1.13, 1.32, 1.13, 2.62, .10, people=0); f.box(-.012, 1.32, .012, 2.62, (20, 20, 22)); f.disc(.62, 1.50, .13, (20, 18, 18), .16); f.disc(.62, 1.30, .24, (34, 40, 60), .16); f.line([(-.95, 1.34), (-.2, 1.78)], (14, 14, 14), .02); f.line([(.15, 1.34), (.9, 1.78)], (14, 14, 14), .02); f.box(-.92, 2.70, .92, 2.98, (14, 14, 16), .03); f.text(0, 2.84, .17, to, (255, 170, 30), 'SemiBold', 1.7); [f.flower(-1.0 + k * .2, 1.30 - .09 * math.sin(math.pi * k / 10), .055, (250, 140, 10) if k % 2 else (250, 214, 40), (180, 40, 10), 6) for k in range(11)] if coat != 1 else None
    f.box(-.55, .98, .55, 1.16, (24, 24, 26), .04); [f.box(-.5, 1.0 + k * .05, .5, 1.02 + k * .05, (130, 134, 140)) for k in range(3)]; [f.box(q * .72, .82, q * 1.18, 1.12, (34, 36, 40), .06) for q in (-1, 1)]; [f.lamp(q * .85, .97, .105) for q in (-1, 1)]; [f.lamp(q * 1.06, .97, .08) for q in (-1, 1)]; f.plate(0, .62, number, .56, (250, 250, 250) if coat == 1 else (244, 196, 20)); f.poly([(-1.27, 1.16), (-.6, 1.20), (-1.27, 1.40)], wave); f.poly([(1.27, 1.16), (.6, 1.20), (1.27, 1.40)], wave)
    b = Pane(-1.27, 1.27, .32, 3.22, 160, c); b.box(-1.27, .32, 1.27, .90, low); b.glass(-.98, 2.02, .98, 2.72, .08, people=3 if coat == 0 else 0); b.poly([(-1.27, 1.05), (1.27, 1.50), (1.27, 1.86), (-1.27, 1.30)], wave); b.poly([(-1.27, 1.34), (1.27, 1.90), (1.27, 1.95), (-1.27, 1.40)], ink)
    b.text(0, 2.98, .19, name, ink, wide=2.0); [b.tail(q * 1.12, 1.62, .17, .52) for q in (-1, 1)]; b.box(-.62, .96, .62, 1.36, (26, 26, 28), .04); [b.box(-.58, .99 + k * .062, .58, 1.015 + k * .062, (74, 76, 80)) for k in range(6)]; b.plate(0, .78, number, .60, (250, 250, 250) if coat == 1 else (244, 196, 20)); b.stripes(-1.27, .40, 1.27, .54, (240, 60, 30), (244, 244, 240), .18)
    b.text(-.88, 1.10, .10, 'HORN OK', ink if coat != 1 else (200, 30, 30), 'SemiBold', .46); b.text(.88, 1.10, .10, 'PLEASE', ink if coat != 1 else (200, 30, 30), 'SemiBold', .46); b.text(0, 1.86, .10, ('आपकी यात्रा मंगलमय हो', 'AC SLEEPER  2 x 1', 'जय माता दी')[coat], ink, 'SemiBold', 1.5)
    l = Pane(-5.42, 5.42, .32, 3.22, 78, c); l.box(-5.42, .32, 5.42, .92, low); n = 7; w = 1.30
    if coat == 0:
        l.box(-5.42, 1.30, 5.42, 1.52, wave); l.box(-5.42, 1.14, 5.42, 1.20, (250, 246, 235))
        for k in range(n): h = -4.95 + k * w; l.glass(h, 1.72, h + w - .16, 2.52, .05, people=2); l.box(h, 2.1, h + w - .16, 2.125, (150, 150, 150)); l.box(h + (w - .16) / 2 - .012, 1.72, h + (w - .16) / 2 + .012, 2.52, (150, 150, 150))
    else:
        l.poly([(-5.42, .92), (-1.0, 1.0), (2.6, 1.72), (5.42, 1.80), (5.42, 1.40), (2.9, 1.30), (-.4, .72), (-5.42, .60)], wave); l.poly([(-5.42, 1.02), (-1.2, 1.10), (2.4, 1.78), (5.42, 1.88), (5.42, 1.82), (2.6, 1.72), (-1.0, 1.02), (-5.42, .94)], (236, 60, 130) if coat == 1 else (250, 210, 70)); l.box(-5.1, 1.92, 4.2, 2.66, (16, 17, 20), .06)
        for k in range(n): h = -4.98 + k * w; l.glass(h, 1.97, h + w - .07, 2.61, .03, wide=.0, people=2 if coat == 1 else 0)
        [l.box(-4.98 + k * w, 2.72, -4.98 + k * w + .9, 2.98, (24, 26, 30), .03) for k in range(n)] if coat == 2 else None
    l.glass(4.32, 1.60, 5.20, 2.52, .06, people=1); l.line([(4.22, .60), (4.22, 2.62), (5.26, 2.62), (5.26, .60)], (30, 30, 34), .02); [l.box(h, .42, h + 1.1, .86, None, .02, (40, 40, 44), .012) for h in (-1.9, -.7, .5, 1.7)]; [l.disc(h, .5, .62, (18, 18, 20)) for h in (3.35, -2.75)]
    if coat < 2: t = Pane(-2.1, 2.1, 0, .34, 78, c, .03); t.text(0, .17, .24, name, ink, wide=4.0)
    roof = tuple(int(q * .9) for q in c)
    def make(near):
        s = Shape(); r = 3 if near else 1; s.loft([(-5.40, 1.16, 1.06, .50, 2.98, .16), (-5.33, 1.24, 1.15, .38, 3.12, .18), (-5.1, 1.27, 1.19, .34, 3.18, .20), (4.95, 1.27, 1.19, .34, 3.18, .20), (5.22, 1.25, 1.16, .34, 3.12, .22), (5.38, 1.17, 1.02, .42, 2.94, .24)], r, panes=dict(front=f, rear=b, side=l), colour=roof, rough=.34, coat=.8, crease=46); wheels(s, near, hub, (196, 198, 202), (.28, .52), True)
        for x in (1, -1): s.lamp(x * 1.12, 1.50, -5.39 if abs(x) else 0, .13, .22, 2, RED, -1); s.disc(x * .85, .97, 5.375, .095, 1, LAMP, 1, 10 if near else 6); s.disc(x * 1.02, .97, 5.36, .07, 1, LAMP, 1, 8 if near else 6)
        # The name over the windows, readable from both sides.
        for x in (1, -1):
            v0, v1 = 2.74, 3.02; q = Shape(); X = lambda v: x * (1.27 + (1.19 - 1.27) * (v - .34) / 2.84 + .008); P = [(X(v0), 0, -2.1), (X(v1), .34, -2.1), (X(v1), .34, 2.1), (X(v0), 0, 2.1)]; z = np.array([0, v0, -.3])
            if coat != 2: q.faces(P, [(0, 1, 2, 3) if x > 0 else (3, 2, 1, 0)], panes=dict(side=t), rough=.34, coat=.8, mirror=False); q.v = [np.array([p[0], p[1] * (v1 - v0) / .34, p[2]]) for p in q.v]; s.take(q, z)
        if near:
            s.both(1.22, 1.46, 2.60, 2.66, 5.20, 5.40, colour=DARK, coat=.2); s.both(1.32, 1.50, 2.08, 2.64, 5.36, 5.44, colour=DARK, coat=.5)
            if coat == 0: s.both(.92, .95, 3.18, 3.42, -4.6, 2.6, colour=(170, 172, 176), coat=.2); [s.box(-.95, .95, 3.40, 3.43, z, z + .04, colour=(170, 172, 176), coat=.2) for z in np.arange(-4.6, 2.7, 1.2)]; [s.box(*q, colour=k, coat=.05, rough=.9) for q, k in (((-.8, -.1, 3.18, 3.60, -3.9, -2.7), (120, 60, 40)), ((.05, .8, 3.18, 3.52, -3.6, -2.5), (50, 80, 110)), ((-.7, .2, 3.18, 3.50, -1.6, -.4), (90, 90, 60)))]
            else: s.loft([(-1.6, .70, .62, 3.12, 3.38, .1), (1.2, .70, .62, 3.12, 3.38, .1)], 2, colour=(214, 216, 218) if coat == 1 else roof, coat=.4)
        return s
    return make

# --- Vans and rickshaws --------------------------------------------------------------------------------------------------
def van(coat):
    hub = (.70, 1.42, .70, -1.28, .32); c, number, word = [((226, 228, 228), 'KA 03 MJ 6421', ''), ((246, 178, 20), 'TN 09 CK 1907', 'JHATPAT'), ((246, 247, 247), 'DL 1C AA 0108', 'AMBULANCE')][coat]; ink = (30, 30, 34) if coat == 1 else (206, 24, 28)
    f = Pane(-.86, .86, .24, 1.96, 150, c); f.box(-.86, .24, .86, .52, (44, 46, 50)); f.glass(-.72, 1.10, .72, 1.72, .07, people=2); f.box(-.40, .60, .40, .78, (26, 28, 30), .04); [f.lamp(q * .64, .74, .10) for q in (-1, 1)]; f.plate(0, .40, number, .46, (250, 250, 250) if coat != 1 else (244, 196, 20))
    if coat == 2: q = Pane(-.6, .6, 0, .22, 150, c, 0); Pane.all.remove(q); q.text(0, .11, .15, 'AMBULANCE', ink, 'SemiBold', 1.0); f.im.paste(q.im.transpose(Image.FLIP_LEFT_RIGHT), tuple(map(int, f.p(-.6, 1.05)))); f.d = ImageDraw.Draw(f.im)
    if coat == 1: f.text(0, .94, .13, word, ink, wide=.9)
    b = Pane(-.86, .86, .24, 1.96, 180, c); b.box(-.86, .24, .86, .50, (44, 46, 50)); b.line([(-.80, .52), (-.80, 1.88), (.80, 1.88), (.80, .52)], tuple(int(q * .7) for q in c), .012); b.glass(-.66, 1.20, .66, 1.70, .06, people=0 if coat else 3); [b.tail(q * .77, .98, .11, .34) for q in (-1, 1)]; b.plate(0, .72, number, .48, (250, 250, 250) if coat != 1 else (244, 196, 20)); b.box(-.2, .84, .2, .88, (40, 40, 44), .01)
    if coat == 0: b.text(0, 1.02, .10, 'मेरा भारत महान', (30, 60, 130), wide=.9); b.disc(.56, 1.12, .001, c)
    if coat == 1: b.text(0, 1.03, .16, 'JHATPAT DELIVERY', ink, wide=1.2)
    if coat == 2: b.text(0, 1.04, .14, 'AMBULANCE', ink, 'SemiBold', 1.0); b.box(-.86, .54, .86, .62, ink)
    l = Pane(-2.16, 2.16, .24, 1.96, 100, c); l.box(-2.16, .24, 2.16, .36, (44, 46, 50)); l.glass(.72, 1.12, 1.32, 1.70, .05, people=1); l.line([(.62, .44), (.62, 1.82)], tuple(int(q * .6) for q in c), .014); l.line([(1.42, .44), (1.42, 1.1)], tuple(int(q * .6) for q in c), .014); l.line([(-.62, .44), (-.62, 1.82)], tuple(int(q * .6) for q in c), .014); [l.disc(h, .32, .41, (20, 20, 22)) for h in (1.42, -1.28)]; l.box(.70, .96, .86, .99, (40, 40, 44))
    if coat == 0: l.glass(-.54, 1.12, .54, 1.70, .05, people=2); l.glass(-1.92, 1.12, -.72, 1.70, .05, people=2); l.box(-2.16, .86, 2.16, .90, (150, 154, 160))
    if coat == 1: l.poly([(-2.16, .70), (.55, 1.0), (.55, 1.12), (-2.16, .82)], (30, 30, 34))
    if coat == 2: l.box(-2.16, .74, 2.16, .88, ink); l.glass(-.54, 1.20, .30, 1.70, .05); l.box(-1.36, 1.22, -1.16, 1.68, (20, 130, 70)); l.box(-1.49, 1.35, -1.03, 1.55, (20, 130, 70))
    if coat == 1: word_ = Pane(-.72, .72, 0, .34, 100, c, .03); word_.text(0, .18, .26, word, ink, wide=1.36)
    def make(near):
        s = Shape(); r = 3 if near else 1; s.loft([(-2.13, .80, .68, .34, 1.80, .10), (-2.04, .86, .74, .26, 1.90, .14), (.62, .86, .74, .26, 1.92, .14), (1.06, .86, .74, .26, 1.84, .14), (1.62, .86, .82, .26, 1.16, .12), (2.02, .84, .80, .26, .98, .12), (2.13, .76, .70, .32, .86, .10)], r, panes=dict(front=f, rear=b, side=l), colour=c, rough=.32, coat=.8, crease=48); wheels(s, near, hub, (170, 174, 178), (.19, .19))
        for x in (1, -1): s.disc(x * .62, .74, 2.137, .08, 1, LAMP, 1, 10 if near else 6); s.lamp(x * .745, .92, -2.12, .08, .17, 2, RED, -1)
        if coat == 1:
            for x in (1, -1): q = Shape(); X = lambda v: x * (.86 - .12 * (v - .26) / 1.64 + .008); P = [(X(1.22), 0, -.72), (X(1.56), .34, -.72), (X(1.56), .34, .72), (X(1.22), 0, .72)]; q.faces(P, [(0, 1, 2, 3) if x > 0 else (3, 2, 1, 0)], panes=dict(side=word_), rough=.32, coat=.8, mirror=False); s.take(q, (0, 1.22, -1.0))
        if coat == 2: s.box(-.5, .5, 1.88, 2.02, .55, .75, colour=(190, 20, 24), coat=.7); s.box(.02, .5, 1.89, 2.03, .54, .76, colour=(30, 70, 200), coat=.7)
        if near: s.both(.80, 1.02, 1.12, 1.28, 1.10, 1.18, colour=DARK, coat=.4)
        if near and coat == 0: s.both(.55, .58, 1.90, 2.0, -1.6, .4, colour=(60, 60, 64), coat=.2); [s.box(-.58, .58, 1.98, 2.0, z, z + .04, colour=(60, 60, 64), coat=.2) for z in (-1.5, -.6, .3)]
        return s
    return make

def auto(coat):
    hub = (0, 1.02, .56, -.82, .24); c, hood, number = [((24, 120, 62), (246, 196, 24), 'DL 1R T 5786'), ((22, 22, 24), (246, 190, 16), 'MH 02 VA 3110')][coat]; trim = hood
    b = Pane(-.72, .72, .22, 1.80, 200, c); b.box(-.72, .98, .72, 1.80, hood); b.glass(-.36, 1.26, .36, 1.50, .05, people=2); b.line([(-.70, 1.0), (.70, 1.0)], (30, 30, 32), .03); b.text(0, 1.64, .11, ('माँ का आशीर्वाद', 'आई एकवीरा')[coat], (160, 20, 24), wide=1.0); b.text(0, 1.13, .10, ('DILLI MERI JAAN', 'HORN OK PLEASE')[coat], (24, 60, 36) if coat == 0 else (30, 30, 34), wide=1.1); [b.tail(q * .60, .70, .10, .22) for q in (-1, 1)]; b.plate(0, .56, number, .46); b.text(0, .82, .10, 'CNG' if coat == 0 else 'MUMBAI', (250, 214, 60), wide=.6); b.box(-.72, .22, .72, .32, (40, 42, 44)); [b.flower(q * .56, 1.30, .08, (206, 40, 60)) for q in (-1, 1)]
    f = Pane(-.72, .72, .22, 1.80, 150, c); f.box(-.72, 1.52, .72, 1.80, hood); f.glass(-.52, .98, .52, 1.48, .05, people=0); f.disc(.02, 1.14, .10, (20, 16, 16), .12); f.disc(.02, .96, .19, (60, 60, 40), .12); f.text(0, 1.64, .12, ('ON CALL', 'TAXI')[coat], (20, 20, 22), wide=.7); f.lamp(0, .78, .11); f.box(-.72, .86, -.42, .94, hood); f.box(.42, .86, .72, .94, hood); f.plate(0, .58, number, .40); [f.flower(-.4 + k * .1, .96 - .05 * math.sin(math.pi * k / 8), .035, (250, 140, 10) if k % 2 else (250, 214, 40), (180, 40, 10), 6) for k in range(9)]
    l = Pane(-1.40, 1.40, .22, 1.80, 120, c); l.box(-1.40, 1.50, 1.40, 1.80, hood); l.box(-1.40, .98, -.66, 1.56, hood); l.box(-.64, .92, .74, 1.50, (18, 17, 18), .05); l.disc(-.30, 1.26, .10, (70, 50, 40), .12); l.disc(-.30, 1.02, .20, (150, 60, 70), .16); l.disc(.42, 1.30, .10, (74, 52, 42), .12); l.disc(.42, 1.06, .18, (150, 140, 100), .16); l.box(-.64, .84, .74, .92, hood); l.box(.74, .92, .80, 1.52, (30, 30, 32)); l.disc(-.82, .24, .33, (16, 16, 18)); l.box(-1.1, .66, .6, .70, hood); l.text(-.05, .76, .001, ' ', c)
    def make(near):
        s = Shape(); r = 3 if near else 1; s.loft([(-1.38, .62, .58, .34, 1.52, .12), (-1.28, .70, .66, .28, 1.68, .18), (-.5, .70, .66, .24, 1.77, .16), (.66, .68, .64, .24, 1.76, .16), (.90, .60, .58, .26, 1.66, .16), (1.18, .42, .46, .34, 1.06, .16), (1.36, .20, .22, .46, .88, .12)], r, panes=dict(front=f, rear=b, side=l), colour=hood, rough=.5, coat=.35, crease=50); s.wheel(8, 0, .24, 1.02, .24, .11, (150, 154, 158), 14 if near else 8); s.wheel(11, .56, .24, -.82, .24, .12, (150, 154, 158), 14 if near else 8); s.wheel(10, -.56, .24, -.82, .24, .12, (150, 154, 158), 14 if near else 8)
        s.disc(0, .78, 1.40, .095, 1, LAMP, 1, 10 if near else 6); [s.lamp(x * .575, .665, -1.392, .075, .1, 2, RED, -1) for x in (1, -1)]
        if near: s.both(.62, .84, 1.06, 1.20, .84, .88, colour=DARK, coat=.3); s.box(-.09, .09, .44, .52, .82, 1.28, colour=c, coat=.4)
        return s
    return make

# --- Everyday cars of Car Studio ------------------------------------------------------------------------------------------
def studio():
    """cars.bin.gz, written by carstudio/Export.cs: for each car near and far its size, its wheels, and its parts by material."""
    import gzip, struct
    b = gzip.open(HERE + '/carstudio/cars.bin.gz').read(); at = [0]
    def g(f): r = struct.unpack_from('<' + f, b, at[0]); at[0] += struct.calcsize('<' + f); return r if len(r) > 1 else r[0]
    out = {}
    for _ in range(g('i')):
        l = b[at[0]]; name = b[at[0] + 1:at[0] + 1 + l].decode(); at[0] += 1 + l; size = g('3f'); wheels_ = [g('4f') for _ in range(g('i'))]; body = None
        for _ in range(g('i')):
            w, n = g('i'), g('i'); v = np.frombuffer(b, '<f4', n * 6, at[0]).reshape(n, 6)[:, :3]; at[0] += n * 24; parts = {}
            for _ in range(g('i')): s, m = g('i'), g('i'); parts[s] = np.frombuffer(b, '<i4', m, at[0]).reshape(-1, 3); at[0] += m * 4
            if w < 0: body = (v, parts)
        out[name] = (size, wheels_, body)
    return out
PAINT, ACCENT, GLASS, TRIM, CHROME, TIRE, RIM, HEAD, TAIL, SEAT = range(10)
LOOKS = {PAINT: dict(paint=True, rough=.30, coat=.9), ACCENT: dict(colour=(26, 27, 29), rough=.5, coat=.3), GLASS: dict(colour=(16, 20, 24), rough=.08, coat=1.), TRIM: dict(colour=(24, 24, 26), rough=.7, coat=.05), CHROME: dict(colour=(186, 188, 192), rough=.22, metal=.9, coat=.4), HEAD: dict(colour=(236, 240, 246), rough=.15, coat=1., kind=1), TAIL: dict(colour=(96, 4, 6), rough=.2, coat=1., kind=2), SEAT: dict(colour=(30, 28, 26), rough=.9, coat=0.)}
def everyday(name, cars, crate=None):
    """near: 2 next to the eye, 1 the low shape of Car Studio, 0 far away. Fewer edges come from fast-simplification (MIT)."""
    import fast_simplification
    def make(near):
        size, w, (v, parts) = cars[name + (' near' if near == 2 else ' far')]; s = Shape(); keep = {PAINT: 2700, ACCENT: 300, GLASS: 9999, TRIM: 520, CHROME: 112, HEAD: 140, TAIL: 140, SEAT: 60} if near == 2 else {k: 9999 for k in range(10)} if near else {PAINT: 420, ACCENT: 40, GLASS: 9999, TRIM: 70, HEAD: 24, TAIL: 24}
        for k, t in parts.items():
            if not keep.get(k): continue
            q, inv = np.unique(np.round(v[t].reshape(-1, 3), 4), axis=0, return_inverse=True); f = inv.reshape(-1, 3); f = f[(f[:, 0] != f[:, 1]) & (f[:, 1] != f[:, 2]) & (f[:, 0] != f[:, 2])]
            if len(f) > keep[k]: q, f = fast_simplification.simplify(q.astype(np.float32), f.astype(np.int32), target_count=keep[k], agg=4)
            look = dict(LOOKS[k]); look.update(dict(colour=crate, rough=.5) if k == ACCENT and crate else {}); s.faces(q, [tuple(int(i) for i in x) for x in f], crease=42 if near == 2 else 32 if near else 50, **look)
        r = w[0][3]; x, zf, zr = abs(w[0][0]), max(q[2] for q in w), min(q[2] for q in w); wheels(s, near == 2, (x, zf, x, zr, r), (178, 180, 184), (r * .64, r * .64)); return s
    return make

def again(home):
    """Only the cars of Car Studio anew: the painted trucks and buses and their picture stay as they are."""
    import json, struct
    b = open(home + '/World/Traffic.apx', 'rb').read(); n = struct.unpack('<i', b[4:8])[0]; d = b[8 + n:]; file = apx.File()
    for m in json.loads(b[8:8 + n])['meshes']:
        if m['name'].split(' ')[0] in STUDIO: continue
        m['at'], m['indexAt'] = file._put(d[m['at']:m['at'] + m['vertices'] * m['stride']]), file._put(d[m['indexAt']:m['indexAt'] + m['indices'] * (4 if m['wide'] else 2)]); file.meshes.append(m)
    cars = studio()
    for n in STUDIO: m = everyday(n, cars, (226, 226, 220) if n == 'box' else None); print(f'{n:10}', *[m(k).put(file, f'{n} 0 {what}') for k, what in ((2, 'near'), (1, 'mid'), (0, 'far'))])
    print('bytes', file.save(home + '/World/Traffic.apx'))
STUDIO = ('sedan', 'hatch', 'suv', 'sport', 'pickup', 'mover', 'box')

def main(home):
    kinds = [('auto', auto, 2), ('van', van, 3), ('truck', truck, 3), ('tanker', tanker, 2), ('bus', bus, 3)]; made = [(f'{n} {i}', m(i)) for n, m, k in kinds for i in range(k)]; cars = studio(); made += [(f'{n} 0', everyday(n, cars, (226, 226, 220) if n == 'box' else None)) for n in STUDIO]; pic = sheet(); pic.save(home + '/Textures/traffic.jpg', quality=92, subsampling=0); file = apx.File()
    for n, m in [q for q in made if q[0].split(' ')[0] in STUDIO]: [m(k).put(file, f'{n} {what}') for k, what in ((2, 'near'), (1, 'mid'), (0, 'far'))]
    for n, m in [q for q in made if q[0].split(' ')[0] not in STUDIO]: a, b = m(True).put(file, n + ' near'), m(False).put(file, n + ' far'); print(f'{n:10} {a:5} {b:5}')
    print('bytes', file.save(home + '/World/Traffic.apx'), 'picture', os.path.getsize(home + '/Textures/traffic.jpg'))
if __name__ == '__main__': a = [x for x in sys.argv[1:] if x != 'everyday']; (again if 'everyday' in sys.argv else main)(a[0] if a else HERE + '/../../Assets/ApexDrive')
