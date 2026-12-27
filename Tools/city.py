"""Builds the free city for Unity: City.apx (streets, pavements, houses), city.bytes (what the car and the traffic need) and the map.
python3 city.py OUT TEXTURES"""
import json, math, struct, sys
import numpy as np
import mapbox_earcut as earcut
from shapely.geometry import Polygon, box, Point
from shapely.ops import unary_union
import apx, plan
from plan import X, Z, NX, NZ, HX, HZ, RC, LOOP, WALK, CURB, FILLET, QUAY, HALFX, HALFZ, AV, ST, PARK, level, lean

OUT, PICS = sys.argv[1], sys.argv[2]
rng = np.random.default_rng(11)
BLOCKS, OWN = plan.blocks()
QUARTER = 3                                      # so many cells each way are one piece of the world
NQX, NQZ = -(-(NX - 1) // QUARTER), -(-(NZ - 1) // QUARTER)
def quarter(x, z):
    i = min(max(int(np.searchsorted(X, x)) - 1, 0), NX - 2) // QUARTER; j = min(max(int(np.searchsorted(Z, z)) - 1, 0), NZ - 2) // QUARTER; return i * NQZ + j

class Heap:
    """Points and triangles of one shape, collected bit by bit."""
    def __init__(self, *cols): self.cols = cols; self.v = {c: [] for c in cols}; self.t = []; self.n = 0
    def add(self, tri, **v):
        n = len(v[self.cols[0]])
        for c in self.cols: a = np.asarray(v[c], float); self.v[c].append(np.broadcast_to(a, (n, a.shape[-1])) if a.ndim < 2 or len(a) != n else a)
        self.t.append(np.asarray(tri, int).reshape(-1, 3) + self.n); self.n += n
    def done(self): return {c: np.concatenate(v) for c, v in self.v.items()}, np.concatenate(self.t)

def up_side(P, T):
    """Unity draws the side from which the corners run clockwise: turn those that look down."""
    a, b, c = P[T[:, 0]], P[T[:, 1]], P[T[:, 2]]; y = np.cross(b - a, c - a)[:, 1]; T = T.copy(); T[y < 0] = T[y < 0][:, ::-1]; return T

# --- Lamps ------------------------------------------------------------------------------------------
kinds = ['lamp', 'lamp2', 'light', 'tree', 'tree2', 'palm', 'hydrant', 'bin', 'bench', 'stop', 'parked', 'planter']
things = {k: [] for k in kinds}                  # x, y, z, turn, size, own number
posts = []                                       # x, z, radius: what stops a car
def thing(k, x, z, turn=0., size=1., r=0., own=None, on=CURB):
    things[k].append((x, float(level(x, z)) + on, z, turn, size, rng.random() if own is None else own))
    if r > 0: posts.append((x, z, r))

LAMPS = []
def lamp(k, x, z, turn, reach): thing(k, x, z, turn, 1., .14); LAMPS.append((x + math.sin(turn) * reach, z + math.cos(turn) * reach))
seg_av = {}; seg_st = {}
for i in range(1, NX - 1):
    for j in range(NZ - 1):
        if not AV[i, j]: continue
        h = HALFX[i]; a = max(plan.low_edge(X[i] - h, -1), plan.low_edge(X[i] + h, -1)) + FILLET if j == 0 else Z[j] + HALFZ[j] + FILLET; b = min(plan.low_edge(X[i] - h, 1), plan.low_edge(X[i] + h, 1)) - FILLET if j == NZ - 2 else Z[j + 1] - HALFZ[j + 1] - FILLET; seg_av[i, j] = (a, b)
        n = max(2, int(round((b - a) / 27))); 
        for k in range(n): z = a + (b - a) * (k + .5) / n; s = 1 if (k + j) % 2 else -1; lamp('lamp2' if h > 7.2 else 'lamp', X[i] + s * (h + .7), z, -s * math.pi / 2, 1.6)
for j in range(1, NZ - 1):
    for i in range(NX - 1):
        if not ST[i, j]: continue
        h = HALFZ[j]; a = max(plan.side_edge(Z[j] - h, -1), plan.side_edge(Z[j] + h, -1)) + FILLET if i == 0 else X[i] + HALFX[i] + FILLET; b = min(plan.side_edge(Z[j] - h, 1), plan.side_edge(Z[j] + h, 1)) - FILLET if i == NX - 2 else X[i + 1] - HALFX[i + 1] - FILLET; seg_st[i, j] = (a, b)
        n = max(2, int(round((b - a) / 30)))
        for k in range(n): x = a + (b - a) * (k + .5) / n; s = 1 if (k + i) % 2 else -1; lamp('lamp', x, Z[j] + s * (h + .7), math.pi if s > 0 else 0., 1.2)

# --- Harbour Drive: a line round the island --------------------------------------------------------------
def ring(step=8.):
    """Points of its middle line, their direction outwards, metres along."""
    hx, hz = HX - RC, HZ - RC; P, N = [], []
    def straight(a, b, n): L = math.dist(a, b); m = max(1, int(round(L / step))); [(P.append((a[0] + (b[0] - a[0]) * k / m, a[1] + (b[1] - a[1]) * k / m)), N.append(n)) for k in range(m)]
    def turn(cx, cz, a0): m = int(round(math.pi / 2 * RC / 6)); [(P.append((cx + RC * math.sin(a), cz + RC * math.cos(a))), N.append((math.sin(a), math.cos(a)))) for a in a0 + np.arange(m) / m * math.pi / 2]
    straight((-hx, HZ), (hx, HZ), (0, 1)); turn(hx, hz, 0); straight((HX, hz), (HX, -hz), (1, 0)); turn(hx, -hz, math.pi / 2); straight((hx, -HZ), (-hx, -HZ), (0, -1)); turn(-hx, -hz, math.pi); straight((-HX, -hz), (-HX, hz), (-1, 0)); turn(-hx, hz, 1.5 * math.pi)
    P, N = np.array(P), np.array(N); d = np.linalg.norm(np.roll(P, -1, 0) - P, axis=1); return P, N, np.concatenate([[0], np.cumsum(d)])
RP, RN, RS = ring(); LENGTH = RS[-1]
def at_ring(s): 
    s = s % LENGTH; k = min(int(np.searchsorted(RS, s, 'right')) - 1, len(RP) - 1); f = (s - RS[k]) / (RS[k + 1] - RS[k]); p = RP[k] * (1 - f) + RP[(k + 1) % len(RP)] * f; n = RN[k] * (1 - f) + RN[(k + 1) % len(RN)] * f; return p, n / np.linalg.norm(n)
for k in range(int(LENGTH / 32)):
    p, n = at_ring(k * 32 + 4); o = LOOP + .8; q = p + n * o; lamp('lamp2', q[0], q[1], math.atan2(-n[0], -n[1]), 1.6)
    p, n = at_ring(k * 32 + 20); q = p + n * (LOOP + 4.2); thing('palm', q[0], q[1], rng.random() * 6.28, rng.uniform(.85, 1.2), .22)
    if k % 2: q = p + n * (LOOP + 8.6); thing('bench', q[0], q[1], math.atan2(n[0], n[1]), 1., .5)
from scipy.spatial import cKDTree
_tree = cKDTree(np.array(LAMPS))
def lit(x, z):
    """How bright the street lamps shine here at night, 0 to 1."""
    d, _ = _tree.query(np.stack([np.ravel(x), np.ravel(z)], 1), k=4, distance_upper_bound=60); return np.clip((1 / (1 + (np.minimum(d, 60) / 7.5) ** 2) ** 1.6).sum(1) * .95, 0, 1).reshape(np.shape(x))

# --- Roads --------------------------------------------------------------------------------------------------
ROAD = {}
def road(x, z, uv, own, tri, tone=1., occl=0.):
    x, z = np.ravel(x), np.ravel(z); q = quarter(x.mean(), z.mean()); h = ROAD.setdefault(q, Heap('p', 'n', 'c', 'u', 'o')); y = level(x, z); P = np.stack([x, y, z], 1)
    h.add(up_side(P, np.asarray(tri).reshape(-1, 3)), p=P, n=np.c_[lean(x, z), np.zeros(len(x))], c=np.stack([np.full(len(x), tone * .5), lit(x, z), np.full(len(x), occl), np.zeros(len(x))], 1), u=uv, o=own)
def grid(a, b): 
    a, b = np.asarray(a, float), np.asarray(b, float); A, B = np.meshgrid(a, b, indexing='ij'); n, m = len(a), len(b); k = np.arange(n * m).reshape(n, m); q = np.stack([k[:-1, :-1], k[1:, :-1], k[1:, 1:], k[:-1, 1:]], -1).reshape(-1, 4); return A.ravel(), B.ravel(), np.concatenate([q[:, [0, 1, 2]], q[:, [0, 2, 3]]])
def cuts(a, b, step): return np.linspace(a, b, max(1, int(round((b - a) / step))) + 1)
# own: half width, length, lanes each way, kind (0 plain, 1 stretch between two crossings, 2 Harbour Drive)
for (i, j), (a, b) in seg_av.items():
    h = HALFX[i]; A, B, t = grid([-h, -h / 2, 0, h / 2, h], cuts(a, b, 7)); road(X[i] + A, B, np.stack([A, B - a], 1), [h, b - a, 3 if h > 10 else 2, 1], t, rng.uniform(.9, 1.1))
for (i, j), (a, b) in seg_st.items():
    h = HALFZ[j]; A, B, t = grid([-h, -h / 2, 0, h / 2, h], cuts(a, b, 7)); road(B, Z[j] + A, np.stack([-A, B - a], 1), [h, b - a, 3 if h > 10 else 2 if h > 7 else 1, 1], t, rng.uniform(.9, 1.1))
def fill(poly, step=0.):
    """Triangles for an outline, cut along a grid of step metres if wanted."""
    todo = [poly]
    if step:
        x0, z0, x1, z1 = poly.bounds; todo = [poly.intersection(box(a, c, a + step, c + step)) for a in np.arange(math.floor(x0 / step) * step, x1, step) for c in np.arange(math.floor(z0 / step) * step, z1, step)]
    P, T, n = [], [], 0
    for g in todo:
        for p in (getattr(g, 'geoms', [g])):
            if p.geom_type != 'Polygon' or p.area < .02: continue
            r = [np.array(p.exterior.coords)[:-1]] + [np.array(q.coords)[:-1] for q in p.interiors]; v = np.concatenate(r); t = earcut.triangulate_float64(v, np.cumsum([len(q) for q in r]).astype(np.uint32)).reshape(-1, 3).astype(int); P.append(v); T.append(t + n); n += len(v)
    return (np.concatenate(P), np.concatenate(T)) if P else (np.zeros((0, 2)), np.zeros((0, 3), int))
solid = {}                                       # blocks by cell, to cut the crossings out
for k, (cells, p) in enumerate(BLOCKS):
    for c in cells: solid[c] = k
crossings = []
for i in range(NX):
    for j in range(NZ):
        on_edge = i in (0, NX - 1) or j in (0, NZ - 1); arms = [AV[i, j] if j < NZ - 1 else False, AV[i, j - 1] if j > 0 else False, ST[i, j] if i < NX - 1 else False, ST[i - 1, j] if i > 0 else False]
        if i in (0, NX - 1) and j in (0, NZ - 1): continue
        if not on_edge and not any(arms): continue
        if on_edge:
            if j in (0, NZ - 1): 
                jj = 0 if j == 0 else NZ - 2; a, b = seg_av[i, jj]; edge = min(plan.low_edge(X[i] - HALFX[i] - FILLET, -1), plan.low_edge(X[i] + HALFX[i] + FILLET, -1)) if j == 0 else max(plan.low_edge(X[i] - HALFX[i] - FILLET, 1), plan.low_edge(X[i] + HALFX[i] + FILLET, 1)); w = box(X[i] - HALFX[i] - FILLET - 1, min(a, edge) if j == 0 else b, X[i] + HALFX[i] + FILLET + 1, a if j == 0 else max(b, edge))
            else:
                ii = 0 if i == 0 else NX - 2; a, b = seg_st[ii, j]; edge = min(plan.side_edge(Z[j] - HALFZ[j] - FILLET, -1), plan.side_edge(Z[j] + HALFZ[j] + FILLET, -1)) if i == 0 else max(plan.side_edge(Z[j] - HALFZ[j] - FILLET, 1), plan.side_edge(Z[j] + HALFZ[j] + FILLET, 1)); w = box(min(a, edge) if i == 0 else b, Z[j] - HALFZ[j] - FILLET - 1, a if i == 0 else max(b, edge), Z[j] + HALFZ[j] + FILLET + 1)
            w = w.intersection(plan.INNER)
        else: w = box(X[i] - HALFX[i] - FILLET, Z[j] - HALFZ[j] - FILLET, X[i] + HALFX[i] + FILLET, Z[j] + HALFZ[j] + FILLET); crossings.append((i, j, arms))
        near = {solid[a, b] for a in (i - 1, i) for b in (j - 1, j) if (a, b) in solid}; w = w.difference(unary_union([BLOCKS[k][1] for k in near])); v, t = fill(w)
        if len(v): road(v[:, 0], v[:, 1], np.stack([v[:, 0] - X[i], v[:, 1] - Z[j]], 1), [50, 100, 0, 0], t)
n = len(RP); across = np.array([-LOOP, -LOOP / 2, 0, LOOP / 2, LOOP])
for a in range(0, n, 14):
    k = np.arange(a, min(a + 14, n) + 1); p, q, s = RP[k % n], RN[k % n], np.where(k < n, RS[np.minimum(k, n)], LENGTH); A, K, t = grid(across, np.arange(len(k))); K = K.astype(int); v = p[K] + q[K] * A[:, None]; road(v[:, 0], v[:, 1], np.stack([-A, s[K]], 1), [LOOP, 99999, 2, 2], t)

# --- Pavements, kerbs, squares, park --------------------------------------------------------------------------
GROUND = {}
PAVING, SLABS, CONCRETE, SAND, GRASS, ROCK, SCRUB, TARMAC = range(8)
def ground(x, z, y, uv, n, tri, shade=.7, mix=0., one=SLABS, two=CONCRETE, q=None, turn=True):
    x, z = np.ravel(x), np.ravel(z); q = quarter(x.mean(), z.mean()) if q is None else q; h = GROUND.setdefault(q, Heap('p', 'n', 'c', 'u')); P = np.stack([x, np.ravel(y), z], 1); m = len(x); n = np.broadcast_to(np.asarray(n, float), (m, 3))
    h.add(up_side(P, np.asarray(tri).reshape(-1, 3)) if turn else tri, p=P, n=np.c_[n, lit(x, z)], c=np.stack([np.broadcast_to(shade, m), np.broadcast_to(mix, m), np.full(m, one / 15), np.full(m, two / 15)], 1), u=uv)
def outline(p, step=9.):
    """Points along an outline and the direction inwards."""
    v = np.array(p.exterior.coords)[:-1]; v = v if p.exterior.is_ccw else v[::-1]; keep = np.linalg.norm(v - np.roll(v, 1, 0), axis=1) > .05; v = v[keep]; out = []
    for a, b in zip(v, np.roll(v, -1, 0)): m = max(1, int(round(np.linalg.norm(b - a) / step))); out += [a + (b - a) * k / m for k in range(m)]
    v = np.array(out); e = np.roll(v, -1, 0) - v; e /= np.linalg.norm(e, axis=1, keepdims=True); n = np.stack([-e[:, 1], e[:, 0]], 1); m = n + np.roll(n, 1, 0); m /= np.maximum((m * n).sum(1, keepdims=True), .3); return v, m
def strip(a, b, ya, yb, **o):
    """A band between two lines of points that run round."""
    m = len(a); k = np.arange(m + 1); s = np.concatenate([[0], np.cumsum(np.linalg.norm(np.roll(a, -1, 0) - a, axis=1))]); A, B = a[k % m], b[k % m]; w = np.linalg.norm(B - A, axis=1); x = np.r_[A[:, 0], B[:, 0]]; z = np.r_[A[:, 1], B[:, 1]]; y = np.r_[ya[k % m], yb[k % m]]; i = np.arange(m); t = np.r_[np.stack([i, i + 1, m + 2 + i], 1), np.stack([i, m + 2 + i, m + 1 + i], 1)]
    ground(x, z, y, np.stack([np.r_[np.zeros(m + 1), w], np.r_[s, s]], 1), o.pop('n', None) if 'n' in o else lean(x, z), t, **o)

def kerb(p, q=None, dirt=True):
    v, n = outline(p); a, b = v, v + n * .16; ya, yb = level(a[:, 0], a[:, 1]) - .02, level(b[:, 0], b[:, 1]) + CURB; m = len(v); up = np.concatenate([np.stack([-n[:, 0], np.full(m, .75), -n[:, 1]], 1)] * 2); up = np.concatenate([up[:m], up[:1], up[m:], up[m:m + 1]]); up /= np.linalg.norm(up, axis=1, keepdims=True)
    strip(a, b, ya, yb, n=up, shade=.82, one=CONCRETE, two=CONCRETE); c = v + n * WALK; strip(b, c, yb, level(c[:, 0], c[:, 1]) + CURB, one=SLABS, two=CONCRETE, mix=.25 + .3 * rng.random(), shade=.62 + .12 * rng.random()); return Polygon(c)

# --- Houses -------------------------------------------------------------------------------------------------------
HOUSE, FAR = {}, {}
boxes = [[] for _ in BLOCKS]                      # x0, z0, x1, z1, top: what stops a car
def wall(h, p, q, n, y0, base, H, layer, tint, occl, off, seed, light=0.):
    """One front from p to q, seen from outside left to right. base: height of the ground floor, H: metres above it."""
    w = math.dist(p, q); u = max(1, round(w / 4)) * 4.; P = [(p[0], base + y0, p[1]), (q[0], base + y0, q[1]), (q[0], base + H, q[1]), (p[0], base + H, p[1])]
    h.add([[0, 2, 1], [0, 3, 2]], p=P, n=[n[0], 0, n[1], 0], c=[*tint, occl], u=[(off, y0), (off + u, y0), (off + u, H), (off, H)], o=[layer / 255, seed, 0, light], k=[H, 0])
def flat(h, P, n, uv, layer, tint, occl, seed=0., light=0.): h.add([[0, 2, 1], [0, 3, 2]], p=P, n=[*n, 0], c=[*tint, occl], u=uv, o=[layer / 255, seed, 1, light], k=[0, 0])
SIDES = lambda a, b, c, d: (((a, b), (c, b), (0, -1)), ((c, b), (c, d), (1, 0)), ((c, d), (a, d), (0, 1)), ((a, d), (a, b), (-1, 0)))     # south, east, north, west
def cube(h, x0, z0, x1, z1, y0, y1, layer, v, tint, occl=.1, roof=True, seed=0.):
    for p, q, n in SIDES(x0, z0, x1, z1): w = math.dist(p, q); flat(h, [(p[0], y0, p[1]), (q[0], y0, q[1]), (q[0], y1, q[1]), (p[0], y1, p[1])], (n[0], 0, n[1]), [(0, v), (w, v), (w, v + min(3.8, y1 - y0)), (0, v + min(3.8, y1 - y0))], layer, tint, occl, seed)
    if roof: flat(h, [(x0, y1, z0), (x1, y1, z0), (x1, y1, z1), (x0, y1, z1)], (0, 1, 0), [(0, v), (x1 - x0, v), (x1 - x0, v + min(3.8, z1 - z0)), (0, v + min(3.8, z1 - z0))], layer, tint, occl, seed)

ROOFS = 14
TINTS = [(1, 1, 1), (.92, .9, .88), (1, .95, .9), (.86, .86, .9), (.95, 1, .96), (1, .97, .88)]
AWN = [(.62, .10, .08), (.08, .30, .18), (.10, .18, .42), (.75, .55, .12), (.55, .55, .5), (.40, .10, .22)]
def house(k, x0, z0, x1, z1, H, layer, sides='SENW', occl=.5, floor=None, plain=(), podium=0., hollow=True):
    """A house on the ground. sides: fronts that one sees. plain: (side, height) of the neighbour that hides its lower part."""
    q = quarter((x0 + x1) / 2, (z0 + z1) / 2); h = HOUSE.setdefault(q, Heap('p', 'n', 'c', 'u', 'o', 'k')); cx = np.array([x0, x1, x1, x0, (x0 + x1) / 2]); cz = np.array([z0, z0, z1, z1, (z0 + z1) / 2]); g = level(cx, cz) + CURB; base = float(g.max()) if floor is None else floor; low = float(g.min()) - base - .6; tint = np.array(TINTS[rng.integers(len(TINTS))]) * rng.uniform(.84, 1.08); tint = np.clip(tint, 0, 1); seed = rng.random(); off = 4. * rng.integers(0, 4); light = 0.; hide = dict(plain)
    for name, (p, w, n) in zip('SENW', SIDES(x0, z0, x1, z1)):
        if name not in sides: continue
        from_ = hide.get(name, low - 0.)
        if from_ >= H - .5: continue
        wall(h, p, w, n, max(from_, low) if name in hide else low, base, H, layer, tint, occl, off, seed)
        if name not in hide and H < 90:                                      # the cornice stands out
            o = .42 if H < 40 else .6; e = np.array([w[0] - p[0], w[1] - p[1]]) / max(math.dist(p, w), .1); a = (p[0] + n[0] * o - e[0] * o, p[1] + n[1] * o - e[1] * o); b = (w[0] + n[0] * o + e[0] * o, w[1] + n[1] * o + e[1] * o); L = math.dist(a, b); top, bot = base + H, base + H - 1.
            h.add([[0, 2, 1], [0, 3, 2]], p=[(a[0], bot + .45, a[1]), (b[0], bot + .45, b[1]), (b[0], top, b[1]), (a[0], top, a[1])], n=[n[0], 0, n[1], 0], c=[*np.clip(tint * 1.06, 0, 1), 0], u=[(0, H - .55), (L, H - .55), (L, H - .02), (0, H - .02)], o=[layer / 255, seed, 0, 0], k=[H, 0])
            h.add([[0, 2, 1], [0, 3, 2]], p=[(p[0], bot, p[1]), (w[0], bot, w[1]), (b[0], bot + .45, b[1]), (a[0], bot + .45, a[1])], n=[n[0] * .5, -.86, n[1] * .5, 0], c=[*(tint * .8), .55], u=[(0, H - 1.), (L, H - 1.), (L, H - .55), (0, H - .55)], o=[layer / 255, seed, 0, 0], k=[H, 0])
            flat(h, [(a[0], top, a[1]), (b[0], top, b[1]), (w[0], top, w[1]), (p[0], top, p[1])], (0, 1, 0), [(0, 9), (L, 9), (L, 9.4), (0, 9.4)], ROOFS, (.9, .9, .88), 0)
    y = base + H; flat(h, [(x0, y, z0), (x1, y, z0), (x1, y, z1), (x0, y, z1)], (0, 1, 0), [(0, 4.1), (x1 - x0, 4.1), (x1 - x0, 7.9), (0, 7.9)], ROOFS, np.full(3, rng.uniform(.6, 1.)), 0, seed)
    f = FAR.setdefault(q, Heap('p', 'n', 'c', 'u', 'o', 'k'))
    if H > 9 or rng.random() < .5:
        for name, (p, w, n) in zip('SENW', SIDES(x0, z0, x1, z1)):
            if name in sides and hide.get(name, 0) < H - 2: wall(f, p, w, n, max(hide.get(name, low), low), base, H, layer, tint, occl, off, seed)
        flat(f, [(x0, y, z0), (x1, y, z0), (x1, y, z1), (x0, y, z1)], (0, 1, 0), [(0, 4.1), (8, 4.1), (8, 7.9), (0, 7.9)], ROOFS, np.full(3, .8), 0, seed)
    boxes[k].append((x0, z0, x1, z1, y)); w, d = x1 - x0, z1 - z0
    if H < 46 and w > 9 and d > 9 and hollow:                                  # what stands on roofs
        r = rng.random(); a, b = x0 + rng.uniform(2, w - 5), z0 + rng.uniform(2, d - 5)
        if r < .42: cube(h, a, b, a + 3.2, b + 2.6, y, y + 2.5, ROOFS, 8.1, (.62, .58, .55)); 
        if r < .2 and H < 32:                                                    # a water tank on legs
            c = (x0 + w * rng.uniform(.3, .7), z0 + d * rng.uniform(.3, .7)); a8 = np.arange(9) * math.pi / 4; R = 1.35; rim = [(c[0] + R * math.cos(t), c[1] + R * math.sin(t)) for t in a8]; ty = y + 2.2
            for i in range(8): p, w2 = rim[i], rim[i + 1]; m = (a8[i] + a8[i + 1]) / 2; flat(h, [(p[0], ty, p[1]), (w2[0], ty, w2[1]), (w2[0], ty + 2.9, w2[1]), (p[0], ty + 2.9, p[1])][::-1] if False else [(w2[0], ty, w2[1]), (p[0], ty, p[1]), (p[0], ty + 2.9, p[1]), (w2[0], ty + 2.9, w2[1])], (math.cos(m), 0, math.sin(m)), [(0, 12.2), (1, 12.2), (1, 15.2), (0, 15.2)], ROOFS, (.50, .36, .26), 0); flat(h, [(w2[0], ty + 2.9, w2[1]), (p[0], ty + 2.9, p[1]), (c[0], ty + 4.1, c[1]), (c[0], ty + 4.1, c[1])], (math.cos(m) * .6, .8, math.sin(m) * .6), [(0, 12.2), (1, 12.2), (1, 13.4), (0, 13.4)], ROOFS, (.30, .26, .24), 0)
            for sx, sz in ((-1, -1), (1, -1), (1, 1), (-1, 1)): cube(h, c[0] + sx * .8 - .08, c[1] + sz * .8 - .08, c[0] + sx * .8 + .08, c[1] + sz * .8 + .08, y, ty, ROOFS, 8.1, (.25, .22, .2), 0, False)
        elif r > .55:
            for _ in range(rng.integers(1, 4)): a, b = x0 + rng.uniform(1.5, w - 3), z0 + rng.uniform(1.5, d - 3); cube(h, a, b, a + 1.5, b + 1.1, y, y + 1.05, ROOFS, 8.1, (.8, .82, .84))
    # Awnings over the shops of the brick houses.
    if layer in (0, 1, 2, 5, 6, 7, 15) and floor is None and low > -1.6:
        for name, (p, w2, n) in zip('SENW', SIDES(x0, z0, x1, z1)):
            if name not in sides or name in hide or rng.random() < .45: continue
            L = math.dist(p, w2); e = ((w2[0] - p[0]) / L, (w2[1] - p[1]) / L); c = np.array(AWN[rng.integers(len(AWN))])
            for s in np.arange(.4, L - 5.4, 8.): 
                a = (p[0] + e[0] * s, p[1] + e[1] * s); b = (p[0] + e[0] * (s + 5.4), p[1] + e[1] * (s + 5.4)); o = 1.15; y1, y0 = base + 3.12, base + 2.5; A = (a[0] + n[0] * o, a[1] + n[1] * o); B = (b[0] + n[0] * o, b[1] + n[1] * o)
                flat(h, [(A[0], y0, A[1]), (B[0], y0, B[1]), (b[0], y1, b[1]), (a[0], y1, a[1])], (n[0] * .47, .88, n[1] * .47), [(0, 8.1), (5.4, 8.1), (5.4, 9.4), (0, 9.4)], ROOFS, c, .15); flat(h, [(A[0], y0 - .22, A[1]), (B[0], y0 - .22, B[1]), (B[0], y0, B[1]), (A[0], y0, A[1])], (n[0], 0, n[1]), [(0, 8.1), (5.4, 8.1), (5.4, 8.3), (0, 8.3)], ROOFS, c * .9, .2)

def cut(L, choices=(12, 16, 16, 20, 24)):
    """Lots along a street."""
    w = []; left = L
    while left > 26: c = float(rng.choice(choices)); w.append(c); left -= c
    if left < 9 and w: w[-1] += left
    else: w.append(left)
    w = np.array(w); return np.concatenate([[0], np.cumsum(w * L / w.sum())])

def rows(k, x0, z0, x1, z1, floors, styles, occl):
    """Two rows of houses back to back, one at each long side of the block."""
    W, D = x1 - x0, z1 - z0; along = W >= D; L, B = (W, D) if along else (D, W); depth = min(17., B / 2 - 1.5) if B > 26 else B; rowsz = [(0, depth), (B - depth, B)] if B > 26 else [(0, B)]
    for r, (d0, d1) in enumerate(rowsz):
        c = cut(L); hs = [4 + 3. * rng.integers(floors[0], floors[1] + 1) + 1 for _ in c[1:]]
        for i, H in enumerate(hs):
            a, b = c[i], c[i + 1]; left = hs[i - 1] if i else None; right = hs[i + 1] if i + 1 < len(hs) else None
            def g(x, z): return float(level(x, z))
            if along: X0, Z0, X1, Z1 = x0 + a, z0 + d0, x0 + b, z0 + d1; nb = [('W', left), ('E', right)]
            else: X0, Z0, X1, Z1 = x0 + d0, z0 + a, x0 + d1, z0 + b; nb = [('S', left), ('N', right)]
            slope = abs(g(X0, Z0) - g(X1, Z1)) + abs(g(X0, Z1) - g(X1, Z0)); hide = [(n, max(0., v - slope - .5)) for n, v in nb if v is not None]; house(k, X0, Z0, X1, Z1, H, int(rng.choice(styles)), occl=occl, plain=[(n, v) for n, v in hide if v > 3])

def towers(k, x0, z0, x1, z1, high):
    W, D = x1 - x0, z1 - z0; nx = max(1, round(W / 44)); nz = max(1, round(D / 40)); xs, zs = np.linspace(x0, x1, nx + 1), np.linspace(z0, z1, nz + 1)
    for i in range(nx):
        for j in range(nz):
            a, b, c, d = xs[i] + (.0 if i == 0 else 2.5), zs[j] + (0 if j == 0 else 2.5), xs[i + 1] - (0 if i == nx - 1 else 2.5), zs[j + 1] - (0 if j == nz - 1 else 2.5); layer = int(rng.choice([8, 9, 10, 11, 3, 10, 4])); H = 4 + 3. * round(high * rng.uniform(.45, 1.25) / 3) + 1
            if H < 34: house(k, a, b, c, d, H, layer, occl=.6); continue
            P = 4 + 3. * rng.integers(1, 5) + 1; house(k, a, b, c, d, P, layer, occl=.6, hollow=False); base = float(level(np.array([a, c, c, a, (a + c) / 2]), np.array([b, b, d, d, (b + d) / 2])).max()) + CURB
            s = rng.uniform(2.5, 6); a, b, c, d = a + s, b + s, c - s, d - s; y = P; steps = 1 if H < 60 else rng.integers(1, 4); hs = np.sort(rng.uniform(.55, .95, steps - 1)) * H if steps > 1 else []; tops = [*hs, H]
            for n, t in enumerate(tops):
                t = 4 + 3. * round((t - 5) / 3) + 1
                if t - y < 6: continue
                # A tower goes on from the podium: its ground floor would show again, so it starts below the roof.
                house(k, a, b, c, d, t - (y - 4.), layer, occl=.12, floor=base + y - 4., hollow=False); boxes[k].pop(); y = t; q = rng.uniform(1.8, 3.6); a, b, c, d = a + q, b + q, c - q, d - q
                if c - a < 9 or d - b < 9: break
            if H > 85:
                m = ((a + c) / 2, (b + d) / 2); q = quarter(*m)
                for heap in (HOUSE[q], FAR[q]): cube(heap, m[0] - .35, m[1] - .35, m[0] + .35, m[1] + .35, base + y, base + y + H * .16, ROOFS, 8.1, (.75, .75, .78), 0, False)

def floor_of(p, one, two=CONCRETE, mix=.3, shade=.65, size=1.):
    x0, z0, x1, z1 = p.bounds; rough = float(np.ptp(level(np.array([x0, x1, x1, x0, (x0 + x1) / 2]), np.array([z0, z0, z1, z1, (z0 + z1) / 2])))) > .25; v, t = fill(p, 10. if rough or p.area > 9000 else 0.)
    if not len(v): return
    c = v[t].mean(1); g = np.array([quarter(*q) for q in c])
    for q in np.unique(g): u, tt = np.unique(t[g == q], return_inverse=True); w = v[u]; ground(w[:, 0], w[:, 1], level(w[:, 0], w[:, 1]) + CURB, w * size, lean(w[:, 0], w[:, 1]), tt.reshape(-1, 3), shade=shade, mix=mix, one=one, two=two, q=q)

def trees(p, n, kind='tree', near=5.):
    x0, z0, x1, z1 = p.bounds; got = []
    for _ in range(n * 6):
        a, b = rng.uniform(x0, x1), rng.uniform(z0, z1)
        if len(got) >= n: break
        if p.contains(Point(a, b)) and all((a - c) ** 2 + (b - d) ** 2 > near * near for c, d in got): got.append((a, b)); thing(kind if rng.random() < .7 else 'tree2', a, b, rng.random() * 6.28, rng.uniform(.8, 1.35), .3)

USE = []
def district(x, z):
    """What is built here: down town in the south, brick on the hills, works in the west."""
    d = math.hypot(x * 1.0, (z + 430) * .85)
    if d < 360: return 'towers', 150 - d * .26
    if x < -780 and -900 < z < 500: return 'works', 0
    if d < 640: return 'mid', 0
    return 'old', 0
for k, (cells, p) in enumerate(BLOCKS):
    inner = kerb(p); x0, z0, x1, z1 = inner.bounds; cx, cz = (x0 + x1) / 2, (z0 + z1) / 2; square = inner.area / max(1., (x1 - x0) * (z1 - z0)); kind, high = district(cx, cz); i0 = min(c[0] for c in cells); j0 = min(c[1] for c in cells)
    if PARK[0] <= i0 < PARK[1] and PARK[2] <= j0 < PARK[3] and len(cells) > 6: use = 'park'
    elif square < .93: use = 'green'
    else: r = rng.random(); use = 'square' if r < .035 else 'parking' if r < (.12 if kind in ('works', 'mid') else .06) else kind
    USE.append(use)
    if use == 'park':
        # Grass with paths and a pond.
        m = np.array([cx, cz]); pond = Polygon([(m[0] + 40 + 58 * math.cos(a) * (1 + .15 * math.sin(3 * a)), m[1] - 45 + 40 * math.sin(a) * (1 + .1 * math.cos(2 * a))) for a in np.linspace(0, 2 * math.pi, 40)[:-1]]); from shapely.geometry import LineString
        ways = unary_union([LineString([(x0, z0), (cx - 30, cz + 20), (x1, z1)]).buffer(2.4), LineString([(x0, z1), (cx - 30, cz + 20), (x1, z0 + 60)]).buffer(2.4), Point(cx - 30, cz + 20).buffer(17), LineString([(x0, cz), (x1, cz + 40)]).buffer(2.)]).intersection(inner).difference(pond.buffer(3)); green = inner.difference(ways).difference(pond.buffer(1.2)); floor_of(green, GRASS, GRASS, 0., .62); floor_of(ways, SAND, PAVING, .3, .72); floor_of(pond.buffer(1.2).difference(pond), ROCK, CONCRETE, .4, .6)
        trees(green.buffer(-4), 210, near=9.); POND = pond
        for a in np.arange(0, 6.28, .7): thing('bench', cx - 30 + 14 * math.sin(a), cz + 20 + 14 * math.cos(a), a + math.pi, 1., .5)
        for a in np.arange(.35, 6.28, 1.4): q = (cx - 30 + 15.6 * math.sin(a), cz + 20 + 15.6 * math.cos(a)); thing('lamp', q[0], q[1], a + math.pi, 1., .14)
        posts.append((float('nan'), 0, 0)); posts.pop()
    elif use == 'green': floor_of(inner, GRASS, GRASS, 0., .62); trees(inner.buffer(-3), max(3, int(inner.area / 260)))
    elif use == 'square':
        floor_of(inner, PAVING, SLABS, .35, .72); trees(inner.buffer(-2).difference(inner.buffer(-7)), int(inner.length / 13), near=9.)
        for a in np.arange(0, 6.28, 1.05): thing('bench', cx + 9 * math.sin(a), cz + 9 * math.cos(a), a, 1., .5)
        for a in np.arange(.5, 6.28, 1.05): thing('planter', cx + 5 * math.sin(a), cz + 5 * math.cos(a), a, 1.3, .9)
    elif use == 'parking':
        floor_of(inner, TARMAC, TARMAC, 0., .55)
        for zz in np.arange(z0 + 6, z1 - 4, 13.):
            for xx in np.arange(x0 + 4, x1 - 3, 2.9):
                if rng.random() < .42: things['parked'].append((xx, float(level(xx, zz)) + CURB, zz, 0. if rng.random() < .5 else math.pi, 1., rng.random()))
    else:
        floor_of(inner, CONCRETE, TARMAC, .5, .5); a, b, c, d = x0, z0, x1, z1
        if kind == 'towers': towers(k, a, b, c, d, high)
        elif kind == 'mid': rows(k, a, b, c, d, (3, 9), [0, 1, 2, 3, 4, 5, 6, 10, 15, 2], .55) if rng.random() < .75 else towers(k, a, b, c, d, 34)
        elif kind == 'works':
            W, D = c - a, d - b
            if rng.random() < .3:                                               # a yard with containers
                for zz in np.arange(b + 4, d - 5, 6.2):
                    for xx in np.arange(a + 3, c - 13, 13.4):
                        if rng.random() < .62:
                            n = rng.integers(1, 4); y = float(level(xx + 6, zz + 1.2)) + CURB; h = HOUSE.setdefault(quarter(xx, zz), Heap('p', 'n', 'c', 'u', 'o', 'k'))
                            for s in range(n): cube(h, xx, zz, xx + 12.2, zz + 2.45, y + s * 2.6, y + s * 2.6 + 2.56, ROOFS, 8.2, np.array([(.55, .14, .08), (.10, .28, .45), (.16, .36, .22), (.72, .46, .10), (.6, .6, .58)][rng.integers(5)]), .25, s == n - 1)
                            boxes[k].append((xx, zz, xx + 12.2, zz + 2.45, y + n * 2.6))
            else: rows(k, a, b, c, d, (0, 2), [12, 13, 13, 12, 3], .4)
        else: rows(k, a, b, c, d, (2, 5), [0, 0, 1, 2, 5, 6, 7, 7, 15, 2], .5)

# --- Trees, bins, lights and parked cars along the streets -------------------------------------------------------------
def beside(a, b, place, h, turn, town):
    """place(t, side, out) gives x, z."""
    for s in (-1, 1):
        for t in np.arange(a + 7 + rng.uniform(0, 5), b - 6, 11.):
            x, z = place(t, s, 1.0); r = rng.random()
            if r < (.55 if town == 'old' else .32): thing('tree', x, z, rng.random() * 6.28, rng.uniform(.62, .95), .16)
            elif r < .62: thing('hydrant', x, z, turn if s > 0 else turn + math.pi, 1., .16)
            elif r < .70: thing('bin', x, z, turn, 1., .22)
        if h < 6.4:                                                              # cars stand at the side of the small streets
            for t in np.arange(a + 8, b - 8, 5.9):
                if rng.random() < .36: x, z = place(t, s, -1.12); things['parked'].append((x, float(level(x, z)), z, turn if s > 0 else turn + math.pi, 1., rng.random()))
for (i, j), (a, b) in seg_av.items(): beside(a, b, lambda t, s, o: (X[i] + s * (HALFX[i] + o), t), HALFX[i], 0., district(X[i], (a + b) / 2)[0])
for (i, j), (a, b) in seg_st.items(): beside(a, b, lambda t, s, o: (t, Z[j] - s * (HALFZ[j] + o)), HALFZ[j], math.pi / 2, district((a + b) / 2, Z[j])[0])
LIGHTS = []
for i, j, arms in crossings:
    big = HALFX[i] > 7 and HALFZ[j] > 7 and all(arms); mid = all(arms) and (HALFZ[j] > 7 or (i * 7 + j * 3) % 4 == 0)
    LIGHTS.append(1. if mid else 0.)
    for (sx, sz, turn, arm) in ((1, -1, 0., arms[1]), (-1, 1, math.pi, arms[0]), (-1, -1, math.pi / 2, arms[3]), (1, 1, -math.pi / 2, arms[2])):
        if not arm: continue
        # Who comes from the south stops at the south side and looks at the light on the far right corner.
        if turn in (0., math.pi): x, z = X[i] + sx * (HALFX[i] + .9), Z[j] - sz * (HALFZ[j] + 1.2)
        else: x, z = X[i] - sx * (HALFX[i] + 1.2), Z[j] + sz * (HALFZ[j] + .9)
        if mid: thing('light', x, z, turn, 1. if turn in (0., math.pi) else 2., .12, own=(len(LIGHTS) - 1))
        else:
            if turn in (0., math.pi): x, z = X[i] + sx * (HALFX[i] + .6), Z[j] + sz * (HALFZ[j] + FILLET + .4)
            else: x, z = X[i] + sx * (HALFX[i] + FILLET + .4), Z[j] + sz * (HALFZ[j] + .6)
            thing('stop', x, z, turn, 1., .07)

# --- The shore ------------------------------------------------------------------------------------------------------------
n = len(RP)
def shore(o0, o1, y0, y1, **o):
    for a in range(0, n, 42):
        k = np.arange(a, min(a + 42, n) + 1); p, q, s = RP[k % n], RN[k % n], np.where(k < n, RS[np.minimum(k, n)], LENGTH); m = len(k); A, B = p + q * o0, p + q * o1; x, z = np.r_[A[:, 0], B[:, 0]], np.r_[A[:, 1], B[:, 1]]; i = np.arange(m - 1); t = np.r_[np.stack([i, i + 1, m + 1 + i], 1), np.stack([i, m + 1 + i, m + i], 1)]
        nn = np.tile([0., 1, 0], (2 * m, 1)) if abs(o1 - o0) > abs(y1 - y0) else np.c_[np.r_[q, q][:, 0], np.full(2 * m, .02), np.r_[q, q][:, 1]] * o.get('face', 1)
        w = max(abs(o1 - o0), abs(y1 - y0)); P = np.stack([x, np.r_[np.full(m, y0), np.full(m, y1)], z], 1); c = np.cross(P[t[:, 1]] - P[t[:, 0]], P[t[:, 2]] - P[t[:, 0]]); f = (c * nn[t[:, 0]]).sum(1); t[f < 0] = t[f < 0][:, ::-1]
        ground(x, z, P[:, 1], np.stack([np.r_[np.zeros(m), np.full(m, w)], np.r_[s, s]], 1), nn, t, turn=False, **{v: o[v] for v in o if v != 'face'})
g0 = 2.5
shore(LOOP, LOOP + .16, g0 - .02, g0 + CURB, shade=.82, one=CONCRETE, two=CONCRETE, face=-1); shore(LOOP + .16, LOOP + 6, g0 + CURB, g0 + CURB, shade=.72, mix=.3, one=PAVING, two=SLABS); shore(LOOP + 6, LOOP + QUAY, g0 + CURB, g0 + CURB, shade=.7, mix=.2, one=SLABS, two=CONCRETE)
E_ = LOOP + QUAY; shore(E_, E_, g0 + CURB, g0 + .95, shade=.75, one=CONCRETE, two=CONCRETE, face=-1); shore(E_, E_ + .35, g0 + .95, g0 + .95, shade=.85, one=CONCRETE, two=CONCRETE); shore(E_ + .35, E_ + .35, g0 + .95, plan.SEA - 1.5, shade=.6, mix=.5, one=CONCRETE, two=ROCK)
SEA_ = Heap('p', 'u')
for o0, o1 in ((0, 14), (14, 50), (50, 170), (170, 600), (600, 1900), (1900, 5200)):
    k = np.arange(n + 1); st = 1 if o1 < 200 else 4; k = np.unique(np.r_[k[::st], n]); p, q, s = RP[k % n], RN[k % n], np.where(k < n, RS[np.minimum(k, n)], LENGTH); m = len(k); far = lambda o: p + q * (E_ + .3 + o); A, B = far(o0), far(o1); clear = lambda o: max(0., .42 - o / 90)
    P = np.stack([np.r_[A[:, 0], B[:, 0]], np.full(2 * m, plan.SEA), np.r_[A[:, 1], B[:, 1]]], 1); i = np.arange(m - 1); t = np.r_[np.stack([i, i + 1, m + 1 + i], 1), np.stack([i, m + 1 + i, m + i], 1)]; SEA_.add(up_side(P, t), p=P, u=np.stack([np.r_[np.full(m, o0 + 1.), np.full(m, o1)], np.zeros(2 * m), np.r_[np.full(m, clear(o0)), np.full(m, clear(o1))], np.r_[s, s]], 1))
c = np.array(POND.exterior.coords)[:-1]; m = np.array([POND.centroid.x, POND.centroid.y]); y = float(level(*m)) - .05; P = np.r_[[[m[0], y, m[1]]], np.stack([c[:, 0], np.full(len(c), y), c[:, 1]], 1)]; i = np.arange(len(c)); SEA_.add(up_side(P, np.stack([np.zeros(len(c), int), 1 + i, 1 + (i + 1) % len(c)], 1)), p=P, u=np.r_[[[25., 0, .5, 0]], np.tile([2.5, 0, .7, 0], (len(c), 1))])

# --- Files ------------------------------------------------------------------------------------------------------------------------
f = apx.File(); total = {}
def put(name, heap, cols, grow=0.):
    v, t = heap.done(); f.mesh(name, [(u, kind, v[c][:, :w] if w else v[c]) for u, kind, c, w in cols], t, grow); total[name.split('/')[0]] = total.get(name.split('/')[0], 0) + len(t)
for q, h in sorted(ROAD.items()): put(f'road/{q:03d}', h, [('Position', 'f4', 'p', 3), ('Normal', 's1', 'n', 4), ('Color', 'u1', 'c', 4), ('TexCoord0', 'f4', 'u', 2), ('TexCoord1', 'f4', 'o', 4)])
for q, h in sorted(GROUND.items()): put(f'ground/{q:03d}', h, [('Position', 'f4', 'p', 3), ('Normal', 's1', 'n', 4), ('Color', 'u1', 'c', 4), ('TexCoord0', 'f4', 'u', 2)])
H_ = [('Position', 'f4', 'p', 3), ('Normal', 's1', 'n', 4), ('Color', 'u1', 'c', 4), ('TexCoord0', 'f4', 'u', 2), ('TexCoord1', 'u1', 'o', 4), ('TexCoord2', 'f2', 'k', 2)]
for q, h in sorted(HOUSE.items()): put(f'house/{q:03d}', h, H_)
for q, h in sorted(FAR.items()): put(f'far/{q:03d}', h, H_)
put('sea/000', SEA_, [('Position', 'f4', 'p', 3), ('TexCoord0', 'f4', 'u', 4)]); size = f.save(OUT + '/City.apx')

def numbers(*a): 
    a = [np.asarray(v, np.float32).ravel() for v in a]; return b''.join(struct.pack('<i', len(v)) + v.tobytes() for v in a)
counts = np.cumsum([0] + [len(b) for b in boxes]); cell = OWN.astype(float)
C = [(i, j, l, *map(float, arms)) for (i, j, arms), l in zip(crossings, LIGHTS)]
with open(OUT + '/city.bytes', 'wb') as g:
    g.write(b'CTY1' + numbers([HX, HZ, RC, LOOP, WALK, CURB, FILLET, plan.RAMP, QUAY, plan.SEA], X, Z, HALFX, HALFZ, plan.NODE, AV, ST, cell, counts, [v for b in boxes for r in b for v in r], posts, C, [[p[0], p[1]] for p in RP], RS))
    g.write(struct.pack('<i', len(kinds)))
    for k in kinds: g.write(numbers(things[k]))

# The map: roads light on dark ground, water blue.
from PIL import Image, ImageDraw
S, W = 1024, 2 * (HZ + 60); im = Image.new('RGB', (S * 2, S * 2), (22, 58, 84)); d = ImageDraw.Draw(im); T = lambda p: [((x + W / 2) / W * S * 2, (W / 2 - z) / W * S * 2) for x, z in p]
d.polygon(T(plan.rounded(-LOOP - QUAY).exterior.coords), fill=(116, 118, 122)); d.polygon(T(plan.rounded(-LOOP).exterior.coords), fill=(226, 228, 232))
for (cells, p), u in zip(BLOCKS, USE): d.polygon(T(p.exterior.coords), fill={'park': (62, 104, 58), 'green': (62, 104, 58), 'square': (120, 112, 98), 'parking': (74, 76, 80)}.get(u, (52, 55, 61)))
d.polygon(T(POND.exterior.coords), fill=(22, 58, 84)); im.resize((S, S), Image.LANCZOS).save(PICS + '/city_map.png')
print('triangles', total, 'file', round(size / 1e6, 1), 'MB'); print({k: len(v) for k, v in things.items()}, 'boxes', counts[-1], 'posts', len(posts), 'crossings', len(C), 'length of Harbour Drive', round(LENGTH))
from collections import Counter; print(Counter(USE))
