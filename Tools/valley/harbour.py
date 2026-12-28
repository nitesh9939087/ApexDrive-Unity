"""Pieces of the harbour's roadside for the valley: reads the shapes of the harbour (Assets/ApexDrive/World) and takes them back
to places on its lap: s metres on the lap, x metres to the right of the middle with the walls at 8.1, y metres above the road."""
import json, os, re, struct, sys
import numpy as np
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.append(os.path.join(HERE, '..'))
import lay

WORLD = os.path.join(HERE, '../../Assets/ApexDrive/World/')
KINDS = {'Float32': (np.float32, 0), 'Float16': (np.float16, 0), 'UNorm8': (np.uint8, 255.), 'SNorm8': (np.int8, 127.), 'UNorm16': (np.uint16, 65535.)}

def shapes(name):
    """All shapes of a file: {name: {attribute: array, 't': triangles}}."""
    b = open(WORLD + name + '.apx', 'rb').read(); n = struct.unpack('<i', b[4:8])[0]; head = json.loads(b[8:8 + n]); o = 8 + n; out = {}
    for m in head['meshes']:
        raw = np.frombuffer(b, np.uint8, m['vertices'] * m['stride'], o + m['at']).reshape(-1, m['stride']); at = 0; a = {}
        for k, kind, c in m['attributes']:
            T, one = KINDS[kind]; w = np.dtype(T).itemsize * c; q = raw[:, at:at + w].copy().view(T).reshape(-1, c).astype(float); at += w; a[k] = np.clip(q / one, -1, 1) if one else q
        a['t'] = np.frombuffer(b, np.uint32 if m['wide'] else np.uint16, m['indices'], o + m['indexAt']).astype(np.int64).reshape(-1, 3); out[m['name']] = a
    return out

def wrong(a):
    """Triangles that look away from where their light comes from: nobody sees them."""
    P, t = a['Position'][:, :3], a['t']; return (np.cross(P[t[:, 1]] - P[t[:, 0]], P[t[:, 2]] - P[t[:, 0]]) * a['Normal'][t][:, :, :3].mean(1)).sum(1) < -1e-9

class Harbour:
    def __init__(self):
        self.L = lay.load(); self.layers = {}
        for file in ('Roadside', 'Stands'):
            for name, a in shapes(file).items():
                if name.startswith('tunnel'): continue
                bad = wrong(a); a['t'][bad] = a['t'][bad][:, ::-1]
                layer, k = name.split('/'); side = file == 'Roadside'; size = 60 if layer == 'nearSide' else 120
                s, x, y = self.back(a['Position'], int(k) * size + size / 2 if side else int(re.findall(r'\d+', layer)[0]) + 100, size / 2 + 60 if side else 180)
                _, _, hx, hz = self.L.frame(s, self.L.wide(s, x)); n = a['Normal']; n = np.stack([n[:, 0] * hz - n[:, 2] * hx, n[:, 1], n[:, 0] * hx + n[:, 2] * hz], 1)
                self.layers.setdefault(layer, []).append(dict(s=s, x=x, y=y, n=n, c=a.get('Color'), u=a['TexCoord0'], o=a.get('TexCoord1'), t=a['t']))
        self.layers = {k: join(v) for k, v in self.layers.items()}

    def back(self, p, s0, span):
        """Which place on the lap lies here? The same steps as bend(), the other way round."""
        from scipy.spatial import cKDTree
        L = self.L; i = np.arange(int(s0 - span), int(s0 + span) + 1); j = i % lay.N; k = cKDTree(np.stack([L.x[j], L.z[j]], 1)).query(p[:, [0, 2]])[1]
        s = i[k].astype(float); x = (p[:, 0] - L.x[j[k]]) * L.hz[0][j[k]] - (p[:, 2] - L.z[j[k]]) * L.hx[0][j[k]]
        for _ in range(60): cx, cz, hx, hz = L.frame(s, x); dx, dz = p[:, 0] - cx, p[:, 2] - cz; x = x + .8 * (dx * hz - dz * hx - x); s = s + np.clip(dx * hx + dz * hz, -20, 20) * .7
        y = p[:, 1] - L.lift(s, x); w = x.copy()
        for _ in range(40): w = w - (L.wide(s, w) - x) * .6
        return s, w, y

    def take(self, layer, a, b, x=(-99, 99), y=(-99, 99)):
        """The triangles between a and b on the lap, moved to s = 0. x, y: only what lies wholly between these."""
        q = self.layers[layer]; t = q['t']; m = q['s'][t].mean(1); keep = (m >= a) & (m < b)
        for v, (lo, hi) in ((q['x'][t], x), (q['y'][t], y)): keep &= (v.min(1) >= lo) & (v.max(1) <= hi)
        return moved(only(q, t[keep]), -a)

def only(q, t):
    used, inv = np.unique(t, return_inverse=True); return {k: inv.reshape(-1, 3) if k == 't' else None if v is None else v[used] for k, v in q.items()}
def moved(q, by): return dict(q, s=q['s'] + by)
def mirror(q): return dict(q, x=-q['x'], n=q['n'] * [-1, 1, 1], t=q['t'][:, ::-1])
def join(parts):
    parts = [p for p in parts if len(p['t'])]; at = np.r_[0, np.cumsum([len(p['s']) for p in parts])[:-1]]
    return {k: None if parts[0][k] is None else np.concatenate([p[k] + a if k == 't' else p[k] for p, a in zip(parts, at)]) for k in parts[0]}

def cut(q, step):
    """Cuts long triangles where s is a whole number of steps, so that they can follow a bend."""
    first, last = int(np.floor(q['s'].min() / step + 1e-3)) + 1, int(np.ceil(q['s'].max() / step - 1e-3)); order = sorted(range(first, last), key=lambda c: -(c & -c) if c else -1e9)     # halves first, then quarters
    for c in np.array(order, float) * step:
        s = q['s'][q['t']]; low, high = s < c - 1e-3, s > c + 1e-3; cross = low.any(1) & high.any(1)
        if not cross.any(): continue
        t = q['t'][cross]; rest = q['t'][~cross]; new = []; add = {k: [] for k in q if k != 't'}; n = len(q['s'])
        for tri in t:
            v = q['s'][tri] - c; r = next(i for i in range(3) if (np.sign(np.round(v[i], 3)) != 0) and np.sign(np.round(v[i], 3)) != np.sign(np.round(v[i - 1], 3)) and np.sign(np.round(v[i], 3)) != np.sign(np.round(v[(i + 1) % 3], 3))); a, b, d = np.roll(tri, -r); ids = []
            for e in (b, d):
                w = q['s'][e] - c
                if abs(w) < 1e-3: ids.append(e); continue
                f = (c - q['s'][a]) / (q['s'][e] - q['s'][a]); ids.append(n)
                for k in add: add[k].append(None if q[k] is None else q[k][a] * (1 - f) + q[k][e] * f)
                n += 1
            new.append([a, ids[0], ids[1]])
            if ids[0] != b: new.append([ids[0], b, ids[1]])
            if ids[1] != d: new.append([b, d, ids[1]])
        q = {k: np.concatenate([rest, np.array(new)]) if k == 't' else None if v is None else np.concatenate([v, np.array(add[k])]) for k, v in q.items()}
    return q

def fine(q, step):
    """A piece whose long faces all run from one end to the other (walls, rails, nets), in short steps."""
    lo, hi = q['s'].min(), q['s'].max(); n = int(np.ceil((hi - lo) / step - .01)); t = q['t']; done = np.zeros(len(t), bool); out = []; new = {k: [] for k in q if k != 't' and q[k] is not None}; at = len(q['s'])
    for i in range(len(t) - 1):
        v = np.unique(t[i:i + 2]); s = q['s'][v]
        if done[i] or len(v) != 4 or (np.abs(s - lo) < .02).sum() != 2 or (np.abs(s - hi) < .02).sum() != 2: continue
        a = [k for k in t[i] if abs(q['s'][k] - lo) < .02] + [k for k in t[i + 1] if abs(q['s'][k] - lo) < .02]; a = list(dict.fromkeys(a)); pair = {}
        for p in a: far = v[np.abs(s - hi) < .02]; pair[p] = far[np.argmin(np.abs(q['x'][far] - q['x'][p]) + np.abs(q['y'][far] - q['y'][p]))]
        f = (np.arange(n + 1) / n)[:, None]
        for p in a:
            for k in new: g = f if q[k].ndim > 1 else f[:, 0]; new[k].append(q[k][p] * (1 - g) + q[k][pair[p]] * g)
        # Which way round: as the first triangle of the pair.
        tri = list(t[i]); side = [p in a for p in tri]; r = next(j for j in range(3) if side[j] != side[j - 1] and side[j] != side[(j + 1) % 3]); w = tri[r:] + tri[:r]; e = np.arange(n); A, B = at + e, at + n + 1 + e
        near = [w[0]] if side[r] else [w[1], w[2]]; flip = (near == [a[0]] and w[1] == pair[a[0]]) or (near == [a[1]] and w[2] == pair[a[1]]) or (len(near) == 2 and near == [a[1], a[0]]) 
        quad = np.concatenate([np.stack([A, A + 1, B + 1], 1), np.stack([A, B + 1, B], 1)]); out.append(quad if flip else quad[:, ::-1]); at += 2 * (n + 1); done[i] = done[i + 1] = True
    if not done.any(): return cut(q, step)
    rest = only(q, t[~done]); main = {k: None if v is None else np.concatenate([v] + new[k]) for k, v in q.items() if k != 't'}; main['t'] = np.concatenate(out); main = only(main, main['t'])
    return join([main, cut(rest, step)]) if len(rest['t']) else main
