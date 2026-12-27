"""Lays the scenery of the web version along the circuit and writes it for Unity.
python3 world.py RAW OUT ; RAW is the folder that the web version's export writes."""
import json, os, sys
import numpy as np
import apx, lay
from circuit import LAP, N, S
from lay import ramp

RAW, OUT = sys.argv[1], sys.argv[2]
L = lay.load(); meta = json.load(open(RAW + '/meta.json'))
PIECE = 120.                                   # metres of road in one shape
TYPES = {'Float32Array': np.float32, 'Int8Array': np.int8, 'Uint8Array': np.uint8, 'Uint16Array': np.uint16, 'Uint32Array': np.uint32}

def read(name):
    m = meta[name]; out = {}
    for k, a in m['attr'].items():
        v = np.fromfile(f"{RAW}/{a['file']}", TYPES[a['type']])
        if k == 'index': out[k] = v.astype(np.int64).reshape(-1, 3); continue
        v = v.reshape(-1, a['size'])[:, a['off']:a['off'] + a['items']]
        if a['norm']: v = v / (127. if v.dtype == np.int8 else 255. if v.dtype == np.uint8 else 65535.)
        out[k] = v.astype(float)
    return out

def ahead(n): return np.stack([n[:, 0], n[:, 1], -n[:, 2]], 1)

def along(p, at=0.):
    """x, y, z of the web version to s, x, y."""
    return at - p[:, 2], p[:, 0], p[:, 1]

def chunks(file, name, attrs, tri, mid, size=PIECE, grow=0.):
    """One shape for each stretch of road. mid: metres on the lap of each triangle. The corners change their order: Unity counts the other way round."""
    k = np.floor((mid % LAP) / size).astype(int); done = 0
    for j in np.unique(k):
        a, t = apx.compact(attrs, tri[k == j]); file.mesh(f'{name}/{j:02d}', a, t[:, ::-1], grow); done += len(t)
    print(f'{name:14s} {done:7d} triangles')

# --- Walls, fences, boards, masts, bridges ----------------------------------------------------------
def roadside():
    f = apx.File()
    for layer, size in (('farSide', 120.), ('midSide', 120.), ('nearSide', 60.)):
        d = read(layer); s, x, y = along(d['position']); n = ahead(d['normal'][:, :3]); mark = d['mark']
        kind = np.round(mark[:, 2] * 127); power = np.clip(mark[:, 3], 0, 1); own = np.zeros((len(s), 4))
        own[:, 0] = np.where(kind == 1, power, 0); own[:, 1] = np.where(kind == 2, power, 0); own[:, 2] = np.where((kind == 3) | (kind == 4), power, 0)
        own[:, 3] = np.where(kind == 4, 4 / 16, np.where(kind > 7, kind / 16, 0))
        t = d['index']; p = L.bend(s, x, y); q = L.turn(s, x, n)
        # In the slow corners a long flat face would cut across the bend: cut it into short ones.
        attrs = [('Position', 'f4', p), ('Normal', 's1', np.c_[q, np.zeros(len(q))]), ('Color', 'u1', d['color']), ('TexCoord0', 'u2', d['uv']), ('TexCoord1', 'u1', own)]
        chunks(f, layer, attrs, t, s[t].mean(1), size)
    d = read('netSide'); s, x, y = along(d['position']); t = d['index']
    chunks(f, 'net', [('Position', 'f4', L.bend(s, x, y)), ('Normal', 's1', np.c_[L.turn(s, x, ahead(d['normal'][:, :3])), np.zeros(len(s))]), ('TexCoord0', 'f4', d['uv'] * [2, 1])], t, s[t].mean(1))
    d = read('lace'); s, x, y = along(d['position'])
    # What clings to the ground takes its place from the table of the ground.
    c = d['cling']; on = c[:, 0] > -.5; g = ground_at(s, c[:, 0]); x = np.where(on, g[0] + c[:, 1], x); y = np.where(on, g[1] + c[:, 2], y)
    keep = s < LAP; t = d['index']; t = t[keep[t].all(1)]
    chunks(f, 'lace', [('Position', 'f4', L.bend(s, x, y)), ('Normal', 's1', np.tile([0, 1, 0, 0], (len(s), 1))), ('TexCoord0', 'f4', d['uv'])], t, s[t].mean(1))
    f.save(OUT + '/Roadside.apx')

# --- Ground ------------------------------------------------------------------------------------------
G = dict(meta['ground'], step=4); GC, GR, GL = 22, 1200, 11
shape = np.array(G['shape'], float).reshape(GR, GC, 4); look = np.array(G['look'], float).reshape(GR, GC, 4)

def ground_at(s, col):
    """x and y of a column of the ground."""
    r = np.asarray(s) / G['step']; i = np.floor(r).astype(int); f = r - i; c = np.clip(np.round(col), 0, GC - 1).astype(int)
    a, b = shape[i % GR, c], shape[(i + 1) % GR, c]; m = a * (1 - f)[:, None] + b * f[:, None]; return m[:, 0], m[:, 1]

def ground():
    f = apx.File(); step = 2                                     # rows of 8 metres
    rows = np.arange(0, GR, step); s = rows * G['step']
    V = {k: [] for k in 'p n c u e'.split()}; T = []; M = []; base = 0
    P = np.zeros((len(rows), GC, 3))
    for c in range(GC): P[:, c] = L.bend(s, shape[rows, c, 0], shape[rows, c, 1])
    # Hills never bury a part of the road that comes by later on the lap.
    d, near = L.nearest(P[:, :, [0, 2]].reshape(-1, 2)); d = d.reshape(P.shape[:2]); near = near.reshape(P.shape[:2])
    gap = np.abs((near - s[:, None] + LAP / 2) % LAP - LAP / 2); most = L.up[near] - .5 + np.clip(d - 14, 0, None) * .55
    bury = (gap > 60) & (P[:, :, 1] > most); print('ground pressed down at', bury.sum()); P[:, :, 1] = np.where(bury, most, P[:, :, 1])
    for c in range(GC - 1):
        if c == GL - 1: continue
        k = c if c >= GL else c                                    # the corner that decides the ground of a square
        own = c if c < GL else c
        lead = c if c >= GL else c
        a, b = P[:, c], P[:, c + 1]; a2, b2 = np.roll(a, -1, 0), np.roll(b, -1, 0); r2 = np.roll(rows, -1)
        # On the left the columns run outwards to the left, on the right to the right: the inner one gives the tile.
        L0, L1 = look[rows, c], look[rows, c + 1]; tile = L0[:, 2].astype(int); hard = tile >= 64; ta, tb = tile & 7, (tile >> 3) & 7
        quad = np.stack([a, b, b2, a2], 1).reshape(-1, 3); m = len(a)
        nx = np.cross(b - a, a2 - a); nx *= np.where(nx[:, 1] < 0, -1, 1)[:, None]; nx /= np.linalg.norm(nx, axis=1)[:, None]
        def soft(col, rr, sm):
            q = look[rr, col]; v = np.stack([q[:, 0], np.sqrt(np.clip(1 - q[:, 0] ** 2 - q[:, 1] ** 2, 1e-4, 1)), -q[:, 1]], 1); return L.turn(sm, shape[rr, col, 0], v)
        ns = np.stack([soft(c, rows, s), soft(c + 1, rows, s), soft(c + 1, r2, s + 8), soft(c, r2, s + 8)], 1)
        ns = np.where(hard[:, None, None], nx[:, None], ns).reshape(-1, 3)
        ac = np.stack([shape[rows, c, 2], shape[rows, c + 1, 2], shape[r2, c + 1, 2], shape[r2, c, 2]], 1).reshape(-1)
        ss = np.stack([s, s, s + 8, s + 8], 1).reshape(-1)
        sh = np.stack([shape[rows, c, 3], shape[rows, c + 1, 3], shape[r2, c + 1, 3], shape[r2, c, 3]], 1).reshape(-1)
        mx = np.stack([look[rows, c, 3], look[rows, c + 1, 3], look[r2, c + 1, 3], look[r2, c, 3]], 1).reshape(-1)
        away = np.abs(np.stack([shape[rows, c, 0], shape[rows, c + 1, 0], shape[r2, c + 1, 0], shape[r2, c, 0]], 1).reshape(-1))
        V['p'].append(quad); V['n'].append(np.c_[ns, np.zeros(len(ns))])
        V['c'].append(np.stack([np.clip(sh * .7, 0, 1), np.clip(mx, 0, 1), np.repeat(ta, 4) / 15, np.repeat(tb, 4) / 15], 1))
        V['u'].append(np.stack([ss, ac], 1)); V['e'].append(np.stack([np.clip(away / 120, 0, 1), 0 * away, 0 * away, 0 * away], 1))
        i = base + np.arange(m)[:, None] * 4; base += 4 * m
        q = np.concatenate([i + [0, 1, 2], i + [0, 2, 3]]); T.append(q); M.append(np.concatenate([s, s]) + 4)
    P_, T_ = np.concatenate(V['p']), np.concatenate(T)
    # The faces of one column all look the same way, also where a rock hangs over: up on the whole. chunks() turns them once more.
    v = np.cross(P_[T_[:, 1]] - P_[T_[:, 0]], P_[T_[:, 2]] - P_[T_[:, 0]])[:, 1]; per = 2 * len(rows); col = np.arange(len(T_)) // per
    for c in np.unique(col): T_[col == c] = T_[col == c][:, ::-1] if v[col == c].sum() > 0 else T_[col == c]
    attrs = [('Position', 'f4', P_), ('Normal', 's1', np.concatenate(V['n'])), ('Color', 'u1', np.concatenate(V['c'])), ('TexCoord0', 'f4', np.concatenate(V['u'])), ('TexCoord1', 'u1', np.concatenate(V['e']))]
    chunks(f, 'ground', attrs, T_, np.concatenate(M), 160.)
    f.save(OUT + '/Ground.apx')

# --- Stands and people -------------------------------------------------------------------------------
def stands():
    f = apx.File()
    for name, m in meta.items():
        if not name.startswith('stand_'): continue
        d = read(name); s, x, y = along(d['position'], m['at']); key = m['key']
        p = L.bend(s, x, y); q = L.turn(s, x, ahead(d['normal'][:, :3])); c = d['color']; c = c if c.shape[1] == 4 else np.c_[c, np.ones(len(c))]
        own = d.get('own', np.zeros((len(s), 4))); t = d['index']
        attrs = [('Position', 'f4', p), ('Normal', 's1', np.c_[q, 0 * s]), ('Color', 'u1', c), ('TexCoord0', 'f4', d['uv']), ('TexCoord1', 'u1', own)]
        chunks(f, f"{key}{m['at']}", attrs, t, np.full(len(t), m['at'] + 1.), 1e6)
    d = read('group_0_0'); s, x, y = along(d['position'], 2750.); t = d['index']
    # The tunnel has no directions of its own: they come from its faces.
    p = L.bend(s, x, y); v = np.cross(p[t[:, 1]] - p[t[:, 0]], p[t[:, 2]] - p[t[:, 0]]); v = -v / (np.linalg.norm(v, axis=1)[:, None] + 1e-9); n = np.zeros_like(p)
    for i in range(3): np.add.at(n, t[:, i], v)
    n /= np.linalg.norm(n, axis=1)[:, None] + 1e-9
    chunks(f, 'tunnel', [('Position', 'f4', p), ('Normal', 's1', np.c_[n, 0 * s]), ('TexCoord0', 'f4', d['uv']), ('TexCoord1', 'u1', d['den']), ('TexCoord2', 'f4', np.stack([x, 2750. - s], 1))], t, s[t].mean(1), 80.)
    f.save(OUT + '/Stands.apx')

# --- Town --------------------------------------------------------------------------------------------
class Taken:
    """Which ground is built on. Boxes that are turned: middle, half sizes, direction."""
    def __init__(self): self.boxes = []
    def corners(self, b): (cx, cz, a, l, hx, hz) = b; return np.array([[cx + sx * a * hz + sz * l * hx, cz - sx * a * hx + sz * l * hz] for sx, sz in ((-1, -1), (1, -1), (1, 1), (-1, 1))])
    def hit(self, b, slack=.82):
        b = (b[0], b[1], b[2] * slack, b[3] * slack, b[4], b[5]); A = self.corners(b); r = np.hypot(b[2], b[3])
        for o in self.boxes:
            if np.hypot(o[0] - b[0], o[1] - b[1]) > r + np.hypot(o[2], o[3]): continue
            B = self.corners(o); apart = False
            for hx, hz in ((b[4], b[5]), (b[5], -b[4]), (o[4], o[5]), (o[5], -o[4])):
                a, c = A @ [hx, hz], B @ [hx, hz]
                if a.max() <= c.min() or c.max() <= a.min(): apart = True; break
            if not apart: return True
        return False
    def add(self, b): self.boxes.append(b)

def town():
    f = apx.File(); d = read('town'); m = meta['town']; P = d['position'].copy(); face = d['face'].copy(); t = d['index']; site = np.full(len(P), -1); at = np.zeros(len(P))
    for i, (s0, a, b, base, kind) in enumerate(m['sites']): site[a:b] = i; at[a:b] = base
    s, x, y = along(P, at); q = np.zeros_like(P); n = ahead(face[:, :3]); nn = np.zeros_like(n); keep = np.ones(len(m['sites']), bool); mid = np.zeros(len(m['sites']))
    taken = Taken(); order = []
    for i, (s0, a, b, base, kind) in enumerate(m['sites']):
        if b <= a: keep[i] = False; continue
        front = x[a:b].max(); order.append((-front, i))
    lost = 0
    for _, i in sorted(order):
        s0, a, b, base, kind = m['sites'][i]; S_, X, Y = s[a:b], x[a:b], y[a:b]; mid[i] = (S_.min() + S_.max()) / 2
        if kind: q[a:b] = L.bend(S_, X, Y); nn[a:b] = L.turn(S_, X, n[a:b]); continue
        # A house stays as it is and turns as a whole. It stands where the middle of its front stands.
        x0 = float(L.wide(np.array(mid[i]), np.array(X.max()))) ; sm = np.array(mid[i]); cx, cz, hx, hz = (float(v) for v in L.frame(sm, np.array(x0)))
        ox, oz = cx + hz * x0, cz - hx * x0; dx, dz = X - X.max(), S_ - mid[i]
        half = ((X.max() - X.min()) / 2, (S_.max() - S_.min()) / 2); box = (ox - hz * half[0], oz + hx * half[0], half[0], half[1], hx, hz)
        c = taken.corners(box); edge = np.concatenate([c * (1 - u) + np.roll(c, -1, 0) * u for u in (0, .25, .5, .75)]); road, near = L.nearest(edge)
        room = 8.1 + max(L.room[0].max(), 0) * 0 + np.maximum(L.room[0][near], L.room[1][near]) + 1.6
        if (road < room).any() or taken.hit(box, .8): keep[i] = False; lost += 1; continue
        taken.add(box)
        lift = float(L.lift(sm, np.array(X.max()))); q[a:b] = np.stack([ox + hz * dx + hx * dz, Y + lift, oz - hx * dx + hz * dz], 1)
        r, u, w = n[a:b].T; nn[a:b] = np.stack([hz * r + hx * w, u, -hx * r + hz * w], 1)
    print('houses', len(order), 'left out', lost)
    t = t[keep[site[t[:, 0]]]]
    attrs = [('Position', 'f4', q), ('Normal', 's1', np.c_[nn, face[:, 3]]), ('Color', 'u1', d['paint']), ('TexCoord0', 'f4', d['at']), ('TexCoord1', 'u1', np.c_[d['kind'][:, :2] / 255, d['kind'][:, 2:] / 255])]
    chunks(f, 'town', attrs, t, mid[site[t[:, 0]]], 160.)
    f.save(OUT + '/Town.apx')
    np.save('/tmp/u/houses.npy', np.array(taken.boxes))

# --- Boats, beach, rocks, people on the quay -----------------------------------------------------------
def things():
    raw = open(f'{os.environ.get("WEB", "/home/user/adr/main/www")}/assets/coast/things.bin', 'rb').read(); size = int.from_bytes(raw[:4], 'little'); models = {}
    for m in json.loads(raw[4:4 + size]):
        o = {'boat': m.get('boat')}
        for k in ('hi', 'lo'):
            q = m[k]; g = lambda key, T, c: np.frombuffer(raw, T, c, 4 + size + q[key]); nn = q['n']
            o[k] = dict(n=nn, p=g('pos', np.int16, nn * 3).reshape(-1, 3) * q['s'], nor=g('nor', np.int8, nn * 4).reshape(-1, 4)[:, :3] / 127., uv=g('uv', np.uint16, nn * 2).reshape(-1, 2) / 65535.,
                        tint=g('tint', np.uint8, nn * 4).reshape(-1, 4) / 255., gloss=g('gloss', np.uint8, nn) / 255., t=g('index', np.uint16, q['t'] * 3).reshape(-1, 3).astype(np.int64))
        models[m['name']] = o
    f = apx.File(); out = {k: dict(p=[], n=[], c=[], u=[], e=[], t=[], m=[], base=0) for k in ('hi', 'lo')}; lost = 0
    for i, it in enumerate(meta['coast']):
        if it['name'] not in models: continue
        m = models[it['name']]; afloat = bool(m['boat']) and it['name'] != 'liner' and it.get('y') is None; wet = m['boat'] or it['name'] == 'mole'
        s0, x0 = np.array(float(it['lap']) % LAP), np.array(float(it['px'])); xw = float(L.wide(s0, x0)); cx, cz, hx, hz = (float(v) for v in L.frame(s0, np.array(xw)))
        ox, oz = cx + hz * xw, cz - hx * xw
        if L.nearest([[ox, oz]])[0][0] < 9.4 and abs(x0) > 9.4: lost += 1; continue
        level = (-1.6 if wet and it.get('y') is None else (it['y'] if it.get('y') is not None else it['level']) + float(L.lift(s0, x0)))
        c, sn = np.cos(it['turn']), np.sin(it['turn'])
        for k in ('hi', 'lo'):
            q = m[k]
            if not q['n']: continue
            # The web version turns about y with z towards the viewer.
            r = q['p'][:, 0] * c + q['p'][:, 2] * sn; w = q['p'][:, 0] * sn - q['p'][:, 2] * c; g = it['size']; r, w, u = r * g, w * g, q['p'][:, 1] * g
            nr = q['nor'][:, 0] * c + q['nor'][:, 2] * sn; nw = q['nor'][:, 0] * sn - q['nor'][:, 2] * c
            o = out[k]; o['p'].append(np.stack([ox + hz * r + hx * w, level + u, oz - hx * r + hz * w], 1)); o['n'].append(np.stack([hz * nr + hx * nw, q['nor'][:, 1], -hx * nr + hz * nw, 0 * nr], 1))
            o['c'].append(q['tint']); o['u'].append(q['uv']); o['e'].append(np.stack([np.full(q['n'], (i * 37 % 256) / 255.), q['gloss'], np.full(q['n'], float(afloat)), np.clip(u / 25.5, 0, 1)], 1))
            o['t'].append(q['t'] + o['base']); o['base'] += q['n']; o['m'].append(np.full(len(q['t']), float(s0)))
    print('things', len(meta['coast']), 'left out', lost)
    for k in ('hi', 'lo'):
        o = out[k]; a = [('Position', 'f4', np.concatenate(o['p'])), ('Normal', 's1', np.concatenate(o['n'])), ('Color', 'u1', np.concatenate(o['c'])), ('TexCoord0', 'u2', np.concatenate(o['u'])), ('TexCoord1', 'u1', np.concatenate(o['e']))]
        chunks(f, 'coast_' + k, a, np.concatenate(o['t']), np.concatenate(o['m']), 60., .4)
    f.save(OUT + '/Coast.apx')

# --- Trees -------------------------------------------------------------------------------------------
def plants():
    m = meta['plants']; R = np.array(m['list']).reshape(-1, m['row']); names = m['names']; cells = m['cells']; W, H = m['sheet']; f = apx.File()
    keys = list(m['colours'])
    def tone(name, part): return m['colours'][next((k for k in keys if name.startswith(k)), 'date')][part]
    s, x, y, size, kind, shade, bloom, own = R[:, :8].T; kind = kind.astype(int); xw = L.wide(s, x)
    p = L.bend(s, x, y); road, near = L.nearest(p[:, [0, 2]]); clear = 8.1 + np.maximum(L.room[0][near], L.room[1][near]) + 1.2; keep = road > clear
    houses = np.load('/tmp/u/houses.npy'); inside = np.zeros(len(p), bool)
    for cx, cz, a, l, hx, hz in houses: dx, dz = p[:, 0] - cx, p[:, 2] - cz; inside |= (np.abs(dx * hz - dz * hx) < a - .3) & (np.abs(dx * hx + dz * hz) < l - .3)
    keep &= ~(inside & (s < 2600)); print('plants', len(R), 'left out', (~keep).sum())
    corner = np.array([[0, 0], [1, 0], [1, 1], [0, 1]], float); P, U, E, C, T, M = [], [], [], [], [], []; base = 0; spots = []
    for i in np.where(keep)[0]:
        n = names[kind[i]]; cx, cy, cw, ch, x0, y0, x1, y1 = cells[n]; q = corner
        mx, my = (x0 + (x1 - x0) * q[:, 0]) * size[i], (y0 + (y1 - y0) * q[:, 1]) * size[i]
        P.append(np.tile(p[i], (4, 1))); U.append(np.stack([(cx + cw * q[:, 0]) / W, 1 - (cy + ch * (1 - q[:, 1])) / H], 1))
        E.append(np.stack([mx, my, (y1 - y0) * size[i] * q[:, 1] ** 2 * .007, np.full(4, own[i])], 1))
        C.append(np.tile([(names.index(n) + .5) / 32, shade[i] * .5 + .5, (bloom[i] + .5) / 8, float(n[:4] in ('date', 'wash') and n[4:] in ('0', '1') and abs(x[i]) < 30)], (4, 1)))
        T.append(np.array([[0, 2, 1], [0, 3, 2]]) + base); M += [s[i]] * 2; base += 4
        if not (n.startswith(('date', 'wash')) and False): spots.append((p[i], R[i, 9]))
    P, U, E, C, T = map(np.concatenate, (P, U, E, C, T))
    # The box around a shape has to hold the turned pictures.
    k = np.floor(np.array(M) / 80).astype(int); cnt = 0
    for j in np.unique(k):
        a, t = apx.compact([('Position', 'f4', P), ('Color', 'u1', C), ('TexCoord0', 'f4', U), ('TexCoord1', 'f4', E)], T[k == j]); f.mesh(f'plants/{j:02d}', a, t, 14.)
    # Real leaves for the palms next to the road.
    palms = [[], []]
    for i in np.where(keep)[0]:
        n = names[kind[i]]
        if n[:4] in ('date', 'wash') and n[4:] in ('0', '1') and abs(x[i]) < 30: palms[n.startswith('wash')].append([*map(float, p[i]), float(size[i]), int(kind[i] % 2), float(own[i]), float(shade[i]), names.index(n), float(s[i])])
    for j in (0, 1):
        d = read(f'palm{j}'); t = d['index']; q = d['position'] * [1, 1, -1]
        f.mesh(f'palm{j}', [('Position', 'f4', q), ('Normal', 's1', np.c_[ahead(d['sheen']), 0 * q[:, 0]]), ('TexCoord0', 'f4', d['uv']), ('TexCoord1', 'u1', np.clip(d['kit'], 0, 1))], t[:, ::-1])
    f.save(OUT + '/Plants.apx')
    json.dump(dict(palms=palms, names=names, leaf=[tone(n, 0) for n in names], bark=[tone(n, 1) for n in names], blooms=m['blooms']), open(OUT + '/plants.json', 'w'))
    print('palms', [len(v) for v in palms])

if __name__ == '__main__' and sys.argv[0].endswith('world.py'):
    os.makedirs(OUT, exist_ok=True); what = sys.argv[3:] or ['roadside', 'ground', 'stands', 'town', 'things', 'plants']
    for w in what: globals()[w]()
