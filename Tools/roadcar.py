"""The cars of the free city. The player's: Car Concept of the Khronos glTF samples (CC BY 4.0), made lighter, without its maker's mark.
The others: street cars of Kayque Rotondo's low poly pack (CC0). python3 roadcar.py CARCONCEPT_DIR RALLY_DIR OUT TEXTURES"""
import io, json, math, struct, sys
import numpy as np
from PIL import Image
from numba import njit
from scipy.spatial import cKDTree
import fast_simplification
import apx, kit

CC, RALLY, OUT, PICS = sys.argv[1:5]

def matrix(n):
    if 'matrix' in n: return np.array(n['matrix'], float).reshape(4, 4).T
    M = np.eye(4); x, y, z, w = n.get('rotation', [0, 0, 0, 1]); R = np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)], [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)], [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]]); M[:3, :3] = R * np.array(n.get('scale', [1, 1, 1])); M[:3, 3] = n.get('translation', [0, 0, 0]); return M
def parts(g, blob):
    """(path of names, material, points, directions, uv, triangles), all where they stand in the car; x to the right, z ahead as in Unity."""
    out = []
    def walk(i, M, path):
        n = g['nodes'][i]; W = M @ matrix(n); name = path + '/' + n.get('name', '')
        if 'mesh' in n:
            for p in g['meshes'][n['mesh']]['primitives']:
                a = p['attributes']; v = kit.accessor(g, blob, a['POSITION']) @ W[:3, :3].T + W[:3, 3]; m = kit.accessor(g, blob, a['NORMAL']) @ np.linalg.inv(W[:3, :3]); m = m / np.maximum(np.linalg.norm(m, axis=1, keepdims=True), 1e-9); u = kit.accessor(g, blob, a['TEXCOORD_0']) if 'TEXCOORD_0' in a else np.zeros((len(v), 2)); t = kit.accessor(g, blob, p['indices']).reshape(-1, 3).astype(np.int64)
                out.append((name, g['materials'][p['material']].get('name', ''), v * [-1, 1, 1], m * [-1, 1, 1], u.astype(float), t[:, ::-1]))
        for c in n.get('children', []): walk(c, W, name)
    for r in g['scenes'][g.get('scene', 0)]['nodes']: walk(r, np.eye(4), '')
    return out

def lighter(v, n, t, want, keep=.5):
    """Fewer triangles, with the directions of the full shape. Gives loose corners: points, directions (one for each corner)."""
    key = np.round(v * 20000).astype(np.int64); _, one, inv = np.unique(key, axis=0, return_index=True, return_inverse=True); inv = inv.ravel(); p, f = v[one], inv[t]; f = f[(f[:, 0] != f[:, 1]) & (f[:, 1] != f[:, 2]) & (f[:, 0] != f[:, 2])]
    if len(f) > want: p, f = fast_simplification.simplify(p.astype(np.float32), f.astype(np.int32), target_reduction=max(0., 1 - want / len(f)), agg=4)
    p = np.asarray(p, float); f = np.asarray(f, int); fn = np.cross(p[f[:, 1]] - p[f[:, 0]], p[f[:, 2]] - p[f[:, 0]]); size = np.linalg.norm(fn, axis=1); f, fn = f[size > 1e-9], fn[size > 1e-9]; fn /= np.linalg.norm(fn, axis=1, keepdims=True)
    # Which side is the outer one? As in the full shape.
    tree = cKDTree(v); d, k = tree.query(p[f].reshape(-1, 3), k=8); c = n[k]; w = np.repeat(fn, 3, 0)[:, None]; fit = (c * w).sum(-1) - np.minimum(d / .02, 3) * .15; best = fit.argmax(1); m = c[np.arange(len(best)), best]; bad = (m * w[:, 0]).sum(1) < keep; m[bad] = w[:, 0][bad]; return p[f].reshape(-1, 3), m

@njit(cache=True, fastmath=True)
def depth(P, T, S, lo, k):
    z = np.full((S, S), -1e9)
    for i in range(len(T)):
        a, b, c = P[T[i, 0]], P[T[i, 1]], P[T[i, 2]]; x0, y0, x1, y1, x2, y2 = (a[0] - lo[0]) * k, (a[1] - lo[1]) * k, (b[0] - lo[0]) * k, (b[1] - lo[1]) * k, (c[0] - lo[0]) * k, (c[1] - lo[1]) * k; d = (x1 - x0) * (y2 - y0) - (x2 - x0) * (y1 - y0)
        if abs(d) < 1e-9: continue
        for y in range(max(0, int(min(y0, y1, y2))), min(S - 1, int(max(y0, y1, y2)) + 1) + 1):
            for x in range(max(0, int(min(x0, x1, x2))), min(S - 1, int(max(x0, x1, x2)) + 1) + 1):
                q, r = x + .5, y + .5; u = ((q - x0) * (y2 - y0) - (x2 - x0) * (r - y0)) / d; v = ((x1 - x0) * (r - y0) - (q - x0) * (y1 - y0)) / d
                if u < -.001 or v < -.001 or u + v > 1.001: continue
                w = a[2] + (b[2] - a[2]) * u + (c[2] - a[2]) * v
                if w > z[y, x]: z[y, x] = w
    return z
def shade(P, T, v, n, rays=96, S=420, floor=True):
    """How much of the sky each corner sees, the road below counts for a little."""
    if floor: q = len(P); P = np.r_[P, [[-6, 0, -6], [6, 0, -6], [6, 0, 6], [-6, 0, 6]]]; T = np.r_[T, [[q, q + 1, q + 2], [q, q + 2, q + 3]]]
    got = np.zeros(len(v)); all_ = np.zeros(len(v)); at = v + n * .012
    for i in range(rays):
        y = 1 - (i + .5) / rays * 1.25; r = math.sqrt(max(0., 1 - y * y)); a = i * 2.399963; d = np.array([r * math.cos(a), y, r * math.sin(a)]); e = np.cross(d, [0, 0, 1.] if abs(d[2]) < .9 else [1., 0, 0]); e /= np.linalg.norm(e); b = np.cross(d, e); M = np.stack([e, b, d], 1); w = np.maximum(n @ d, 0) * (1 if y > 0 else .35); Q = P @ M; R = at @ M; lo = R[:, :2].min(0) - .05; k = (S - 2) / (np.ptp(R[:, :2], axis=0).max() + .1)
        z = depth(Q, T.astype(np.int64), S, lo, k); x = np.clip(((R[:, 0] - lo[0]) * k).astype(int), 0, S - 1); yy = np.clip(((R[:, 1] - lo[1]) * k).astype(int), 0, S - 1); got += w * (z[yy, x] < R[:, 2] + .01); all_ += np.maximum(n @ d, 0) * (1 if y > 0 else .35)
    return got / np.maximum(all_, 1e-6)

def write(f, name, P, N, C, O, U, grow=.05):
    """Joins equal corners. C: colour (root of the light), roughness. O: metal, lacquer, share of the paint, kind of lamp / 16. N.w: shade."""
    row = np.concatenate([np.round(P * 8192), np.round(N * 127), np.round(C * 255), np.round(O * 255), np.round(U * 4096)], 1); _, one, inv = np.unique(row, axis=0, return_index=True, return_inverse=True); t = inv.reshape(-1, 3); t = t[(t[:, 0] != t[:, 1]) & (t[:, 1] != t[:, 2]) & (t[:, 0] != t[:, 2])]
    f.mesh(name, [('Position', 'f4', P[one]), ('Normal', 's1', N[one]), ('Color', 'u1', C[one]), ('TexCoord0', 'f2', U[one]), ('TexCoord1', 'u1', O[one])], t, grow); print(f'{name:12s} {len(t):6d} triangles {len(one):6d} points', P.min(0).round(2), P.max(0).round(2))

WHITE = lambda P: np.tile([990.5 / 1024, 1 - 990.5 / 1024], (len(P), 1))
root = lambda *c: tuple(math.sqrt(x) for x in c)
# colour, roughness, metal, lacquer, share of the paint, lamp: 1 front, 2 rear and brake, 3 turning
LOOKS = {'Paint 1': (root(1, 1, 1), .30, .0, 1, 1, 0), 'Paint 2': (root(.022, .022, .024), .34, 0, .9, 0, 0), 'Glass': (root(.006, .007, .009), .05, 0, 1, 0, 0), 'Rim1': (root(.03, .03, .032), .32, .7, .3, 0, 0), 'Rim2': (root(.75, .75, .77), .16, 1, 0, 0, 0), 'Tireside': (root(.020, .020, .021), .82, 0, 0, 0, 0), 'Tiretread': (root(.016, .016, .017), .92, 0, 0, 0, 0),
         'Headlight': (root(.75, .78, .82), .12, .2, 1, 0, 1), 'Brakelight': (root(.35, .008, .008), .18, 0, 1, 0, 2), 'Signallight': (root(.55, .20, .01), .2, 0, 1, 0, 3), 'Mirror': (root(.8, .82, .85), .04, 1, 0, 0, 0), 'Mechanical': (root(.035, .035, .037), .55, .5, 0, 0, 0), 'License': (root(.5, .5, .5), .6, 0, 0, 0, 0), 'Hardware': (root(.3, .3, .3), .4, 1, 0, 0, 0), 'Disc': (root(.35, .34, .33), .4, 1, 0, 0, 0), 'Brake': (root(.5, .02, .01), .4, 0, .6, 0, 0), '': (root(.012, .012, .013), .6, 0, 0, 0, 0)}
def look(m):
    for k, v in LOOKS.items():
        if k and m.startswith(k): return v
    return LOOKS['']
f = apx.File(); g = json.load(open(CC + '/glTF/CarConcept.gltf')); blob = open(CC + '/glTF/' + g['buffers'][0]['uri'], 'rb').read(); all_ = parts(g, blob)
if '-v' in sys.argv: [print(n[-50:], m, len(t), v.min(0).round(2), v.max(0).round(2)) for n, m, v, k, u, t in all_ if len(t) < 700]
wheel = [q for q in all_ if 'WheelRearR' in q[0] and 'Caliper' not in q[0] and 'BrakePad' not in q[0]]; rim = np.concatenate([q[2] for q in wheel if q[1].startswith('Tire')]); lo, hi = rim.min(0), rim.max(0); hub = (lo + hi) / 2; print('wheel', lo.round(3), hi.round(3)); front = np.concatenate([q[2] for q in all_ if 'WheelFrontR' in q[0] and q[1].startswith('Tire')]); print('front', front.min(0).round(3), front.max(0).round(3))
skip = ('Wiper', 'Interior', 'Wheel', 'Steering', 'Pedal'); body = [q for q in all_ if not any(s in q[0].rsplit('/', 1)[-1] for s in skip) and 'Wheel' not in q[0]]; total = sum(len(q[5]) for q in body); print('body', total)
def make(name, group, share, move=None, least=24, fine={}):
    P, N, C, O = [], [], [], []
    for n, m, v, d, u, t in group:
        s = share * next((k for w, k in fine.items() if m.startswith(w)), 1); p, q = lighter(v, d, t, max(least, int(len(t) * s))); c, r, me, co, pa, la = look(m); P.append(p); N.append(q); C.append(np.tile([*c, r], (len(p), 1))); O.append(np.tile([me, co, pa, la / 16], (len(p), 1)))
    return [np.concatenate(a) for a in (P, N, C, O)]
fullP = np.concatenate([q[2] for q in all_ if 'Wiper' not in q[0]]); at = np.cumsum([0] + [len(q[2]) for q in all_ if 'Wiper' not in q[0]]); fullT = np.concatenate([q[5] + at[i] for i, q in enumerate(q for q in all_ if 'Wiper' not in q[0])])
for name, share in (('player', .34), ('player_lo', .07)):
    P, N, C, O = make(name, body, share, fine={'Glass': .5, 'License': 1, 'm': .5}); a = shade(fullP, fullT, P, N); a = np.clip(a, 0, 1); write(f, name, P, np.c_[N, a], C, O, WHITE(P), .3)
P, N, C, O = make('wheel', wheel, .30, fine={'Tire': 1.5}); P = P - hub; a = np.clip(.35 + .65 * np.clip(np.hypot(P[:, 1], P[:, 2]) / .3, 0, 1) * np.where(P[:, 0] > -.02, 1, .5), 0, 1); write(f, 'wheel', P, np.c_[N, a], C, O, WHITE(P), .05)

# --- The traffic: one picture for all. Above 4 x 3 cars (alpha: where the paint is), below their wheels and number plates.
import glob, os
S = 1024; sheet = np.zeros((S, S, 4), np.float32); sheet[960:, 960:, :3] = 1.; info = []
FLAT = {'Glass': LOOKS['Glass'], 'Black': ((.10, .10, .11), .55, 0, 0, 0, 0), 'Chrome': ((.75, .75, .77), .2, 1, 0, 0, 0)}
def texture(g, blob, name):
    m = next(m for m in g['materials'] if m.get('name') == name); im = g['images'][g['textures'][m['pbrMetallicRoughness']['baseColorTexture']['index']]['source']]; v = g['bufferViews'][im['bufferView']]; return np.asarray(Image.open(io.BytesIO(blob[v.get('byteOffset', 0):v.get('byteOffset', 0) + v['byteLength']])).convert('RGB'), np.float32) / 255.
f2 = apx.File()
for i, path in enumerate(sorted(glob.glob(RALLY + '/models/street_*.glb'))[:12]):
    b = open(path, 'rb').read(); n = struct.unpack('<I', b[12:16])[0]; g = json.loads(b[20:20 + n]); blob = b[28 + n:]; q = parts(g, blob); a = texture(g, blob, 'Body'); lum = a.max(-1); sat = lum - a.min(-1); bins, cnt = np.unique((a.reshape(-1, 3) * 15).round().astype(int), axis=0, return_counts=True); order = np.argsort(-cnt); D = next((bins[o] / 15. for o in order if bins[o].max() > 3), np.ones(3))
    # The main colour becomes white, so that every car can wear another one.
    hue = lambda c: c / np.maximum(np.linalg.norm(c, axis=-1, keepdims=True), 1e-4); like = np.clip(((hue(a) * hue(D)).sum(-1) - .955) / .035, 0, 1) * np.clip((lum - .16) / .1, 0, 1); tone = np.clip(lum / D.max(), 0, 1.25) / 1.25; c = a * (1 - like[..., None]) + tone[..., None] * like[..., None]; ox, oy = (i % 4) * 256, (i // 4) * 256; sheet[oy:oy + 256, ox:ox + 256, :3] = c; sheet[oy:oy + 256, ox:ox + 256, 3] = like
    w = texture(g, blob, 'Wheel'); wx, wy = (i % 6) * 128, 768 + (i // 6) * 64; sheet[wy:wy + w.shape[0], wx:wx + w.shape[1], :3] = w; p = texture(g, blob, 'Plate'); px, py = (i % 6) * 128, 896 + (i // 6) * 48; sheet[py:py + p.shape[0], px:px + p.shape[1], :3] = p
    def place(u, x, y, w, h): return np.stack([(x + .75 + np.clip(u[:, 0], 0, 1) * (w - 1.5)) / S, 1 - (y + .75 + np.clip(u[:, 1], 0, 1) * (h - 1.5)) / S], 1)
    V, M, C, O, U, W, T, m = [], [], [], [], [], [], [], 0; own = []
    for name, mat, v, d, u, tri in q:
        if any(s in name for s in ('Interior', 'Shadow')) or mat in ('Housing', 'Headliner', 'Seat', 'Shadow'): continue
        c, r, me, co, pa, la = FLAT.get(mat, ((1, 1, 1), .35, 0, 1 if mat == 'Body' else 0, 1 if mat == 'Body' else 0, 0)); 
        if mat == 'Headlights': r, co, la = .15, 1, 1
        if mat == 'Taillights': r, co, la = .2, 1, 2
        if mat == 'Wheel': r, la = .6, 15
        uv = place(u, ox, oy, 256, 256) if mat in ('Body', 'Headlights', 'Taillights') else place(u, wx, wy, w.shape[1], w.shape[0]) if mat == 'Wheel' else place(u, px, py, p.shape[1], p.shape[0]) if mat == 'Plate' else np.full((len(v), 2), 990.5 / S) * [1, 0] + [0, 1 - 990.5 / S]
        mid = (v.min(0) + v.max(0)) / 2 if mat == 'Wheel' else np.zeros(3); k = len(v); V.append(v); M.append(d); C.append(np.tile([*c, r], (k, 1))); O.append(np.tile([me, co, pa, la / 16], (k, 1))); U.append(uv); W.append(np.tile([mid[1], mid[2]], (k, 1))); T.append(tri + m); m += k; own.append((mat, v, d, u, tri))
    V, M, C, O, U, W, T = (np.concatenate(z) for z in (V, M, C, O, U, W, T)); a = np.clip(shade(V, T, V, M, 64, 300), 0, 1); f2.mesh(f'car/{i:02d}', [('Position', 'f4', V), ('Normal', 's1', np.c_[M, a]), ('Color', 'u1', C), ('TexCoord0', 'f2', U), ('TexCoord1', 'u1', O), ('TexCoord2', 'f2', W)], T, .1); info.append((os.path.basename(path)[:-4], len(T), V.min(0).round(2).tolist(), V.max(0).round(2).tolist()))
    # From far away: the same with a fifth of the triangles; points keep their picture through the nearest old point.
    keep = [(mat, v, d, u, tri) for mat, v, d, u, tri in own if mat in ('Body', 'Glass', 'Wheel')]; vv = np.concatenate([k[1] for k in keep]); base = np.cumsum([0] + [len(k[1]) for k in keep]); tt = np.concatenate([k[4] + base[j] for j, k in enumerate(keep)]); P, N = lighter(vv, np.concatenate([k[2] for k in keep]), tt, 420, .2)
    tree = cKDTree(np.c_[V, M * .25]); _, near = tree.query(np.c_[P, N * .25]); o = O[near].copy(); o[o[:, 3] > .9, 3] = 0; f2.mesh(f'low/{i:02d}', [('Position', 'f4', P), ('Normal', 's1', np.c_[N, a[near]]), ('Color', 'u1', C[near]), ('TexCoord0', 'f2', U[near]), ('TexCoord1', 'u1', o), ('TexCoord2', 'f2', W[near] * 0)], np.arange(len(P)).reshape(-1, 3), .1)
Image.fromarray((np.clip(sheet, 0, 1) * 255).round().astype(np.uint8)).save(PICS + '/road_cars.png'); [print(*k) for k in info]
f.meshes += [dict(m, at=m['at'] + f.size, indexAt=m['indexAt'] + f.size) for m in f2.meshes]; f.data += f2.data; f.size += f2.size; print(round(f.save(OUT + '/RoadCars.apx') / 1e6, 2), 'MB')
