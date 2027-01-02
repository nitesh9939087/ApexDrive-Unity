"""The two 4x4 cars of the open world: his own models (see Credits in README.md) with doors, bonnet and tailgate that open, a cabin, and glass to look through.
python3 suv.py URUS.glb G65.glb OUT.apx [urus] [g65]      needs what cars.py needs

Besides the shapes of cars.py (body, wheelF/R, holdF/R, near, mid, far) a car gets
  glass        its windows, those of the doors apart
  inside       seats, dashboard, floor; steer: the steering wheel round its hub
  door0..3     front left, front right, rear left, rear right; bonnet, tail: each round its hinge, with a skin inside and edges; NAMEglass: the window in it
Where the hinges are is printed and stands in Parts.cs. Places are metres, x right, y up, z ahead, the middle of the car on the ground."""
import json, math, struct, sys
import numpy as np
import cars as c, apx
from cars import ID, faces
from scipy.spatial import cKDTree
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components
c.L.update(leather=(.090, .087, .084, .62, 0, .08, 0, 0), cloth=(.050, .050, .053, .95, 0, 0, 0, 0), trim=(.052, .052, .055, .45, 0, .3, 0, 0), screen=(.05, .13, .19, .12, 0, 1, 0, 0), lining=(.18, .175, .17, .95, 0, 0, 0, 0), mirror=(.75, .77, .80, .03, 1, 0, 0, 0))
c.NAMES[:] = list(c.L); c.TABLE = np.array([c.L[k] for k in c.NAMES], float); ID.update({k: i for i, k in enumerate(c.NAMES)}); GLASS = ID['glass']

# --- Reading -------------------------------------------------------------------------------------------
def glb(path, M):
    """All parts of a .glb as c.read gives those of a .gltf. M: signs that turn and mirror it into Unity's space."""
    b = open(path, 'rb').read(); n = struct.unpack('<I', b[12:16])[0]; g = json.loads(b[20:20 + n]); blob = b[28 + n:]; out = []; pics = {}
    def picture(m):
        t = m.get('pbrMetallicRoughness', {}).get('baseColorTexture')
        if not t: return None
        i = g['textures'][t['index']]['source']
        if i not in pics:
            import io; from PIL import Image
            v = g['bufferViews'][g['images'][i]['bufferView']]; at = v.get('byteOffset', 0); pics[i] = np.asarray(Image.open(io.BytesIO(blob[at:at + v['byteLength']])).convert('RGBA'), np.float32) / 255
        return pics[i]
    def walk(i, W):
        n = g['nodes'][i]; W = W @ c.matrix(n)
        for p in g['meshes'][n['mesh']]['primitives'] if 'mesh' in n else []:
            a = p['attributes']; v = c.accessor(g, blob, a['POSITION']).astype(float) @ W[:3, :3].T + W[:3, 3]; m = c.accessor(g, blob, a['NORMAL']).astype(float) @ np.linalg.inv(W[:3, :3]); m /= np.maximum(np.linalg.norm(m, axis=1, keepdims=True), 1e-9); t = c.accessor(g, blob, p['indices']).reshape(-1, 3).astype(np.int64); mat = g['materials'][p['material']]; im = picture(mat)
            if np.linalg.det(W[:3, :3]) > 0: t = t[:, ::-1]
            q = dict(name=n.get('name', ''), mat=mat['name'], v=v * M, n=m * M, t=t, tint=None)
            if im is not None and 'TEXCOORD_0' in a: h, w = im.shape[:2]; u = c.accessor(g, blob, a['TEXCOORD_0']).astype(float)[t].mean(1) % 1; q['tint'] = im[np.minimum((u[:, 1] * h).astype(int), h - 1), np.minimum((u[:, 0] * w).astype(int), w - 1)]
            out.append(q)
        for k in n.get('children', []): walk(k, W)
    for r in g['scenes'][g.get('scene', 0)]['nodes']: walk(r, np.eye(4))
    return out

class Heap:
    """Loose triangles: corners c, directions n, look k."""
    def __init__(s, c_=None, n=None, k=None): s.c = np.zeros((0, 3, 3)) if c_ is None else c_; s.n = np.zeros((0, 3, 3)) if n is None else n; s.k = np.zeros(0, int) if k is None else np.asarray(k)
    def __len__(s): return len(s.k)
    def of(s, m): return Heap(s.c[m], s.n[m], s.k[m])
    def __add__(s, o): return Heap(np.r_[s.c, o.c], np.r_[s.n, o.n], np.r_[s.k, o.k])
    def parts(s): return s.c.reshape(-1, 3), s.n.reshape(-1, 3), np.arange(len(s) * 3).reshape(-1, 3), s.k
    def sliced(s, a, d):
        """Cuts along the plane a.p = d: what lies above it, what lies below."""
        h = s.c @ np.asarray(a, float) - d; up = (h >= -1e-7).all(1); down = (h <= 1e-7).all(1) & ~up; mid = ~up & ~down; A, B = [s.of(up)], [s.of(down)]
        if mid.any():
            C, N, K, H = s.c[mid], s.n[mid], s.k[mid], h[mid]; one = (H > 0).sum(1) == 1; lone = np.where(one, H.argmax(1), H.argmin(1)); r = np.arange(len(C)); i0, i1, i2 = lone, (lone + 1) % 3, (lone + 2) % 3
            f, g = H[r, i0] / (H[r, i0] - H[r, i1]), H[r, i0] / (H[r, i0] - H[r, i2]); mix = lambda X, t, j: X[r, i0] + (X[r, j] - X[r, i0]) * t[:, None]; pf, pg, nf, ng = mix(C, f, i1), mix(C, g, i2), mix(N, f, i1), mix(N, g, i2); st = lambda *x: np.stack(x, 1)
            tip = Heap(st(C[r, i0], pf, pg), st(N[r, i0], nf, ng), K); rest = Heap(np.r_[st(pf, C[r, i1], C[r, i2]), st(pf, C[r, i2], pg)], np.r_[st(nf, N[r, i1], N[r, i2]), st(nf, N[r, i2], ng)], np.r_[K, K]); two = np.r_[one, one]; A += [tip.of(one), rest.of(~two)]; B += [tip.of(~one), rest.of(two)]
        join = lambda q: Heap(np.concatenate([x.c for x in q]), np.concatenate([x.n for x in q]), np.concatenate([x.k for x in q])); return join(A), join(B)
    def carved(s, poly, ax, ay):
        """What lies within an outline (corners in order, no dents) seen along the third axis, and the rest."""
        p = np.asarray(poly, float); area = np.sum(p[:, 0] * np.roll(p[:, 1], -1) - np.roll(p[:, 0], -1) * p[:, 1]); p = p if area > 0 else p[::-1]; rest = []; q = s
        for i in range(len(p)):
            a, b = p[i], p[(i + 1) % len(p)]; w = np.zeros(3); w[ax], w[ay] = -(b[1] - a[1]), b[0] - a[0]; w /= np.linalg.norm(w); q, r = q.sliced(w, w[ax] * a[0] + w[ay] * a[1]); rest.append(r)
        return q, sum(rest[1:], rest[0])
def pieces(h, q=3000):
    """Number of the connected piece of one look that each triangle belongs to."""
    _, inv = np.unique(np.c_[np.round(h.c.reshape(-1, 3) * q).astype(np.int64), np.repeat(h.k, 3)], axis=0, return_inverse=True); t = inv.reshape(-1, 3); n = inv.max() + 1; return connected_components(coo_matrix((np.ones(len(t) * 2), (np.r_[t[:, 0], t[:, 1]], np.r_[t[:, 1], t[:, 2]])), (n, n)), False)[1][t[:, 0]]
def heap(parts, look):
    C, N, K = [], [], []
    for q in parts:
        k = look(q)
        if k is None: continue
        k = np.array([-1 if x is None or x == 'none' else ID[x] for x in np.broadcast_to(np.asarray(k, object), len(q['t']))]); ok = k >= 0; C.append(q['v'][q['t'][ok]]); N.append(q['n'][q['t'][ok]]); K.append(k[ok])
    return Heap(np.concatenate(C), np.concatenate(N), np.concatenate(K))

# --- Edges and skins of what opens ----------------------------------------------------------------------
class Skin:
    """How far out the shell reaches at a place seen from the side: axis 0 from the right (left with side -1), 1 from above, 2 from behind."""
    def __init__(s, h, axis, side): s.ax, s.ay = {0: (2, 1), 1: (0, 2), 2: (0, 1)}[axis]; s.axis, s.side = axis, side; q, _ = c.sampled(h.c.reshape(-1, 3), np.arange(len(h) * 3).reshape(-1, 3), .008); q = q[q[:, axis] * side > 0] if axis == 0 else q; s.q = q; s.tree = cKDTree(q[:, [s.ax, s.ay]])
    def at(s, p):
        d, i = s.tree.query(np.asarray(p, float), k=24); z = s.q[i, s.axis] * s.side; z = np.where(d < np.maximum(d[:, :1] * 1.5, .02), z, -9); return z.max(1) * s.side
    def place(s, p, deep): o = np.zeros((len(p), 3)); p = np.asarray(p, float); o[:, s.ax], o[:, s.ay] = p[:, 0], p[:, 1]; o[:, s.axis] = s.at(p) - deep * s.side; return o
def dense(line, step, closed=True):
    line = np.asarray(line, float); out = []
    for i in range(len(line) if closed else len(line) - 1): a, b = line[i], line[(i + 1) % len(line)]; n = max(1, int(np.ceil(np.linalg.norm(b - a) / step))); out += [a + (b - a) * j / n for j in range(n)]
    return np.array(out if closed else out + [line[-1]])
def grown(line, by):
    """An outline moved outwards (inwards with less than 0)."""
    p = np.asarray(line, float); mid = p.mean(0); a, b = p - np.roll(p, 1, 0), np.roll(p, -1, 0) - p; nrm = lambda v: np.c_[v[:, 1], -v[:, 0]] / np.maximum(np.linalg.norm(v, axis=1, keepdims=True), 1e-9); m = nrm(a) + nrm(b); m /= np.maximum(np.linalg.norm(m, axis=1, keepdims=True), 1e-9); area = np.sum(p[:, 0] * np.roll(p[:, 1], -1) - np.roll(p[:, 0], -1) * p[:, 1]); return p + m * by * np.sign(area)
def strip(A, B, look, closed=True, flip=False):
    """A band between two rows of places."""
    n = len(A); i = np.arange(n if closed else n - 1); j = (i + 1) % n; t = np.r_[np.stack([A[i], A[j], B[i]], 1), np.stack([B[i], A[j], B[j]], 1)]; t = t[:, ::-1] if flip else t; f, _ = faces(t.reshape(-1, 3), np.arange(len(t) * 3).reshape(-1, 3)); look = np.broadcast_to(np.asarray(look), len(i)); return Heap(t, np.repeat(f[:, None], 3, 1), np.r_[look, look])
def edge(skin, line, deep, look, step=.05, inside=True, first=.0):
    """The edge of a hole or of what fills it: from the shell inwards."""
    p = dense(line, step); return strip(skin.place(p, first), skin.place(p, deep), look(p) if callable(look) else ID[look], flip=not inside)
def sheet(skin, poly, deep, look, step=.08, flat=0):
    """The inner side of a door: follows the shell, deep behind it."""
    from scipy.spatial import Delaunay
    p = dense(poly, step); lo, hi = p.min(0), p.max(0); g = np.stack(np.meshgrid(np.arange(lo[0], hi[0], step), np.arange(lo[1], hi[1], step)), -1).reshape(-1, 2); q = np.asarray(poly, float); area = np.sum(q[:, 0] * np.roll(q[:, 1], -1) - np.roll(q[:, 0], -1) * q[:, 1]); q = q if area > 0 else q[::-1]; far = np.min([((b - a)[0] * (g[:, 1] - a[1]) - (b - a)[1] * (g[:, 0] - a[0])) / np.linalg.norm(b - a) for a, b in zip(q, np.roll(q, -1, 0))], 0); p = np.r_[p, g[far > step * .4]]; t = Delaunay(p).simplices; v = skin.place(p, deep)
    if flat: m = np.median(v[:, skin.axis]); v[:, skin.axis] += (m - v[:, skin.axis]) * flat
    t = v[t]; f, size = faces(t.reshape(-1, 3), np.arange(len(t) * 3).reshape(-1, 3)); t = t[size > 1e-7]; f = f[size > 1e-7]; wrong = f[:, skin.axis] * skin.side > 0; t[wrong] = t[wrong][:, ::-1]; f[wrong] *= -1; k = look(t.mean(1)) if callable(look) else np.full(len(t), ID[look]); return Heap(t, np.repeat(f[:, None], 3, 1), k)
def box(mid, half, look, round_=.0, turn=None):
    """A box, its corners cut by round_: soft enough for armrests and seats."""
    h = np.asarray(half, float); r = min(round_, h.min() * .95); pts = []; s = [(x, y, z) for x in (-1, 1) for y in (-1, 1) for z in (-1, 1)]
    from scipy.spatial import ConvexHull
    for q in s: q = np.array(q); pts += [q * h] if r <= 0 else [q * (h - r * np.array(a)) for a in ((0, 1, 1), (1, 0, 1), (1, 1, 0), (.3, .3, .3))]
    p = np.array(pts); t = p[ConvexHull(p).simplices]; f, _ = faces(t.reshape(-1, 3), np.arange(len(t) * 3).reshape(-1, 3)); wrong = (f * t.mean(1)).sum(1) < 0; t[wrong] = t[wrong][:, ::-1]; f[wrong] *= -1; n = np.repeat(f[:, None], 3, 1)
    if r > 0: m = t / np.maximum(np.abs(t).max(-1, keepdims=True), 1e-9); n = n * .5 + (t / h) * .5; n /= np.linalg.norm(n, axis=-1, keepdims=True)
    if turn is not None: t, n = t @ turn.T, n @ turn.T
    return Heap(t + np.asarray(mid, float), n, np.full(len(t), ID[look]))
def rod(a, b, r, look, n=10, r2=None, caps=True):
    a, b = np.asarray(a, float), np.asarray(b, float); d = (b - a) / np.linalg.norm(b - a); e = np.cross(d, [0, 1, 0] if abs(d[1]) < .9 else [1, 0, 0]); e /= np.linalg.norm(e); g = np.cross(d, e); w = np.arange(n) / n * 2 * np.pi; o = np.cos(w)[:, None] * e + np.sin(w)[:, None] * g; r2 = r if r2 is None else r2; h = strip(a + o * r, b + o * r2, ID[look]); m = np.stack([o, np.roll(o, -1, 0), o], 1); m2 = np.stack([o, np.roll(o, -1, 0), np.roll(o, -1, 0)], 1); h.n = np.r_[m, m2]
    if caps:
        for p, q, s in ((a, r, -1), (b, r2, 1)): t = np.stack([np.tile(p, (n, 1)), p + o * q, p + np.roll(o, -1, 0) * q], 1); h = h + Heap(t, np.tile(d * s, (n, 3, 1)), np.full(n, ID[look]))
    f, _ = faces(h.c.reshape(-1, 3), np.arange(len(h) * 3).reshape(-1, 3)); wrong = (f * h.n.mean(1)).sum(1) < 0; h.c[wrong] = h.c[wrong][:, ::-1]; h.n[wrong] = h.n[wrong][:, ::-1]; return h
def tilt(x=0, y=0, z=0):
    x, y, z = np.radians([x, y, z]); X = np.array([[1, 0, 0], [0, math.cos(x), -math.sin(x)], [0, math.sin(x), math.cos(x)]]); Y = np.array([[math.cos(y), 0, math.sin(y)], [0, 1, 0], [-math.sin(y), 0, math.cos(y)]]); Z = np.array([[math.cos(z), -math.sin(z), 0], [math.sin(z), math.cos(z), 0], [0, 0, 1]]); return Y @ X @ Z

# --- The two cars ---------------------------------------------------------------------------------------
def light_of(q): return q['tint'][:, :3].max(1)
def g65(q):
    m, t = q['mat'], q['tint']; z = q['v'][q['t']].mean(1)[:, 2]; y = q['v'][q['t']].mean(1)[:, 1]; wheel = lambda: np.abs(q['v'][q['t']].mean(1)[:, 0] + 10.5) > 2.6
    if m == 'Trunkrearlight1Mtl': return np.where(z < 24.6, 'rear', np.where((z > 41.9) & (y < 3.6), 'front', 'none'))
    if m == 'Trunkglass1Mtl': return np.where((z < 23.5) & (y < 3.3) | (z > 35.9) | (np.abs(q['v'][q['t']].mean(1)[:, 0] + 10.5) < 3) & (z > 30), 'none', 'glass')
    if m == 'Buttons1Mtl': l, a = light_of(q), t[:, 3]; inner = (z > 28) & (z < 36.2); return np.where(a < .45, 'none', np.where(l > .3, 'white' if False else 'silver', np.where(inner, 'trim', 'none')))
    if m == 'Wheel0031Mtl': return np.where((t[:, 3] > .5) & (light_of(q) > .5), 'silver', 'none')
    if m == 'Wheel0161Mtl': red = t[:, 0] > t[:, 1:3].max(1) + .15; return np.where(red, 'brake', np.where(light_of(q) > .3, 'disc', 'matt'))
    if m == 'Wheel0171Mtl': return np.where(light_of(q) > .5, 'silver', 'rim')
    if m == 'Engine1Mtl': return np.where(t[:, 3] < .4, 'none', np.where(light_of(q) > .45, 'alu', 'steel'))
    if m == 'Harmankardon1Mtl': return np.where((t[:, 3] > .5) & (light_of(q) > .3), 'silver', 'none')
    if m == 'Handle1Mtl': return np.where(z < 23.2, 'chrome', 'chrome')
    if m == 'Something2Mtl': return 'leather'
    return {'Doorpaint1Mtl': 'paint', 'Front1Mtl': 'front', 'Glass0031Mtl': 'turn', 'Glass1Mtl': 'rear', 'Windscreen1Mtl': 'glass', 'Carbon1Mtl': 'trim', 'Frontbumpergrille2Mtl': 'matt', 'Grille1Mtl': 'steel', 'Interior14Mtl': 'screen', 'Interior16Mtl': 'lining', 'Interior18Mtl': 'mirror', 'Interior1Mtl': 'cloth', 'Mirror1Mtl': 'mirror',
            'Rightturnsignal1Mtl': 'turn', 'Something15Mtl': 'steel', 'Something1Mtl': 'black', 'Something3Mtl': 'trim', 'Something8Mtl': 'black', 'Suspension1Mtl': 'steel', 'Underbody1Mtl': 'matt', 'Wheel0191Mtl': 'tyre'}.get(m)
def urus(q):
    m, n, w = q['mat'], q['name'], q['name'].startswith('<Wheel'); x = np.abs(q['v'][q['t']].mean(1)[:, 0]); y, z = q['v'][q['t']].mean(1)[:, 1], q['v'][q['t']].mean(1)[:, 2]
    if n.startswith(('Cube.004', 'Cube.005', '<Wheel.006', '<Wheel.004', '<Wheel.005', '<Wheel.003', 'Circle')): return None
    if w: return {'Material': np.where(x < .905 if z.mean() < 0 else x < .875, 'brake', 'silver'), 'Material.054': 'rim', 'Material.053': 'gloss', 'CRBN_JANTE.005': 'silver', 'Material.072': 'tyre', 'Material.071': 'tyre', 'plaquette_de_frein.015': 'disc', 'visse.015': 'steel'}.get(m)
    if n.startswith('glass.001'): return 'none'                                                      # panes over the lamps: the lamps themselves have to be seen
    if n.startswith('wheels3'): return 'silver'
    if m == 'material': return 'second' if n.startswith(('yellow.003', 'yellow.004', 'gloss_black_002', 'Cube.001', 'gloss_black_008')) else 'carbon'
    return {'Material': 'paint', 'Vitres': 'glass', 'Fond': 'matt', 'BreaksRedPaint': 'rear', 'Black_metal': 'gloss', 'GreyElements': 'matt', 'BlackPaint': 'gloss', 'BreakDiscs_1': 'gloss', 'BreakDiscs': 'rear', 'Material.006': 'front', 'Default_Material': 'turn', 'Material.004': 'gloss', 'Light_RED': 'rear', 'material_13': 'turn', 'Light': 'front',
            'Material.005': 'mirror', 'Material.008': 'rear', 'Material.001': 'alu'}.get(m)

def wheels_of(W, zs):
    """The wheels on the right, front and rear, round their hubs, the brakes apart. W: a heap of all wheels."""
    wheels, holds, hubs = [], [], []
    for z in zs:
        m = (np.abs(W.c.mean(1)[:, 2] - z) < .75) & (W.c.mean(1)[:, 0] > 0); w = W.of(m); ty = w.c[w.k == ID['tyre']].reshape(-1, 3); lo, hi = ty.min(0), ty.max(0); hub = (lo + hi) / 2; w.c = w.c - hub; still = w.k == ID['brake']; wheels.append(w.of(~still)); holds.append(w.of(still)); hubs.append(hub)
    return wheels, holds, hubs
def visible(h, block, least=1, rays=150):
    """What of h can be seen at all with block around it, turned so that its outer side looks outwards; and from how many sides."""
    if not len(h): return h, np.zeros(0)
    P, _, T, _ = (h + block).parts(); a, b = c.seen(P, T, None, rays); a, b = a[:len(h)], b[:len(h)]; flip = b > a; o = Heap(h.c.copy(), h.n.copy(), h.k); o.c[flip] = o.c[flip][:, ::-1]; o.n[flip] = o.n[flip][:, ::-1]; f, size = faces(o.c.reshape(-1, 3), np.arange(len(o) * 3).reshape(-1, 3)); wrong = (o.n * f[:, None]).sum(-1) < 0; o.n[wrong] *= -1; keep = (a + b >= least) & (size > 1e-10); return o.of(keep), (a + b)[keep]
class Car:
    def __init__(s, id_): s.id, s.info = id_, {}
def fewer(h, want, error=.01, weight=.35):
    if not len(h): return np.zeros((0, 3)), np.zeros((0, 3)), np.zeros(0, int)
    return c.lighter(*h.parts(), want, error, weight)

def finish(f, car, shell, inside, moving, wheels, holds, hubs, budget):
    """Writes everything. moving: name -> (heap, place of the hinge, its axis, degrees)."""
    id_ = car.id; radius = [float(np.linalg.norm(w.c[w.k == ID['tyre']][:, :, 1:], axis=2).max()) for w in wheels]
    for h, r in zip(hubs, radius): h[1] = r
    def standing(): return sum((Heap((w.c * [s, 1, s]) + h * [s, 1, 1], w.n * [s, 1, s], w.k) for w, h in zip(wheels, hubs) for s in (1, -1)), Heap())
    W = standing(); closed = sum((m[0] for m in moving.values()), shell); WP, _, WT, _ = (closed + W).parts(); lo, hi = closed.c.min((0, 1)), closed.c.max((0, 1)); body_only = closed.c[np.abs(closed.c.mean(1)[:, 1] - .7) < .35]
    print(f'{id_}: size {np.round(hi - lo, 3)}, wheels {[np.round(h, 3).tolist() for h in hubs]} radius {np.round(radius, 3)}', flush=True)
    car.info.update(half=[round(float(hi[0]), 3), round(float(hi[1]), 3), round(float(max(-lo[2], hi[2])), 3)], front=[round(float(v), 4) for v in hubs[0]], rear=[round(float(v), 4) for v in hubs[1]], radius=[round(r, 4) for r in radius])
    def out(name, h, want, error=.008, grow=.05, about=None, open_=None, sky=None):
        p, n, k = fewer(h, want, error); P, T = (WP, WT) if open_ is None else open_; A = c.shade(P, T, p, n) if sky is None else sky(p, n); c.write(f, f'{id_}/{name}', p if about is None else p - about, n, k, A, grow=grow)
    glass = shell.k == GLASS; out('body', shell.of(~glass), budget['body'], .006, .2); out('glass', shell.of(glass), 500)
    # The cabin with the doors away: as light falls in when somebody looks.
    roomP, _, roomT, _ = (shell.of(~glass) + inside['cabin']).parts(); soft = lambda p, n: np.clip(.42 + .85 * c.shade(roomP, roomT, p, n), 0, 1)
    if len(inside['cabin']): out('inside', inside['cabin'], budget['inside'], .02, .05, sky=soft)
    if 'steer' in inside: h, at, axis = inside['steer']; out('steer', h, 1300, .02, .02, about=at, sky=soft); car.info['steer'] = [np.round(at, 4).tolist(), np.round(axis, 4).tolist()]
    car.info['parts'] = {}
    for name, (h, at, axis, turn) in moving.items():
        g = h.k == GLASS; out(name, h.of(~g), budget.get(name, 1300), .014, .3, about=at, sky=lambda p, n: np.clip(.45 + .65 * c.shade(*[(h.parts())[i] for i in (0, 2)], p, n), 0, 1) * np.where(n[:, 1] < -.5, .85, 1)); car.info['parts'][name] = [np.round(at, 4).tolist(), axis, turn]
        if g.any(): out(name + 'glass', h.of(g), 120, .004, .3, about=at, sky=lambda p, n: np.ones(len(p)))
    dish = lambda P_, r: np.clip(.32 + .68 * np.clip(np.hypot(P_[:, 1], P_[:, 2]) / (r * .72), 0, 1), 0, 1) * np.where(P_[:, 0] < P_[:, 0].max() - .16, .55, 1); small = []
    for i, tag in enumerate('FR'):
        w, r = wheels[i].parts(), radius[i]; p, n, q = c.wheel(w, budget.get('wheel', 3000), .02, .35, 40, 5, 3); c.write(f, f'{id_}/wheel{tag}', p, n, q, dish(p, r)); print('   wheel', tag, flush=True)
        if len(holds[i]): p, n, q = fewer(holds[i], 260, .05); c.write(f, f'{id_}/hold{tag}', p, n, q, np.full(len(p), .7))
        small.append([c.wheel(w, 700, .1, .3, 18, 2, 2), c.disk(w, r, 12), c.disk(w, r, 8)])
    o, many = visible(closed, W, 6); plain = np.arange(len(c.NAMES)); plain[[ID[k] for k in ('carbon', 'matt', 'gloss', 'steel', 'engine', 'seat', 'trim', 'leather', 'cloth', 'lining')]] = ID['black']; plain[[ID[k] for k in ('alu', 'chrome', 'white', 'mirror')]] = ID['silver']; P2, N2, TN, KN = o.parts(); KN = plain[KN]; skin = c.shell(P2, N2, TN, KN, hubs, radius)
    for step, tag in enumerate(('near', 'mid', 'far')):
        p, n, q = c.far(skin, budget['lods'][step], (0, .06, .03)[step]) if step else c.lighter(P2, N2, TN, KN, budget['lods'][0], .03, .6); A = c.shade(WP, WT, p, n); kinds = np.zeros(len(p))
        for i in range(2):
            wp, wn, wq = small[i][step]; wa = dish(wp, radius[i])
            for side in (1, -1): q2 = wp if side > 0 else c.turned(wp); p = np.r_[p, q2 + hubs[i] * [side, 1, 1]]; n = np.r_[n, wn if side > 0 else c.turned(wn)]; q = np.r_[q, wq]; A = np.r_[A, wa]; kinds = np.r_[kinds, np.full(len(wp), 8 + 2 * i + (side > 0))]
        c.write(f, f'{id_}/{tag}', p, n, q, A, kinds, .1)
    return car.info

def pointed(h, s, mid): return Heap((h.c - mid) * s, h.n, h.k)
def doors_out(h, polys, side, least, whole=None):
    """The doors of one side: polys: outlines without dents that make one door; least: how far out a triangle has to lie. whole: pieces that go along as they are."""
    m = (h.c[:, :, 0] * side).min(1) > least; q, rest = h.of(m), h.of(~m); got = Heap()
    for p in polys: a, q = q.carved(p, 2, 1); got = got + a
    return got, rest + q
def make_g65(path):
    ps = glb(path, np.array([1, 1, -1.])); H = heap(ps, g65); s = 4.60 / 20.96; mid = np.array([-10.5, 0, (22.07 + 43.03) / 2]); H = pointed(H, s, mid); to = lambda p: [((z - mid[2]) * s, y * s) for z, y in p]; m = H.c.mean(1); zs = [(41.31 - 1.83 - mid[2]) * s, (24.98 + 1.83 - mid[2]) * s]
    # Wheels: everything round the hubs outside of the frame, but not the arches of the body.
    near = np.zeros(len(H), bool); low = np.zeros(len(H), bool)
    for z in zs:
        r = np.hypot(H.c[:, :, 2] - z, H.c[:, :, 1] - 1.83 * s).max(1); near |= (r < 1.86 * s) & (np.abs(m[:, 0]) > 2.75 * s)
    w = near & np.isin(H.k, [ID[k] for k in ('tyre', 'rim', 'silver', 'brake', 'disc', 'matt')]) & (H.k != ID['paint']); W = H.of(w); H = H.of(~w); wheels, holds, hubs = wheels_of(W, zs); print('wheels', len(W), [len(x) for x in wheels], [len(x) for x in holds])
    # The door cards and the mirrors go along with their doors as whole pieces.
    k = pieces(H, 4000); n = k.max() + 1; a = np.full((n, 3), 9.); b = -a
    for i in range(3): np.minimum.at(a, k, H.c[:, i]); np.maximum.at(b, k, H.c[:, i])
    x0, x1 = np.where(a[:, 0] > 0, a[:, 0], -b[:, 0]) / s, np.where(a[:, 0] > 0, b[:, 0], -a[:, 0]) / s; z0, z1, y0, y1 = a[:, 2] / s + mid[2], b[:, 2] / s + mid[2], a[:, 1] / s, b[:, 1] / s; moving = {}
    front = [[(32.10, 2.06), (36.38, 2.06), (36.45, 2.9), (36.45, 5.18), (35.06, 7.79), (32.10, 7.79)]]; rear = [[(29.49, 2.06), (31.80, 2.06), (31.89, 2.9), (31.89, 7.79), (28.38, 7.79), (28.20, 5.5), (28.20, 4.03), (28.70, 3.28)]]
    taken = np.zeros(len(H), int)                                                           # 1 to 4: which door a whole piece belongs to
    for i, (zl, zr) in enumerate(((31.95, 36.5), (31.95, 36.5), (27.9, 31.95), (27.9, 31.95))):
        sd = 1 if i % 2 else -1; card = (np.sign(a[:, 0] + b[:, 0]) == sd) & (x0 > 2.9) & (x1 > 3.05) & (x1 < 3.75) & (z0 > zl) & (z1 < zr) & (y0 > 2.0) & (y1 < 7.8); card |= (np.sign(a[:, 0] + b[:, 0]) == sd) & (x0 > 3.6) & (z0 > 35.1) & (z1 < 36.4) & (y0 > 4.8) & (i < 2); taken[card[k]] = i + 1
    whole = [H.of(taken == i + 1) for i in range(4)]; H = H.of(taken == 0)
    for i, name in enumerate(('door0', 'door1', 'door2', 'door3')):
        sd = 1 if i % 2 else -1; poly = [to(p) for p in (front if i < 2 else rear)]; shell_ = Skin(H.of(np.isin(H.k, [ID['paint'], GLASS]) & (np.abs(H.c.mean(1)[:, 0]) < 3.86 * s)), 0, sd); got, H = doors_out(H, poly, sd, 3.22 * s); got = got + whole[i]; line = poly[0]
        belt = lambda p: np.where(p[:, 1] > 5.3 * s, ID['trim'], ID['paint']); got = got + edge(shell_, grown(line, -.004), .075, belt, first=.004) + sheet(shell_, grown([p if p[1] < 5 * s else (p[0], 5.2 * s) for p in line][:4 if i < 2 else 9] + ([] if i > 1 else [(line[-1][0], 5.2 * s)]), -.012) if i < 2 else grown([(z, min(y, 5.2 * s)) for z, y in line if y < 5.4 * s] + [to([(28.2, 5.2)])[0]], -.012), .062, 'cloth', .1); H = H + edge(shell_, grown(line, .004), .085, belt, inside=False, first=.004)
        hinge = to([(36.45, 4)] if i < 2 else [(31.90, 4)])[0]; moving[name] = (got, np.array([sd * 3.66 * s, 4 * s, hinge[0]]), [0, 1, 0], -sd * (64 if i < 2 else 66))
    # Bonnet and tailgate are parts of their own in this model.
    k = pieces(H, 4000); n = k.max() + 1; a = np.full((n, 3), 99.); b = -a
    for i in range(3): q = H.c[:, i] / s + [0, 0, mid[2]]; np.minimum.at(a, k, q); np.maximum.at(b, k, q)
    lid = ((a[:, 2] > 36.7) & (b[:, 2] < 42.4) & (np.maximum(-a[:, 0], b[:, 0]) < 3.52) & (a[:, 1] > 4.40) & ((b[:, 1] - a[:, 1]) < .95))[k] & np.isin(H.k, [ID[x] for x in ('paint', 'trim', 'matt', 'silver')]) & ~((b[:, 2] > 41.2) & ((a[:, 0] > 2.3) | (b[:, 0] < -2.3)))[k] & (H.c.mean(1)[:, 1] / s > 4.45 + (42.2 - H.c.mean(1)[:, 2] / s - mid[2]) * .10)
    moving['bonnet'] = (H.of(lid), np.array([0, 5.30 * s, (36.85 - mid[2]) * s]), [1, 0, 0], -52)
    gate = ((b[:, 2] < 24.40) & (np.maximum(-a[:, 0], b[:, 0]) < 2.42) & (a[:, 1] > 2.62) & (b[:, 1] < 8.13) & ~((a[:, 0] > 2.35) | (b[:, 0] < -2.35)))[k] & (H.k != ID['rear']); moving['tail'] = (H.of(gate), np.array([-2.33 * s, 4 * s, (23.62 - mid[2]) * s]), [0, 1, 0], 98); H = H.of(~lid & ~gate)
    # The steering wheel: what lies round its hub.
    m = H.c / s + [0, 0, mid[2]]; hub = np.array([-1.69, 5.42, 34.28]); axis = np.array([0, .42, -.907]); axis /= np.linalg.norm(axis); d = m - hub; along = d @ axis; off = np.linalg.norm(d - along[..., None] * axis, axis=2); st = (off.max(1) < .93) & (np.abs(along).max(1) < .34); steer = H.of(st); H = H.of(~st); print('steer', len(steer), 'bonnet', lid.sum(), 'gate', gate.sum())
    return H, moving, wheels, holds, hubs, (steer, (hub - [0, 0, mid[2]]) * s, axis)
def spare(H, steer):
    """Seats, dashboard and engine of the G 65 as whole pieces, metres of that car: for cars that come without."""
    s = 4.60 / 20.96; z0 = (22.07 + 43.03) / 2; k = pieces(H, 4000); n = k.max() + 1; a = np.full((n, 3), 99.); b = -a
    for i in range(3): q = H.c[:, i] / s + [0, 0, z0]; np.minimum.at(a, k, q); np.maximum.at(b, k, q)
    w = np.maximum(-a[:, 0], b[:, 0]); is_ = lambda *l: np.isin(H.k, [ID[x] for x in l]); mid = (a + b) / 2
    cabin = ((w < 3.62) & (a[:, 1] > 2.3) & (b[:, 1] < 7.6) & (a[:, 2] > 27.3) & (b[:, 2] < 37.1) & ~((np.abs(mid[:, 0]) > 3.0) & (b[:, 0] - a[:, 0] < .8)))[k] & is_('leather', 'trim', 'screen', 'silver', 'black', 'cloth', 'steel') & ~((mid[:, 1] > 6.9) & (a[:, 2] > 32.6))[k] & ~((mid[:, 2] > 36.2) & (mid[:, 1] > 5.2))[k]
    engine = ((w < 3.1) & (a[:, 1] > 2.2) & (b[:, 1] < 5.1) & (a[:, 2] > 37.0) & (b[:, 2] < 42.3))[k] & is_('steel', 'alu', 'silver', 'trim'); return dict(cabin=H.of(cabin), engine=H.of(engine), steer=steer, s=s, z0=z0)
def moved(h, scale, shift): scale = np.asarray(scale, float); n = h.n / scale; return Heap(h.c * scale + shift, n / np.maximum(np.linalg.norm(n, axis=-1, keepdims=True), 1e-9), h.k)
def make_urus(path, kit):
    """kit: seats, dashboard and engine of the other car (make_g65), whose maker lets them be used again; this model comes without a cabin."""
    ps = glb(path, np.array([-1, 1, 1.])); W = heap([q for q in ps if q['name'].startswith('<Wheel.001') or q['name'].startswith('<Wheel.002')], urus); B = heap([q for q in ps if not q['name'].startswith('<')], urus); tz = (2.59 - 2.35) / 2; up = .744; mid = np.array([0, -up, tz])
    B, W = pointed(B, 1, mid), pointed(W, 1, mid); wheels, holds, hubs = wheels_of(W, (1.56 - tz, -1.36 - tz)); to = lambda p: [(z - tz, y + up) for z, y in p]; moving = {}; B.c[:, :, 1] += .045                                       # it stands a little higher here than on the show ground
    up += .045; H = B; m = lambda h: h.c.mean(1); outer = np.isin(H.k, [ID[x] for x in ('paint', 'glass', 'second', 'gloss')]) & (np.abs(m(H)[:, 0]) < 1.0)
    low1 = [(-.043, -.335), (1.005, -.335), (1.03, .0), (.99, .315), (.93, .336), (-.105, .362)]; low1a = [(-.043, -.335), (-.105, .362), (-.055, .0)]; win1 = [(.90, .338), (.34, .682), (-.16, .690), (-.118, .358)]; low2 = [(-1.168, -.335), (-.053, -.335), (-.063, .0), (-.115, .362), (-1.10, .412), (-1.182, .31)]; win2 = [(-1.02, .428), (-.895, .612), (-.74, .640), (-.17, .690), (-.128, .36)]
    mirror = (np.abs(m(H)[:, 0]) > .80) & (m(H)[:, 2] + tz > .56) & (m(H)[:, 2] + tz < .88) & (m(H)[:, 1] - up > .325) & (m(H)[:, 1] - up < .5); mirrors = H.of(mirror); H = H.of(~mirror); skins = [Skin(H.of((lambda q: np.isin(H.k, [ID[x] for x in ('paint', 'glass', 'gloss')]) & (np.abs(q[:, 0]) < .99))(m(H))), 0, sd) for sd in (-1, 1)]
    for i in range(4):
        sd = 1 if i % 2 else -1; sk = skins[i % 2]; lower, win = (low1, win1) if i < 2 else (low2, win2); got, H = doors_out(H, [to(lower)], sd, .74); g2, H = doors_out(H, [to(win)], sd, .52); got = got + g2
        if i < 2: got = got + mirrors.of(m(mirrors)[:, 0] * sd > 0)
        line = to(lower); card = sheet(sk, grown(line, -.012), .085, 'leather', .05 if i > 1 else .07, flat=.35)
        if i > 1: arch = [(-1.36 + .505 * math.cos(w), -.37 + .505 * math.sin(w)) for w in np.radians([14, 25, 36, 47, 58, 66])]; line = to([(-.87, -.335), *lower[1:5], (-1.182, .31), (-1.165, .115), *arch[::-1]]); card = card.of(np.hypot(card.c[:, :, 2] + tz + 1.36, card.c[:, :, 1] - up + .37).min(1) > .50)
        got = got + edge(sk, grown(line, -.003), .085, 'paint', first=.003) + card; H = H + edge(sk, grown(line, .003), .10, 'gloss', inside=False, first=.003)
        # The skin inside: armrest with its handle, a pocket below, the loudspeaker.
        z0, z1 = min(z for z, _ in line), max(z for z, _ in line); zc = (z0 + z1) / 2 + (.05 if i < 2 else .16); x = float(np.median(sk.place([(zc, up - .02)], .085)[:, 0])); at = lambda y, z, out_: (x - sd * out_, up + y, z)
        got = got + box(at(.10, zc, .035), (.045, .028, .27 if i < 2 else .20), 'trim', .02) + box(at(-.20, zc + .02, .02), (.03, .055, .25 if i < 2 else .17), 'cloth', .02) + rod(at(-.17, z1 - .16 if i < 2 else z0 + .42, .0), at(-.17, z1 - .16 if i < 2 else z0 + .42, .02), .075, 'black', 18) + box(at(.215, zc + .18, .02), (.012, .012, .05), 'chrome', .008) + box(at(.26, zc, .012), (.02, .03, (z1 - z0) * .40), 'carbon', .01)
        hinge = 1.0 - tz if i < 2 else -.08 - tz; moving[f'door{i}'] = (got, np.array([sd * .90, up, hinge]), [0, 1, 0], -sd * (62 if i < 2 else 60))
    # Its black inner shell goes where a cabin and an engine come.
    q = H.c.mean(1) + [0, -up, tz]; H = H.of(~((H.k == ID['matt']) & (np.abs(q[:, 0]) < .97) & ((q[:, 2] > -2.02) & (q[:, 2] < 1.02) & ~((np.hypot(q[:, 2] + 1.36, q[:, 1] + .37) < .66) & (np.abs(q[:, 0]) > .5)) | (q[:, 2] > 1.02) & (q[:, 2] < 2.22) & (q[:, 1] > -.12) & (np.abs(q[:, 0]) < .80))))
    k = pieces(H, 4000); n = k.max() + 1; a = np.full((n, 3), 99.); b = -a
    for i in range(3): np.minimum.at(a, k, H.c[:, i]); np.maximum.at(b, k, H.c[:, i])
    a[:, 1] -= up; b[:, 1] -= up; a[:, 2] += tz; b[:, 2] += tz; w = np.maximum(-a[:, 0], b[:, 0]); lid = ((H.k == ID['second']) & ((a[:, 2] > 1.06) & (b[:, 2] < 2.5) & (w > .7) & (a[:, 1] > .03))[k]); bonnet = H.of(lid); H = H.of(~lid); top = Skin(bonnet, 1, 1); under = bonnet.of(m(bonnet)[:, 1] > 0); under = Heap(under.c[:, ::-1] - [0, .03, 0], -under.n[:, ::-1], np.full(len(under), ID['matt'])); under.c[:, :, 0] *= .97; moving['bonnet'] = (bonnet + under, np.array([0, up + .345, 1.115 - tz]), [1, 0, 0], -50)
    gate = [(-.622, -.083), (.622, -.083), (.648, .20), (.648, .388), (.565, .628), (-.565, .628), (-.648, .388), (-.648, .20)]; g = [(x, y + up) for x, y in gate]; c_ = H.c + [0, -up, tz]; back = (c_[:, :, 2] < np.maximum(-1.30 - (.66 - c_[:, :, 1]) * 1.3, -1.92)).all(1); wing = (H.k == ID['second']) & (c_.mean(1)[:, 2] < -1.86) & (c_.mean(1)[:, 1] > .365) & (np.abs(c_.mean(1)[:, 0]) < .8); q, r = H.of(back & ~wing).carved(g, 0, 1); wing_ = H.of(wing); H = H.of(~back & ~wing) + r
    sk = Skin(q.of(np.isin(q.k, [ID[x] for x in ('paint', 'glass', 'gloss')])), 2, -1); line = [(x, y + up) for x, y in gate]; q = q + edge(sk, grown(line, -.004), .06, 'gloss', first=.004) + sheet(sk, [(x, y + up) for x, y in ((-.60, -.07), (.60, -.07), (.625, .37), (-.625, .37))], .06, 'trim', .08); H = H + edge(sk, grown(line, .004), .09, 'gloss', inside=False, first=.004); moving['tail'] = (q + wing_, np.array([0, up + .628, -1.40 - tz]), [1, 0, 0], 66)
    # Cabin: seats and dashboard of the other car, floor, sides, roof; and the engine bay.
    ky = .80; put = lambda h: moved(h, (1.02, ky, 1.0), np.array([0, .455 - 2.06 * kit['s'] * ky, -.05 - tz - (32.0 - kit['z0']) * kit['s']])); cabin = put(kit['cabin']); st, hub, axis = kit['steer']; at = hub * [1.02, ky, 1] + [0, .455 - 2.06 * kit['s'] * ky, -.05 - tz - (32.0 - kit['z0']) * kit['s']]; steer = Heap((st.c - hub) * .94 + at, st.n, st.k)
    roof = H.of(np.isin(H.k, [ID['second'], ID['paint']]) & (H.c.mean(1)[:, 1] - up > .60) & (np.abs(H.n.mean(1)[:, 1]) > .5) & (np.abs(H.c.mean(1)[:, 0]) < .62) & (H.c.mean(1)[:, 2] + tz > -1.45) & (H.c.mean(1)[:, 2] + tz < .52)); lining = Heap(roof.c[:, ::-1] - [0, .035, 0], np.where(roof.n[:, ::-1][..., 1:2] > 0, -1, 1) * roof.n[:, ::-1], np.full(len(roof), ID['lining']))
    slab = lambda x0, x1, y0, y1, z0, z1, look: box(((x0 + x1) / 2, up + (y0 + y1) / 2, (z0 + z1) / 2 - tz), (abs(x1 - x0) / 2, abs(y1 - y0) / 2, abs(z1 - z0) / 2), look)
    room = slab(-.86, .86, -.40, -.36, -1.0, 1.05, 'cloth') + slab(-.86, .86, -.36, .30, 1.03, 1.08, 'cloth') + slab(-.80, .80, -.10, -.06, -2.05, -1.0, 'cloth') + slab(-.80, .80, -.38, -.06, -1.02, -.98, 'cloth') + slab(-.24, .24, -.36, -.24, -1.0, .6, 'cloth') + slab(-.70, .70, .28, .30, -1.95, -1.22, 'cloth')
    for sd in (-1, 1): room = room + slab(sd * .84, sd * .87, -.10, .33, -2.05, -1.10, 'cloth') + slab(sd * .745, sd * .80, -.36, .38, -.13, -.03, 'trim') + slab(sd * .80, sd * .93, -.40, -.345, -.98, 1.03, 'trim')
    bay = moved(kit['engine'], (.95, .80, .95), np.array([0, up - .30 - 2.6 * kit['s'] * .80, 1.10 - tz - (37.1 - kit['z0']) * kit['s'] * .95])); bay = bay + slab(-.74, .74, -.34, -.32, 1.05, 2.30, 'matt') + slab(-.80, -.72, -.34, .04, 1.05, 2.2, 'matt') + slab(.72, .80, -.34, .04, 1.05, 2.2, 'matt') + slab(-.72, .72, -.34, .02, 2.26, 2.30, 'matt')
    return H + bay, moving, wheels, holds, hubs, cabin + lining + room, (steer, at, axis)
COL = {'paint': (.45, .05, .04), 'second': (.05, .05, .06), 'glass': (.06, .08, .10), 'front': (.9, .9, .8), 'rear': (.7, .02, .02), 'turn': (.8, .35, .03), 'leather': (.16, .12, .10), 'lining': (.3, .3, .28)}
def show(h, seeglass=True): return np.array([COL.get(k, tuple(np.maximum(np.array(c.L[k][:3]), .02))) for k in c.NAMES])[h.k]
def posed(moving, share):
    o = Heap()
    for h, at, axis, turn in moving.values():
        a = math.radians(turn * share); u = np.array(axis, float); K = np.array([[0, -u[2], u[1]], [u[2], 0, -u[0]], [-u[1], u[0], 0]]); R = np.eye(3) + math.sin(a) * K + (1 - math.cos(a)) * K @ K; o = o + Heap((h.c - at) @ R.T + at, h.n @ R.T, h.k)
    return o

def split_cabin(H, moving, W, zone):
    """What can only be seen from inside or through an open door, apart from the shell. zone: z from, to; height from; half width."""
    closed = sum((m[0] for m in moving.values()), Heap()); P, _, T, _ = (H + closed + W).parts(); a, b = c.seen(P, T, None); many = (a + b)[:len(H)]; q = H.c.mean(1); room = (q[:, 2] > zone[0]) & (q[:, 2] < zone[1]) & (q[:, 1] > zone[2]) & (np.abs(q[:, 0]) < zone[3]); inner = np.isin(H.k, [ID[x] for x in ('leather', 'cloth', 'lining', 'screen')]); ins = room & ((many < 2) | inner) & (H.k != GLASS); return H.of(~ins), H.of(ins)
def one(job):
    name, paths = job; k = c.Kept(); G = make_g65(paths[1])
    if name == 'g65': H, moving, wheels, holds, hubs, steer = G
    else: H, moving, wheels, holds, hubs, cabin, steer = make_urus(paths[0], spare(G[0], G[5]))
    hubs = [np.array(h) for h in hubs]; W = sum((Heap(w.c * [s, 1, s] + h * [s, 1, 1], w.n * [s, 1, s], w.k) for w, h in zip(wheels, hubs) for s in (1, -1)), Heap())
    if name == 'g65': H, cabin = split_cabin(H, moving, W, (-1.95, 1.02, .42, .80)); print('cabin', len(cabin), 'shell', len(H))
    st, hub, axis = steer; cabin, _ = visible(cabin, st); st, _ = visible(st, Heap()); moving = {n: (visible(m[0], Heap())[0], *m[1:]) for n, m in moving.items()}
    # Of the shell all that shows from outside with everything open.
    opened = posed(moving, 1); H, _ = visible(H, Heap(cabin.c, cabin.n, cabin.k) + opened + W); car = Car(name); info = finish(k, car, H, dict(cabin=cabin, steer=(st, hub, axis)), moving, wheels, holds, hubs, BUDGET[name]); return k, name, info
BUDGET = {'g65': dict(body=17000, inside=9000, tail=2000, bonnet=900, door0=1900, door1=1900, door2=1500, door3=1500, wheel=3000, lods=(17000, 3000, 850)), 'urus': dict(body=17000, inside=8000, tail=2200, bonnet=1300, door0=1600, door1=1600, door2=1500, door3=1500, wheel=3600, lods=(17000, 3000, 850))}
if __name__ == '__main__':
    from concurrent.futures import ProcessPoolExecutor
    f = apx.File(); info = {}; names = sys.argv[4:] or ['urus', 'g65']
    with ProcessPoolExecutor(2) as pool:
        for kept, n, i in pool.map(one, [(n, sys.argv[1:3]) for n in names]):
            info[n] = i
            for m in kept: f.mesh(*m)
    print(round(f.save(sys.argv[3]) / 1e6, 2), 'MB'); print(json.dumps(info))
