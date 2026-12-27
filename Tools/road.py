"""The road with its kerbs, the ideal line, the speeds of the other drivers, and the sea.
python3 road.py RAW OUT"""
import json, struct, sys
import numpy as np
from scipy.sparse import diags, csr_matrix, vstack
from scipy.optimize import lsq_linear
import apx, lay
from circuit import LAP, N, S
from lay import ramp, smooth
from world import chunks

RAW, OUT = sys.argv[1], sys.argv[2]
L = lay.load(); meta = json.load(open(RAW + '/meta.json')); STEP = 2.
PAINT = dict(grid=[.02, .07, .2], marina=[.002, .135, .165], city=[.3, .018, .012], tunnel=[.42, .23, .004], cliffs=[.006, .085, .27], park=[.008, .15, .04])
DRS = (232., 2010.)
FOOT = 8.1                                        # the wall stands here where there is no extra room

def ideal():
    """The line that bends least, inside of the kerbs. Metres to the right of the middle, every 4 metres."""
    n = N // 4; i = np.arange(n) * 4; cx, cz, hx, hz = L.x[i], L.z[i], L.hx[0][i], L.hz[0][i]; D = csr_matrix((n, n))
    D = diags([1., -2., 1.], [-1, 0, 1], (n, n)).tolil(); D[0, n - 1] = 1; D[n - 1, 0] = 1; D = D.tocsr()
    A = vstack([D @ diags(hz), D @ diags(-hx), diags(np.full(n, .0012))]).tocsr(); b = np.concatenate([-(D @ cx), -(D @ cz), np.zeros(n)])
    e = lsq_linear(A, b, (-5.75, 5.75), method='trf', lsq_solver='lsmr', max_iter=80, tol=1e-7).x
    return smooth(np.interp(S, np.arange(n + 1) * 4, np.r_[e, e[0]]), 5)

# The car: see Scripts/Vehicle/CarSpec.cs. Speeds in metres per second.
MASS, MU, DOWN, DRAG, POWER = 800., 1.62, 3.55, .92, 735e3
def speeds(k, share=1.):
    """Fastest speed for each metre on a line with this curvature."""
    k = np.abs(k); v = np.full(N, 98.); g = 9.81
    for _ in range(25):                               # grip grows with the speed
        v = np.minimum(98., np.sqrt(share * MU * (g + DOWN * v * v / MASS) / np.maximum(k, 1e-5)))
    v = np.minimum(v, 98.)
    for lap in range(2):
        for i in range(N - 1, -1, -1):                # braking
            j = (i + 1) % N; a = share * MU * (g + DOWN * v[j] ** 2 / MASS); side = v[j] ** 2 * k[j]; a = np.sqrt(max(a * a - side * side, 1.)) * .82 + DRAG * v[j] ** 2 / MASS
            v[i] = min(v[i], np.sqrt(v[j] ** 2 + 2 * a))
        for i in range(N):                            # power
            j = (i + 1) % N; a = share * MU * (g * .55 + DOWN * .55 * v[i] ** 2 / MASS); side = v[i] ** 2 * k[i] * .55; a = np.sqrt(max(a * a - side * side, 1.))
            a = min(a, POWER / max(v[i], 12) / MASS) - DRAG * v[i] ** 2 / MASS; v[j] = min(v[j], np.sqrt(max(v[i] ** 2 + 2 * a, 1.)))
    return v

def marks(f):
    """Grid boxes, lines, boards on the ground, arrows: flat pieces a little above the road."""
    out = []; WHITE, GREEN, YELLOW = (1, 1, 1), (.05, .6, .24), (1, .62, .05)
    def mark(at, x, wide, long, color, kind, l): out.append((at, x, wide / 2, long / 2, color, kind, l))
    def bar(at, x, wide, long, color=WHITE): mark(at + long / 2, x, wide, long, color, 0, (0, 0, 0, 0))
    def glyph(at, x, wide, long, cell, row, cells=1, color=WHITE, flip=False):
        a, b = cell / 8, (cell + cells) / 8; mark(at + long / 2, x, wide, long, color, 1, (b if flip else a, 1 - (row + 1) / 2, a if flip else b, 1 - row / 2))
    def figures(at, x, wide, long, number, color=WHITE):
        t = str(number); [glyph(at, x + (i - (len(t) - 1) / 2) * wide * .9, wide, long, int(c) % 8, int(c) >> 3, 1, color) for i, c in enumerate(t)]
    mark(8, 0, 14.2, 2.4, WHITE, 2, (.8, 0, 0, 0)); bar(6.3, 0, 14.2, .18)
    for i in range(22):
        at, cx = 20 + i * 8, 2 if i % 2 else -2; bar(at, cx, 2.5, .2); bar(at - 1.1, cx - 1.17, .16, 1.1); bar(at - 1.1, cx + 1.17, .16, 1.1); figures(at + .7, cx, .62, 1.9, 22 - i)
    bar(196.5, 0, 14.2, .5)
    for i in range(12): bar(300 + i * 8, 5.6, .16, 8.02)
    glyph(306, 6.6, 1.5, 4.2, 6, 1, 2); glyph(322, 6.6, .85, 4.4, 2, 1)
    for at in DRS:
        for x in (-2, 2): glyph(at - 9, x, 1.9, 5, 4, 1, 2, GREEN)
        bar(at, 0, 14.2, .7, GREEN); bar(at + 1.1, 0, 14.2, .18, GREEN)
    for at, deg, r, _ in L.corners:
        if r > 75: continue
        side = 1 if deg > 0 else -1; start = at - abs(np.radians(deg)) * r / 2 - 6
        for far in (150, 100, 50): figures(start - far, -side * 5.5, .7, 3.6, far); bar(start - far - .9, -side * 5.5, 2.1, .22)
        for lane in (-2, 2): glyph(start - 190, lane, 1.25, 5, 3, 1, 1, WHITE, side > 0)
    for z in meta['zones'][1:]: bar(z['from'], 0, 14.2, .16, YELLOW); bar(z['from'] + .5, 0, 14.2, .16, YELLOW)
    P, U, H, K, C, T = [], [], [], [], [], []
    for i, (at, x, a, b, color, kind, l) in enumerate(out):
        n = max(1, int(np.ceil(b / 1.5))); q = np.linspace(-1, 1, n + 1); mx, my = a + .03, b + .06; g = np.array([[sx * mx, t * my] for t in q for sx in (-1, 1)]); base = sum(map(len, P)); s = (at + g[:, 1]) % LAP
        p = L.bend(s, x + g[:, 0], np.full(len(g), .014)); P.append(p); U.append(np.c_[g, np.tile([a, b], (len(g), 1))]); H.append(np.stack([x + g[:, 0], at + g[:, 1]], 1)); K.append(np.tile(l, (len(g), 1))); C.append(np.tile([*np.array(color, float) ** (1 / 2.2), kind / 4], (len(g), 1)))
        for k in range(n): j = base + k * 2; T += [[j, j + 2, j + 3], [j, j + 3, j + 1]]
    P, U, H, K, C = map(np.concatenate, (P, U, H, K, C)); T = np.array(T); v = np.cross(P[T[:, 1]] - P[T[:, 0]], P[T[:, 2]] - P[T[:, 0]])[:, 1]; print('marks', len(out), 'up', (v > 0).mean()); T = np.where((v > 0)[:, None], T, T[:, ::-1])
    f.mesh('marks', [('Position', 'f4', P), ('Normal', 's1', np.tile([0, 1, 0, 0], (len(P), 1))), ('Color', 'u1', C), ('TexCoord0', 'f4', H), ('TexCoord1', 'f4', U), ('TexCoord2', 'f4', K)], T)

def main():
    line = ideal(); px, pz = L.x + L.hz[0] * line, L.z - L.hx[0] * line
    d1x, d1z = (np.roll(px, -4) - np.roll(px, 4)) / 8, (np.roll(pz, -4) - np.roll(pz, 4)) / 8; d2x, d2z = (np.roll(px, -4) - 2 * px + np.roll(px, 4)) / 16, (np.roll(pz, -4) - 2 * pz + np.roll(pz, 4)) / 16
    k = smooth((d1z * d2x - d1x * d2z) / (d1x ** 2 + d1z ** 2) ** 1.5, 4); v = speeds(k)
    print('lap', round(float((1 / v).sum()), 1), 's, slowest', (v.min() * 3.6).round(), 'fastest', (v.max() * 3.6).round(), 'line', line.min().round(1), line.max().round(1))
    kerb = np.zeros((2, N)); brake = np.zeros(N); a = np.gradient(v * v / 2)
    for at, deg, r, _ in L.corners:
        if r > 160: continue
        d = (S - at + LAP / 2) % LAP - LAP / 2; half = abs(np.radians(deg)) * r / 2; inner, outer = (1, 0) if deg > 0 else (0, 1)
        def put(i, a_, b_): kerb[i] = np.maximum(kerb[i], ramp(a_ - 5, a_ + 3, d) * (1 - ramp(b_ - 3, b_ + 5, d)))
        put(inner, -half * .85, half * .95); put(outer, half * .75, half + 52); 
        if r < 90: put(outer, -half - 48, -half * .85)
    brake = smooth(np.clip(-a / 34, 0, 1), 6); start = ramp(0, 20, S) * (1 - ramp(150, 300, S)); brake = np.maximum(brake, start * .75)
    f = apx.File(); i = (np.arange(0, LAP, STEP)).astype(int); s = i.astype(float); wl, wr = FOOT + L.room[0][i], FOOT + L.room[1][i]
    cols = [('L', .28), ('L', 0.), ('l', 8.1), ('l', 7.95), ('l', 7.5), ('l', 7.24), ('m', -5.), ('m', -2.5), ('m', 0.), ('m', 2.5), ('m', 5.), ('r', 7.24), ('r', 7.5), ('r', 7.95), ('r', 8.1), ('R', 0.), ('R', .28)]
    up = {7.5: .045, 7.95: .075}; P, U, E, C, K = [], [], [], [], []; zones = [next(z['name'] for z in meta['zones'] if m < z['to']) for m in s]
    paint = np.array([PAINT[z] for z in zones]) ** (1 / 2.2); age = (1 + .07 * np.sin(s * 2 * np.pi / LAP * 5 + 1) + .05 * np.sin(s * 2 * np.pi / LAP * 13)) / 2
    for kind, w in cols:
        x = {'L': -wl - w, 'R': wr + w, 'l': np.maximum(np.full(len(s), -w), -wl), 'r': np.minimum(np.full(len(s), w), wr), 'm': np.full(len(s), w)}[kind]
        y = np.zeros(len(s)) if w not in up else up[w] * kerb[0 if kind == 'l' else 1][i]
        cx, cz, hx, hz = L.x[i], L.z[i], L.hx[0][i], L.hz[0][i]; P.append(np.stack([cx + hz * x, y + L.lift(s, x), cz - hx * x], 1))
        U.append(np.stack([x, s], 1)); E.append(np.stack([x - line[i], wl, wr, brake[i]], 1)); C.append(np.c_[paint, age]); K.append(np.stack([kerb[0][i], kerb[1][i], 0 * s, 0 * s], 1))
    n = len(s); m = len(cols)
    def tie(q, wrap=0.): q = np.stack(q, 1); e = q[:1].copy(); e[..., 1 if wrap else 0] += wrap; return np.concatenate([q, e]).reshape(-1, q.shape[-1])
    P = tie(P); U = tie(U, LAP); E = tie(E); C = tie(C); K = tie(K); r = np.arange(n)[:, None] * m + np.arange(m - 1)[None]; r = r.reshape(-1)
    T = np.concatenate([np.stack([r, r + 1, r + m + 1], 1), np.stack([r, r + m + 1, r + m], 1)]); mid = np.concatenate([(r // m) * STEP + 1] * 2)
    nr = np.zeros_like(P); q = np.cross(P[T[:, 1]] - P[T[:, 0]], P[T[:, 2]] - P[T[:, 0]]); q *= np.where(q[:, 1] < 0, -1, 1)[:, None]
    for c in range(3): np.add.at(nr, T[:, c], q)
    nr /= np.linalg.norm(nr, axis=1)[:, None]
    v0 = np.cross(P[T[:, 1]] - P[T[:, 0]], P[T[:, 2]] - P[T[:, 0]])[:, 1]; print('faces up after turning', (v0 > 0).mean())
    T = np.where((v0 > 0)[:, None], T[:, ::-1], T)     # Unity: clockwise seen from above, that is a cross product that looks up; chunks() turns once more
    chunks(f, 'road', [('Position', 'f4', P), ('Normal', 's1', np.c_[nr, 0 * nr[:, 0]]), ('Color', 'u1', C), ('TexCoord0', 'f4', U), ('TexCoord1', 'f4', E), ('TexCoord2', 'u1', K)], T, mid, 120.)
    marks(f)
    # --- Sea: a band along the shore with its foam, then open water to the horizon.
    shore = np.array(meta['shore']); g = np.arange(0, 1200, 3); s = g * 4.; out = [-1.4, 1.2, 4, 8, 14, 23, 38, 70, 150]
    beach = ramp(3880, 4000, s) * (1 - ramp(4600, 4700, s)); rock = ramp(2880, 2960, s) * (1 - ramp(3850, 3930, s)); port = ramp(660, 760, s) * (1 - ramp(1660, 1790, s))
    PP, EE = [], []
    for c, o in enumerate(out):
        x = shore[g] * (1 - ramp(20, 90, o)) + 16 * ramp(20, 90, o) + o; p = L.bend(s, x, 0 * s); p[:, 1] = -1.6
        foam = (.55 * rock + .18 * (1 - beach - rock) if c < 2 else .3 * rock if c < 4 else 0 * s); q = max(0, o)
        clear = (beach * np.exp(-q / 30) + rock * .62 * np.exp(-q / 15) + (1 - beach - rock) * .4 * np.exp(-q / 18)) * (1 - port) + port * .2
        PP.append(p); EE.append(np.stack([np.full(len(s), o), np.clip(foam, 0, 1), np.clip(clear, 0, 1), s], 1))
    mx, mz = L.x.mean(), L.z.mean(); edge = PP[-1]; way = np.stack([edge[:, 0] - mx, edge[:, 2] - mz], 1); far = way / np.linalg.norm(way, axis=1)[:, None] * 5200 + [mx, mz]
    for t in (.02, .07, .2, .5, 1.): PP.append(np.stack([edge[:, 0] * (1 - t) + far[:, 0] * t, 0 * s - 1.6, edge[:, 2] * (1 - t) + far[:, 1] * t], 1)); EE.append(np.stack([0 * s + 200 + t * 3000, 0 * s, 0 * s, s], 1))
    m = len(PP); n = len(s); P = np.stack(PP, 1).reshape(-1, 3); E = np.stack(EE, 1).reshape(-1, 4); r = np.arange(n)[:, None] * m + np.arange(m - 1)[None]; r = r.reshape(-1); w = ((r // m + 1) % n) * m + r % m
    T = np.concatenate([np.stack([r, r + 1, w + 1], 1), np.stack([r, w + 1, w], 1)]); v0 = np.cross(P[T[:, 1]] - P[T[:, 0]], P[T[:, 2]] - P[T[:, 0]])[:, 1]; T = np.where((v0 > 0)[:, None], T, T[:, ::-1])
    col = r % m; col = np.concatenate([col, col]); near = T[col < 8]; a, t = apx.compact([('Position', 'f4', P), ('TexCoord0', 'f4', E)], T); f.mesh('sea', a, t)
    f.save(OUT + '/Road.apx')
    # --- The circuit as numbers: Scripts/Track/Circuit.cs reads it.
    i = np.arange(0, N, 2); z = np.array([['grid', 'marina', 'city', 'tunnel', 'cliffs', 'park'].index(next(q['name'] for q in meta['zones'] if m < q['to'])) for m in i], np.float32)
    rows = np.stack([L.x[i], L.z[i], L.up[i], L.hx[0][i], L.hz[0][i], L.bank[i], FOOT + L.room[0][i], FOOT + L.room[1][i], line[i], v[i], k[i], kerb[0][i], kerb[1][i], z, brake[i]], 1).astype(np.float32)
    names = '\n'.join(f'{a:.1f},{d:.1f},{r:.0f},{n}' for a, d, r, n in L.corners).encode()
    open(OUT + '/circuit.bytes', 'wb').write(struct.pack('<4siifi', b'CIR1', len(rows), rows.shape[1], 2., len(names)) + rows.tobytes() + names)
    np.save('/tmp/u/speed.npy', v); json.dump(line.tolist(), open('/tmp/u/ideal.json', 'w'))

main()
