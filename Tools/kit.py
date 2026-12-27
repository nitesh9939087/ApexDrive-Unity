"""Reads the pieces of the free Downtown City kit (Quaternius, CC0) and draws them from the front:
colour, direction, depth, glass. The city's house fronts are pictures of these pieces."""
import json, os
import numpy as np
from numba import njit
from PIL import Image

KIT = os.environ.get('KIT', '/home/claude/tilakpatell/tilakverse-assets/quaternius/downtown-city-megakit/Exports/glTF (Godot)/')
PIC = {'MI_Asphalt': 'Concrete_Asphalt', 'MI_Concrete': 'Concrete', 'MI_Dirt': 'Dirt', 'MI_InteriorFloor': 'MarbleFloor', 'MI_InteriorRoof': 'Concrete', 'MI_InteriorWall': 'RedBrick', 'MI_Ornaments': 'Ornaments',
       'MI_RedBrick': 'RedBrick', 'MI_RedBrick_Pale': 'RedBrick', 'MI_Roof_Slate': 'RoofSlate', 'MI_Trim': 'Trim', 'MI_Trim_Dark': 'Trim', 'MI_Trim_Green': 'Trim', 'MI_Trim_MetalConcrete': 'MetalConcrete'}
MATS = list(PIC) + ['MI_Glass', 'MI_FakeInterior', 'MI_FakeInterior_1', 'MI_FakeInterior_2', 'MI_FakeInterior_3', 'MI_FakeInterior_4', 'MI_StreetDecals']
TYPES = {5126: np.float32, 5125: np.uint32, 5123: np.uint16, 5121: np.uint8}; SIZE = {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3, 'VEC4': 4}
_pieces, _pics = {}, {}

def lin(a): return np.where(a <= .04045, a / 12.92, ((a + .055) / 1.055) ** 2.4)
def srgb(a): a = np.clip(a, 0, 1); return np.where(a <= .0031308, a * 12.92, 1.055 * a ** (1 / 2.4) - .055)

def accessor(g, blob, i):
    a = g['accessors'][i]; v = g['bufferViews'][a['bufferView']]; t = TYPES[a['componentType']]; n = SIZE[a['type']]; at = v.get('byteOffset', 0) + a.get('byteOffset', 0); step = v.get('byteStride', 0)
    if step and step != n * t().itemsize: raw = np.frombuffer(blob, np.uint8, step * (a['count'] - 1) + n * t().itemsize, at); idx = np.arange(a['count'])[:, None] * step + np.arange(n * t().itemsize); out = raw[idx].copy().view(t).reshape(-1, n)
    else: out = np.frombuffer(blob, t, a['count'] * n, at).reshape(-1, n)
    return out / np.iinfo(t).max if a.get('normalized') else out

def piece(name):
    """[(material, corners (n,3,3), directions (n,3,3), uv (n,3,2))]"""
    if name in _pieces: return _pieces[name]
    g = json.load(open(KIT + name + '.gltf')); blob = open(KIT + g['buffers'][0]['uri'], 'rb').read(); out = []; node = g['nodes'][0]
    for m in g['meshes']:
        for p in m['primitives']:
            at = p['attributes']; t = accessor(g, blob, p['indices']).reshape(-1, 3).astype(int); v = accessor(g, blob, at['POSITION']).astype(float); n = accessor(g, blob, at['NORMAL']).astype(float); u = accessor(g, blob, at['TEXCOORD_0']).astype(float) if 'TEXCOORD_0' in at else np.zeros((len(v), 2))
            if 'scale' in node: v = v * node['scale']
            if 'translation' in node: v = v + node['translation']
            out.append((g['materials'][p['material']]['name'], v[t], n[t], u[t]))
    _pieces[name] = out; return out

def pic(name, kind):
    if kind == 'Normal' and name == 'Concrete_Asphalt': name = 'Concrete'
    k = (name, kind)
    if k not in _pics:
        im = Image.open(KIT + f'T_{name}_{kind}.png').convert('RGB'); im = im.resize((1024, 1024), Image.BOX) if im.size[0] > 1024 else im; a = np.asarray(im, np.float32) / 255.; _pics[k] = lin(a).astype(np.float32) if kind == 'BaseColor' else a
    return _pics[k]

@njit(cache=True)
def _fill(z, mat, uv, nrm, tan, bit, P, N, U, T, B, m, scale):
    h, w = z.shape
    for i in range(len(P)):
        x0, y0 = P[i, 0, 0] * scale, P[i, 0, 1] * scale; x1, y1 = P[i, 1, 0] * scale, P[i, 1, 1] * scale; x2, y2 = P[i, 2, 0] * scale, P[i, 2, 1] * scale
        d = (x1 - x0) * (y2 - y0) - (x2 - x0) * (y1 - y0)
        if d <= 1e-9: continue
        xa, xb = int(np.floor(min(x0, x1, x2))), int(np.ceil(max(x0, x1, x2))); ya, yb = int(np.floor(min(y0, y1, y2))), int(np.ceil(max(y0, y1, y2)))
        for yy in range(max(0, ya), min(h, yb + 1)):
            for xx in range(xa, xb + 1):
                cx, cy = xx + .5, yy + .5
                b = ((cx - x0) * (y2 - y0) - (x2 - x0) * (cy - y0)) / d; c = ((x1 - x0) * (cy - y0) - (cx - x0) * (y1 - y0)) / d; a = 1 - b - c
                if a < -1e-6 or b < -1e-6 or c < -1e-6: continue
                q = xx % w; zz = a * P[i, 0, 2] + b * P[i, 1, 2] + c * P[i, 2, 2]
                if zz <= z[yy, q]: continue
                z[yy, q] = zz; mat[yy, q] = m
                for k in range(2): uv[yy, q, k] = a * U[i, 0, k] + b * U[i, 1, k] + c * U[i, 2, k]
                for k in range(3): nrm[yy, q, k] = a * N[i, 0, k] + b * N[i, 1, k] + c * N[i, 2, k]; tan[yy, q, k] = T[i, k]; bit[yy, q, k] = B[i, k]

class Canvas:
    """A wall seen from the front, wide metres by high metres; it goes on at its left and right side."""
    def __init__(self, wide, high, scale):
        self.scale = scale; w, h = int(wide * scale), int(high * scale); self.z = np.full((h, w), -9., np.float32); self.mat = np.full((h, w), -1, np.int16); self.uv = np.zeros((h, w, 2), np.float32); self.n = np.zeros((h, w, 3), np.float32); self.t = np.zeros((h, w, 3), np.float32); self.b = np.zeros((h, w, 3), np.float32)
    def put(self, parts, x, y, out=0., turn=0, mirror=False, stretch=(1, 1), skip=()):
        for m, P, N, U in (piece(parts) if isinstance(parts, str) else parts):
            if m in skip or m not in MATS: continue
            P, N = P.copy(), N.copy()
            if turn: c, s = np.cos(turn), np.sin(turn); R = np.array([[c, 0, s], [0, 1, 0], [-s, 0, c]]); P, N = P @ R.T, N @ R.T
            if mirror: P[..., 0] *= -1; N[..., 0] *= -1; P, N, U = P[:, ::-1], N[:, ::-1], U[:, ::-1]
            P[..., 0] = P[..., 0] * stretch[0] + x; P[..., 1] = P[..., 1] * stretch[1] + y; P[..., 2] += out
            e1, e2 = P[:, 1] - P[:, 0], P[:, 2] - P[:, 0]; u1, u2 = U[:, 1] - U[:, 0], U[:, 2] - U[:, 0]; d = u1[:, 0] * u2[:, 1] - u2[:, 0] * u1[:, 1]; d = np.where(np.abs(d) < 1e-12, 1e-12, d)[:, None]
            T = (e1 * u2[:, 1:] - e2 * u1[:, 1:]) / d; B = -(e2 * u1[:, :1] - e1 * u2[:, :1]) / d; unit = lambda a: a / np.maximum(np.linalg.norm(a, axis=-1, keepdims=True), 1e-12)
            _fill(self.z, self.mat, self.uv, self.n, self.t, self.b, P, N, U.astype(float), unit(T), unit(B), MATS.index(m), float(self.scale))

    def paint(self, tint={}, seed=0):
        """colour (linear), direction, glass, room (what one sees in a lit window), shade."""
        h, w = self.z.shape; c = np.zeros((h, w, 3), np.float32); n = self.n / np.maximum(np.linalg.norm(self.n, axis=-1, keepdims=True), 1e-6); out = n.copy()
        for i, m in enumerate(MATS):
            on = self.mat == i
            if not on.any() or m not in PIC: continue
            u = self.uv[on]; base, bump = pic(PIC[m], 'BaseColor'), pic(PIC[m], 'Normal'); H, W = base.shape[:2]; a = (np.floor(u[:, 0] * W).astype(int)) % W; b = (np.floor(u[:, 1] * H).astype(int)) % H; col = base[b, a]
            c[on] = np.clip(col * np.asarray(tint.get(m, (1, 1, 1)), np.float32), 0, 1); H, W = bump.shape[:2]; k = bump[(np.floor(u[:, 1] * H).astype(int)) % H, (np.floor(u[:, 0] * W).astype(int)) % W] * 2 - 1
            q = self.t[on] * k[:, :1] + self.b[on] * k[:, 1:2] + n[on] * np.maximum(k[:, 2:], .2); out[on] = q / np.maximum(np.linalg.norm(q, axis=-1, keepdims=True), 1e-6)
        return c, out
