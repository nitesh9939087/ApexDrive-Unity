"""The road of the valley circuit with its kerbs and marks, the ideal line, the speeds of the other drivers, and the map of the
road for the shaders. Same shapes as those of ../road.py.   python3 road.py OUT"""
import os, struct, sys
import numpy as np
from scipy.sparse import csr_matrix, diags, vstack
from scipy.optimize import lsq_linear
import line
from line import FOOT, LAP, N, S, gap, part, ramp, smooth
sys.path.append(os.path.join(line.HERE, '..')); import apx

L = line.Line(); STEP = 2.; GRID, HILLS = 0, 6                 # zones: what one hears there
PAINT = [.02, .05, .13]; DRS = (232., 1610.)                   # Scripts/Core/Tracks.cs has the same lines

def chunks(f, name, attrs, tri, mid, size=120.):
    """One shape for each stretch of road. Corners clockwise as seen from outside."""
    k = np.floor((mid % LAP) / size).astype(int)
    for j in np.unique(k): f.mesh(f'{name}/{j:02d}', *apx.compact(attrs, tri[k == j]))
    print(f'{name:12s}{len(tri):8d} triangles')

def upward(P, T):
    """Turns triangles so that Unity sees them from above."""
    v = np.cross(P[T[:, 1]] - P[T[:, 0]], P[T[:, 2]] - P[T[:, 0]])[:, 1]; return np.where((v > 0)[:, None], T, T[:, ::-1])

def normals(P, T):
    n = np.zeros_like(P); q = np.cross(P[T[:, 1]] - P[T[:, 0]], P[T[:, 2]] - P[T[:, 0]])
    for c in range(3): np.add.at(n, T[:, c], q)
    return n / np.maximum(np.linalg.norm(n, axis=1), 1e-9)[:, None]

def ideal():
    """The line that bends least, inside of the kerbs. Metres to the right of the middle."""
    n = N // 4; i = np.arange(n) * 4; cx, cz, hx, hz = L.x[i], L.z[i], L.hx[0][i], L.hz[0][i]
    D = diags([1., -2., 1.], [-1, 0, 1], (n, n)).tolil(); D[0, n - 1] = 1; D[n - 1, 0] = 1; D = D.tocsr()
    A = vstack([D @ diags(hz), D @ diags(-hx), diags(np.full(n, .0012))]).tocsr(); b = np.concatenate([-(D @ cx), -(D @ cz), np.zeros(n)])
    e = lsq_linear(A, b, (-5.75, 5.75), method='trf', lsq_solver='lsmr', max_iter=80, tol=1e-7).x
    return smooth(np.interp(S, np.arange(n + 1) * 4, np.r_[e, e[0]]), 5)

MASS, MU, DOWN, DRAG, POWER = 800., 1.62, 3.55, .92, 735e3     # the formula car, see ../road.py
def speeds(k):
    k = np.abs(k); v = np.full(N, 98.); g = 9.81
    for _ in range(25): v = np.minimum(98., np.sqrt(MU * (g + DOWN * v * v / MASS) / np.maximum(k, 1e-5)))
    for lap in range(2):
        for i in range(N - 1, -1, -1):
            j = (i + 1) % N; a = MU * (g + DOWN * v[j] ** 2 / MASS); side = v[j] ** 2 * k[j]; a = np.sqrt(max(a * a - side * side, 1.)) * .82 + DRAG * v[j] ** 2 / MASS; v[i] = min(v[i], np.sqrt(v[j] ** 2 + 2 * a))
        for i in range(N):
            j = (i + 1) % N; a = MU * (g * .55 + DOWN * .55 * v[i] ** 2 / MASS); side = v[i] ** 2 * k[i] * .55; a = np.sqrt(max(a * a - side * side, 1.))
            a = min(a, POWER / max(v[i], 12) / MASS) - DRAG * v[i] ** 2 / MASS; v[j] = min(v[j], np.sqrt(max(v[i] ** 2 + 2 * a, 1.)))
    return v

def marks(f):
    """Grid boxes, lines, boards on the ground, arrows: flat pieces a little above the road."""
    out = []; WHITE, GREEN = (1, 1, 1), (.05, .6, .24)
    def mark(at, x, wide, long, color, kind, l): out.append((at, x, wide / 2, long / 2, color, kind, l))
    def bar(at, x, wide, long, color=WHITE): mark(at + long / 2, x, wide, long, color, 0, (0, 0, 0, 0))
    def glyph(at, x, wide, long, cell, row, cells=1, color=WHITE, flip=False):
        a, b = cell / 8, (cell + cells) / 8; mark(at + long / 2, x, wide, long, color, 1, (b if flip else a, 1 - (row + 1) / 2, a if flip else b, 1 - row / 2))
    def figures(at, x, wide, long, number):
        t = str(number); [glyph(at, x + (i - (len(t) - 1) / 2) * wide * .9, wide, long, int(c) % 8, int(c) >> 3) for i, c in enumerate(t)]
    mark(8, 0, 14.2, 2.4, WHITE, 2, (.8, 0, 0, 0)); bar(6.3, 0, 14.2, .18)
    for i in range(22):
        at, cx = 20 + i * 8, 2 if i % 2 else -2; bar(at, cx, 2.5, .2); bar(at - 1.1, cx - 1.17, .16, 1.1); bar(at - 1.1, cx + 1.17, .16, 1.1); figures(at + .7, cx, .62, 1.9, 22 - i)
    bar(line.START, 0, 14.2, .5)
    for at in DRS:
        for x in (-2, 2): glyph(at - 9, x, 1.9, 5, 4, 1, 2, GREEN)
        bar(at, 0, 14.2, .7, GREEN); bar(at + 1.1, 0, 14.2, .18, GREEN)
    P, U, H, K, C, T = [], [], [], [], [], []
    for at, x, a, b, color, kind, l in out:
        n = max(1, int(np.ceil(b / 1.5))); q = np.linspace(-1, 1, n + 1); mx, my = a + .03, b + .06; g = np.array([[sx * mx, t * my] for t in q for sx in (-1, 1)]); base = sum(map(len, P)); s = (at + g[:, 1]) % LAP
        P.append(L.flat(s, x + g[:, 0], np.full(len(g), .014))); U.append(np.c_[g, np.tile([a, b], (len(g), 1))]); H.append(np.stack([x + g[:, 0], at + g[:, 1]], 1)); K.append(np.tile(l, (len(g), 1))); C.append(np.tile([*np.array(color, float) ** (1 / 2.2), kind / 4], (len(g), 1)))
        for k in range(n): j = base + k * 2; T += [[j, j + 2, j + 3], [j, j + 3, j + 1]]
    P, U, H, K, C = map(np.concatenate, (P, U, H, K, C)); T = upward(P, np.array(T)); print('marks', len(out))
    f.mesh('marks', [('Position', 'f4', P), ('Normal', 's1', np.tile([0, 1, 0, 0], (len(P), 1))), ('Color', 'u1', C), ('TexCoord0', 'f4', H), ('TexCoord1', 'f4', U), ('TexCoord2', 'f4', K)], T)

def lane():
    """For every place of the land: metres beside the road, height of the road, turn of the masts. Far from the tunnel of the other circuit."""
    STEP_, EDGE = 5., 420.; x0, x1, z0, z1 = L.x.min() - EDGE, L.x.max() + EDGE, L.z.min() - EDGE, L.z.max() + EDGE; NX, NY = int((x1 - x0) / STEP_), int((z1 - z0) / STEP_)
    gx, gz = np.meshgrid(x0 + (np.arange(NX) + .5) * (x1 - x0) / NX, z0 + (np.arange(NY) + .5) * (z1 - z0) / NY); far, i = L.nearest(np.stack([gx, gz], -1).reshape(-1, 2)); i = i.reshape(NY, NX); far = far.reshape(NY, NX)
    dx, dz = gx - L.x[i], gz - L.z[i]; side = np.clip(np.sign(dx * L.hz[0][i] - dz * L.hx[0][i]) * far, -200, 200); s = S[i]
    out = np.stack([side, L.up[i], np.cos((s - 30) * np.pi / 60), np.full_like(side, 400.)], -1).astype(np.float16)
    return x0, z0, x1 - x0, z1 - z0, NX, NY, out, s

def main(out):
    e = ideal(); px, pz = L.x + L.hz[0] * e, L.z - L.hx[0] * e
    d1x, d1z = (np.roll(px, -4) - np.roll(px, 4)) / 8, (np.roll(pz, -4) - np.roll(pz, 4)) / 8; d2x, d2z = (np.roll(px, -4) - 2 * px + np.roll(px, 4)) / 16, (np.roll(pz, -4) - 2 * pz + np.roll(pz, 4)) / 16
    k = smooth((d1z * d2x - d1x * d2z) / (d1x ** 2 + d1z ** 2) ** 1.5, 4); v = speeds(k)
    print('lap', round(float((1 / v).sum()), 1), 's, slowest', (v.min() * 3.6).round(), 'fastest', (v.max() * 3.6).round(), 'line', e.min().round(1), e.max().round(1))
    kerb = np.zeros((2, N)); a = np.gradient(v * v / 2)
    for at, deg, r, _ in L.corners:
        d = gap(S, at); half = abs(np.radians(deg)) * r / 2; inner, outer = (1, 0) if deg > 0 else (0, 1)
        def put(i, a_, b_): kerb[i] = np.maximum(kerb[i], ramp(a_ - 5, a_ + 3, d) * (1 - ramp(b_ - 3, b_ + 5, d)))
        put(inner, -half * .85, half * .95); put(outer, half * .75, half + 52)
        if r < 90: put(outer, -half - 48, -half * .85)
    brake = smooth(np.clip(-a / 34, 0, 1), 6); brake = np.maximum(brake, ramp(0, 20, S) * (1 - ramp(150, 300, S)) * .75)
    f = apx.File(); i = np.arange(0, LAP, 2); s = i.astype(float); wall = FOOT + L.room[:, i]; tar = L.soft[:, i] == 0
    # The strip between kerb and wall belongs to the road where it is tarmac; grass and gravel belong to the land.
    cols = [('L', .28), ('L', 0.), ('l', 8.1), ('l', 7.95), ('l', 7.5), ('l', 7.24), ('m', -5.), ('m', -2.5), ('m', 0.), ('m', 2.5), ('m', 5.), ('r', 7.24), ('r', 7.5), ('r', 7.95), ('r', 8.1), ('R', 0.), ('R', .28)]
    high = {7.5: .045, 7.95: .075}; P, U, E, C, K = [], [], [], [], []; age = (1 + .07 * np.sin(s * 2 * np.pi / LAP * 5 + 1) + .05 * np.sin(s * 2 * np.pi / LAP * 13)) / 2
    for kind, w in cols:
        x = {'L': -wall[0] - w, 'R': wall[1] + w, 'l': np.full(len(s), -w), 'r': np.full(len(s), w), 'm': np.full(len(s), w)}[kind]; y = np.zeros(len(s)) if w not in high else high[w] * kerb[0 if kind == 'l' else 1][i]
        P.append(np.stack([L.x[i] + L.hz[0][i] * x, y + L.lift(s, x), L.z[i] - L.hx[0][i] * x], 1)); U.append(np.stack([x, s], 1)); E.append(np.stack([x - e[i], wall[0], wall[1], brake[i]], 1))
        C.append(np.c_[np.tile(np.array(PAINT) ** (1 / 2.2), (len(s), 1)), age]); K.append(np.stack([kerb[0][i], kerb[1][i], 0 * s, 0 * s], 1))
    n, m = len(s), len(cols)
    def tie(q, wrap=0.): q = np.stack(q, 1); z = q[:1].copy(); z[..., 1 if wrap else 0] += wrap; return np.concatenate([q, z]).reshape(-1, q.shape[-1])
    P = tie(P); U = tie(U, LAP); E = tie(E); C = tie(C); K = tie(K); r = (np.arange(n)[:, None] * m + np.arange(m - 1)[None]).reshape(-1); row, col = r // m, r % m; keep = (col > 1) & (col < m - 3) | (col < 2) & tar[0][row] | (col > m - 4) & tar[1][row]; r, row = r[keep], row[keep]
    T = upward(P, np.concatenate([np.stack([r, r + 1, r + m + 1], 1), np.stack([r, r + m + 1, r + m], 1)])); nr = normals(P, T); nr[-m:] = nr[:m] = (nr[:m] + nr[-m:]) / 2
    chunks(f, 'road', [('Position', 'f4', P), ('Normal', 's1', np.c_[nr, 0 * nr[:, 0]]), ('Color', 'u1', C), ('TexCoord0', 'f4', U), ('TexCoord1', 'f4', E), ('TexCoord2', 'u1', K)], T, np.concatenate([row * STEP + 1] * 2)); marks(f); f.save(out + '/Road.apx')
    # --- The circuit as numbers: Scripts/Core/Circuit.cs reads it. The last two columns say what lies between kerb and wall.
    zone = np.where((gap(s, 0) > -60) & (s < 540) | (s > LAP - 60), GRID, HILLS)
    rows = np.stack([L.x[i], L.z[i], L.up[i], L.hx[0][i], L.hz[0][i], L.bank[i], wall[0], wall[1], e[i], v[i], k[i], kerb[0][i], kerb[1][i], zone, brake[i], L.soft[0][i], L.soft[1][i]], 1).astype(np.float32)
    names = '\n'.join(f'{a:.1f},{d:.1f},{r:.0f},{n}' for a, d, r, n in L.corners).encode()
    open(out + '/circuit.bytes', 'wb').write(struct.pack('<4siifi', b'CIR1', len(rows), rows.shape[1], STEP, len(names)) + rows.tobytes() + names)
    x0, z0, w, h, NX, NY, data, _ = lane(); open(out + '/lane.bytes', 'wb').write(b'LAN1' + struct.pack('<iiffff', NX, NY, x0, z0, w, h) + data.tobytes()); print('map', NX, NY)

if __name__ == '__main__': main(sys.argv[1])
