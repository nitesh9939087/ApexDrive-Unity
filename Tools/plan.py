"""The plan of the free city: an island of 2.3 x 2.6 kilometres with a road along the sea, avenues, streets, hills and blocks.
x is east, z is north, y is up. Avenues run north, streets run east. City.cs works with the same sums."""
import numpy as np
from shapely.geometry import Polygon, box
from shapely.ops import unary_union

HX, HZ, RC, LOOP = 1150., 1300., 150., 8.6       # middle line of Harbour Drive, its corners, half its width
WALK, CURB, FILLET, RAMP = 3.3, .15, 5., 11.     # pavement, height of the kerb, round corners, metres in which a street starts to climb
QUAY = 12.                                       # promenade between Harbour Drive and the railing
SEA = -1.6
rng = np.random.default_rng(2026)

def spread(total, n, low, high):
    w = rng.uniform(low, high, n); return np.concatenate([[0], np.cumsum(w / w.sum() * total)])
X = np.round(-HX + spread(2 * HX, 20, .84, 1.16), 1); Z = np.round(-HZ + spread(2 * HZ, 31, .86, 1.14), 1); NX, NZ = len(X), len(Z)
HALFX = np.full(NX, 7.3); HALFX[4::4] = 10.8; HALFX[0] = HALFX[-1] = LOOP
HALFZ = np.full(NZ, 5.5); HALFZ[5::5] = 7.3; HALFZ[15] = 10.8; HALFZ[0] = HALFZ[-1] = LOOP
AV = np.ones((NX, NZ - 1), bool); ST = np.ones((NX - 1, NZ), bool)       # which stretches of avenue and street are there
PARK = (8, 12, 17, 23)                           # avenues 8 to 12, streets 17 to 23
AV[PARK[0] + 1:PARK[1], PARK[2]:PARK[3]] = False; ST[PARK[0]:PARK[1], PARK[2] + 1:PARK[3]] = False
for _ in range(44):                              # some blocks grow together
    i, j = rng.integers(2, NX - 3), rng.integers(2, NZ - 3)
    if rng.random() < .5:
        if HALFX[i] < 8 and AV[i, j - 1:j + 2].all() and ST[i - 1:i + 1, j:j + 2].all(): AV[i, j] = False
    elif HALFZ[j] < 6 and ST[i - 1:i + 2, j].all() and AV[i:i + 2, j - 1:j + 1].all(): ST[i, j] = False
XX, ZZ = np.meshgrid(X, Z, indexing='ij')
def bump(x, z, high, wide): return high * np.exp(-((XX - x) ** 2 + (ZZ - z) ** 2) / (2 * wide * wide))
_e = np.clip((np.minimum(HX - np.abs(XX), HZ - np.abs(ZZ)) - 60) / 170, 0, 1); _e = _e * _e * (3 - 2 * _e)
NODE = np.round(2.5 + _e * (bump(430, 660, 38, 215) + bump(-540, 420, 25, 170) + bump(640, -560, 13, 140) + bump(-250, 980, 12, 120)), 2); NODE[_e <= 0] = 2.5
for i, j in ((a, b) for a in range(PARK[0], PARK[1] + 1) for b in range(PARK[2], PARK[3] + 1)): NODE[i, j] = min(NODE[i, j], 5.0)
STEEP = .10                                      # no street climbs more than this from corner to corner
for _ in range(60):
    for k, (axis, gap) in enumerate(((0, np.diff(X)[:, None]), (1, np.diff(Z)[None]))):
        a, b = (NODE[:-1], NODE[1:]) if axis == 0 else (NODE[:, :-1], NODE[:, 1:]); np.minimum(a, b + STEEP * gap, out=a); np.minimum(b, a + STEEP * gap, out=b)
NODE = np.round(NODE, 2)

def climb(d, L, a, b):
    """0 to 1 over a stretch of L metres that stays level for a metres at its start and b at its end, with soft beginnings."""
    M = L - a - b; u = np.clip(d - a, 0, M); r = np.minimum(RAMP, M * .45); s = 1 / (M - r); return np.where(u < r, s * u * u / (2 * r), np.where(u > M - r, 1 - s * (M - u) ** 2 / (2 * r), s * (u - r / 2)))
def level(x, z):
    """Height of the ground without kerbs."""
    x, z = np.asarray(x, float), np.asarray(z, float); i = np.clip(np.searchsorted(X, x) - 1, 0, NX - 2); j = np.clip(np.searchsorted(Z, z) - 1, 0, NZ - 2)
    p = climb(x - X[i], X[i + 1] - X[i], HALFX[i] + FILLET, HALFX[i + 1] + FILLET); q = climb(z - Z[j], Z[j + 1] - Z[j], HALFZ[j] + FILLET, HALFZ[j + 1] + FILLET)
    return (NODE[i, j] * (1 - p) + NODE[i + 1, j] * p) * (1 - q) + (NODE[i, j + 1] * (1 - p) + NODE[i + 1, j + 1] * p) * q
def lean(x, z, e=.25): 
    n = np.stack([(level(np.asarray(x) - e, z) - level(np.asarray(x) + e, z)) / (2 * e), np.ones(np.shape(x)), (level(x, np.asarray(z) - e) - level(x, np.asarray(z) + e)) / (2 * e)], -1); return n / np.linalg.norm(n, axis=-1, keepdims=True)

def rounded(inset, segs=12):
    hx, hz, r = HX - inset, HZ - inset, RC - inset; return box(-hx + r, -hz + r, hx - r, hz - r).buffer(r, quad_segs=segs)
def outside(x, z, inset=0.):
    """Distance to the middle line of Harbour Drive, less than 0 inside."""
    qx = np.abs(x) - (HX - RC); qz = np.abs(z) - (HZ - RC); return np.hypot(np.maximum(qx, 0), np.maximum(qz, 0)) + np.minimum(np.maximum(qx, qz), 0) - RC
INNER = rounded(LOOP)

def low_edge(x, sign):
    """Where the inner edge of Harbour Drive lies north or south at this x."""
    r, cx = RC - LOOP, HX - RC; d = max(0., abs(x) - cx); return sign * (HZ - RC + np.sqrt(max(0., r * r - d * d)))
def side_edge(z, sign):
    r, cz = RC - LOOP, HZ - RC; d = max(0., abs(z) - cz); return sign * (HX - RC + np.sqrt(max(0., r * r - d * d)))

def blocks():
    """Each block with its cells and its outline: [(list of (i, j), polygon)]"""
    own = -np.ones((NX - 1, NZ - 1), int); out = []
    for i in range(NX - 1):
        for j in range(NZ - 1):
            if own[i, j] >= 0: continue
            k = len(out); todo = [(i, j)]; own[i, j] = k; cells = []
            while todo:
                a, b = todo.pop(); cells.append((a, b))
                for c, d, open_ in ((a + 1, b, AV[a + 1, b] if a + 1 < NX - 1 else True), (a - 1, b, AV[a, b] if a > 0 else True), (a, b + 1, ST[a, b + 1] if b + 1 < NZ - 1 else True), (a, b - 1, ST[a, b] if b > 0 else True)):
                    if not open_ and own[c, d] < 0: own[c, d] = k; todo.append((c, d))
            parts = []
            for a, b in cells:
                parts.append(box(X[a] + (HALFX[a] if AV[a, b] else -.01), Z[b] + (HALFZ[b] if ST[a, b] else -.01), X[a + 1] - (HALFX[a + 1] if AV[a + 1, b] else -.01), Z[b + 1] - (HALFZ[b + 1] if ST[a, b + 1] else -.01)))
            p = unary_union(parts).buffer(.02, join_style=2).buffer(-.02, join_style=2).intersection(INNER); p = p.buffer(-FILLET, quad_segs=5).buffer(FILLET, quad_segs=5)
            if p.geom_type != 'Polygon': p = max(p.geoms, key=lambda g: g.area)
            out.append((cells, p))
    return out, own

if __name__ == '__main__':
    b, own = blocks(); print(NX, NZ, 'blocks', len(b), 'area', sum(p.area for _, p in b) / 1e6, 'steepest', max(np.abs(np.diff(NODE, axis=0) / np.diff(X)[:, None]).max(), np.abs(np.diff(NODE, axis=1) / np.diff(Z)[None]).max()), 'top', NODE.max()); print(np.diff(X).round(), np.diff(Z).round())
