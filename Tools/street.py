"""What stands along the streets of the city (Street.apx: lamps, traffic lights, hydrants...) and its trees (CityTrees.apx, pictures that turn
to the viewer, from the same sheet as those of the circuit). python3 street.py CITY_BYTES PLANTS_SHEET_INFO OUT"""
import json, math, struct, sys
import numpy as np
import apx, plan
BYTES, SHEET, OUT = sys.argv[1:4]; WHITE = (990.5 / 1024, 1 - 990.5 / 1024); f = apx.File(); root = lambda *c: tuple(math.sqrt(v) for v in c)

class Shape:
    def __init__(self): self.v, self.n, self.c, self.o, self.t, self.m = [], [], [], [], [], 0
    def put(self, v, n, t, colour, rough=.6, metal=0., coat=0., lamp=0, shade=None):
        v, n = np.asarray(v, float), np.asarray(n, float); n = n / np.linalg.norm(n, axis=1, keepdims=True); t = np.asarray(t, int); c = np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]]); turn = (c * n[t].mean(1)).sum(1) < 0; t[turn] = t[turn][:, ::-1]
        a = 1 - .55 * np.exp(-v[:, 1] * 3.5) * np.where(n[:, 1] > .5, .5, 1) if shade is None else np.full(len(v), shade); self.v.append(v); self.n.append(np.c_[n, a]); self.c.append(np.tile([*colour, rough], (len(v), 1))); self.o.append(np.tile([metal, coat, 0, lamp / 16], (len(v), 1))); self.t.append(t + self.m); self.m += len(v); return self
    def box(self, x0, y0, z0, x1, y1, z1, colour, skip='', turn=0., at=(0, 0, 0), **k):
        for ax, s, name in ((0, 1, 'E'), (0, -1, 'W'), (1, 1, 'T'), (1, -1, 'B'), (2, 1, 'N'), (2, -1, 'S')):
            if name in skip: continue
            q = np.array([[x0, y0, z0], [x1, y1, z1]], float); u, w = [a for a in range(3) if a != ax]; p = np.zeros((4, 3)); p[:, ax] = q[1 if s > 0 else 0, ax]; p[:, u] = q[[0, 1, 1, 0], u]; p[:, w] = q[[0, 0, 1, 1], w]; n = np.zeros((4, 3)); n[:, ax] = s
            if turn: a, b = math.cos(turn), math.sin(turn); R = np.array([[a, 0, b], [0, 1, 0], [-b, 0, a]]); p, n = p @ R.T, n @ R.T
            self.put(p + at, n, [[0, 1, 2], [0, 2, 3]], colour, **k)
        return self
    def tube(self, a, b, r0, r1, colour, sides=6, cap=False, **k):
        a, b = np.asarray(a, float), np.asarray(b, float); d = (b - a) / np.linalg.norm(b - a); u = np.cross(d, [0, 0, 1.] if abs(d[2]) < .9 else [1., 0, 0]); u /= np.linalg.norm(u); w = np.cross(d, u); g = np.arange(sides + 1) * 2 * math.pi / sides; ring = np.outer(np.cos(g), u) + np.outer(np.sin(g), w); i = np.arange(sides); m = sides + 1; self.put(np.r_[a + ring * r0, b + ring * r1], np.r_[ring, ring], np.r_[np.stack([i, i + 1, m + i + 1], 1), np.stack([i, m + i + 1, m + i], 1)], colour, **k)
        if cap: self.put(np.r_[[b], b + ring * r1], np.tile(d, (m + 1, 1)), np.stack([0 * i, 1 + i, 2 + i], 1), colour, **k)
        return self
    def save(self, name):
        v, n, c, o, t = map(np.concatenate, (self.v, self.n, self.c, self.o, self.t)); f.mesh(name, [('Position', 'f4', v), ('Normal', 's1', n), ('Color', 'u1', c), ('TexCoord0', 'f2', np.tile(WHITE, (len(v), 1))), ('TexCoord1', 'u1', o), ('TexCoord2', 'f2', np.zeros((len(v), 2)))], t, .3); print(name, len(t), 'triangles')

STEEL, DARK, BLACK, YELLOW = root(.20, .21, .22), root(.035, .04, .045), root(.012, .012, .013), root(.75, .42, .03)
def lamp(name, high, reach, colour, heads):
    s = Shape(); s.tube((0, 0, 0), (0, .9, 0), .13, .11, colour, 8, metal=.3, rough=.5).tube((0, .9, 0), (0, high, 0), .075, .05, colour, 6, metal=.3, rough=.5)
    for d in heads:
        s.tube((0, high - .45, 0), (0, high + .15, d * reach * .55), .035, .03, colour, 4, metal=.3, rough=.5).tube((0, high + .15, d * reach * .55), (0, high + .18, d * reach), .03, .03, colour, 4, metal=.3, rough=.5)
        z = d * reach; s.box(-.13, high + .10, z - .42, .13, high + .22, z + .42, colour, skip='B', rough=.5, metal=.3).box(-.10, high + .085, z - .36, .10, high + .10, z + .36, root(.9, .85, .75), skip='TEWNS', lamp=7, rough=.4)
    s.save(name)
lamp('lamp', 6.2, 1.3, DARK, (1,)); lamp('lamp2', 8.6, 1.9, STEEL, (1,))

s = Shape(); s.tube((0, 0, 0), (0, .5, 0), .12, .10, STEEL, 8, metal=.4, rough=.5).tube((0, .5, 0), (0, 5.9, 0), .075, .055, STEEL, 6, metal=.4, rough=.5).tube((0, 5.6, 0), (-3.9, 5.85, 0), .05, .035, STEEL, 5, metal=.4, rough=.5)
def head(x, y, z):
    s.box(x - .17, y - .52, z - .12, x + .17, y + .52, z + .10, BLACK, rough=.55).box(x - .27, y - .62, z + .10, x + .27, y + .62, z + .115, BLACK, skip='EWTB', rough=.6)
    for k, (kind, tone) in enumerate(((4, (.9, .05, .03)), (5, (.95, .55, .04)), (6, (.05, .85, .35)))):
        c = np.array([x, y + .32 - k * .32, z - .125]); g = np.arange(9) * 2 * math.pi / 8; s.put(np.r_[[c], c + np.stack([np.cos(g) * .115, np.sin(g) * .115, 0 * g], 1)], np.tile([0, 0, -1.], (10, 1)), [[0, 1 + i, 2 + i] for i in range(8)], root(*tone), lamp=kind, rough=.3, shade=1.)
        s.box(c[0] - .12, c[1] + .11, z - .26, c[0] + .12, c[1] + .125, z - .12, BLACK, skip='N', rough=.6)
head(0, 3.0, -.14); head(-3.75, 5.75, -.05); s.box(-.12, 1.0, -.16, .12, 1.32, -.07, YELLOW, rough=.5); s.save('light')

s = Shape(); R = root(.62, .035, .02); s.tube((0, 0, 0), (0, .08, 0), .17, .17, R, 8, cap=True, coat=.5, rough=.4).tube((0, .08, 0), (0, .55, 0), .105, .10, R, 8, coat=.5, rough=.4).tube((0, .55, 0), (0, .62, 0), .14, .13, R, 8, cap=True, coat=.5, rough=.4).tube((0, .62, 0), (0, .74, 0), .11, .03, R, 8, cap=True, coat=.5, rough=.4).tube((-.2, .42, 0), (.2, .42, 0), .055, .055, R, 6, coat=.5, rough=.4).tube((0, .40, 0), (0, .40, -.2), .07, .07, root(.5, .5, .48), 6, cap=True, metal=.6, rough=.4); s.save('hydrant')
s = Shape(); G = root(.03, .06, .05); s.tube((0, .06, 0), (0, .82, 0), .23, .27, G, 10, rough=.5, metal=.2).tube((0, .82, 0), (0, .90, 0), .28, .28, root(.18, .19, .19), 10, rough=.4, metal=.6).tube((0, .90, 0), (0, .98, 0), .28, .10, G, 10, cap=True, rough=.5); s.save('bin')
s = Shape(); W = root(.20, .11, .055)
for z in (-.14, .02, .18): s.box(-.85, .43, z - .06, .85, .47, z + .06, W, rough=.6)
for y in (.62, .80): s.box(-.85, y - .06, -.27 - (y - .62) * .3, .85, y + .06, -.24 - (y - .62) * .3, W, rough=.6)
for x in (-.7, .7): s.box(x - .03, 0, -.2, x + .03, .43, -.14, DARK, rough=.5, metal=.4).box(x - .03, 0, .16, x + .03, .43, .22, DARK, rough=.5, metal=.4).box(x - .03, .40, -.26, x + .03, .88, -.20, DARK, rough=.5, metal=.4)
s.save('bench')
s = Shape(); s.tube((0, 0, 0), (0, 2.75, 0), .032, .032, STEEL, 5, metal=.5, rough=.45); g = np.arange(9) * math.pi / 4 + math.pi / 8
def disc(r, z, tone, way): c = np.array([0, 2.4, z]); s.put(np.r_[[c], c + np.stack([np.cos(g) * r, np.sin(g) * r, 0 * g], 1)], np.tile([0, 0, way], (10, 1)), [[0, 1 + i, 2 + i] for i in range(8)], root(*tone), rough=.45, shade=1.)
disc(.385, -.040, (.85, .85, .83), -1.); disc(.35, -.043, (.62, .02, .02), -1.); disc(.385, -.036, (.25, .25, .25), 1.)
# The word, of strokes.
def stroke(x0, y0, x1, y1, w=.022): a, b = np.array([x0, y0]), np.array([x1, y1]); d = (b - a) / math.dist(a, b); n = np.array([-d[1], d[0]]) * w; a, b = a - d * w * .8, b + d * w * .8; s.put([[*(a - n), -.046], [*(b - n), -.046], [*(b + n), -.046], [*(a + n), -.046]], np.tile([0, 0, -1.], (4, 1)), [[0, 1, 2], [0, 2, 3]], root(.85, .85, .83), rough=.45, shade=1.)
for k, letter in enumerate(([(.1, .2, 0, .2), (0, .2, 0, .1), (0, .1, .1, .1), (.1, .1, .1, 0), (.1, 0, 0, 0)], [(0, .2, .1, .2), (.05, .2, .05, 0)], [(0, 0, 0, .2), (0, .2, .1, .2), (.1, .2, .1, 0), (.1, 0, 0, 0)], [(0, 0, 0, .2), (0, .2, .1, .2), (.1, .2, .1, .1), (.1, .1, 0, .1)])):
    for x0, y0, x1, y1 in letter: stroke(-.26 + k * .14 + x0, 2.3 + y0, -.26 + k * .14 + x1, 2.3 + y1)
s.save('stop')
s = Shape(); s.box(-.62, 0, -.62, .62, .62, .62, root(.42, .40, .37), skip='BT', rough=.75).box(-.62, .62, -.62, .62, .621, .62, root(.05, .035, .025), skip='BEWNS', rough=.9); s.save('planter')
f.save(OUT + '/Street.apx')

# --- Trees ---------------------------------------------------------------------------------------------------------------------------
b = open(BYTES, 'rb').read(); at = 4; parts = []
def nxt():
    global at
    n = struct.unpack_from('<i', b, at)[0]; v = np.frombuffer(b, np.float32, n, at + 4); at += 4 + n * 4; return v
for _ in range(15): parts.append(nxt())
assert struct.unpack_from('<i', b, at)[0] == 12, struct.unpack_from('<i', b, at); at += 4; T = {k: nxt().reshape(-1, 6) for k in ('lamp', 'lamp2', 'light', 'tree', 'tree2', 'palm', 'hydrant', 'bin', 'bench', 'stop', 'parked', 'planter')}
m = json.load(open(SHEET)); names, cells = m['names'], m['cells']; W, H = m['sheet']; corner = np.array([[0, 0], [1, 0], [1, 1], [0, 1]], float); heap = {}; rng = np.random.default_rng(5); X, Z = plan.X, plan.Z; palms = [[], []]; NQZ = -(-(len(Z) - 1) // 3)
def quarter(x, z): i = int(np.clip(np.searchsorted(X, x, 'right') - 1, 0, len(X) - 2)); j = int(np.clip(np.searchsorted(Z, z, 'right') - 1, 0, len(Z) - 2)); return i // 3 * NQZ + j // 3
def plant(name, x, y, z, high, own):
    cx, cy, cw, ch, x0, y0, x1, y1 = cells[name]; k = high / y1; q = corner; l = heap.setdefault(quarter(x, z), []); flip = own * 7 % 1 < .5; u = 1 - q[:, 0] if flip else q[:, 0]; mx = (x0 + (x1 - x0) * u) * (k * (-1 if flip else 1)) if flip else (x0 + (x1 - x0) * u) * k; my = (y0 + (y1 - y0) * q[:, 1]) * k
    if flip: mx = -mx
    l.append((np.tile([x, y, z], (4, 1)), np.tile([(names.index(name) + .5) / 32, own * 11 % 1, (int(own * 5) + .5) / 8, float(name[:4] in ('date', 'wash'))], (4, 1)), np.stack([(cx + cw * u) / W, 1 - (cy + ch * (1 - q[:, 1])) / H], 1), np.stack([mx, my, (y1 - y0) * k * q[:, 1] ** 2 * .007, np.full(4, own)], 1)))
for x, y, z, turn, size, own in T['tree']: plant('oak0' if own < .5 else 'oak1', x, y - .05, z, 8.4 * size, own)
for x, y, z, turn, size, own in T['tree2']: plant(('pine0', 'pine1', 'cypress')[int(own * 3)], x, y - .05, z, (9.5, 9., 10.)[int(own * 3)] * size, own)
for x, y, z, turn, size, own in T['palm']: k = int(own < .5); n = ('date', 'wash')[k] + str(int(own * 20) % 2); c = cells[n]; hi = (7.6, 11.)[k] * size; plant(n, x, y - .05, z, hi, own); palms[k].append([float(x), float(y - .05), float(z), float(hi / c[7]), int(n[4]), float(own), float(own * 11 % 1 * 2 - 1), names.index(n), 0.])
for x, y, z, turn, size, own in T['planter']: plant('oleander', x, y + .55, z, 1.7 * size, own)
f = apx.File(); n = 0
for q, l in sorted(heap.items()):
    P, C, U, E = (np.concatenate([a[k] for a in l]) for k in range(4)); t = np.concatenate([np.array([[0, 2, 1], [0, 3, 2]]) + i * 4 for i in range(len(l))]); f.mesh(f'trees/{q:03d}', [('Position', 'f4', P), ('Color', 'u1', C), ('TexCoord0', 'f4', U), ('TexCoord1', 'f4', E)], t, 12.); n += len(l)
json.dump(dict(palms=palms), open(OUT + '/city_palms.json', 'w')); print('trees', n, 'pieces', len(heap), round(f.save(OUT + '/CityTrees.apx') / 1e6, 2), 'MB', 'palms', [len(p) for p in palms])
