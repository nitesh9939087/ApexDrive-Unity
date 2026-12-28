"""Cars that wear a picture: their real paint, logos and tyres, baked onto light shapes.
python3 painted.py MODELS OUT(Assets/ApexDrive) [-v]      needs what cars.py needs, and xatlas embreex trimesh

MODELS/w17 holds the model as plain glTF. Writes World/W17.apx (the same parts as in cars.py, and also
  helm         the steering wheel with the driver's hands, around its hub, its axis along z
  driver       his helmet, which he does not see himself) and Textures/w17_skin.jpg (own car), w17_others.jpg (near, mid, far).
Where the share of the paint is 1, the colour comes from the picture (keyword APEX_SKIN in Racer.shader)."""
import json, math, os, sys
import numpy as np
from numba import njit
from PIL import Image
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components
from scipy.spatial import cKDTree
import meshoptimizer as mo, xatlas
from trimesh import Trimesh
from trimesh.ray.ray_pyembree import RayMeshIntersector
import apx, cars
from cars import ID, accessor, matrix

# Looks with the colour of the picture: root of nothing, roughness, metal, lacquer, share of the picture, kind.
for name, row in dict(skin=(1, 1, 1, .30, 0, 1, 1, 0), weave=(1, 1, 1, .40, 0, .45, 1, 0), dull=(1, 1, 1, .72, 0, .1, 1, 0), rubber=(1, 1, 1, .84, 0, 0, 1, 0), rimmed=(1, 1, 1, .42, .25, .3, 1, 0), cloth=(1, 1, 1, .9, 0, 0, 1, 0)).items():
    cars.NAMES.append(name); cars.TABLE = np.vstack([cars.TABLE, row]); ID[name] = len(cars.NAMES) - 1

LOOKS = [('mercedes_paint', 'skin'), ('mercedes_decals', 'decal'), ('mercedes_number', 'decal'), ('sw_decals', 'decal'), ('mercedes_mirror', 'chrome'), ('mercedes_colordriver', 'skin'), ('mercedes_carbon', 'weave'), ('mercedes_detail', 'weave'), ('generics.', 'dull'), ('mercedes_wheel_hub', 'rimmed'), ('tread', 'tyre'), ('sidewall', 'tyre'), ('discs', 'disc'), ('rear_light', 'weave'), ('gp21', 'cloth'), ('chrome', 'dull')]
HELM = ('mercedes_sw', 'sw_carbon', 'sw_decals', 'generics_lcd', 'indicator', 'rev_lights', 'kers', 'whitelight', 'CLEARLED')
def look(m):
    for k, v in LOOKS:
        if m.startswith(k): return v
    return 'dull'

# --- The model with its pictures ---------------------------------------------------------------------------
class Source:
    """All triangles that carry colour, for rays: v, t, u, picture of each triangle, which of them are see-through."""
    def __init__(self, parts):
        self.pics = {}; P, T, U, W, D, N, m = [], [], [], [], [], [], 0
        for q in parts:
            i = self.pic(q); P.append(q['v']); N.append(q['n']); T.append(q['t'] + m); U.append(q['u'] if q['u'] is not None else np.zeros((len(q['v']), 2))); W.append(np.full(len(q['t']), i)); D.append(np.full(len(q['t']), look(q['mat']) == 'decal')); m += len(q['v'])
        self.P, self.T, self.U, self.W, self.D = np.concatenate(P), np.concatenate(T), np.concatenate(U), np.concatenate(W), np.concatenate(D); self.images = [self.pics[k] for k in self.pics]; N = np.concatenate(N)
        self.fn, big = cars.faces(self.P, self.T); self.rays = RayMeshIntersector(Trimesh(self.P, self.T, process=False)); some, who = cars.sampled(self.P, self.T[~self.D], .006); self.near = cKDTree(some); self.near_of = np.where(~self.D)[0][who]; self.solid = np.where(~self.D)[0]; self.front = np.sign((big * (self.fn * N[self.T[:, 0]]).sum(1))[self.D].sum()) if self.D.any() else 1.; self.firm = RayMeshIntersector(Trimesh(self.P, self.T[self.solid], process=False))
    def pic(self, q):
        # Fibres of the carbon are finer than the pictures here: they become their mean colour.
        key = (q.get('pic'), q.get('plain'))
        if key not in self.pics:
            if q.get('plain') is not None: im = np.array(q['plain'] + (1,), np.float32)[None, None]
            else:
                im = np.asarray(Image.open(q['pic']).convert('RGBA'), np.float32) / 255
                if 'carbon' in q['mat']: im = np.r_[(im[..., :3] ** 2.2).mean((0, 1)) ** (1 / 2.2), 1].astype(np.float32)[None, None]
            self.pics[key] = im
        return list(self.pics).index(key)
    def colour(self, tri, bary):
        out = np.zeros((len(tri), 4), np.float32); uv = (self.U[self.T[tri]] * bary[..., None]).sum(1) % 1
        for i in np.unique(self.W[tri]): im = self.images[i]; h, w = im.shape[:2]; k = self.W[tri] == i; out[k] = im[np.minimum((uv[k, 1] * h).astype(int), h - 1), np.minimum((uv[k, 0] * w).astype(int), w - 1)]
        out[~self.D[tri], 3] = 1; return out
    def bary(self, tri, p):
        a, b, c = (self.P[self.T[tri, i]] for i in range(3)); e, f, g = b - a, c - a, p - a; d00, d01, d11, d20, d21 = (e * e).sum(1), (e * f).sum(1), (f * f).sum(1), (g * e).sum(1), (g * f).sum(1); den = np.maximum(d00 * d11 - d01 * d01, 1e-18); v = np.clip((d11 * d20 - d01 * d21) / den, 0, 1); w = np.clip((d00 * d21 - d01 * d20) / den, 0, 1); return np.stack([np.clip(1 - v - w, 0, 1), v, w], 1)
    def true(self, p, n, wide):
        """The light shape cuts corners. This finds the place on the full model that p stands for: the nearest one along n, up to `wide` away."""
        best = np.full(len(p), np.inf); o = p + n * wide; go = np.arange(len(p)); at = np.full(len(p), wide)
        for _ in range(9):
            hit = self.firm.intersects_first(o[go], -n[go]); ok = hit >= 0; go, hit = go[ok], self.solid[hit[ok]]
            if not len(go): break
            f = self.fn[hit]; s = (n[go] * f).sum(1); s = np.where(np.abs(s) < 1e-6, 1e-6, s); far = np.maximum(((o[go] - self.P[self.T[hit, 0]]) * f).sum(1) / s, 0); at[go] -= far; better = (np.abs(s) > .5) & (np.abs(at[go]) < np.abs(best[go])); best[go[better]] = at[go[better]]; at[go] -= 2e-5; o[go] = p[go] + n[go] * at[go][:, None]; go = go[at[go] > -wide]
            if not len(go): break
        return np.where(np.isfinite(best) & (np.abs(best) < wide), best, 0)
    def at(self, p, n, reach, wide=.05):
        """The colour that one sees at p when looking against n: logos first, which float up to `reach` above it, then what they stand on."""
        p = p + n * self.true(p, n, wide)[:, None]; col, left = np.zeros((len(p), 3), np.float32), np.ones(len(p), np.float32); o, d = p + n * reach, -n; stands = reach - .004; go = np.arange(len(p)); deep = np.zeros(len(p))
        for _ in range(12):
            if not len(go): break
            hit = self.rays.intersects_first(o[go], d[go]); ok = hit >= 0; go, hit = go[ok], hit[ok]
            if not len(go): break
            a = self.P[self.T[hit, 0]]; far = ((a - o[go]) * self.fn[hit]).sum(1) / np.where(np.abs(s := (d[go] * self.fn[hit]).sum(1)) < 1e-6, 1e-6, s); q = o[go] + d[go] * far[:, None]; deep[go] += np.maximum(far, 0); ok = deep[go] < reach * 2.2; go, hit, q = go[ok], hit[ok], q[ok]
            c = self.colour(hit, self.bary(hit, q)); lean = (self.fn[hit] * n[go]).sum(1) * np.where(self.D[hit], self.front, 1); flat = np.where(self.D[hit], lean, np.abs(lean)) > .35; other = ~self.D[hit] & (deep[go] < stands); col[go[other]] = 0; left[go[other]] = 1; flat &= ~other; part = c[:, 3] * left[go] * flat; col[go] += c[:, :3] * part[:, None]; left[go] -= part; o[go] = q + d[go] * 2e-5; go = go[left[go] > .02]
        none = left > .02
        if none.any(): _, i = self.near.query(p[none]); t = self.near_of[i]; c = self.colour(t, self.bary(t, p[none])); col[none] += c[:, :3] * left[none][:, None]
        return col

# --- One picture for many shapes ----------------------------------------------------------------------------
@njit(cache=True)
def drawn(uv, S, who, bary):
    for i in range(len(uv)):
        a, b, c = uv[i, 0] * S, uv[i, 1] * S, uv[i, 2] * S; d = (b[0] - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (b[1] - a[1])
        if abs(d) < 1e-9: continue
        for y in range(max(0, int(min(a[1], b[1], c[1])) - 1), min(S - 1, int(max(a[1], b[1], c[1])) + 1) + 1):
            for x in range(max(0, int(min(a[0], b[0], c[0])) - 1), min(S - 1, int(max(a[0], b[0], c[0])) + 1) + 1):
                q, r = x + .5, y + .5; u = ((q - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (r - a[1])) / d; v = ((b[0] - a[0]) * (r - a[1]) - (q - a[0]) * (b[1] - a[1])) / d
                if u < -.02 or v < -.02 or u + v > 1.02: continue
                who[y, x] = i; bary[y, x, 0] = 1 - u - v; bary[y, x, 1] = u; bary[y, x, 2] = v

def unwrapped(shapes, size, pad):
    """shapes: [(corners, share of the sharpness for each triangle)]. Gives the places in the picture for each corner; all in one square picture."""
    groups = []
    for s, (c, w) in enumerate(shapes):
        for x in np.unique(w[w > 0]):
            of = np.where(w == x)[0]; p = c.reshape(-1, 3, 3)[of].reshape(-1, 3); _, one, inv = np.unique(np.round(p * 20000).astype(np.int64), axis=0, return_index=True, return_inverse=True); groups.append((s, of, (p[one] * x).astype(np.float32), inv.ravel().reshape(-1, 3).astype(np.uint32)))
    lo, hi, best = 0, None, None; texels = size * .16
    for _ in range(12):
        a = xatlas.Atlas()
        for _, _, p, t in groups: a.add_mesh(p, t)
        co = xatlas.ChartOptions(); co.max_iterations = 2; co.normal_seam_weight = 1.; po = xatlas.PackOptions(); po.resolution = size; po.padding = pad; po.texels_per_unit = texels; po.bilinear = True; po.create_image = False; a.generate(co, po)
        if a.atlas_count == 1 and max(a.width, a.height) <= size: lo = texels; best = [a[i] for i in range(len(groups))], a.width, a.height, texels
        else: hi = texels
        texels = lo * 1.35 if hi is None else (lo + hi) / 2 if lo else texels * .7
        if hi and lo and hi / lo < 1.03: break
    got, w, h, texels = best; print(f'  picture {size}: {texels:.0f} points for a metre, used {w} x {h}', flush=True); uv = [np.zeros((len(c), 2)) for c, _ in shapes]
    for (s, of, p, t), (vm, idx, u) in zip(groups, got): at = u[idx.ravel()] * [w / size, h / size]; k = (of[:, None] * 3 + np.arange(3)).ravel(); uv[s][k] = at
    return uv

def baked(shapes, uvs, sources, size, reach, wide=.05):
    """shapes: [(corners, directions, picture share)]."""
    S = size * 2; out = np.zeros((S, S, 3), np.float32); have = np.zeros((S, S), bool)
    for (c, n, w), uv, (src, move) in zip(shapes, uvs, sources):
        of = np.where(w > 0)[0]; who = np.full((S, S), -1, np.int64); b = np.zeros((S, S, 3)); drawn(uv.reshape(-1, 3, 2)[of], S, who, b); y, x = np.where(who >= 0); t = of[who[y, x]]; k = b[y, x][..., None]; p = (c.reshape(-1, 3, 3)[t] * k).sum(1) + move; f = np.cross(c.reshape(-1, 3, 3)[t][:, 1] - c.reshape(-1, 3, 3)[t][:, 0], c.reshape(-1, 3, 3)[t][:, 2] - c.reshape(-1, 3, 3)[t][:, 0]); f /= -np.maximum(np.linalg.norm(f, axis=1, keepdims=True), 1e-12)
        out[y, x] = src.at(p, f, reach, wide); have[y, x] = True
    from scipy import ndimage
    i = ndimage.distance_transform_edt(~have, return_distances=False, return_indices=True); out = out[i[0], i[1]]; return out.reshape(size, 2, size, 2, 3).mean((1, 3))

def write(f, name, P, N, K, A, uv, kind=None, grow=.03):
    """As in cars.py, with places in the picture."""
    C = cars.TABLE[K]; own = C[:, 7] if kind is None else np.where(kind > 0, kind, C[:, 7]); col = np.c_[np.sqrt(C[:, :3]), C[:, 3]]; lk = np.c_[C[:, 4], C[:, 5], C[:, 6], own / 16]; uv = np.c_[uv[:, 0], 1 - uv[:, 1]]
    row = np.concatenate([np.round(P * 8192), np.round(N * 63), np.round(A * 63)[:, None], np.round(col * 255), np.round(lk * 255), np.round(uv * 16384)], 1); _, one, inv = np.unique(row, axis=0, return_index=True, return_inverse=True); t = inv.reshape(-1, 3); t = t[(t[:, 0] != t[:, 1]) & (t[:, 1] != t[:, 2]) & (t[:, 0] != t[:, 2])]
    idx = np.zeros(t.size, np.uint32); mo.optimize_vertex_cache(idx, t.astype(np.uint32).ravel(), vertex_count=len(one)); f.mesh(name, [('Position', 'f4', P[one]), ('Normal', 's1', np.c_[N, A][one]), ('Color', 'u1', col[one]), ('TexCoord0', 'u1', lk[one]), ('TexCoord1', 'u2', uv[one])], idx.reshape(-1, 3)[:, ::-1], grow); print(f'  {name:18s} {len(t):6d} triangles {len(one):6d} points', flush=True)

def sheets(P, T, K, cell):
    """Thin plates of carbon become two sheets: rims narrower than a cell vanish, and nothing is joined that does not go on smoothly. Only then can they lose triangles."""
    key = np.c_[np.round(P[T.ravel()] / cell).astype(np.int64), np.repeat(K, 3)]; _, one, inv = np.unique(key, axis=0, return_index=True, return_inverse=True); p = P[T.ravel()[one]]; q = inv.reshape(-1, 3); k = (q[:, 0] != q[:, 1]) & (q[:, 1] != q[:, 2]) & (q[:, 0] != q[:, 2]); q, K = q[k], K[k]
    r = np.argmin(q, 1); q = np.stack([q[np.arange(len(q)), (r + i) % 3] for i in range(3)], 1); q, k = np.unique(q, axis=0, return_index=True); K = K[k]; fn, _ = cars.faces(p, q); e = np.r_[q[:, [0, 1]], q[:, [1, 2]], q[:, [2, 0]]]; who = np.tile(np.arange(len(q)), 3); back = e[:, 0] > e[:, 1]; e = np.sort(e, 1); sides = {}; A, B = [], []
    for i, c in enumerate((e[:, 0] * len(p) + e[:, 1]).tolist()): sides.setdefault(c, ([], []))[int(back[i])].append(i)
    for up, down in sides.values():
        for d, i, j in sorted(((fn[who[i]] @ fn[who[j]], i, j) for i in up for j in down), reverse=True):
            if d > -.3 and i in up and j in down: A.append(i); B.append(j); up.remove(i); down.remove(j)
    corner = lambda i, v: who[i] * 3 + np.argmax(q[who[i]] == v[:, None], 1); A, B = np.array(A), np.array(B); a, b = (np.concatenate([corner(x, e[A][:, s]) for s in (0, 1)]) for x in (A, B)); m = len(q) * 3; _, lab = connected_components(coo_matrix((np.ones(len(a)), (a, b)), shape=(m, m)), directed=False); u, one = np.unique(lab, return_index=True); return p[q.ravel()[one]], np.searchsorted(u, lab).reshape(-1, 3), K

def halves(P, N, T, K, want, error, weight, cell=.004):
    """Painted panels keep their curves, the many small pieces of carbon behind them lose more."""
    out = []; paint = K == ID['skin']
    for which, w, e, c in zip((paint, ~paint), want, error, (.0004, cell)):
        p, t, k = sheets(P, T[which], K[which], c); n = cars.even(p, t, *cars.faces(p, t)); of = np.zeros(len(p), int); of[t.ravel()] = np.repeat(k, 3); apart = p + n * 1e-4 * (1 + np.random.default_rng(1).random((len(p), 1)))
        if len(t) > w: t = cars.simplify(t, apart, n, [weight] * 3, w, e, 0)
        fn, size = cars.faces(p, t); t, fn = t[size > 1e-9], fn[size > 1e-9]; q = p[t].reshape(-1, 3); out.append((q, cars.directions(P, N, T[which], q, np.repeat(fn, 3, 0), .0003), of[t].ravel()))
    return [np.concatenate(v) for v in zip(*out)]

# --- The driver ------------------------------------------------------------------------------------------------
def smooth(rods, cell=.011, soft=.022):
    """One skin around rods (from, to, radius at both ends)."""
    from skimage.measure import marching_cubes
    lo = np.min([np.minimum(a, b) - max(r, s) for a, b, r, s in rods], 0) - .05; hi = np.max([np.maximum(a, b) + max(r, s) for a, b, r, s in rods], 0) + .05; n = np.ceil((hi - lo) / cell).astype(int); g = np.stack(np.meshgrid(*[np.arange(k) for k in n], indexing='ij'), -1) * cell + lo; total = 0
    for a, b, r, s in rods: a, b = np.array(a), np.array(b); h = np.clip(((g - a) @ (b - a)) / ((b - a) @ (b - a)), 0, 1); total = total + np.exp(-(np.linalg.norm(g - a - h[..., None] * (b - a), axis=-1) - (r + (s - r) * h)) / soft)
    v, t, _, _ = marching_cubes(-soft * np.log(np.maximum(total, 1e-30)), 0); v = v * cell + lo; t = t.astype(np.int64); m = cars.even(v, t, *cars.faces(v, t))
    if (m * (v - v.mean(0))).sum() < 0: t = t[:, ::-1]; m = -m
    return dict(name='driver', mat='cloth', v=v, n=m, t=t, u=None, c=None, pic=None)

def loaded(path):
    """A file of apx.py: places, directions, first picture places, sheet, moving part, triangles."""
    b = open(path, 'rb').read(); n = int.from_bytes(b[4:8], 'little'); h = json.loads(b[8:8 + n]); m = next(m for m in h['meshes'] if m['name'] == 'body'); v = np.frombuffer(b, np.uint8, m['vertices'] * m['stride'], 8 + n + m['at']).reshape(-1, m['stride'])
    t = np.frombuffer(b, np.uint32 if m['wide'] else np.uint16, m['indices'], 8 + n + m['indexAt']).astype(np.int64).reshape(-1, 3); return v[:, :12].copy().view(np.float32).astype(float), v[:, 12:15].copy().view(np.int8) / 127., v[:, 16:24].copy().view(np.float32).astype(float), np.round(v[:, 24:26] / 255. * 8).astype(int), t
def of(body, sheet, part, move, pic, mat, plain=None):
    p, n, u, s, t = body; t = t[(s[t] == [sheet, part]).all((1, 2))]; k, inv = np.unique(t, return_inverse=True); return dict(name=mat, mat=mat, v=p[k] + move, n=n[k], t=inv.reshape(-1, 3), u=np.c_[u[k, 0], 1 - u[k, 1]], c=None, pic=pic, plain=plain)

# --- The car -----------------------------------------------------------------------------------------------------
HUB = np.array([0, .553, .602]); OLD = np.array([0, .595, .43])          # hubs of its steering wheel and of that of the Formula car, whose driver sits here too
def make(f, src, home):
    parts = cars.read(f'{src}/w17/w17.gltf'); fine = loaded(home + '/World/CarFine.apx'); picture = home + '/Textures/car_skin_1.jpg'
    helmet = of(fine, 0, 4, np.array([0, .038, .060]), picture, 'helmet'); hands = of(fine, 0, 5, HUB - OLD, None, 'glove', (.10, .11, .12))
    suit = smooth([((-.13, .60, .02), (.13, .60, .02), .062, .062), ((0, .58, .03), (0, .36, .10), .13, .13), ((-.17, .585, .03), (-.225, .50, .25), .052, .046), ((.17, .585, .03), (.225, .50, .25), .052, .046), ((-.225, .50, .25), (-.16, .535, .47), .044, .036), ((.225, .50, .25), (.16, .535, .47), .044, .036), ((0, .63, .02), (0, .70, .03), .055, .055)]); suit['plain'] = (.13, .14, .15)
    wheels = lambda q: q['mat'].startswith(('mercedes_wheel_hub', 'tread', 'sidewall', 'discs')); helm = [q for q in parts if q['mat'].startswith(HELM)]; round_ = [q for q in parts if wheels(q)]; body = [q for q in parts if not wheels(q) and not q['mat'].startswith(HELM)] + [suit]
    for q in body:       # the steering column comes through the display in the file
        v = q['v']; k = (np.abs(v[:, 0]) < .013) & (np.abs(v[:, 1] - .59) < .014) & (v[:, 2] > .53) & (v[:, 2] < .60)
        if q['mat'].startswith('generics.'): v[k, 2] = .60
    named = lambda q: 'dull' if q['mat'] in ('helmet', 'glove') and q['mat'] == 'glove' else 'skin' if q['mat'] == 'helmet' else look(q['mat']); drawn_ = lambda qs: cars.gather(qs, lambda q: None if named(q) == 'decal' else named(q))
    # Wheels: the right one of each axle, around its hub.
    hubs, turning, own = [], [], []
    for z in (1, -1):
        mine = [dict(q, t=q['t'][((q['v'][q['t']].mean(1)[:, [0, 2]] * [1, z]) > 0).all(1)]) for q in round_]; mine = [q for q in mine if len(q['t'])]; g = cars.gather(mine, lambda q: look(q['mat'])); ty = np.unique(g[2][g[3] == ID['tyre']]); lo, hi = g[0][ty].min(0), g[0][ty].max(0); hub = (lo + hi) / 2; hubs.append(hub); turning.append((g[0] - hub, *g[1:])); own.append(Source([dict(q, v=q['v'] - hub) for q in mine]))
    P, N, T, K = drawn_(body); radius = [float((w[0][np.unique(w[2][w[3] == ID['tyre']])][:, 1:] ** 2).sum(1).max() ** .5) for w in turning]; mid = np.array([0, min(h[1] - r for h, r in zip(hubs, radius)), (P[:, 2].min() + P[:, 2].max()) / 2])
    P = P - mid; hubs = [h - mid for h in hubs]; everything = Source([dict(q, v=q['v'] - mid) for q in body]); inside = Source([dict(q, v=q['v'] - HUB) for q in helm + [hands]]); head = Source([dict(helmet, v=helmet['v'] - mid)])
    for h, r in zip(hubs, radius): h[1] = r
    # The lamps at its tail glow: the oval one and the two at the ends of the wing.
    c = P[T]; lamp = (c[:, :, 2].max(1) < -2.45 - mid[2]) & ((np.abs(c[:, :, 0]).max(1) < .05) & (c[:, :, 1].min(1) > .30 - mid[1]) & (c[:, :, 1].max(1) < .43 - mid[1]) | (np.abs(np.abs(c[:, :, 0]) - .5685).max(1) < .008) & (c[:, :, 1].min(1) > .75 - mid[1])); K[lamp & (K == ID['weave'])] = ID['rear']; print('lamp', lamp.sum())
    allP, allT, m = [P], [T], len(P)
    for w, h in zip(turning, hubs):
        for side in (1, -1): q = w[0] if side > 0 else cars.turned(w[0]); allP.append(q + h * [side, 1, 1]); allT.append(w[2] + m); m += len(q)
    WP, WT = np.concatenate(allP), np.concatenate(allT).astype(np.int64); a, b = cars.seen(WP, WT, None); a, b = a[:len(T)], b[:len(T)]; flip = b > a; many = a + b; keep = many > 1; T = np.where(flip[:, None], T[:, ::-1] + len(P), T); P2, N2 = np.r_[P, P], np.r_[N, -N]; T, K, many = T[keep], K[keep], many[keep]
    _, N2, loose = cars.rounded(P2, T, 38); P2, T = P2[T].reshape(-1, 3), loose; lo, hi = P2.min(0), P2.max(0); print(f'w17: {len(keep)} triangles, seen {len(T)}; size {np.round(hi - lo, 3)}, wheels at {[np.round(h, 3).tolist() for h in hubs]}, radius {np.round(radius, 3)}', flush=True)
    info = dict(half=[round(float(max(-lo[0], hi[0], *(h[0] + w[0][:, 0].max() for h, w in zip(hubs, turning)))), 3), round(float(hi[1]), 3), round(float(max(-lo[2], hi[2])), 3)], front=[round(float(v), 4) for v in hubs[0]], rear=[round(float(v), 4) for v in hubs[1]], radius=[round(r, 4) for r in radius], helm=np.round(HUB - mid, 4).tolist())
    # Logos and paint are sharper than bare carbon.
    logos = np.concatenate([cars.sampled(q['v'] - mid, q['t'], .012)[0] for q in parts if look(q['mat']) == 'decal' and not q['mat'].startswith('sw_')]); logos = cKDTree(logos)
    def sharp(c, k):
        k = k[::3]; m = c.reshape(-1, 3, 3); w = np.where(np.isin(k, [ID['skin'], ID['cloth']]), 1., .4); size = np.linalg.norm(m[:, 1] - m[:, 0], axis=1); hit = np.min([logos.query(sum(m[:, j] * a[j] for j in range(3)))[0] for a in ((1 / 3, 1 / 3, 1 / 3), (.7, .15, .15), (.15, .7, .15), (.15, .15, .7))], 0) < .014; return np.where(cars.TABLE[k][:, 6] < .5, 0, np.where(hit, 1., w))
    even = lambda c, k, x: np.where(cars.TABLE[k[::3]][:, 6] < .5, 0, x)
    def worn(g): p, n, k = g; k = np.where(k == ID['tyre'], ID['rubber'], k); return p, n, k
    dish = lambda P_, r: np.clip(.32 + .68 * np.clip(np.hypot(P_[:, 1], P_[:, 2]) / (r * .72), 0, 1), 0, 1) * np.where(P_[:, 0] < P_[:, 0].max() - .16, .55, 1)
    # The player's own car.
    p, n, k = halves(P2, N2, T, K, (14000, 24000), (.05, .3), .5, .002); shapes = [('body', p, n, k, cars.shade(WP, WT, p, n), sharp(p, k), everything, .2)]
    for w, tag, r, s in zip(turning, 'FR', radius, own): p, n, k = worn(cars.wheel(w, 2600, .02, .35, 40, 5, 3)); shapes.append((f'wheel{tag}', p, n, k, dish(p, r), even(p, k, .55), s, .03))
    g = cars.gather([dict(q, v=q['v'] - HUB) for q in helm + [hands]], lambda q: None if look(q['mat']) == 'decal' or q['mat'] == 'sw_decals' else 'dull'); p, n, k = cars.lighter(*g, 4200, .02, .3); shapes.append(('helm', p, n, k, np.full(len(p), .8), even(p, k, 1.1), inside, .05))
    g = cars.gather([dict(helmet, v=helmet['v'] - mid)], named); p, n, k = cars.lighter(*g, 1372, .01); shapes.append(('driver', p, n, k, cars.shade(WP, WT, p, n), even(p, k, .9), head, .03))
    uv = unwrapped([(s[1], s[5]) for s in shapes], 2048, 3); pic = baked([(s[1], s[2], s[5]) for s in shapes], uv, [(s[6], 0) for s in shapes], 2048, .022); Image.fromarray(np.uint8(np.clip(pic, 0, 1) * 255 + .5)).save(home + '/Textures/w17_skin.jpg', quality=93, subsampling=0)
    for s, u in zip(shapes, uv): write(f, 'w17/' + s[0], *s[1:5], u, grow=s[7])
    # The cars of the others: three steps of detail in one piece, with the driver and his wheel.
    more = [dict(q, v=q['v'] - mid) for q in helm + [helmet, dict(hands, v=hands['v'])]]; e = cars.gather(more, lambda q: None if named(q) == 'decal' or q['mat'] == 'sw_decals' else named(q)); rare = many > 6; TN, KN = T[rare], K[rare]; m = len(P2); P3, N3 = np.r_[P2, e[0]], np.r_[N2, e[1]]; helmetT = e[2] + m
    TN, KN = np.r_[TN, helmetT], np.r_[KN, e[3]]; all_ = Source([dict(q, v=q['v'] - mid) for q in body + helm + [helmet, hands]]); skin = cars.shell(P3, N3, TN, KN, hubs, radius, .016); shapes = []
    for step, tag in enumerate(('near', 'mid', 'far')):
        p, n, k = cars.far(skin, (0, 3400, 900)[step], (0, .06, .03)[step]) if step else halves(P3, N3, TN, KN, (8000, 11000), (.1, 1), .5, .005); A = cars.shade(WP, WT, p, n); w = sharp(p, k) * (1, .55, .28)[step]; shapes.append([f'{tag}', p, n, k, A, w, np.zeros(len(p)), all_])
        for i in range(2):
            r = radius[i]; wp, wn, wk = worn([cars.wheel(turning[i], 900, .1, .3, 20, 3, 2), cars.disk(turning[i], r, 14), cars.disk(turning[i], r, 9)][step]); wk = np.where(wk == ID['rim'], ID['rimmed'], wk); shapes.append([i, wp, wn, wk, dish(wp, r), even(wp, wk, (.45, .3, .2)[step]), np.zeros(len(wp)), own[i]])
    uv = unwrapped([(s[1], s[5]) for s in shapes], 1024, 2); pic = baked([(s[1], s[2], s[5]) for s in shapes], uv, [(s[7], 0) for s in shapes], 1024, .022); Image.fromarray(np.uint8(np.clip(pic, 0, 1) * 255 + .5)).save(home + '/Textures/w17_others.jpg', quality=92, subsampling=0)
    for j in range(0, 9, 3):
        tag, p, n, k, A, _, kinds, _ = shapes[j]; u = uv[j]
        for i in range(2):
            _, wp, wn, wk, wa, _, _, _ = shapes[j + 1 + i]
            for s in (1, -1): p = np.r_[p, (wp if s > 0 else cars.turned(wp)) + hubs[i] * [s, 1, 1]]; n = np.r_[n, wn if s > 0 else cars.turned(wn)]; k = np.r_[k, wk]; A = np.r_[A, wa]; u = np.r_[u, uv[j + 1 + i]]; kinds = np.r_[kinds, np.full(len(wp), 8 + 2 * i + (s > 0))]
        write(f, 'w17/' + tag, p, n, k, A, u, kinds, .1)
    return info

if __name__ == '__main__':
    src, home = sys.argv[1:3]; f = apx.File(); info = make(f, src, home); print(round(f.save(home + '/World/W17.apx') / 1e6, 2), 'MB'); print(json.dumps(info))
