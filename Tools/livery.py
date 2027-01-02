"""Dresses the vehicles of the work: taxi, police car, ambulance, city bus, box truck, and a parcel van for the traffic. Writes their shapes (World/Livery.apx) and one picture for all of them (Textures/livery.jpg).
python3 livery.py [ASSETS]      ASSETS: Assets/ApexDrive
The bodies are those that the game has already: VOLTA and HAMMER of Cars.apx, "mover" and "box" of Traffic.apx; the city bus is built here. Each painted corner gets its place on the picture, straight from the side, from above,
from before or from behind, so the words lie on the metal and the whole vehicle stays one shape and one draw. Lamps of a light bar have kind 6 (left, red) and 7 (right, blue), signs that shine have kind 6, see Racer.shader.
All companies are made up. The ambulance says RESCUE: the red cross is a protected sign and no decoration."""
import json, math, os, struct, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFont
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE); sys.path.insert(0, HERE + '/endless')
import apx, vehicles
from vehicles import Pane, Shape, FONTS, wheels, LAMP, RED, DARK
vehicles.WIDE, vehicles.HIGH = 2048, 2048
TYPES = {'Float32': ('<f4', 4), 'Float16': ('<f2', 2), 'UNorm8': ('u1', 1), 'SNorm8': ('i1', 1), 'UNorm16': ('<u2', 2)}

def read(path):
    """The shapes of an .apx file: name -> dict of arrays."""
    b = open(path, 'rb').read(); n = struct.unpack('<i', b[4:8])[0]; d = b[8 + n:]; out = {}
    for m in json.loads(b[8:8 + n])['meshes']:
        raw = np.frombuffer(d, np.uint8, m['vertices'] * m['stride'], m['at']).reshape(m['vertices'], m['stride']); at = 0; a = {}
        for what, kind, k in m['attributes']:
            t, s = TYPES[kind]; v = np.frombuffer(raw[:, at:at + s * k].tobytes(), t).reshape(-1, k).astype(float); at += s * k; a[what] = v / 255 if kind == 'UNorm8' else np.maximum(v / 127, -1) if kind == 'SNorm8' else v / 65535 if kind == 'UNorm16' else v
        a['tri'] = np.frombuffer(d, '<u4' if m['wide'] else '<u2', m['indices'], m['indexAt']).reshape(-1, 3).astype(int); out[m['name'].replace('/', ' ')] = a
    return out

# --- Drawing -------------------------------------------------------------------------------------------------------
BLACK, WHITE_, INK = (14, 15, 18), (236, 238, 240), (20, 22, 26)
def word(p, h, v, high, t, c, kind='BoldItalic', wide=None, turn=0, edge=None, mirror=False):
    """Letters in the middle of (h, v), high: of the capitals, metres. turn: 90, 180, 270 degrees; mirror: to be read in a mirror."""
    s = max(6, round(high * p.k * 1.42)); f = ImageFont.truetype(FONTS + kind + '.ttf', s)
    while wide and p.d.textlength(t, font=f) > wide * p.k and s > 6: s -= 1; f = ImageFont.truetype(FONTS + kind + '.ttf', s)
    w, u = int(p.d.textlength(t, font=f) + s), int(s * 1.5); m = Image.new('L', (w, u), 0); ImageDraw.Draw(m).text((w / 2, u / 2), t, font=f, fill=255, anchor='mm', stroke_width=0); e = None
    if edge: e = Image.new('L', (w, u), 0); ImageDraw.Draw(e).text((w / 2, u / 2), t, font=f, fill=255, anchor='mm', stroke_width=max(1, round(edge[1] * p.k)))
    def put(q, colour):
        if mirror: q = q.transpose(Image.FLIP_LEFT_RIGHT)
        if turn: q = q.rotate(turn, expand=True)
        x, y = p.p(h, v); p.im.paste(Image.new('RGB', q.size, colour), (round(x - q.width / 2), round(y - q.height / 2)), q)
    if e: put(e, edge[0])
    put(m, c); p.d = ImageDraw.Draw(p.im)
def checker(p, h0, h1, v, u, a, b, rows=2):
    s = u / rows; n = int(round(abs(h1 - h0) / s)); w = (h1 - h0) / n; p.box(h0, v, h1, v + u, a)
    for r in range(rows):
        for k in range(n):
            if (k + r) % 2: p.box(h0 + k * w, v + r * s, h0 + (k + 1) * w, v + (r + 1) * s, b)
class Side:
    """One side of a vehicle, drawn with z to the front, whichever hand it is: words stay readable on both."""
    def __init__(self, z0, z1, v0, v1, ppm, c): self.both = [(s, Pane(min(z0 * s, z1 * s), max(z0 * s, z1 * s), v0, v1, ppm, c, .012)) for s in (1, -1)]
    def box(self, z0, v0, z1, v1, c, r=0, **k): [p.box(z0 * s, v0, z1 * s, v1, c, r, **k) for s, p in self.both]
    def poly(self, pts, c): [p.poly([(z * s, v) for z, v in pts], c) for s, p in self.both]
    def word(self, z, v, high, t, c, kind='BoldItalic', **k): [word(p, z * s, v, high, t, c, kind, **k) for s, p in self.both]
    def checker(self, z0, z1, *a): [checker(p, min(z0 * s, z1 * s), max(z0 * s, z1 * s), *a) for s, p in self.both]
    def each(self, f): [f(p, s) for s, p in self.both]
    right = property(lambda q: q.both[0][1]); left = property(lambda q: q.both[1][1])
FRESH = .012
def pane(h, v0, v1, ppm, c): return Pane(-h, h, v0, v1, ppm, c, FRESH)

# --- From a body to a dressed one ----------------------------------------------------------------------------------
def dress(m, side, top, front, rear, steep=.62, ends=.80, panel=None, plain=None):
    """Gives every painted corner of a body its place on the picture. panel: turns glass into metal where it says so; plain: painted parts that keep the colour of the file."""
    P, N, C, L, T = m['Position'], m['Normal'], m['Color'].copy(), m['TexCoord0'].copy(), m['tri']; kind = np.floor(L[:, 3] * 16 + .5); s = Shape(); known = {}; dark = (kind == 4) | (kind == 0) & (C[:, :3].max(1) < .12) & (C[:, 3] < .12)
    face = np.cross(P[T[:, 1]] - P[T[:, 0]], P[T[:, 2]] - P[T[:, 0]]); size = np.linalg.norm(face, axis=1); U = face / np.maximum(size, 1e-12)[:, None]
    mean = N[T][:, :, :3].mean(1); mean /= np.maximum(np.linalg.norm(mean, axis=1), 1e-9)[:, None]; U = np.where((size < 1e-9)[:, None], mean, U); U *= np.where((U * mean).sum(1) < 0, -1, 1)[:, None]
    for t, u in zip(T, U):
        mid = P[t].mean(0); k = kind[t[0]]; paint = L[t, 2].mean() > .5 and k in (0, 5); metal = panel is not None and dark[t[0]] and panel(mid, u)
        if plain is not None and paint and plain(mid, u): paint = False
        q = None
        if paint or metal: q = front if u[2] > ends else rear if u[2] < -ends else top if u[1] > steep else side.right if u[0] > 0 else side.left
        ids = []
        for i in t:
            key = (i, id(q), metal); j = known.get(key)
            if j is None:
                j = known[key] = len(s.v); p = P[i]; h, v = (0, 0) if q is None else (-p[0], p[1]) if q is front else (p[0], p[1]) if q is rear else (p[0], p[2]) if q is top else (p[2], p[1]) if q is side.right else (-p[2], p[1])
                s.v.append(p); s.n.append(N[i]); s.c.append([.98, .98, .98, .3] if metal else C[i]); s.l.append([0, .8, 1, 0] if metal else [0 if q else L[i, 0], L[i, 1], 1 if q else L[i, 2], 0 if q else L[i, 3]]); s.uv.append((q, h, v))
            ids.append(j)
        s.t.append(tuple(ids))
    return s
def join(a, b): n = len(a.v); a.v += b.v; a.n += b.n; a.c += b.c; a.l += b.l; a.uv += b.uv; a.t += [(i + n, j + n, k + n) for i, j, k in b.t]; return a
def roof(m, z, x=.4):
    """How high the body is there: straight down on its faces."""
    P, high = m['Position'], 0
    for t in m['tri']:
        a, b, c = P[t][:, [0, 2, 1]]; d = (b[1] - c[1]) * (a[0] - c[0]) + (c[0] - b[0]) * (a[1] - c[1])
        if abs(d) < 1e-9: continue
        for e in (-x, x):
            u = ((b[1] - c[1]) * (e - c[0]) + (c[0] - b[0]) * (z - c[1])) / d; v = ((c[1] - a[1]) * (e - c[0]) + (a[0] - c[0]) * (z - c[1])) / d
            if u >= 0 and v >= 0 and u + v <= 1: high = max(high, u * a[2] + v * b[2] + (1 - u - v) * c[2])
    return high

def bar(y, z, half, near, deep=.13, high=.105):
    """A light bar across the roof: lamps left red, right blue, a white piece between them."""
    s = Shape(); y += .025; s.box(-half, half, y, y + .03, z - deep, z + deep, colour=(22, 23, 26), coat=.3, rough=.5)
    if near: s.both(half * .62, half * .74, y - .07, y, z - .05, z + .05, colour=(22, 23, 26), coat=.2)
    n = 4 if near else 1; w = (half - .14) / n
    for e in (-1, 1):
        for k in range(n):
            a = .14 + k * w; b = a + w - (.018 if near else 0); x0, x1 = (a, b) if e > 0 else (-b, -a); s.box(x0, x1, y + .03, y + high, z - deep * .92, z + deep * .92, colour=(40, 70, 210) if e > 0 else (200, 24, 22), coat=.9, rough=.18, kind=7 if e > 0 else 6)
    s.box(-.13, .13, y + .03, y + high * .9, z - deep * .8, z + deep * .8, colour=(214, 218, 222), coat=.8, rough=.25); return s

def sign(y, z, near, p, q):
    """The sign on the roof of a taxi: p the words on its front and back, q its ends. It shines as a whole."""
    s = Shape(); y += .02; s.box(-.30, .30, y, y + .03, z - .09, z + .09, colour=(22, 23, 26), coat=.3); k = dict(panes=dict(front=p, rear=p, side=q, top=q), coat=.7, rough=.3, kind=6)
    low = [(-.29, 0, -.085), (.29, 0, -.085), (.29, 0, .085), (-.29, 0, .085)]; high = [(-.27, .145, -.045), (.27, .145, -.045), (.27, .145, .045), (-.27, .145, .045)]; P = [(a, 0 if b == 0 else b, c) for a, b, c in low + high]
    s2 = Shape(); s2.faces(P, [(0, 4, 5, 1), (2, 6, 7, 3), (1, 5, 6, 2), (3, 7, 4, 0), (4, 7, 6, 5)], crease=20, **k); s2.v = [np.array([v[0], v[1] + y + .03, v[2] + z]) for v in s2.v]; return join(s, s2)

def board(s, x0, x1, y0, y1, z, way, p):
    """A board of lit letters. way: 1 looks ahead, -1 back."""
    q = [(x0, y0, z), (x0, y1, z), (x1, y1, z), (x1, y0, z)]; q = q if way < 0 else q[::-1]; b = Shape(); b.faces(q, [(0, 1, 2, 3)], panes=dict(front=p, rear=p), coat=.5, rough=.3, kind=6); b.uv = [(pn, h, v - y0) for pn, h, v in b.uv]; return join(s, b)

# --- The vehicles --------------------------------------------------------------------------------------------------
def cab(cars):
    c, dark, h = (250, 184, 12), (22, 22, 24), 2.36; s = Side(-h, h, .12, 1.44, 148, c); s.box(-h, .12, h, .33, dark); s.checker(-1.95, 1.62, .78, .13, (250, 246, 232), dark, 2); s.box(-1.95, .765, 1.62, .778, dark); s.box(-1.95, .912, 1.62, .925, dark)
    s.word(.46, .57, .15, 'CITY CAB', dark, wide=.92); s.word(-.66, .57, .15, 'TAXI', dark, 'SemiBold', wide=.6); s.word(-1.93, .60, .10, '07', dark, 'SemiBold')
    t = Pane(-1.0, 1.0, -h, h, 120, c, FRESH); word(t, 0, 1.50, .20, 'CITY CAB', dark, turn=180, wide=1.2); word(t, 0, -.72, .34, '07', dark, 'SemiBold'); f = pane(1.0, .12, 1.44, 130, c); f.box(-1, .12, 1, .24, dark); b = pane(1.0, .12, 1.44, 140, c); b.box(-1, .12, 1, .26, dark); word(b, 0, .93, .11, 'CITY CAB', dark, wide=.8); word(b, .58, .60, .07, 'CALL 2007', dark, 'SemiBold', wide=.5)
    p = Pane(-.3, .3, 0, .15, 400, (255, 214, 70), 0); p.box(-.3, 0, .3, .012, dark); p.box(-.3, .138, .3, .15, dark); word(p, 0, .075, .098, 'TAXI', (16, 16, 18), 'SemiBold'); q = Pane(-.3, .3, 0, .15, 60, (255, 214, 70), 0)
    def make(k): return join(dress(cars['volta ' + k], s, t, f, b), sign(roof(cars['volta near'], -.18, .25), -.18, k == 'near', p, q))
    return make

def patrol(cars):
    c, white, blue, gold, h = (15, 17, 22), (232, 234, 237), (26, 74, 168), (226, 176, 52), 2.50; s = Side(-h, h, .10, 1.42, 152, c)
    # White doors and roof, the rest black, a blue line with a gold edge over the whole length.
    s.poly([(-.98, .10), (.90, .10), (.72, 1.02), (.30, 1.42), (-1.2, 1.42), (-1.15, 1.0)], white); s.poly([(-h, .80), (h, .74), (h, .69), (-h, .73)], blue); s.poly([(-h, .815), (h, .752), (h, .742), (-h, .80)], gold)
    s.word(-.02, .52, .25, 'POLICE', (18, 32, 78), wide=1.25); s.word(-2.02, .57, .12, '112', white, 'SemiBold'); s.word(2.07, .53, .10, '21', white, 'SemiBold')
    t = Pane(-1.02, 1.02, -h, h, 128, c, FRESH); t.poly([(-1.02, -1.2), (1.02, -1.2), (1.02, .34), (.7, .40), (-.7, .40), (-1.02, .34)], white); word(t, 0, -.62, .40, '21', c, 'SemiBold'); word(t, 0, 2.02, .24, 'POLICE', white, turn=180, wide=1.3); [word(t, q * .60, 1.35, .17, 'POLICE', white, turn=90 * q, wide=.7) for q in (-1, 1)]; word(t, 0, -2.18, .15, 'POLICE', white, wide=.9)
    f = pane(1.02, .10, 1.42, 130, c); word(f, 0, .42, .09, '', white); b = pane(1.02, .10, 1.42, 150, c); word(b, 0, .80, .12, 'POLICE', white, wide=.8); b.poly([(-1.02, .30), (1.02, .30), (1.02, .33), (-1.02, .33)], blue)
    def make(k): m = cars['muscle ' + k]; o = dress(m, s, t, f, b); return join(o, bar(roof(cars['muscle near'], -.22), -.22, .58, k == 'near'))
    return make

def blind(p, u):
    """Behind the doors of the driver a van for work has metal where the other one has windows."""
    return p[2] < .28 and abs(p[0]) > .7 and u[2] > -.5
def medic(rides):
    c, red, h = (242, 243, 244), (214, 32, 26), 2.56; lime = (206, 226, 40); s = Side(-h, h, .15, 2.14, 128, c)
    # Squares of two colours along the side, as rescue cars wear them, and a red band above.
    s.checker(-2.56, 2.56, .42, .44, red, lime, 2); s.box(-h, .15, h, .30, (52, 54, 58)); s.box(-2.3, 1.86, 1.22, 1.99, red); s.word(-.62, 1.44, .42, 'RESCUE', red, wide=1.9); s.word(-.62, 1.10, .13, 'EMERGENCY  112', (24, 46, 96), 'SemiBold', wide=1.6); s.word(1.52, 1.10, .11, '14', red, 'SemiBold')
    t = Pane(-1.02, 1.02, -h, h, 96, c, FRESH); t.box(-.62, -2.1, .62, -2.0, red); word(t, 0, -.5, .55, '14', red, 'SemiBold'); t.box(-.62, .9, .62, 1.0, red); f = pane(1.04, .15, 2.14, 128, c); f.box(-1.04, .15, 1.04, .30, (52, 54, 58)); word(t, 0, 2.19, .19, 'RESCUE', red, wide=1.2, turn=180, mirror=True); checker(f, -1.04, -.78, .42, .26, red, lime, 2); checker(f, .78, 1.04, .42, .26, red, lime, 2)
    b = pane(1.04, .15, 2.14, 140, c); b.box(-1.04, .15, 1.04, .30, (52, 54, 58))
    for k in range(-7, 8): b.poly([(k * .2, .42), (k * .2 + .1, .42), (k * .2 + .1 + (.34 if k >= 0 else -.34), .86), (k * .2 + (.34 if k >= 0 else -.34), .86)], red if k % 2 else lime)
    word(b, 0, 1.02, .16, 'RESCUE', red, wide=1.2); b.box(-1.04, 1.86, 1.04, 1.99, red)
    def make(k): m = rides['mover 0 ' + k]; o = dress(m, s, t, f, b, panel=blind); y = roof(rides['mover 0 near'], 1.0); return join(join(o, bar(y, 1.0, .74, k == 'near', .15, .13)), bar(y, -1.95, .5, False, .09, .09))
    return make

def parcel(rides):
    c, pink, h = (250, 250, 250), (246, 96, 30), 2.56; navy = (28, 34, 76); s = Side(-h, h, .15, 2.14, 84, navy); s.poly([(-h, .15), (.2, .15), (1.1, 2.14), (-h, 2.14)], pink); s.poly([(.2, .15), (.42, .15), (1.32, 2.14), (1.1, 2.14)], c); s.word(-1.0, 1.52, .32, 'QUICKPOST', c, wide=2.1); s.word(-1.1, 1.16, .11, 'AT YOUR DOOR BEFORE YOU ARE', c, 'SemiBold', wide=2.0); s.box(-h, .15, h, .28, (40, 42, 46))
    t = Pane(-1.02, 1.02, -h, h, 56, pink, FRESH); f = pane(1.04, .15, 2.14, 84, navy); word(t, 0, 2.19, .17, 'QUICKPOST', c, wide=1.4, turn=180); b = pane(1.04, .15, 2.14, 90, pink); word(b, 0, .70, .17, 'QUICKPOST', c, wide=1.5); word(b, 0, .50, .08, 'PARCELS DAY AND NIGHT', c, 'SemiBold', wide=1.3)
    def make(k): return dress(rides['mover 0 ' + k], s, t, f, b, panel=blind)
    return make

def hauler(rides):
    c, green, sand, h = (240, 241, 238), (14, 92, 84), (244, 168, 46), 3.32; s = Side(-h, h, .22, 3.16, 106, green); s.box(-h, .22, h, .36, (30, 32, 35))
    # The box: white with a wide band that climbs to the front. Ribs of the walls every 60 centimetres.
    s.box(-h, 1.08, .42, 3.16, c); [s.box(-3.2 + k * .6, 1.14, -3.2 + k * .6 + .014, 3.1, (208, 211, 210)) for k in range(7)]; s.poly([(-h, 1.35), (.42, 2.05), (.42, 2.55), (-h, 1.85)], green); s.poly([(-h, 1.25), (.42, 1.95), (.42, 2.03), (-h, 1.33)], sand); s.word(-1.45, 2.62, .40, 'NORTHLINE', green, wide=3.1); s.word(-1.5, 1.20, .12, 'FREIGHT FOR THE COAST', (60, 66, 70), 'SemiBold', wide=2.2); s.word(.86, .78, .13, 'NORTHLINE', c, wide=.86); s.box(.42, 1.06, h, 1.11, sand)
    t = Pane(-1.17, 1.17, -h, h, 62, c, FRESH); t.box(-1.17, .44, 1.17, h, green); word(t, 0, -1.4, .62, 'NL 8', green, 'SemiBold'); f = pane(1.17, .22, 3.16, 104, green); f.box(-1.17, 2.46, 1.17, 3.16, c); word(f, 0, 2.80, .22, 'NORTHLINE', green, wide=1.9); f.box(-1.17, 1.10, 1.17, 1.15, sand)
    b = pane(1.17, .22, 3.16, 116, c); b.box(-1.17, .22, 1.17, 1.04, green); b.stripes(-1.17, .42, 1.17, .56, (240, 60, 30), (244, 244, 240), .2); b.box(-.012, 1.1, .012, 3.1, (90, 94, 98)); [b.box(q * .5 - .02, 1.1, q * .5 + .02, 3.1, (150, 154, 158)) for q in (-1, 1)]; [b.box(q * .5 - .07, 1.62, q * .5 + .07, 1.70, (80, 84, 88)) for q in (-1, 1)]; word(b, 0, 2.62, .26, 'NORTHLINE', green, wide=1.8); word(b, -.6, 1.34, .10, 'KEEP DISTANCE', (60, 66, 70), 'SemiBold', wide=.8); b.disc(.72, 1.38, .15, (210, 24, 26)); b.disc(.72, 1.38, .115, (250, 250, 250)); word(b, .72, 1.38, .12, '90', INK, 'SemiBold')
    def make(k):
        # The box of the file has a colour of its own: here it wears the picture like the cab.
        m = rides['box 0 ' + k]; L = m['TexCoord0'].copy(); P = m['Position']; crate = (L[:, 2] < .5) & (np.floor(L[:, 3] * 16 + .5) == 0) & (P[:, 1] > 1.04) & (P[:, 2] < .46) & (m['Color'][:, :3].min(1) > .8); q = dict(m); L[crate, 2] = 1; q['TexCoord0'] = L; C = m['Color'].copy(); C[crate, :3] = np.minimum(1, C[crate, :3] * 1.06); q['Color'] = C; return dress(q, s, t, f, b)
    return make

def citybus():
    """A modern city bus: low windows, doors on the right, boards with its number in front, behind and beside the door."""
    c, teal, deep, sun = (238, 240, 241), (0, 132, 140), (10, 62, 78), (255, 150, 30); hub = (1.05, 3.35, 1.05, -2.75, .50); glass = (18, 21, 25)
    f = pane(1.27, .32, 3.22, 128, teal); f.box(-1.27, 2.50, 1.27, 3.22, (16, 18, 21)); f.glass(-1.14, 1.06, 1.14, 2.56, .12, people=0); f.disc(.62, 1.34, .13, (24, 21, 20), .16); f.disc(.62, 1.10, .24, (30, 44, 70), .18); f.line([(-.98, 1.10), (-.1, 1.5)], (12, 12, 12), .022); f.line([(.1, 1.10), (.98, 1.5)], (12, 12, 12), .022); f.box(-1.27, .32, 1.27, .50, (34, 36, 40)); [f.box(q * .62, .66, q * 1.22, .94, (22, 24, 27), .07) for q in (-1, 1)]; [f.lamp(q * .80, .80, .095) for q in (-1, 1)]; [f.lamp(q * 1.05, .80, .075) for q in (-1, 1)]; word(f, 0, .80, .12, 'CITY LINE', c, wide=.9); f.plate(0, .58, 'AX 12 2007', .5, (250, 250, 250)); f.box(-1.27, .965, 1.27, 1.0, sun)
    b = pane(1.27, .32, 3.22, 136, c); b.poly([(-1.27, .32), (1.27, .32), (1.27, 1.66), (-1.27, 1.46)], teal); b.poly([(-1.27, 1.48), (1.27, 1.68), (1.27, 1.74), (-1.27, 1.54)], sun); b.box(-1.27, .32, 1.27, .50, (34, 36, 40)); b.glass(-.98, 1.98, .98, 2.58, .09, people=3); b.box(-.72, .84, .72, 1.30, (16, 40, 48), .04); [b.box(-.68, .88 + k * .066, .68, .91 + k * .066, (4, 84, 92)) for k in range(6)]; [b.tail(q * 1.10, 1.24, .15, .44) for q in (-1, 1)]; b.plate(0, .66, 'AX 12 2007', .5, (250, 250, 250)); word(b, 0, 1.80, .10, 'CITY LINE', deep, wide=.8); b.box(-1.0, 2.66, 1.0, 3.0, (16, 18, 21), .03)
    s = Side(-5.44, 5.44, .32, 3.22, 92, c); s.poly([(-5.44, .32), (5.44, .32), (5.44, 1.38), (1.2, 1.30), (-3.0, 1.62), (-5.44, 1.46)], teal); s.poly([(-5.44, 1.48), (-3.0, 1.64), (1.2, 1.32), (5.44, 1.40), (5.44, 1.46), (1.2, 1.39), (-3.0, 1.71), (-5.44, 1.54)], sun); s.box(-5.44, .32, 5.44, .48, (34, 36, 40)); s.box(-5.2, 1.52, 5.3, 2.62, glass, .08)
    n = 7; w = 1.30; [s.each(lambda p, q, k=k: p.glass(*sorted((q * (-4.95 + k * w), q * (-4.95 + k * w + w - .08)))[:1], 1.58, sorted((q * (-4.95 + k * w), q * (-4.95 + k * w + w - .08)))[1], 2.54, .04, wide=0, people=2)) for k in range(n)]; s.each(lambda p, q: p.glass(min(q * 4.28, q * 5.2), 1.34, max(q * 4.28, q * 5.2), 2.54, .05, wide=.02, people=1 if q < 0 else 0)); s.word(-1.2, 2.86, .22, 'CITY LINE', deep, wide=2.2); s.word(-3.6, .86, .20, '12', c, 'SemiBold'); s.word(1.0, .80, .13, 'RIDE WITH US', c, wide=1.5)
    for z in (-1.0, 3.98): p = s.right; p.box(z - .66, .44, z + .66, 2.66, (20, 22, 26), .04); [p.glass(z + e * .32 - .28, .62, z + e * .32 + .28, 2.56, .05, wide=.012) for e in (-1, 1)]; p.box(z - .012, .48, z + .012, 2.62, (10, 10, 12))
    [s.each(lambda p, q, z=z: p.disc(q * z, .5, .63, (17, 18, 20))) for z in (3.35, -2.75)]; t = Pane(-1.27, 1.27, -5.44, 5.44, 40, c, FRESH); t.box(-.8, -3.4, .8, -.6, (206, 210, 213), .2); word(t, 0, 2.2, 1.0, '12', teal, 'SemiBold'); lit = Pane(-.96, .96, 0, .30, 190, (10, 10, 11), 0); word(lit, -.68, .15, .215, '12', (255, 172, 40), 'SemiBold'); word(lit, .20, .15, .165, 'CITY CENTRE', (255, 172, 40), 'SemiBold', wide=1.25)
    def make(k):
        near = k == 'near'; o = Shape(); o.loft([(-5.40, 1.18, 1.12, .46, 3.04, .12), (-5.34, 1.24, 1.18, .36, 3.14, .15), (-5.1, 1.27, 1.21, .32, 3.18, .17), (5.0, 1.27, 1.21, .32, 3.18, .17), (5.24, 1.25, 1.19, .32, 3.14, .19), (5.40, 1.19, 1.10, .40, 3.02, .2)], 3 if near else 1, panes=dict(front=f, rear=b, side='side', top=t), colour=c, rough=.32, coat=.85, crease=46)
        o.uv = [(s.right if x[0] > 0 else s.left, v[2] if x[0] > 0 else -v[2], h[2]) if h[0] == 'side' else (t, v[0], v[2]) if h[0] is t else h for h, v, x in zip(o.uv, o.v, o.n)]; wheels(o, near, hub, (150, 153, 158), (.28, .52), True)
        for x in (1, -1): o.lamp(x * 1.10, 1.24, -5.415, .11, .40, 2, RED, -1); o.disc(x * .80, .80, 5.415, .085, 1, LAMP, 1, 12 if near else 6); o.disc(x * 1.05, .80, 5.395, .065, 1, LAMP, 1, 10 if near else 6)
        board(o, -.96, .96, 2.67, 2.97, 5.418, 1, lit); board(o, -.96, .96, 2.68, 2.98, -5.412, -1, lit)
        if near: o.both(1.24, 1.50, 2.52, 2.57, 5.22, 5.42, colour=DARK, coat=.2); o.both(1.34, 1.52, 1.98, 2.56, 5.38, 5.46, colour=DARK, coat=.5); o.loft([(-3.4, .80, .70, 3.14, 3.40, .1), (-.6, .80, .70, 3.14, 3.40, .1)], 2, colour=(206, 210, 213), coat=.5)
        return o
    return make

# --- For bodies that are dressed by the game (Livery.Dress) ---------------------------------------------------------
def kits():
    """What is hung on any other body: a light bar or a sign for its roof, whose foot is at 0, and a plate with a word for each door. The plates stand at x = 1 and -1: the game makes them as wide as the body."""
    gold = (250, 184, 12); p = Pane(-.3, .3, 0, .15, 260, (255, 214, 70), 0); word(p, 0, .075, .098, 'TAXI', INK, 'SemiBold'); q = Pane(-.3, .3, 0, .15, 40, (255, 214, 70), 0); r = Pane(-.3, .3, 0, .15, 260, (18, 20, 24), 0); word(r, 0, .075, .10, 'BUS 12', (255, 178, 42), 'SemiBold'); e = Pane(-.3, .3, 0, .15, 40, (18, 20, 24), 0)
    bars = [('police', bar(0, 0, .58, True)), ('medic', bar(0, 0, .58, True, .14, .12)), ('cab', sign(0, 0, True, p, q)), ('bus', sign(0, 0, True, r, e))]; out = [(f'bar-{n} near', s) for n, s in bars]
    for n, t, long, c, ink, line in (('police', 'POLICE', 1.30, WHITE_, (18, 32, 78), (26, 74, 168)), ('medic', 'RESCUE', 1.30, WHITE_, (214, 32, 26), (206, 226, 40)), ('cab', 'CITY CAB', 1.30, gold, INK, INK), ('bus', 'CITY BUS', 1.60, (0, 132, 140), WHITE_, (255, 150, 30))):
        w = Pane(-long / 2, long / 2, -.17, .17, 200, c, FRESH); w.box(-long / 2, -.17, long / 2, -.125, line); word(w, 0, .02, .19, t, ink, wide=long - .12); o = Shape()
        for x in (1, -1): a, b = (-long / 2, long / 2) if x > 0 else (long / 2, -long / 2); o.faces([(x, -.17, a), (x, .17, a), (x, .17, b), (x, -.17, b)], [(0, 1, 2, 3)], panes=dict(side=w), mirror=False, coat=.6, rough=.35)
        out.append((f'side-{n} near', o))
    return out

def main(home):
    cars, rides = read(home + '/World/Cars.apx'), read(home + '/World/Traffic.apx'); all_ = [('cab', cab(cars)), ('patrol', patrol(cars)), ('medic', medic(rides)), ('citybus', citybus()), ('hauler', hauler(rides)), ('parcel', parcel(rides))]; shapes = [(f'{n} {k}', m(k)) for n, m in all_ for k in ('near', 'mid', 'far')] + kits()
    vehicles.sheet().save(home + '/Textures/livery.jpg', quality=92, subsampling=0); file = apx.File(); put(file, shapes); print('bytes', file.save(home + '/World/Livery.apx'), 'picture', os.path.getsize(home + '/Textures/livery.jpg'))
def put(file, shapes):
    for name, s in shapes:
        uv = np.array([p.uv(h, v) if p else (0, 0) for p, h, v in s.uv]); tri = np.array(s.t); attrs = [('Position', 'f4', s.v), ('Normal', 's1', s.n), ('Color', 'u1', s.c), ('TexCoord0', 'u1', s.l), ('TexCoord1', 'u2', uv)]; rows = np.concatenate([np.round(np.asarray(a, float), 4) for _, _, a in attrs], 1); _, first, back = np.unique(rows, axis=0, return_index=True, return_inverse=True); tri = back.reshape(-1)[tri]
        tri = tri[(tri[:, 0] != tri[:, 1]) & (tri[:, 1] != tri[:, 2]) & (tri[:, 0] != tri[:, 2])]; file.mesh(name, [(a, k, np.asarray(v, float)[first]) for a, k, v in attrs], tri, grow=.05); print(f'{name:14} {len(first):6} corners {len(tri):6} triangles')
if __name__ == '__main__': main(sys.argv[1] if len(sys.argv) > 1 else HERE + '/../Assets/ApexDrive')
