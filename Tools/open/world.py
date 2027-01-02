"""The open world: 2 x 2 km of land with roads, trails, a river, hills, an airfield.   python3 world.py OUT.bytes [picture.png]      needs numpy scipy numba pillow

Lays the lines of all roads, lets them find their heights, shapes the land round them and writes one file that the game reads (Core/OpenMap.cs).
The way it is built up (broad hills, small ones, forest higher, then river and roads pressed in with soft masks) follows AuraLite World Generator by Alexander Nyr
(Apache 2.0, Editor/TerrainGenerator.cs); rain that carves the hills is Hans Beyer's droplets. Metres: x east, z north, y up; the middle of the map is 0, 0; the sea is at -1.6."""
import math, struct, sys
import numpy as np
from numba import njit
from scipy import ndimage, sparse
from scipy.sparse.linalg import spsolve
from scipy.spatial import cKDTree
N, CELL, HALF, SEA = 1025, 2.0, 1024.0, -1.6; rnd = np.random.default_rng(2027)
ax = np.arange(N) * CELL - HALF; X, Z = np.meshgrid(ax, ax)                       # [row z, column x]
smooth = lambda a, b, v: (lambda t: t * t * (3 - 2 * t))(np.clip((v - a) / (b - a), 0, 1)); mix = lambda a, b, t: a + (b - a) * t
def noise(size, seed, octaves=4, fall=.5):
    """Soft hills of this size in metres, about -1 to 1."""
    out = np.zeros((N, N)); r = np.random.default_rng(seed); amp = tot = 0; amp = 1.
    for o in range(octaves):
        n = int(np.ceil(2 * HALF / size * 2 ** o)) + 4; g = r.standard_normal((n, n)); y = np.linspace(1, 1 + 2 * HALF / size * 2 ** o, N); out += amp * ndimage.map_coordinates(g, np.meshgrid(y, y, indexing='ij'), order=3, mode='nearest'); tot += amp * amp; amp *= fall
        if size / 2 ** o < 9: break
    return out / math.sqrt(tot) / 1.15

# --- Lines ----------------------------------------------------------------------------------------------
HIGHWAY, STREET, TRAIL, GRAVEL = 0, 1, 2, 3; HALVES = {HIGHWAY: 8.1, STREET: 4.3, TRAIL: 3.4, GRAVEL: 3.6}
def line(points, closed=False, soft=1.):
    """Rows every 2 metres along a soft curve through these places."""
    p = np.array(points, float)
    from scipy.interpolate import CubicSpline
    q = np.r_[p, p[:1]] if closed else p; d = np.r_[0, np.cumsum(np.linalg.norm(np.diff(q, axis=0), axis=1) ** .5)]; c = CubicSpline(d, q, bc_type='periodic' if closed else 'natural'); t = np.linspace(0, d[-1], 6000); f = c(t); l = np.r_[0, np.cumsum(np.linalg.norm(np.diff(f, axis=0), axis=1))]; n = int(round(l[-1] / 2)); n -= n % 2; n = round(n / 960) * 960 if closed else n; s = np.arange(n + (0 if closed else 1)) * l[-1] / n; r = np.stack([np.interp(s, l, f[:, k]) for k in (0, 1)], 1)
    k = 14 * soft; r = ndimage.gaussian_filter1d(r, k / 2, axis=0, mode='wrap') if closed else np.stack([ndimage.gaussian_filter1d(r[:, i] - np.linspace(r[0, i], r[-1, i], len(r)), k / 2, mode='constant') + np.linspace(r[0, i], r[-1, i], len(r)) for i in (0, 1)], 1); return r
class Road:
    def __init__(s, name, kind, points, closed=False, soft=1.):
        s.name, s.kind, s.closed = name, kind, closed; s.p = line(points, closed, soft); s.n = len(s.p); s.y = np.zeros(s.n); s.flags = np.zeros(s.n, int); s.den = np.full(s.n, 9999.); s.half = HALVES[kind]; d = (np.roll(s.p, -1, 0) - np.roll(s.p, 1, 0)) if closed else np.gradient(s.p, axis=0); s.h = d / np.linalg.norm(d, axis=1, keepdims=True); a = np.unwrap(np.arctan2(s.h[:, 0], s.h[:, 1])); b = np.gradient(a) / 2
        if closed: b[0] = b[1]; b[-1] = b[-2]
        s.bend = ndimage.gaussian_filter1d(b, 4, mode='wrap' if closed else 'nearest'); most = {HIGHWAY: .055, STREET: .05, TRAIL: .04, GRAVEL: .04}[kind]; s.bank = np.clip(s.bend * {HIGHWAY: 14, STREET: 5, TRAIL: 2, GRAVEL: 2}[kind], -most, most)
    def tree(s): return cKDTree(s.p)
BRIDGE, LAMPS, RAIL_L, RAIL_R, JOIN, PAVE = 1, 2, 4, 8, 16, 32      # PAVE: a pavement on both sides

ring = Road('ring', HIGHWAY, [(-812, -430), (-845, -160), (-815, 130), (-790, 400), (-700, 640), (-500, 770), (-230, 800), (60, 770), (330, 800), (590, 775), (770, 620), (835, 380), (800, 130), (840, -130), (815, -410), (735, -650), (540, -800), (260, -830), (-60, -800), (-360, -835), (-640, -770), (-770, -620)], True, 1.6)
def on(road, x, z, off=0.):
    """The place of a road next to this one, off metres to its right."""
    i = road.tree().query((x, z))[1]; return tuple(road.p[i] + np.array([road.h[i][1], -road.h[i][0]]) * off)
west, east, south, north = on(ring, -840, -60), on(ring, 815, 20), on(ring, 470, -830), on(ring, -230, 800)
main = Road('main', STREET, [west, (-700, -52), (-560, -40), (-430, -95), (-290, -110), (-170, -60), (-90, -40), (0, -40), (95, -40), (210, -10), (330, -50), (470, -70), (620, -10), (735, 14), east])
port = Road('port', STREET, [south, (462, -740), (440, -640), (395, -540), (380, -420), (310, -320), (190, -270), (110, -190), (60, -110), (40, -40)])
air = Road('air', STREET, [on(main, -430, -95), (-452, -190), (-440, -300), (-400, -385), (-300, -425), (-180, -432), (-60, -420), (60, -400), (190, -270)])
hill = Road('hill', STREET, [(0, -40), (12, 60), (60, 150), (150, 190), (250, 170), (330, 200), (360, 290), (300, 360), (220, 400), (230, 480), (320, 520), (420, 500), (500, 430), (560, 330), (640, 290), (720, 330), on(ring, 835, 330)])
woods = Road('woods', TRAIL, [on(main, -560, -40), (-575, 60), (-520, 160), (-560, 260), (-650, 330), (-640, 440), (-540, 500), (-430, 470), (-370, 540), (-420, 640), (-330, 690), (-250, 640), (-240, 740), north], soft=.6)
mud = Road('mud', TRAIL, [on(woods, -520, 160), (-430, 190), (-360, 150), (-280, 200), (-310, 290), (-390, 330), (-340, 410), (-250, 400), (-190, 330), (-130, 250), (-60, 200), on(hill, 60, 150)], soft=.6)
ford = Road('ford', TRAIL, [on(mud, -250, 400), (-170, 440), (-80, 430), (10, 470), (80, 430), (110, 350), (105, 270), on(hill, 150, 190)], soft=.6)
top = Road('top', TRAIL, [on(hill, 320, 520), (350, 590), (430, 610), (500, 560), (560, 600), (640, 560), (650, 470), (600, 400), on(hill, 560, 330)], soft=.6)
quarry = Road('quarry', GRAVEL, [on(main, 470, -70), (500, -160), (580, -210), (650, -170), (700, -230), (690, -330), (610, -370), (520, -330), (470, -390), on(port, 380, -430)], soft=.7)
beach = Road('beach', GRAVEL, [on(ring, -812, -430), (-880, -400), (-905, -300), (-915, -160), (-905, -30), (-895, 90), on(ring, -815, 130)], soft=.7)
back = Road('back', TRAIL, [on(air, -440, -300), (-560, -330), (-650, -260), (-700, -160), (-640, -110), on(main, -560, -40)], soft=.6)
# The town south of the plaza: three avenues from north to south, three streets across them. They come last, so that nothing that counts roads or rows from before has to change.
oak = Road('oak', STREET, [on(main, -190, -68), (-190, -180), (-190, -270), (-190, -350), on(air, -190, -432)], soft=.3)
lime = Road('lime', STREET, [on(main, -90, -40), (-90, -180), (-90, -270), (-90, -350), on(air, -90, -423)], soft=.3)
rose = Road('rose', STREET, [(8, -80), (8, -180), (8, -270), (8, -350), on(air, 8, -410)], soft=.3)
elm = Road('elm', STREET, [on(oak, -190, -180), (-90, -180), (8, -180), (70, -178), on(port, 117, -195)], soft=.3)
king = Road('king', STREET, [on(oak, -190, -270), (-90, -270), (8, -270), (80, -262), on(port, 156, -240)], soft=.3)
park = Road('park', STREET, [on(oak, -190, -350), (-90, -350), (8, -350), (60, -350), on(air, 112, -350)], soft=.3)
TOWN = [oak, lime, rose, elm, king, park]; ROADS = [ring, main, port, air, hill, woods, mud, ford, top, quarry, beach, back] + TOWN
# Yards beside a street of the town, where the jobs begin: x, z, half sizes. Their long side lies at the street.
YARDS = [('taxi', -41, -198.5, 21, 14.7), ('school', -141, -198.5, 21, 14.7), ('post', -41, -288.5, 21, 14.7), ('works', -141, -288.5, 21, 14.7)]
river = line([(640, 720), (560, 690), (470, 650), (330, 655), (200, 610), (90, 560), (40, 470), (-30, 380), (-70, 300), (-150, 100), (-260, 20), (-330, -30), (-350, -130), (-330, -230), (-420, -260), (-560, -210), (-690, -90), (-790, -20), (-880, 30), (-1024, 60)], soft=1.2)

# --- Land -----------------------------------------------------------------------------------------------
def dist(p, r=None):
    d, i = cKDTree(p).query(np.c_[X.ravel(), Z.ravel()], workers=-1, distance_upper_bound=r or np.inf); return d.reshape(N, N), i.reshape(N, N)
def land():
    broad, mid, small = noise(620, 1), noise(210, 2, 4), noise(60, 3, 3); ne = smooth(-260, 520, X * .62 + Z * .78) ; h = 13 + 9 * broad + 4.5 * mid + 1.1 * small                       # soft country
    peaks = np.maximum(0, 1 - np.hypot(X - 420, (Z - 560) * 1.05) / 520); peak2 = np.maximum(0, 1 - np.hypot(X - 300, Z - 830) / 330); peak3 = np.maximum(0, 1 - np.hypot(X + 420, Z - 560) / 420); ridge = 1 - np.abs(noise(260, 7, 5, .55)); h += 112 * peaks ** 1.25 * (.62 + .38 * ridge) + 60 * peak2 ** 1.1 * (.7 + .3 * ridge) + 34 * peak3 ** 1.2 * (.65 + .35 * ridge) + ne * 7 * mid
    table = noise(170, 11, 3); q = smooth(.1, .35, table) * smooth(360, 520, X) * smooth(-20, -160, Z) * smooth(-620, -470, Z); h += 17 * q                                                 # tables of rock in the east
    h = 4.2 + np.logaddexp(0, (h - 4.2) / 3.) * 3.                                                               # nothing drowns by itself
    # The coast in the west, hills all round as the edge of the world.
    shore = -930 + 26 * noise(230, 21, 3); h = mix(h, 3.2 + .8 * mid, smooth(150, 30, X - shore)); h = np.where(X < shore + 34, mix(h, SEA - 5.5, smooth(34, -46, X - shore)), h)
    edge = np.maximum(np.maximum(np.abs(Z), X), 0); rim = smooth(900, 1024, edge) * smooth(shore + 60, shore + 260, X); h += rim * (30 + 13 * broad + 9 * mid + 8 * ridge)
    return h
@njit(cache=True)
def rain(h, many, seed, mask):
    np.random.seed(seed); n = h.shape[0]
    for _ in range(many):
        x, y = np.random.random() * (n - 3) + 1, np.random.random() * (n - 3) + 1
        if mask[int(y), int(x)] < .15: continue
        dx = dy = 0.; v, w, s = 1., 1., 0.
        for _ in range(46):
            i, j = int(x), int(y); u, t = x - i, y - j; a, b, c, d = h[j, i], h[j, i + 1], h[j + 1, i], h[j + 1, i + 1]; gx = (b - a) * (1 - t) + (d - c) * t; gy = (c - a) * (1 - u) + (d - b) * u; old = a * (1 - u) * (1 - t) + b * u * (1 - t) + c * (1 - u) * t + d * u * t
            dx = dx * .12 - gx * .88; dy = dy * .12 - gy * .88; l = math.sqrt(dx * dx + dy * dy)
            if l < 1e-6: break
            dx /= l; dy /= l; x += dx; y += dy
            if x < 1 or y < 1 or x > n - 3 or y > n - 3: break
            i2, j2 = int(x), int(y); u2, t2 = x - i2, y - j2; new = h[j2, i2] * (1 - u2) * (1 - t2) + h[j2, i2 + 1] * u2 * (1 - t2) + h[j2 + 1, i2] * (1 - u2) * t2 + h[j2 + 1, i2 + 1] * u2 * t2; dh = new - old; can = max(-dh, .02) * v * w * 5
            if s > can or dh > 0: put = min(dh, s) if dh > 0 else (s - can) * .3; s -= put; h[j, i] += put * (1 - u) * (1 - t); h[j, i + 1] += put * u * (1 - t); h[j + 1, i] += put * (1 - u) * t; h[j + 1, i + 1] += put * u * t
            else:
                take = min((can - s) * .28, -dh); s += take
                for q in range(-2, 4):
                    for p in range(-2, 4):
                        r = max(0., 2.6 - math.hypot(i + p - x + dx, j + q - y + dy))
                        if r > 0 and 0 <= i + p < n and 0 <= j + q < n: h[j + q, i + p] -= take * r / 18.
            v = math.sqrt(max(0., v * v - dh * 4)); w *= .985
def find(p, base, lam, pins, closed, steep, firm=()):
    """Heights along a line: near the land, but bending only softly. pins: row -> height."""
    n = len(p); D = sparse.diags([1, -2, 1], [0, 1, 2], shape=(n - 2, n)) if not closed else sparse.csr_matrix(sparse.diags([1, -2, 1], [0, 1, 2], shape=(n, n + 2)))[:, :n] + sparse.csr_matrix(sparse.diags([1, -2, 1], [0, 1, 2], shape=(n, n + 2)))[:, n:].dot(sparse.eye(2, n)); w = np.ones(n) * .02; y = base.copy()
    for i in firm: w[i] = 1.
    for i, v in pins.items(): w[i] = 4000; y[i] = v
    for turn in range(7):
        g = spsolve((sparse.diags(w) + lam * D.T @ D).tocsc(), w * y); a, b = g.copy(), g.copy(); m = steep * 2 * .94
        # Too steep places: half way between the lowest line above it and the highest one below it that is not.
        for k in range(1, n): a[k] = min(a[k], a[k - 1] + m); b[k] = max(b[k], b[k - 1] - m)
        for k in range(n - 2, -1, -1): a[k] = min(a[k], a[k + 1] + m); b[k] = max(b[k], b[k + 1] - m)
        t = (a + b) / 2; bad = np.abs(t - g) > .05
        if not bad.any(): break
        free = np.ones(n, bool); free[list(pins)] = False; y = np.where(free, t, y); w = np.where(free, .4, w)
    return g
at = lambda h, p: ndimage.map_coordinates(h, [(p[:, 1] + HALF) / CELL, (p[:, 0] + HALF) / CELL], order=1, mode='nearest')

LOTS = [y[0] for y in YARDS]
def main_():
    h = land(); high = smooth(16, 60, h); rain(h, 260000, 5, high + .0); h = ndimage.gaussian_filter(h, .7)
    # The town stands on ground that is nearly even.
    tw = smooth(70, 0, np.maximum(np.maximum(-215 - X, X - 75), np.maximum(-440 - Z, Z + 95))); h = mix(h, ndimage.gaussian_filter(h, 34 / CELL), tw)
    # Flat places first: they shape the roads that lead there. x, z, half sizes, turn in degrees, height, what covers them.
    pads = [('plaza', 0, -40, 62, 46, 0, None, 0), ('runway', -110, -560, 470, 24, 0, None, 1), ('apron', -170, -487, 130, 46, 0, None, 1), ('drift', 560, -560, 88, 66, 0, None, 1), ('beachpark', -742, -300, 30, 40, 0, None, 1), ('summit', 420, 545, 20, 16, 0, None, 1)] + [(n, x, z, a, b, 0, None, 1) for n, x, z, a, b in YARDS]
    out = []
    for i, (name, x, z, a, b, turn, y, kind) in enumerate(pads):
        d = np.maximum(np.abs(X - x) - a, np.abs(Z - z) - b); core = d < 0; y = float(np.median(h[core])) if name != 'runway' else 9.0
        if name == 'apron': y = 9.0
        if name == 'summit': y = float(np.quantile(h[core], .75))
        h = mix(h, y, smooth(34 if name != 'summit' else 16, 2.5, d) if name not in LOTS else smooth(14, 1, d)); out.append((name, x, z, a, b, y)); print(name, round(y, 2))
    pads = out; sure = {n: y for n, *_, y in pads}
    # River: falls from the hills to the sea.
    rs = np.arange(len(river)) * 2.; b = at(h, river); level = np.interp(rs / rs[-1], [0, .12, .3, .45, .62, .85, .93, 1], [34, 24, 13.5, 9.5, 6.4, 1.2, SEA, SEA]); wide = 5 + 4 * np.sin(rs / 91) * .5 + 5 * smooth(500, 1900, rs); fi = np.argmin(np.hypot(river[:, 0] + 62, river[:, 1] - 325))
    d, i = dist(river, 160); i = np.minimum(i, len(river) - 1); lev, wd = level[i], wide[i]; bed = lev - (.55 + 1.5 * smooth(1, .25, d / np.maximum(wd, 1))) * smooth(1.35, .7, d / np.maximum(wd, 1)); valley = lev + .5 + np.maximum(0, d - wd) * .10 + (np.maximum(0, d - wd) / 26) ** 2 * 3.4; h = np.where(d < 150, np.minimum(h, valley), h); h = np.where(d < wd * 1.45, np.minimum(h, np.where(d < wd * 1.35, bed, lev + .4)), h); water = (d < wd * 1.6)
    river_y = level
    # Roads: each finds its height; where it meets one that is there already it takes that height.
    done = []; keep = np.zeros((N, N)); LAM = {HIGHWAY: 40000, STREET: 2500, TRAIL: 60, GRAVEL: 160}; STEEP = {HIGHWAY: .055, STREET: .10, TRAIL: .26, GRAVEL: .17}
    for r in ROADS:
        base = at(ndimage.gaussian_filter(h, {HIGHWAY: 9, STREET: 5, TRAIL: 1.2, GRAVEL: 2}[r.kind]), r.p); pins = {}; rd, ri = cKDTree(river).query(r.p); over = rd < wide[ri] * 1.2 + 3
        for q in done:
            dd, ii = q.tree().query(r.p)
            for e in ([0, r.n - 1] if not r.closed else []):
                if dd[e] < 5: pins[e] = q.y[ii[e]]; more = range(1, 7) if e == 0 else range(r.n - 7, r.n - 1); [pins.__setitem__(k, q.y[ii[k]] - (q.bank[ii[k]] * float(np.dot(r.p[k] - q.p[ii[k]], [q.h[ii[k]][1], -q.h[ii[k]][0]])))) for k in more if dd[k] < q.half + 1]
            for k in np.where((dd < 3) & (np.arange(r.n) > 12) & (np.arange(r.n) < r.n - 12))[0]: pins[int(k)] = q.y[ii[k]]
        for (n_, x, z, a, b_, y) in pads:
            ins = np.where((np.abs(r.p[:, 0] - x) < a + 2 * (n_ in LOTS)) & (np.abs(r.p[:, 1] - z) < b_ + 7 * (n_ in LOTS)))[0]; [pins.__setitem__(int(k), y) for k in ins]
        if r.kind in (HIGHWAY, STREET):
            for k in np.where(over)[0]: base[k] = max(base[k], level[ri[k]] + (6.2 if r.kind == HIGHWAY else 4.4)); 
        if r.kind in (TRAIL, GRAVEL): [pins.__setitem__(int(k), level[ri[k]] - .35) for k in np.where(rd < wide[ri] * 1.1)[0]]
        if r is ring: base = np.clip(base, 5.5, 46); base = np.where(np.hypot(r.p[:, 0] - 300, r.p[:, 1] - 800) < 330, np.minimum(base, 36), base); t = int(np.argmin(np.hypot(r.p[:, 0] - 300, r.p[:, 1] - 830))); t -= t % 2; k = np.arange(r.n); r.den = ((k - t + r.n // 2) % r.n - r.n // 2) * 2.; r.den = np.where(np.abs(r.den) < 1200, r.den, 9999)
        r.y = find(r.p, base, LAM[r.kind], pins, r.closed, STEEP[r.kind], np.where(over)[0] if r.kind in (HIGHWAY, STREET) else ())
        if r.kind in (HIGHWAY, STREET): b0 = over & (r.y > level[ri] + 2.2); r.flags |= np.where(ndimage.binary_dilation(b0, iterations=5), BRIDGE, 0)
        else: r.y = np.where(rd < wide[ri] * 1.1, np.minimum(r.y, level[ri] - .30), r.y); r.y = np.where(rd < wide[ri] * 1.1 + 30, ndimage.gaussian_filter1d(r.y, 2.2), r.y)     # through the water
        slope = np.abs(np.gradient(r.y) / 2); print(f'{r.name:7s} {r.n * 2:5d} m, heights {r.y.min():.1f} to {r.y.max():.1f}, steepest {slope.max() * 100:.0f} %, tightest {1 / np.abs(r.bend).max():.0f} m, bridge {(r.flags & BRIDGE).astype(bool).sum() * 2} m')
        d, i = dist(r.p, 90); near = d < 89; i = np.minimum(i, r.n - 1); side = (X - r.p[i, 0]) * r.h[i, 1] - (Z - r.p[i, 1]) * r.h[i, 0]; y = r.y[i] - r.bank[i] * np.clip(side, -r.half - 2, r.half + 2); ramp = np.clip(np.abs(h - y) * 1.9, 5, 46) if r.kind != TRAIL else np.clip(np.abs(h - y) * 1.5, 3.5, 22); w = np.where(near, smooth(r.half + 2.2 + ramp, r.half + 1.8, d), 0); w *= 1 - keep
        free = ((r.flags[i] & BRIDGE) > 0); w = np.where(free, 0, w)
        den = np.abs(r.den[i]); over_ = near & (den < 152); h_ = mix(h, y - .02, w)
        if r is ring: cap = r.y[i] + 13 + 8 * smooth(150, 60, den); h_ = np.where(over_, np.maximum(h, mix(cap, h, smooth(24, 80, d))), h_); ap = near & (den >= 152) & (den < 230); h_ = np.where(ap, mix(y - .02, np.maximum(h, h_), smooth(r.half + 3, r.half + 26, d)), h_)
        h = h_; keep = np.maximum(keep, np.where(near & ~free, smooth(r.half + 9, r.half + 2.5, d), 0)); done.append(r)
    for (n_, x, z, a, b_, y) in pads: d = np.maximum(np.abs(X - x) - a, np.abs(Z - z) - b_); h = mix(h, y, smooth(4, 1, d) * (1 - keep * (d > 0)))
    return h, pads, level, wide

# --- What is where --------------------------------------------------------------------------------------
GRASS, DIRT, MUD, SAND, ROCK, STONES, TAR, LEAVES = range(8)
def cover(h, pads, level, wide):
    """What the ground is made of, and how dense the wood is."""
    gy, gx = np.gradient(h, CELL); steep = np.hypot(gx, gy); n1, n2 = noise(150, 31, 3), noise(38, 32, 3); s = np.zeros((N, N), np.uint8); wood = np.zeros((N, N))
    shore = -930 + 26 * noise(230, 21, 3); dr = np.full((N, N), 99.); streets = np.full((N, N), 99.)
    for r in ROADS: d, _ = dist(r.p, 60); d = np.minimum(d, 60) - r.half; dr = np.minimum(dr, d); streets = np.minimum(streets, d) if r.kind in (HIGHWAY, STREET) else streets
    east = smooth(330, 480, X) * smooth(20, -120, Z) * smooth(-680, -520, Z); s[(n1 > .75) & (h > 8)] = DIRT; s[(h < 3.4 + .8 * n2) & (X < shore + 110)] = SAND; s[(east + .25 * n2 > .55)] = SAND; s[steep > .62 + .1 * n2] = ROCK; dw, i = dist(river, 60); i = np.minimum(i, len(river) - 1); s[(dw < wide[i] * 1.5 + 1.5 + 1.5 * n2) & (s != ROCK)] = STONES
    f = smooth(.0, .55, n1 + .5 * smooth(-150, -420, X) * smooth(60, 300, Z) + .55 * smooth(30, 60, h) + .2 * n2 - 1.2 * east); f *= smooth(.75, .45, steep) * smooth(3.2, 6, h) * (dr > 3.5) * smooth(3, 14, dw - wide[i]); f = np.where(X < shore + 70, 0, f)
    town = smooth(26, 0, np.maximum(np.maximum(-215 - X, X - 75), np.maximum(-416 - Z, Z + 80))); s[(town > .3) & (s != STONES)] = GRASS; f *= 1 - .72 * town
    for (_, x, z, a, b, y) in pads: f *= smooth(3, 22, np.maximum(np.abs(X - x) - a, np.abs(Z - z) - b))
    s[(f > .55) & (s == GRASS)] = LEAVES
    return s, f
# Pits of mud: x, z, half sizes, turn in degrees, how deep.
PITS = [(-318, 246, 17, 11, 20, .55), (-372, 306, 14, 9, 60, .5), (-345, 372, 19, 12, -15, .65), (-262, 372, 15, 10, 40, .5), (-545, 214, 12, 7, 80, .4), (-640, 385, 13, 7, 85, .4), (-430, 200, 11, 8, 30, .4), (-600, -300, 14, 8, 25, .45), (-395, 585, 11, 7, 70, .35), (-90, 432, 12, 8, 0, .4), (-300, 306, 24, 15, 45, .7)]
# Ramps: x, z, way of the jump in degrees from north, long, wide, high.
RAMPS = [(-330, -560, 90, 17, 9, 2.4), (-40, -552, 90, 24, 10, 4.2), (150, -568, 270, 17, 9, 2.4), (-560, -560, 90, 13, 8, 1.6), (604, -196, 100, 13, 8, 2.0), (-902, -230, 5, 11, 7, 1.4), (392, 604, 80, 12, 7, 1.8), (-300, -500, 200, 12, 8, 1.5), (600, -515, 0, 14, 9, 2.0)]
def main__(out, picture=None):
    h, pads, level, wide = main_(); s, f = cover(h, pads, level, wide)
    for x, z, a, b, turn, deep in PITS:
        c, d = math.cos(math.radians(turn)), math.sin(math.radians(turn)); u, v = (X - x) * c + (Z - z) * d, -(X - x) * d + (Z - z) * c; q = np.sqrt((u / a) ** 2 + (v / b) ** 2); h -= deep * smooth(1.05, .55, q); s[(q < 1.12)] = MUD; f *= smooth(1.0, 1.5, q)
    # Rails: along the highway, on bridges, and where it goes down beside a street. Gaps where roads meet.
    for r in ROADS:
        right = np.stack([r.h[:, 1], -r.h[:, 0]], 1); br = (r.flags & BRIDGE) > 0
        for hand, bit in ((-1, RAIL_L), (1, RAIL_R)):
            low = np.minimum(at(h, r.p + right * hand * (r.half + 6)), at(h, r.p + right * hand * (r.half + 11))) - r.y; rail = np.ones(r.n, bool) if r.kind == HIGHWAY else ndimage.binary_dilation(low < -3.2, iterations=4) | br if r.kind == STREET else br
            for q in ROADS:
                if q is r: continue
                e = r.p + right * hand * (r.half + 1.); dd, ii = q.tree().query(e); rail &= ~(dd < q.half + (5.5 if q.kind in (STREET, HIGHWAY) else 3.0))
            for (_, x, z, a, b_, y) in pads: e = r.p + right * hand * (r.half + 1.); rail &= ~((np.abs(e[:, 0] - x) < a + 2) & (np.abs(e[:, 1] - z) < b_ + 2) & (r.kind != HIGHWAY))
            rail = ndimage.binary_opening(rail, iterations=2) | (rail & br); r.flags |= np.where(rail, bit, 0)
        if r in TOWN: r.flags &= ~(RAIL_L | RAIL_R)
        if r in TOWN or r in (main, port): free = ndimage.binary_erosion((r.flags & (BRIDGE | RAIL_L | RAIL_R)) == 0, iterations=3, border_value=1); r.flags |= np.where(free & ((r in TOWN) | (r is main) & (r.p[:, 0] > -470) & (r.p[:, 0] < 300) | (r is port) & (r.p[:, 1] > -268)), PAVE, 0)
        if r in (ring, main, port, air, *TOWN): r.flags |= LAMPS
    zones = [('MEET PLAZA', -20, -62, 90), ('AIRPORT', -520, -560, 90), ('DRIFT PAD', 500, -560, 90), ('MUD PARK', *on(mud, -390, 330), None), ('HILL TOP', 420, 545, 200), ('RIVER FORD', *on(ford, -170, 440), None), ('NEON TUNNEL', *on(ring, 60, 770, 3), None), ('BEACH', *on(beach, -915, -160), None), ('QUARRY', *on(quarry, 580, -210), None), ('NORTH WOODS', *on(woods, -540, 500), None), ('CITY CENTER', 8, -226, 180)]
    traps = []
    def trap(name, r, x, z): i = int(r.tree().query((x, z))[1]); traps.append((name, *r.p[i], math.degrees(math.atan2(r.h[i, 0], r.h[i, 1])), r.half * 2 + 2))
    trap('COAST SPEED', ring, -845, -260); trap('NORTH SPEED', ring, -230, 800); trap('EAST SPEED', ring, 820, -60); trap('SOUTH SPEED', ring, -60, -800); trap('MAIN STREET', main, 210, -10); traps.append(('RUNWAY', 240, -560, 90, 46)); trap('TUNNEL EXIT', ring, 560, 780)
    houses = []
    def rows(r, a, b, off, step, kinds, hand):
        i = a
        while i < b:
            w, d = rnd.uniform(6, 10), rnd.uniform(5, 7.5); k = min(int(i + w / 2), r.n - 1); g = np.array([r.h[k, 1], -r.h[k, 0]]) * hand; c = r.p[k] + g * (r.half + off + d); ok = all(cKDTree(q.p).query(c)[0] > q.half + (max(w, d) + 1.5 if q is r or not (r in TOWN or q in TOWN) else math.hypot(w, d) * .93 + 4.7) for q in ROADS) and np.hypot(river[:, 0] - c[0], river[:, 1] - c[1]).min() > 24 and all(np.maximum(abs(c[0] - x) - a_ - w, abs(c[1] - z) - b_ - w) > 2 for _, x, z, a_, b_, _ in pads) and not (r.flags[k] & BRIDGE)
            low = h[int((c[1] + HALF) / CELL) - 3:int((c[1] + HALF) / CELL) + 4, int((c[0] + HALF) / CELL) - 3:int((c[0] + HALF) / CELL) + 4]
            ok = ok and all(math.hypot(q[0] - c[0], q[1] - c[1]) > max(q[3], q[4]) + max(w, d) - 1.5 for q in houses)
            if ok and np.ptp(low) < 3.2: houses.append((c[0], c[1], math.degrees(math.atan2(g[0], g[1])), w, d, int(rnd.integers(*kinds[1:])), kinds[0])); f[(np.hypot(X - c[0], Z - c[1]) < max(w, d) + 7)] = 0
            i += int(w + rnd.uniform(*step))
    for hand in (-1, 1): rows(main, 150, 290, 5, (1, 5), (0, 2, 5), hand); rows(main, 340, 395, 5, (1, 5), (0, 3, 7), hand); rows(main, 480, 560, 5, (1, 4), (0, 3, 7), hand); rows(port, 330, 420, 6, (2, 7), (2, 1, 3), hand); rows(air, 60, 100, 7, (5, 12), (2, 1, 3), hand); rows(hill, 70, 150, 9, (8, 22), (2, 1, 3), hand)
    # The town: tall houses round the plaza, shops along its streets, flats behind them, each yard with a house of its own at its back.
    T0, T1, SHOP, FLAT = (1, 7, 14), (1, 5, 9), (0, 2, 6), (3, 4, 8)
    houses += [(x, z - b - 7.5, 180, 15, 6.5, 2, 0) for _, x, z, a, b in YARDS]
    for r, kinds in ((rose, (T0, T1, SHOP)), (lime, (T0, SHOP, SHOP)), (oak, (SHOP, FLAT, FLAT)), (elm, (SHOP, T1, SHOP)), (king, (SHOP, SHOP, FLAT)), (park, (FLAT, SHOP, FLAT))):
        for hand in (-1, 1):
            for k in range(3): rows(r, 5 + k * (r.n - 10) // 3, 5 + (k + 1) * (r.n - 10) // 3, 5, (1, 3), kinds[k], hand)
    rows(air, 110, 300, 6, (3, 9), (2, 1, 3), 1); rows(port, 250, 325, 6, (2, 7), (2, 1, 3), 1)
    # Hangars and the tower at the airfield, sheds at the quarry; kind 5 hangar, 6 tower, 7 fuel station roof.
    houses += [(-262, -462, 180, 17, 13, 3, 5), (-222, -462, 180, 17, 13, 3, 5), (-182, -462, 180, 17, 13, 3, 5), (-112, -458, 180, 5, 5, 6, 6), (-78, -462, 180, 12, 9, 2, 5), (34, -74, 0, 11, 6.5, 1, 7), (536, -286, 60, 9, 6, 2, 5)]
    drifts = [('DRIFT PAD', -1, 560, -560, 88, 66), ('HILL PASS', ROADS.index(hill), 180, 420, 0, 0), ('AIR BEND', ROADS.index(air), 40, 230, 0, 0)]
    lo, hi = float(h.min()) - .5, float(h.max()) + .5; k = (hi - lo) / 65535; o = bytearray(b'OPN1'); I = lambda *v: o.extend(struct.pack('<%di' % len(v), *v)); F = lambda *v: o.extend(struct.pack('<%df' % len(v), *v)); S = lambda t: (I(len(t)), o.extend(t.encode()))
    I(N); F(CELL, lo, k); o.extend(np.round((h - lo) / k).astype('<u2').tobytes()); o.extend(s.tobytes()); o.extend((np.clip(f, 0, 1)[::2, ::2] * 255).astype(np.uint8).tobytes()); I(len(ROADS))
    for r in ROADS: S(r.name); I(r.kind, int(r.closed), r.n); F(r.half); o.extend(np.stack([r.p[:, 0], r.y, r.p[:, 1], r.h[:, 0], r.h[:, 1], r.bank, r.bend, r.den], 1).astype('<f4').tobytes()); o.extend(r.flags.astype(np.uint8).tobytes())
    I(len(river)); o.extend(np.stack([river[:, 0], level, river[:, 1], wide], 1).astype('<f4').tobytes()); I(len(pads)); [(S(p[0]), F(*p[1:])) for p in pads]; I(len(PITS)); [F(*p) for p in PITS]; I(len(RAMPS)); [F(*p) for p in RAMPS]; I(len(traps)); [(S(t[0]), F(*t[1:])) for t in traps]
    I(len(zones))
    for name, x, z, way in zones:
        if way is None: best = min((float(np.hypot(*(r.p - [x, z]).T).min()), r) for r in ROADS)[1] if False else min(ROADS, key=lambda r: np.hypot(*(r.p - [x, z]).T).min()); i = int(np.hypot(*(best.p - [x, z]).T).argmin()); way = math.degrees(math.atan2(best.h[i, 0], best.h[i, 1]))
        S(name); F(x, z, way)
    I(len(houses)); [F(*q) for q in houses]; I(len(drifts)); [(S(d[0]), I(d[1]), F(*d[2:])) for d in drifts]; open(out, 'wb').write(bytes(o)); import zlib; print(out, round(len(o) / 1e6, 2), 'MB, packed', round(len(zlib.compress(bytes(o))) / 1e6, 2), 'houses', len(houses)); return h, s, f, pads, level, wide, houses, zones, traps
if __name__ == '__main__': main__(*sys.argv[1:3])
