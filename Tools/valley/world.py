"""What stands along the valley circuit: walls, rails, tyres, fences, masts, boards, stands, the land with its hills and pond, trees.
Walls, stands and people are pieces of the harbour, laid along another road (harbour.py). python3 world.py OUT"""
import json, os, sys
import numpy as np
import line
from line import FOOT, LAP, N, S, gap, part, ramp, smooth
from harbour import Harbour, cut, fine, join, mirror, moved, only
from road import L, chunks, normals, upward
sys.path.append(os.path.join(line.HERE, '..')); import apx

LEFT, RIGHT = 0, 1; SIGN = (-1, 1); STRAIGHT = 488       # so far the start straight is the one of the harbour
PILE = .84                                              # metres from one pile of tyres to the next
STANDS = [(1184, 'stands1178', 1178, LEFT), (1888, 'stands2058', 2058, LEFT), (3216, 'stands2498', 2498, LEFT), (2496, 'stands1178', 1178, LEFT)]  # where, which one, its place at the harbour

def tight(s, side):
    """Radius of the wall at this place, + where it stands on the inside of the bend."""
    k = L.at(smooth(L.k, 3), s) * SIGN[side]; r = 1 / np.maximum(np.abs(k), 1e-4); w = FOOT + L.at(L.room[side], s); return r - w * np.sign(k)

# --- Which wall stands where --------------------------------------------------------------------------
def real(s, x, y=0.):
    """Metres on the ground for one metre of the lap, beside the road."""
    a, b = L.bend(np.array([s - .5, s + .5]), np.array([x, x], float), np.array([y, y], float)); return float(np.hypot(*(b - a)[[0, 2]]))

def walls():
    """One letter for each 8 metres and side: B boards, A rail, T tyres, C soft blocks, P plain concrete, - nothing (the start straight has its own), and where a fence stands."""
    n = LAP // 8; at = np.arange(n) * 8 + 4.; kind = np.full((2, n), 'A', '<U1'); net = np.zeros((2, n), bool)
    for place, deg, r, name in L.corners:
        d = gap(at, place); half = abs(np.radians(deg)) * r / 2; out = LEFT if deg > 0 else RIGHT
        kind[out][(d > -half - 130) & (d < -half - 38)] = 'B'; kind[out][(d > half + 12) & (d < half + 80)] = 'B'; net[out] |= (d > -half - 60) & (d < half + 40)
        kind[out][(d > -half - 38) & (d < half + 12)] = 'T' if r < 60 else 'B'
    for place, half in ((2934, 44),): kind[RIGHT][np.abs(gap(at, place)) < half] = 'C'
    for place, _, _, side in STANDS: d = gap(at, place + 45); net[side] |= np.abs(d) < 60; kind[side][(np.abs(d) < 52) & (kind[side] == 'A')] = 'B'
    for side in (0, 1): net[side] |= (at < 620) | (at > LAP - 80); kind[side][at > LAP - 60] = 'B'; kind[side][(at > STRAIGHT) & (at < 560)] = 'B'; kind[side][at < STRAIGHT] = '-'
    # Where another part of the road passes close by, a fence keeps cars apart.
    for side in (0, 1): net[side] |= L.at(near[side], at) < 24
    return kind, net

def neighbours():
    """Metres from each wall to the wall of another part of the road."""
    from scipy.spatial import cKDTree
    out = np.zeros((2, N)); j = np.arange(0, N, 4); mid = np.stack([L.x[j], L.z[j]], 1)
    for side in (0, 1):
        x = SIGN[side] * (FOOT + L.room[side]); p = L.flat(S, x, 0 * S)[:, [0, 2]]; d = np.linalg.norm(p[:, None] - mid[None], axis=2) - FOOT - L.room.max(0)[j][None]; d[np.abs(gap(S[:, None], j[None])) < 110] = 999; out[side] = d.min(1)
    return out
near = neighbours()

def roadside(f, H):
    big = {k: [] for k in ('farSide', 'midSide', 'nearSide', 'net')}
    def put(layer, q, at, side=None, along=True): big[layer].append(moved(q, at))
    # The start straight: everything that stands there, from the first grid place to the end of the grandstand.
    for layer in big: put(layer, H.take(layer, 0, STRAIGHT), 0)
    kind, net = walls(); wall = dict(x=(8, 9.2), y=(-1, 1.62)); left = dict(x=(-9.2, -8), y=(-1, 1.62))
    def both(layer, a, b): q = H.take(layer, a, b, **wall); return [mirror(q), q]
    plain, rail, posts = both('farSide', 1704, 1712), both('farSide', 1528, 1536), both('midSide', 1528, 1536)
    pile = [H.take('nearSide', 2096 + k * .64, 2096.64 + k * .64, (-9, -7.9), (-1, 1.6)) for k in range(25)]; block = both('farSide', 1104, 1112)
    # Boards: one advertiser on each 8 metres, those of the left wall and of the right wall of the harbour.
    boards = [[], []]
    for side in (0, 1):
        for a in range(496, 1000 if side else 1600, 8):
            q = H.take('farSide', a, a + 8, **(wall if side else left))
            if len(q['t']) == 10 and .15 < q['u'][:, 1].min() < .6: boards[side].append(q)
    print('boards to choose from', [len(b) for b in boards]); short = {}
    def panel(key, q, layer, at, step):
        if step < 8:
            if (key, step) not in short: short[key, step] = fine(q, step)
            q = short[key, step]
        put(layer, q, at)
    fence = [H.take('net', 2096, 2104, (-9, -8)), None]; poles = [H.take('nearSide', 100, 108, (-9, -8), (.8, 4)), None]; fence[1], poles[1] = mirror(fence[0]), mirror(poles[0])
    for side in (0, 1):
        for i, k in enumerate(kind[side]):
            at = i * 8; r = min(tight(at + d, side) if tight(at + d, side) > 0 else 1e3 for d in (0., 4., 8.)); r = min(r, min(abs(float(tight(at + d, side))) for d in (0., 4., 8.))); step = 1. if r < 14 else 2. if r < 60 else 4. if r < 160 else 8.
            if k == 'B': g = (i // 5 * 7 + side * 3) % len(boards[side]); panel(('b', side, g), boards[side][g], 'farSide', at, step)
            elif k == 'C': panel(('c', side), block[side], 'farSide', at, step); put('midSide', posts[side], at)
            elif k in 'AT':
                panel(('a', side), rail[side], 'farSide', at, step); put('midSide', posts[side], at)
                if k == 'T' and (i == 0 or kind[side][i - 1] != 'T'):       # piles of tyres, each as wide as it is, however long the wall is outside of the bend
                    s, end, n = at, at + 8 * next((j for j, o in enumerate(kind[side][i:]) if o != 'T'), 0), 0
                    while s < end: q = pile[n % 25]; share = PILE / .64 / real(s, SIGN[side] * 8.2); q = dict(q, s=q['s'] * share); put('nearSide', q if side == LEFT else mirror(q), s); s += .64 * share; n += 1
            if net[side][i] and k != '-': panel(('n', side), fence[side], 'net', at, step); put('nearSide', poles[side], at)
    # A mast every 60 metres, left and right in turn: the light at night falls from there (lane() in road.py).
    mast = [H.take('farSide', 148, 152, (-12, -8.2), (-.3, 14)), H.take('farSide', 568, 572, (8.2, 12), (-.3, 14))]
    mast = [only(q, q['t'][~((q['y'][q['t']].max(1) < 1.6) & (np.abs(q['x'][q['t']]).min(1) < 8.9))]) for q in mast]
    for s in range(510, LAP, 60): side = LEFT if (s - 30) % 120 == 0 else RIGHT; put('farSide', mast[side], s - 2)
    # 150, 100 and 50 metres before the corners that need the brake.
    sign = {}
    for side, places in ((RIGHT, (930, 980, 1030)), (LEFT, (1900, 1950, 2000))):
        lim = (8.3, 9.8) if side else (-9.8, -8.3)
        for m, a in zip((150, 100, 50), places): q = H.take('farSide', a - 2, a + 2, lim, (-.3, 2.8)); sign[side, m] = moved(only(q, q['t'][q['y'][q['t']].max(1) > 1.15]), -2)
    for name in ('Mill Hill', 'Orchard', 'Chapel', 'Brook', 'Low Step', 'Forest Gate'):
        place, deg, r, _ = next(c for c in L.corners if c[3] == name); turn = place - abs(np.radians(deg)) * r / 2; side = LEFT if deg > 0 else RIGHT
        for m in (150, 100, 50):
            if (name, m) not in (('Brook', 150), ('Low Step', 150), ('Forest Gate', 150), ('Forest Gate', 100)): put('farSide', sign[side, m], turn - m)
    # Bridges and gates across the road.
    gate = [H.take('farSide', 1230, 1234, (-14, 14), (-.3, 9)), H.take('farSide', 2294, 2298, (-14, 14), (-.3, 9))]; gate = [only(q, q['t'][~((q['y'][q['t']].max(1) < 1.6) & (np.abs(np.abs(q['x'][q['t']]) - 8.4).max(1) < .5) & (np.ptp(q['s'][q['t']], axis=1) > 3))]) for q in gate]
    put('farSide', cut(gate[0], 4.), 860); put('farSide', gate[1], 2700)
    bridge = join([H.take(layer, 1553, 1567, (-15, 15), (1.7, 12)) for layer in ('farSide', 'midSide')] + [H.take('farSide', 1553, 1567, (-15, -9.2), (-.3, 12))] + [H.take('farSide', 1553, 1567, (9.2, 15), (-.3, 12))]); put('farSide', bridge, 1700)
    for layer, parts in big.items():
        q = join(parts); P = L.bend(q['s'], q['x'], q['y']); Q = L.turn(q['s'], q['x'], q['n']); mid = q['s'][q['t']].mean(1)
        attrs = [('Position', 'f4', P), ('Normal', 's1', np.c_[Q, 0 * q['s']])] + ([('TexCoord0', 'f4', q['u'])] if layer == 'net' else [('Color', 'u1', q['c']), ('TexCoord0', 'u2', q['u']), ('TexCoord1', 'u1', q['o'])])
        chunks(f, layer, attrs, q['t'], mid, 60. if layer == 'nearSide' else 120.)

def stands(f, H):
    fans(f, H)
    def put(layer, name, by):
        q = moved(H.layers[layer], by); attrs = [('Position', 'f4', L.bend(q['s'], q['x'], q['y'])), ('Normal', 's1', np.c_[L.turn(q['s'], q['x'], q['n']), 0 * q['s']]), ('Color', 'u1', q['c']), ('TexCoord0', 'f4', q['u']), ('TexCoord1', 'u1', q['o'])]; f.mesh(name, *apx.compact(attrs, q['t']))
    for k in (60, 280):
        for what in ('stands', 'people'): put(f'{what}{k}', f'{what}{k}/00', 0)
    H.layers['stands0/00'], H.layers['people0/00'] = H.take('stands4640', 4800, 4861), H.take('people4640', 4800, 4861); put('stands0/00', 'stands0/00', 0); put('people0/00', 'people0/00', 0)
    for i, (at, layer, home, _) in enumerate(STANDS): put(layer, f'{layer}/{i + 1:02d}', at - home); put(layer.replace('stands', 'people'), f"{layer.replace('stands', 'people')}/{i + 1:02d}", at - home)

def fans(f, H):
    """People who stand behind the fences outside of the corners: those who stand at the fence of the harbour's start straight."""
    pool = H.take('people60', 60, 280, (-14.2, -11), (-.3, 2.6)); s = pool['s'][pool['t']].mean(1); kind, net = walls(); parts = []
    for place, deg, r, name in L.corners:
        half = abs(np.radians(deg)) * r / 2; side = LEFT if deg > 0 else RIGHT
        a, k = place - half - 40, -1
        while a < place + half + 30:
            k += 1; share = 1 / real(a + 12, SIGN[side] * 12.5); at = a; a += 24 * share        # each person as wide as they are
            if near[side][int(at + 12) % N] < 30 or not net[side][int((at + 12) % LAP) // 8] or at > LAP - 40: continue
            b = (k * 53 + int(place)) % 190; q = moved(only(pool, pool['t'][(s >= b) & (s < b + 24)]), -b); q = dict(q, s=q['s'] * share + at); parts.append(mirror(q) if side == RIGHT else q)
    q = join(parts); q['y'] = q['y'] - .06; mid = q['s'][q['t']].mean(1); print('fans', len(q['t'])); chunks(f, 'people', [('Position', 'f4', L.bend(q['s'], q['x'], q['y'])), ('Normal', 's1', np.c_[L.turn(q['s'], q['x'], q['n']), 0 * q['s']]), ('Color', 'u1', q['c']), ('TexCoord0', 'f4', q['u']), ('TexCoord1', 'u1', q['o'])], q['t'], mid)

# --- The land -------------------------------------------------------------------------------------------
GRASS, SAND, FOREST, ROCK, CONCRETE, TARMAC, SLABS = 4, 3, 6, 5, 2, 7, 1; SEA = -1.6            # the tiles of Ground.shader; water always lies at -1.6
WATER = (-36., -92., 24., 60.)                                                      # middle and half sizes of the pond
YARDS = [(RIGHT, 0, 320, (None, 14.1, 20.2, 27.5, 40, 54), (TARMAC, SLABS, SLABS, TARMAC, CONCRETE)), (LEFT, 0, STRAIGHT, (None, 14, 19.5, 28, 38), (CONCRETE, TARMAC, TARMAC, SLABS))]      # side, from, to, borders to the outside, what lies between them
HOUSES = [(35, 262, 17, 8), (418, -95, 5, 3), (-95, 492, 4, 4), (-352, 96, 6, 5), (-22, 28, 2, 9)]     # villages and farms: middle, how many houses, seed
rng = np.random.default_rng(7)

def noise(p, size, seed):
    """Soft hills between -1 and 1."""
    g = np.random.default_rng(seed); out = 0
    for k in range(5): a = g.uniform(0, 2 * np.pi); w = 2 * np.pi / size * g.uniform(.6, 1.5); out = out + np.sin((p[:, 0] * np.cos(a) + p[:, 1] * np.sin(a)) * w + g.uniform(0, 6.28)) * g.uniform(.6, 1.2)
    return out / 2.6

class Land:
    """Height of the land at any place, and what grows there."""
    def __init__(self):
        from scipy.spatial import cKDTree, ConvexHull
        self.i = np.arange(0, N, 6); mid = np.stack([L.x, L.z], 1); self.mid = mid[self.i]; self.up = L.up[self.i]; self.tree = cKDTree(mid); self.edges = []
        for side in (0, 1): x = SIGN[side] * (FOOT + L.room[side]); self.edges.append(L.flat(S, x, 0 * S)[:, [0, 2]])
        self.edge = cKDTree(np.concatenate(self.edges)); q = ConvexHull(mid); self.hull = q.equations[:, :3]
        # Behind the stands and the pits the land stays level.
        flat = [(k * 8., side, cols[-1] + 6) for side, a, b, cols, _ in YARDS for k in range(a // 8 - 1, b // 8 + 2)]
        for at, _, _, side in STANDS: flat += [(at + k, side, 16) for k in range(-12, 108, 8)]
        self.flat = np.array([[*L.flat(np.array([s % LAP]), np.array([SIGN[side] * (w / 2 + 8.)]), np.zeros(1))[0], w / 2 + 6] for s, side, w in flat])

    def away(self, p): return self.edge.query(p)[0]                                   # metres to the nearest wall
    def outside(self, p): return np.maximum(0, (p @ self.hull[:, :2].T + self.hull[:, 2]).max(1))        # metres outside of the lap as a whole
    def inside(self, p):
        """Is this on the road or between its walls?"""
        d, i = self.tree.query(p); side = ((p[:, 0] - L.x[i]) * L.hz[0][i] - (p[:, 1] - L.z[i]) * L.hx[0][i] > 0).astype(int); return d < FOOT + L.room[side, i] - .02

    def yard(self, p, more=0.):
        """Is this on the paving behind the pits or the stands?"""
        d, i = self.tree.query(p); x = (p[:, 0] - L.x[i]) * L.hz[0][i] - (p[:, 1] - L.z[i]) * L.hx[0][i]; on = np.zeros(len(p), bool)
        for side, a, b, cols, _ in YARDS: on |= (x * SIGN[side] > FOOT) & (x * SIGN[side] < cols[-1] + more) & (i > a - more) & (i < b + more)
        return on
    def road(self, p):
        """Height of the roads around, the near ones count most."""
        out = np.zeros(len(p))
        for a in range(0, len(p), 4000): d2 = ((p[a:a + 4000, None] - self.mid[None]) ** 2).sum(-1); w = 1 / (d2 + 30) ** 2; out[a:a + 4000] = (w * self.up).sum(1) / w.sum(1)
        return out

    def height(self, p):
        d, o = self.away(p), self.outside(p); own = 9.5 + 4.5 * noise(p, 330, 1) + 1.2 * noise(p, 90, 2); rise = 60 + 50 * noise(p, 900, 3)
        far = ramp(rise, rise + 900, o); hills = own + far * (95 + 60 * noise(p, 1100, 4) + 16 * noise(p, 330, 5)) + ramp(40, 260, o) * (9 + 8 * noise(p, 420, 6))
        e2 = ((p[:, None] - self.flat[None, :, [0, 2]]) ** 2).sum(-1); j = e2.argmin(1); e = np.sqrt(e2[np.arange(len(p)), j]) - self.flat[j, 3]; level = 1 - ramp(0, 26, e)
        b = ramp(4, 95, d); h = self.road(p) * (1 - b) + np.maximum(hills, .4) * b; w2 = 1 / (e2 + 25) ** 3; h = h * (1 - level) + level * ((w2 * self.flat[None, :, 1]).sum(1) / w2.sum(1) - .05)
        pond = np.hypot((p[:, 0] - WATER[0]) / WATER[2], (p[:, 1] - WATER[1]) / WATER[3]) + .06 * noise(p, 60, 9); w = 1 - ramp(.75, 1.75, pond); return h * (1 - w) + w * (SEA - 1.4)

    def forest(self, p):
        d, o = self.away(p), self.outside(p); return ramp(-.05, .3, noise(p, 260, 11) * .8 + noise(p, 110, 12) * .3 + ramp(120, 800, o) * .75 - .35 * (o < 1)) * ramp(14, 34, d)
    def field(self, p): d, o = self.away(p), self.outside(p); return ramp(.25, .4, noise(p, 210, 21)) * ramp(30, 60, d) * (1 - ramp(500, 900, o))

def ground(f):
    from scipy.spatial import Delaunay
    land = Land(); P, C, U, T = [], [], [], []; count = 0
    # 1. The strip between kerb and wall: first grass, then gravel where cars run out. It starts a little under the road.
    s = np.arange(0, LAP + 1, 4.)
    for side in (0, 1):
        wall = FOOT + L.at(L.room[side], s) + .35; bed = L.at(smooth((L.soft[side] == 2).astype(float), 5), s); x = np.stack([0 * s + 7.75, np.minimum(9.5, wall - .2), np.minimum(10.6, wall - .1), wall], 1); mix = np.stack([0 * s, 0 * s, bed, bed], 1); y = np.array([-.05, -.012, -.012, -.012]); shade = np.array([.86, 1., 1., .8]); n, m = x.shape
        q = L.flat(np.repeat(s, m), (x * SIGN[side]).reshape(-1), np.tile(y, n)); r = (np.arange(n - 1)[:, None] * m + np.arange(m - 1)).reshape(-1); keep = L.soft[side][(s[r // m]).astype(int) % LAP] > 0; r = r[keep]
        t = upward(q, np.concatenate([np.stack([r, r + 1, r + m + 1], 1), np.stack([r, r + m + 1, r + m], 1)])); P.append(q); U.append(np.stack([np.repeat(s, m), x.reshape(-1)], 1)); T.append(t + count); count += len(q)
        C.append(np.stack([np.tile(shade, n), mix.reshape(-1), np.full(len(q), GRASS), np.full(len(q), SAND)], 1))
    road = sum(map(len, T)); extra = []
    for side, a, b, cols, tiles in YARDS:
        s = np.arange(a, b + 1, 8.); x = np.stack([FOOT + L.at(L.room[side], s) + .2] + [0 * s + c for c in cols[1:]], 1) * SIGN[side]; n, m = x.shape; q = L.flat(np.repeat(s, m), x.reshape(-1), np.full(n * m, -.012)); extra.append(np.concatenate([q[-m:], q[:m], q[m - 1::m]]))
        for k, tile in enumerate(tiles):
            r = np.arange(n - 1); c = np.stack([q[r * m + k], q[r * m + k + 1], q[r * m + m + k + 1], q[r * m + m + k]], 1).reshape(-1, 3); w = np.arange(n - 1)[:, None] * 4; t = upward(c, np.concatenate([w + [0, 1, 2], w + [0, 2, 3]])); P.append(c); xx = np.abs(x); U.append(np.stack([np.stack([s[r], s[r], s[r + 1], s[r + 1]], 1).reshape(-1), np.stack([xx[r, k], xx[r, k + 1], xx[r + 1, k + 1], xx[r + 1, k]], 1).reshape(-1)], 1))
            C.append(np.stack([np.full(len(c), 1.), np.full(len(c), .5), np.full(len(c), tile), np.full(len(c), tile)], 1)); T.append(t + count); count += len(c)
    # 2. The land: rows of points along the walls, then points that lie further and further apart.
    pts = []; high = []; rows = [(.35, 4), (3.2, 4), (7, 8), (13, 12), (22, 16), (34, 20)]
    for off, step in rows:
        for side in (0, 1):
            a = np.arange(0, LAP, step) + 0.; r = tight(a, side) if off > 1 else 1e3 + 0 * a; x = FOOT + L.at(L.room[side], a) + off; q = L.flat(a, SIGN[side] * x, np.full(len(a), -.012)); p = q[:, [0, 2]]
            keep = np.ones(len(a), bool) if off < 1 else (land.away(p) > off * .82) & ~land.inside(p); pts.append(p[keep]); high.append(np.where(off < 1, q[:, 1], np.nan)[keep])
    for q in extra: pts.append(q[:, [0, 2]]); high.append(q[:, 1])
    mid = np.array([50., 0.])
    for step, lo, hi in ((15, 40, 125), (30, 112, 330), (62, 300, 800), (120, 720, 2300)):
        n = int(2400 / step); g = np.stack(np.meshgrid(np.arange(-n, n + 1), np.arange(-n, n + 1)), -1).reshape(-1, 2) * [step, step * .87]; g[:, 0] += (np.round(g[:, 1] / (step * .87)) % 2) * step / 2; g = g + rng.uniform(-.22, .22, g.shape) * step + mid
        d = land.away(g); g = g[(d > lo) & (d < hi) & (np.hypot(*(g - mid).T) < 2150)]; g = g[~land.inside(g)]; pts.append(g); high.append(np.full(len(g), np.nan))
    a = np.linspace(0, 2 * np.pi, 70, endpoint=False); g = mid + 2200 * np.stack([np.cos(a), np.sin(a)], 1); pts.append(g); high.append(np.full(len(g), np.nan))
    n = 64; a = np.linspace(0, 2 * np.pi, n, endpoint=False)
    for k in (.55, .95, 1.12, 1.3): g = np.array(WATER[:2]) + np.stack([np.cos(a) * WATER[2], np.sin(a) * WATER[3]], 1) * k; g = g[land.away(g) > 9]; pts.append(g); high.append(np.full(len(g), np.nan))
    p, h = np.concatenate(pts), np.concatenate(high); keep = np.ones(len(p), bool)
    border = np.arange(len(p)); at = sum(len(v) for v in pts[:len(rows) * 2]); border = (border >= at) & (border < at + sum(map(len, extra))); keep &= border | ~land.yard(p, 2.5); p, h = p[keep], h[keep]; keep = np.ones(len(p), bool)
    from scipy.spatial import cKDTree
    pairs = cKDTree(p).query_pairs(1.6, output_type='ndarray'); wall = ~np.isnan(h); drop = pairs.max(1); drop = drop[~wall[drop]]; keep[drop] = False; p, h = p[keep], h[keep]; wall = ~np.isnan(h); y = np.where(wall, h, land.height(p))
    t = Delaunay(p).simplices; c = p[t].mean(1); m = [(p[t[:, k]] + p[t[:, (k + 1) % 3]]) / 2 for k in range(3)]; t = t[~(land.yard(c) | land.inside(c) | (land.inside(m[0]) & land.inside(m[1])) | (land.inside(m[1]) & land.inside(m[2])) | (land.inside(m[0]) & land.inside(m[2])))]
    q = np.stack([p[:, 0], y, p[:, 1]], 1); t = upward(q, t); wood, grain = land.forest(p), land.field(p); near_wood = np.zeros(len(p), bool); has = (wood[t] > .01).any(1); near_wood[t[has].reshape(-1)] = True; grain = np.where(near_wood, 0, grain)
    n = normals(q, t); shade = np.clip(1 + .05 * noise(p, 70, 31) + .06 * noise(p, 400, 32), .8, 1.12) * np.where(wall, .82, 1); d = land.away(p)
    pair = np.where(has[:, None], [[GRASS, FOREST]], [[GRASS, SAND]]); mix = np.where(has[:, None], wood[t], grain[t] * .36)
    v = np.cross(q[t[:, 1]] - q[t[:, 0]], q[t[:, 2]] - q[t[:, 0]]); steep = np.abs(v[:, 1]) < .78 * np.linalg.norm(v, axis=1); pair[steep] = [ROCK, GRASS]; mix[steep] = .22
    uv = p[t].copy(); side = np.abs(v[steep][:, 0]) > np.abs(v[steep][:, 2]); uv[steep] = np.stack([np.where(side[:, None], q[t[steep]][:, :, 2], q[t[steep]][:, :, 0]), q[t[steep]][:, :, 1] * 1.3], -1)      # the picture of rocks lies on the face, not on the map
    P.append(q[t].reshape(-1, 3)); U.append(uv.reshape(-1, 2)); C.append(np.concatenate([shade[t].reshape(-1, 1), mix.reshape(-1, 1), np.repeat(pair, 3, 0)], 1)); T.append(np.arange(len(t) * 3).reshape(-1, 3) + count)
    P, U, C, T = map(np.concatenate, (P, U, C, T)); nr = normals(P, T); nr[count:] = n[t].reshape(-1, 3)
    # Corners that agree in all things become one.
    key = np.c_[np.round(P, 3), np.round(U, 2), np.round(C, 3)]; _, first, inv = np.unique(key, axis=0, return_index=True, return_inverse=True); inv = inv.reshape(-1); P, U, C, nr, T = P[first], U[first], C[first], nr[first], inv[T]
    attrs = [('Position', 'f4', P), ('Normal', 's1', np.c_[nr, 0 * nr[:, 0]]), ('Color', 'u1', C / [1 / .7, 1, 15, 15]), ('TexCoord0', 'f4', U), ('TexCoord1', 'u1', np.zeros((len(P), 4)))]
    # Shapes: by stretch of road near it, by direction further away.
    c = P[T].mean(1)[:, [0, 2]]; d, i = land.tree.query(c); far = d > 260; a = np.degrees(np.arctan2(c[:, 0] - mid[0], c[:, 1] - mid[1])) % 360; k = np.where(far, 100 + (a / 30).astype(int), i // 240)
    for j in np.unique(k): f.mesh(f'ground/{j:02d}', *apx.compact(attrs, T[k == j]))
    print('ground', len(T), 'beside the road', road, 'heights', y.min().round(1), y.max().round(1))
    return land

def pond(f):
    """Water: metres from the shore (so far that no surf rolls), no foam, how clear, metres along it."""
    x0, z0, a, b = WATER; g = np.array([[x0 + u * a * 1.9, z0 + v * b * 1.5] for v in np.linspace(-1, 1, 13) for u in np.linspace(-1, 1, 5)]); m = 5; r = (np.arange(12)[:, None] * m + np.arange(m - 1)).reshape(-1); q = np.stack([g[:, 0], np.full(len(g), SEA), g[:, 1]], 1); t = upward(q, np.concatenate([np.stack([r, r + 1, r + m + 1], 1), np.stack([r, r + m + 1, r + m], 1)]))
    f.mesh('sea', [('Position', 'f4', q), ('TexCoord0', 'f4', np.stack([0 * q[:, 0] + 12, 0 * q[:, 0], 0 * q[:, 0] + .12, g[:, 1]], 1))], t)

# --- Houses, trees, grass --------------------------------------------------------------------------------
def village(f, land):
    """Houses of two floors with a roof of tiles, one of the villages with a church. Pictures: 0 front, 8 bricks, 12 tiles, 13 plain wall (Town.shader); each front picture is 6 windows wide and 6 floors high."""
    P, N_, C, U, K, T = [], [], [], [], [], []; spots = []
    def face(corners, uv, tile, paint, open_=(1, 1, 1, 1), number=0):
        c = np.array(corners, float); n = np.cross(c[1] - c[0], c[2] - c[0]); n /= np.linalg.norm(n); at = len(P); P.extend(c); N_.extend([[*n, .09 if tile in (0, 8) else 0]] * len(c)); C.extend([[*paint, o] for o in open_[:len(c)]]); U.extend(uv); K.extend([[tile / 255, number / 255, 16 / 255, 0]] * len(c)); T.append([at, at + 1, at + 2]); 
        if len(c) == 4: T.append([at, at + 2, at + 3])
    def house(x, z, turn, wide, deep, floors, tile, paint, number, roof=(1, .92, .84), steep=.62):
        y = float(land.height(np.array([[x, z]]))[0]); a, b = np.cos(turn), np.sin(turn); up = floors * 3.2; w, d = wide / 2, deep / 2
        def at(u, h, v): return [x + u * a + v * b, y + h, z - u * b + v * a]
        ring = [(-w, -d), (w, -d), (w, d), (-w, d)]
        for k in range(4):
            (u0, v0), (u1, v1) = ring[k], ring[(k + 1) % 4]; l = np.hypot(u1 - u0, v1 - v0); windows = max(1, round(l / 3.2)); o = (number * 2 + k) % 6
            face([at(u0, 0, v0), at(u0, up, v0), at(u1, up, v1), at(u1, 0, v1)], [[o / 6, 0], [o / 6, -floors / 6], [(o + windows) / 6, -floors / 6], [(o + windows) / 6, 0]], tile, paint, (.75, 1, 1, .75), number)
            face([at(u0, -4, v0), at(u0, 0, v0), at(u1, 0, v1), at(u1, -4, v1)], [[0, 0], [0, -.4], [l / 10, -.4], [l / 10, 0]], 13, [c * .6 for c in paint], (.5, .75, .75, .5), number)
        e, g = .6, .5; top = up + (d + e) * steep; low = up - .05
        for s_ in (-1, 1):                                    # the two slopes of the roof
            q = [at(-s_ * (w + g), low, -s_ * (d + e)), at(-s_ * (w + g), top, 0), at(s_ * (w + g), top, 0), at(s_ * (w + g), low, -s_ * (d + e))]; n = (2 * w + 2 * g) / 11; h = np.hypot(d + e, top - low) / 11; face(q, [[0, 0], [0, -h], [n, -h], [n, 0]], 12, roof)
            q = [at(s_ * w, up, s_ * d), at(s_ * w, up + d * steep, 0), at(s_ * w, up, -s_ * d)]; face(q[::-1], [[0, 0], [.4, -.3], [.8, 0]], 13, paint)
        spots.append((x, z, np.hypot(w, d) + 1.5))
    white = [(1, .97, .9), (.98, .9, .74), (.95, .82, .66), (.92, .93, .92), (.99, .86, .78)]
    for cx, cz, many, seed in HOUSES:
        r = np.random.default_rng(seed); way = r.uniform(0, 6.28); done = 0; church = many > 12
        if church:
            house(cx, cz, way, 20, 9, 2, 13, (.97, .94, .86), 1, steep=1.1); a, b = np.cos(way), np.sin(way); x, z = cx - 12.5 * a, cz + 12.5 * b; y = float(land.height(np.array([[x, z]]))[0])
            for k in range(4):                                # its tower, with a pointed roof
                e = way + k * np.pi / 2; ux, uz, vx, vz = np.cos(e), -np.sin(e), np.sin(e), np.cos(e); q = lambda u, h, v: [x + u * ux + v * vx, y + h, z + u * uz + v * vz]
                face([q(-2.6, -4, -2.6), q(-2.6, 17, -2.6), q(2.6, 17, -2.6), q(2.6, -4, -2.6)], [[0, 0], [0, -2], [.5, -2], [.5, 0]], 13, (.97, .94, .86), (.7, 1, 1, .7)); face([q(-3, 16.9, -3), q(0, 27, 0), q(3, 16.9, -3)], [[0, 0], [.3, -1], [.6, 0]], 12, (.8, .74, .7))
            spots.append((x, z, 5))
        for k in range(400):
            if done >= many: break
            u, v = (r.uniform(-1, 1) * 9 * np.sqrt(many) * 1.2, r.choice([-1, 1]) * r.uniform(12, 15) + 30 * r.integers(-1, 2)) if many > 6 else r.uniform(-26, 26, 2); x, z = cx + u * np.cos(way) + v * np.sin(way), cz - u * np.sin(way) + v * np.cos(way); size = (r.choice([9.6, 12.8, 12.8, 16]), r.uniform(7.5, 9.5))
            if land.away(np.array([[x, z]]))[0] < 24 or land.yard(np.array([[x, z]]), 12)[0] or any(np.hypot(x - a, z - b) < e + np.hypot(*size) / 2 + 1 for a, b, e in spots): continue
            house(x, z, way + r.choice([0, 0, np.pi / 2]) + r.uniform(-.12, .12), *size, int(r.choice([1, 2, 2, 2])), 8 if r.random() < .16 else 0, white[r.integers(len(white))], done + 3); done += 1
    P, T = np.array(P), np.array(T); g = np.linalg.norm(P[:, None, [0, 2]] - np.array([h[:2] for h in HOUSES])[None], axis=2).argmin(1)
    for j in range(len(HOUSES)): f.mesh(f'town/{j:02d}', *apx.compact([('Position', 'f4', P), ('Normal', 's1', np.array(N_)), ('Color', 'u1', np.array(C)), ('TexCoord0', 'f4', np.array(U)), ('TexCoord1', 'u1', np.array(K))], T[g[T[:, 0]] == j]))
    print('houses', len(spots), 'triangles', len(T)); return np.array(spots)

def plants(f, land, spots, out):
    sheet = json.load(open(os.path.join(line.HERE, '../plants_sheet.json'))); names, cells = sheet['names'], sheet['cells']; W, H_ = sheet['sheet']; rows = []; r = np.random.default_rng(5)
    def free(p, room): return (np.linalg.norm(p[:, None] - spots[None, :, :2], axis=2) > spots[:, 2] + room).all(1)
    def add(p, kinds, lo, hi, far, y=0.):
        h = land.height(p) + y
        for q, u in zip(p, h): rows.append((q[0], u - .12, q[1], names.index(kinds[r.integers(len(kinds))]), r.uniform(lo, hi), r.uniform(-1, 1), r.integers(4), r.random(), far))
    def spread(step, lo, hi):
        n = int(1900 / step); g = np.stack(np.meshgrid(np.arange(-n, n + 1), np.arange(-n, n + 1)), -1).reshape(-1, 2) * float(step); g = g + r.uniform(-.45, .45, g.shape) * step + [50, 0]; g = g[(np.abs(g - [50, 0]) < hi + 480).all(1)]; d = land.away(g); g = g[(d > lo) & (d < hi)]; return g[~land.inside(g) & ~land.yard(g, 5)]
    # Woods near by: single trees. The edge of a wood has more bushes. A few trees stand alone in the meadows.
    p = spread(9, 7.5, 135); w = land.forest(p); wet = np.hypot((p[:, 0] - WATER[0]) / WATER[2], (p[:, 1] - WATER[1]) / WATER[3]); p, w = p[wet > 1.35], w[wet > 1.35]; dry = free(p, 4); p, w = p[dry], w[dry]; dice = r.random(len(p)); d = land.away(p)
    add(p[(w > .55) & (dice < .62)], ['oak0', 'oak1', 'oak1', 'oak0', 'oak0', 'oak1', 'pine0', 'cypress'], .8, 1.35, 0); add(p[(w > .15) & (dice > .8) & (d < 70)], ['bush', 'bush', 'oleander'], .8, 1.5, 0); add(p[(w < .15) & (dice < .035)], ['oak0', 'oak1', 'oak0', 'pine1'], .8, 1.25, 0)
    # Trees round the villages, in a row behind the paddock and along the pond.
    for x, z, e in spots[::2]: q = np.array([[x, z]]) + r.uniform(-1, 1, (3, 2)) * (e + 14); add(q[free(q, 1.5) & (land.away(q) > 8)], ['oak0', 'oak1', 'cypress', 'bush'], .6, 1., 0)
    s = np.arange(6, 330, 13.); add(L.flat(s, 0 * s + 60, 0 * s)[:, [0, 2]], ['cypress', 'cypress', 'oak0'], .8, 1.1, 0); s = np.arange(4, STRAIGHT, 11.); add(L.flat(s, 0 * s - 44, 0 * s)[:, [0, 2]], ['oak0', 'oak1', 'oak1', 'pine0'], 1., 1.5, 0)
    a = np.linspace(0, 2 * np.pi, 46, endpoint=False) + r.uniform(-.05, .05, 46); q = np.array(WATER[:2]) + np.stack([np.cos(a) * WATER[2], np.sin(a) * WATER[3]], 1) * r.uniform(1.28, 1.5, (46, 1)); q = q[land.away(q) > 5]; add(q, ['tall', 'tall', 'bush', 'oak1', 'tall'], .7, 1.1, 0)
    # High grass and bushes at the foot of walls and rails, outside.
    for side in (0, 1):
        s = np.arange(STRAIGHT + 20, LAP - 60, 7.) + r.uniform(-3, 3, len(np.arange(STRAIGHT + 20, LAP - 60, 7.))); x = FOOT + L.at(L.room[side], s) + r.uniform(1.4, 3.4, len(s)); q = L.flat(s, x * SIGN[side], 0 * s)[:, [0, 2]]; q = q[(land.away(q) > 1.2) & ~land.inside(q)]; k = r.random(len(q)); add(q[k < .8], ['tuft', 'tall', 'tuft', 'tuft'], .7, 1.15, 0); add(q[k > .93], ['bush'], .5, .8, 0)
    # Woods on the hills: rows of trees in one picture.
    for step, lo, hi, a, b in ((25, 118, 420, .8, 1.15), (43, 420, 1000, 1.15, 1.7), (72, 1000, 1750, 1.7, 2.5)): p = spread(step, lo, hi); add(p[(land.forest(p) > .5) & free(p, 24)], ['wood'], a, b, 1, -.6)
    q = np.array(rows); n = len(q); print('plants', (q[:, 8] == 0).sum(), 'rows of wood', (q[:, 8] == 1).sum()); cell = np.array([cells[k] for k in names], float)[q[:, 3].astype(int)]; corner = np.array([[0, 0], [1, 0], [1, 1], [0, 1]], float)
    flip = np.where((r.random(n) < .5) & (q[:, 8] == 1), 1, 0)[:, None]; u = np.abs(corner[None, :, 0] - flip); v = np.tile(corner[:, 1], (n, 1)); size = q[:, 4][:, None]; cx, cy, cw, ch, x0, y0, x1, y1 = (c[:, None] for c in cell.T)
    P = np.repeat(q[:, :3], 4, 0); U = np.stack([(cx + cw * u) / W, 1 - (cy + ch * (1 - v)) / H_], -1).reshape(-1, 2); E = np.stack([(x0 + (x1 - x0) * corner[None, :, 0]) * size, (y0 + (y1 - y0) * v) * size, np.where(q[:, 8:9] == 1, 0, (y1 - y0) * size * v ** 2 * .007), np.repeat(q[:, 7:8], 4, 1)], -1).reshape(-1, 4)
    C = np.repeat(np.stack([(q[:, 3] + .5) / 32, q[:, 5] * .5 + .5, (q[:, 6] + .5) / 8, 0 * q[:, 0]], 1), 4, 0); T = (np.array([[0, 2, 1], [0, 3, 2]])[None] + np.arange(n)[:, None, None] * 4).reshape(-1, 3); attrs = [('Position', 'f4', P), ('Color', 'u1', C), ('TexCoord0', 'f4', U), ('TexCoord1', 'f4', E)]
    far = q[:, 8] == 1; i = land.tree.query(q[:, [0, 2]])[1]; a = np.degrees(np.arctan2(q[:, 0] - 50, q[:, 2])) % 360; key = np.repeat(np.where(far, 1000 + (a / 30).astype(int) + 12 * (land.away(q[:, [0, 2]]) > 420), i // 80), 2)
    for j in np.unique(key): f.mesh(f'plants/{j:02d}' if j < 1000 else f'woods/{j - 1000:02d}', *apx.compact(attrs, T[key == j]), 14. if j < 1000 else 45.)
    p = json.load(open(os.path.join(line.HERE, '../../Assets/ApexDrive/World/plants.json'))); green = np.array([.86, 1.1, .8]); tall = ('oak0', 'oak1', 'bush', 'wood', 'tuft', 'tall')
    p['palms'] = [[], []]; p['leaf'] = [[round(float(x), 4) for x in np.array(c) * (green if n_ in tall else 1)] for n_, c in zip(p['names'], p['leaf'])]; json.dump(p, open(out + '/plants.json', 'w'))

def grass(f):
    """Cards with blades of grass on the strip between kerb and wall, where it is grass. They turn to the viewer; Blades.shader gives them the colour of the ground below."""
    r = np.random.default_rng(21); rows = []
    for side in (0, 1):
        s, k = np.meshgrid(np.arange(0, LAP, 1.35), np.arange(0, 14)); s, k = s.reshape(-1), k.reshape(-1); s = (s + r.uniform(-.6, .6, len(s)) + (k % 2) * .67) % LAP; x = FOOT + .55 + k * 1.05 + r.uniform(-.42, .42, len(s)); soft = L.soft[side][s.astype(int) % N]
        keep = (x < FOOT + L.at(L.room[side], s) - .12) & ((soft == 1) | (soft == 2) & (x < 9.4)); s, x = s[keep], x[keep]; p = L.flat(s, x * SIGN[side], np.full(len(s), -.03)); edge = FOOT + L.at(L.room[side], s) - x; tall = r.uniform(.24, .44, len(s)) * (.5 + .5 * np.clip((x - FOOT) / 2.4, 0, 1)) * (1 + .45 * np.sin(s * .21 + x * .9) * np.sin(s * .053 + 1) + .7 * np.exp(-(edge / .8) ** 2)); rows.append(np.c_[p, s, x, r.uniform(.9, 1.5, len(s)), tall, r.random(len(s))])
    q = np.concatenate(rows); n = len(q); corner = np.array([[-.5, 0], [.5, 0], [.5, 1], [-.5, 1]]); U = np.stack([(q[:, 7:8] + corner[None, :, 0] * q[:, 5:6] / 2.3), np.tile(corner[:, 1], (n, 1))], -1).reshape(-1, 2)
    attrs = [('Position', 'f4', np.repeat(q[:, :3], 4, 0)), ('TexCoord0', 'f2', U), ('TexCoord1', 'f2', np.stack([corner[None, :, 0] * q[:, 5:6], corner[None, :, 1] * q[:, 6:7]], -1).reshape(-1, 2)), ('TexCoord2', 'f4', np.repeat(q[:, 3:5], 4, 0))]
    T = (np.array([[0, 2, 1], [0, 3, 2]])[None] + np.arange(n)[:, None, None] * 4).reshape(-1, 3); key = np.repeat(q[:, 3] // 40, 2).astype(int)
    for j in np.unique(key): f.mesh(f'blades/{j:02d}', *apx.compact(attrs, T[key == j]), .5)
    print('grass', n, 'cards in', len(np.unique(key)), 'pieces')

def main(out, what):
    if 'side' in what:
        H = Harbour(); f = apx.File(); roadside(f, H); f.save(out + '/Roadside.apx'); f = apx.File(); stands(f, H); f.save(out + '/Stands.apx')
    if 'ground' in what: f = apx.File(); ground(f); pond(f); f.save(out + '/Ground.apx')
    if 'grass' in what: f = apx.File(); grass(f); f.save(out + '/Grass.apx')
    if 'plants' in what: land = Land(); f = apx.File(); spots = village(f, land); f.save(out + '/Town.apx'); f = apx.File(); plants(f, land, spots, out); f.save(out + '/Plants.apx')

if __name__ == '__main__': main(sys.argv[1], sys.argv[2] if len(sys.argv) > 2 else 'side ground plants grass')
