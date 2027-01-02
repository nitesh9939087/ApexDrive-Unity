"""Makes the people of the open world: World/people.bytes and Textures/people_0.png and so on.

  python -I Tools/people/people.py MPFB SYSTEM LIBRARY.glb [--look DIR]

MPFB: the unpacked add-on MPFB 2 (extensions.blender.org), SYSTEM: the unpacked pack "makehuman_system_assets_cc0", LIBRARY: AnimationLibrary_Godot_Standard.glb
of the Universal Animation Library by Quaternius. Bodies, clothes, hair, skins and movements are CC0. Needs numpy, scipy, Pillow and pymeshlab.
Each person: a light body, clothes fitted to it, one picture for all of it, a fine and a coarse shape, 22 bones. The movements are turned over to these bones.
"""
import gzip, io, json, math, multiprocessing, os, struct, sys, tempfile
import numpy as np
from PIL import Image
from scipy.spatial import cKDTree

HERE = os.path.dirname(os.path.abspath(__file__)); GAME = os.path.join(HERE, '..', '..', 'Assets', 'ApexDrive')
args = [a for a in sys.argv[1:] if not a.startswith('--')]; MP, SY, LIB = args[:3]; LOOK = sys.argv[sys.argv.index('--look') + 1] if '--look' in sys.argv else None
SIZE, FINE, COARSE = 1024, 5200, 1300

# Bone, its parent, the same in the library, in MakeHuman's rig, and the bone whose joint tells which way it points.
BONES = [('hips', -1, 'DEF-hips', 'pelvis', None), ('spine1', 0, 'DEF-spine.001', 'spine_01', None), ('spine2', 1, 'DEF-spine.002', 'spine_02', None), ('spine3', 2, 'DEF-spine.003', 'spine_03', None), ('neck', 3, 'DEF-neck', 'neck_01', None), ('head', 4, 'DEF-head', 'head', None)]
for s, S in (('l', 'L'), ('r', 'R')):
    k = len(BONES); BONES += [('clav_' + s, 3, 'DEF-shoulder.' + S, 'clavicle_' + s, None), ('arm_' + s, k, 'DEF-upper_arm.' + S, 'upperarm_' + s, ('DEF-forearm.' + S, 'lowerarm_' + s)), ('fore_' + s, k + 1, 'DEF-forearm.' + S, 'lowerarm_' + s, ('DEF-hand.' + S, 'hand_' + s)), ('hand_' + s, k + 2, 'DEF-hand.' + S, 'hand_' + s, ('DEF-f_middle.01.' + S, 'middle_01_' + s))]
for s, S in (('l', 'L'), ('r', 'R')):
    k = len(BONES); BONES += [('thigh_' + s, 0, 'DEF-thigh.' + S, 'thigh_' + s, ('DEF-shin.' + S, 'calf_' + s)), ('calf_' + s, k, 'DEF-shin.' + S, 'calf_' + s, ('DEF-foot.' + S, 'foot_' + s)), ('foot_' + s, k + 1, 'DEF-foot.' + S, 'foot_' + s, None), ('ball_' + s, k + 2, 'DEF-toe.' + S, 'ball_' + s, None)]
CLIPS = [('idle', 'Idle_Loop', 1), ('walk', 'Walk_Loop', 1), ('jog', 'Jog_Fwd_Loop', 1), ('sprint', 'Sprint_Loop', 1), ('jump', 'Jump_Start', 0), ('fall', 'Jump_Loop', 1), ('land', 'Jump_Land', 0), ('drive', 'Driving_Loop', 1), ('sit', 'Sitting_Idle_Loop', 1), ('talk', 'Idle_Talking_Loop', 1), ('use', 'Interact', 0), ('pick', 'PickUp_Table', 0), ('fix', 'Fixing_Kneeling', 1), ('dance', 'Dance_Loop', 1), ('push', 'Push_Loop', 1), ('swim', 'Swim_Fwd_Loop', 1), ('float', 'Swim_Idle_Loop', 1)]
TEE, KHAKI = 'clothes/', None
# name, sex, share of caucasian / asian / african, muscle and weight (-1 to 1), height (-1 to 1), how dark the skin, skins (light, dark), clothes, shoes, hair, colour of the upper clothes (hue, saturation, light), colour of the hair
PEOPLE = [
    dict(name='JACKET', sex='male', race=(.6, .15, .25), muscle=.3, weight=0, high=.04, dark=.42, skin=('young_caucasian_male', 'young_african_male'), wear='male_casualsuit05', shoes='shoes05', hair='short04', top=None, hairy=(.55, .5, .5)),
    dict(name='WHITE TEE', sex='male', race=(.5, .2, .3), muscle=.5, weight=0, high=.02, dark=.55, skin=('young_caucasian_male2', 'young_african_male'), wear='male_casualsuit06', shoes='shoes06', hair='short01', top=None, hairy=(.7, .7, .7)),
    dict(name='ROSE TEE', sex='female', race=(.6, .2, .2), muscle=.1, weight=-.2, high=.1, dark=.35, skin=('young_caucasian_female', 'young_african_female'), wear='female_casualsuit01', shoes='shoes05', hair='bob01', top=(.94, .55, 1.15), hairy=(.8, .75, .75)),
    dict(name='OFFICE', sex='female', race=(.5, .3, .2), muscle=0, weight=-.1, high=.2, dark=.28, skin=('young_asian_female', 'young_african_female'), wear='female_elegantsuit01', shoes='shoes04', hair='long01', top=None, hairy=(.6, .55, .55)),
    dict(name='SHIRT', sex='male', race=(.5, .3, .2), muscle=0, weight=.35, high=0, dark=.48, skin=('middleage_caucasian_male', 'middleage_african_male'), wear='male_casualsuit03', shoes='shoes01', hair='short02', top=None, hairy=(.5, .5, .5)),
    dict(name='MECHANIC', sex='male', race=(.6, .2, .2), muscle=.6, weight=.3, high=.1, dark=.5, skin=('middleage_asian_male', 'middleage_african_male'), wear='male_worksuit01', shoes='shoes03', hair='short03', top=None, hairy=(.45, .42, .4)),
    dict(name='SUIT', sex='male', race=(.7, .15, .15), muscle=.2, weight=.1, high=.1, dark=.38, skin=('middleage_caucasian_male', 'middleage_african_male'), wear='male_elegantsuit01', shoes='shoes04', hair='short02', top=None, hairy=(.8, .78, .75)),
    dict(name='MINT TEE', sex='female', race=(.2, .1, .7), muscle=.2, weight=0, high=.05, dark=.72, skin=('young_caucasian_female2', 'young_african_female'), wear='female_casualsuit01', shoes='shoes06', hair='ponytail01', top=(.43, .5, 1.1), hairy=(.28, .22, .2)),
    dict(name='OFFICER', sex='male', race=(.6, .1, .3), muscle=.6, weight=.1, high=.14, dark=.52, skin=('young_caucasian_male', 'young_african_male'), wear='male_casualsuit01', shoes='shoes03', hair='short04', top=(.11, .42, 1.35), low=(.10, .30, .75), hairy=(.4, .4, .4)),
]

# --- Turning ----------------------------------------------------------------------------------------------------
def qmat(q): x, y, z, w = q; return np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)], [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)], [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])
def matq(m):
    t = np.trace(m)
    if t > 0: s = math.sqrt(t + 1) * 2; return np.array([(m[2, 1] - m[1, 2]) / s, (m[0, 2] - m[2, 0]) / s, (m[1, 0] - m[0, 1]) / s, s / 4])
    i = int(np.argmax(np.diag(m))); j, k = (i + 1) % 3, (i + 2) % 3; s = math.sqrt(max(1e-9, 1 + m[i, i] - m[j, j] - m[k, k])) * 2; q = np.zeros(4); q[i] = s / 4; q[j] = (m[j, i] + m[i, j]) / s; q[k] = (m[k, i] + m[i, k]) / s; q[3] = (m[k, j] - m[j, k]) / s; return q
def unit(v): return v / max(1e-9, np.linalg.norm(v))
def between(a, b):
    a, b = unit(a), unit(b); v = np.cross(a, b); c = a @ b; k = np.array([[0, -v[2], v[1]], [v[2], 0, -v[0]], [-v[1], v[0], 0]]); return np.eye(3) + k + k @ k / (1 + c)

# --- The library of movements -------------------------------------------------------------------------------------
class Library:
    def __init__(self, path):
        g = open(path, 'rb').read(); n = struct.unpack('<I', g[12:16])[0]; self.j = json.loads(g[20:20 + n]); self.b = g[28 + n:]; j = self.j; self.nodes = j['nodes']; self.by = {k.get('name'): i for i, k in enumerate(self.nodes)}; self.up = {c: i for i, k in enumerate(self.nodes) for c in k.get('children', [])}
        sk = j['skins'][0]; inv = self.read(sk['inverseBindMatrices']).reshape(-1, 4, 4).transpose(0, 2, 1); self.rest = {self.nodes[k]['name']: np.linalg.inv(m) for k, m in zip(sk['joints'], inv)}; self.clips = {a['name']: a for a in j['animations']}
    def read(self, i):
        a = self.j['accessors'][i]; v = self.j['bufferViews'][a['bufferView']]; k = {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3, 'VEC4': 4, 'MAT4': 16}[a['type']]; t = {5126: '<f4', 5121: 'u1', 5123: '<u2', 5125: '<u4', 5122: '<i2', 5120: 'i1'}[a['componentType']]; at = v.get('byteOffset', 0) + a.get('byteOffset', 0); return np.frombuffer(self.b, t, a['count'] * k, at).reshape(a['count'], k).astype(float)
    def frames(self, name):
        """World place and turning of every node in each of thirty pictures a second."""
        a = self.clips[name]; got = {}; end = 0
        for c in a['channels']: s = a['samplers'][c['sampler']]; t = self.read(s['input'])[:, 0]; got[c['target']['node'], c['target']['path']] = (t, self.read(s['output'])); end = max(end, t[-1])
        n = int(round(end * 30)) + 1; out = []
        def at(i, path, t, rest):
            if (i, path) not in got: return np.array(rest, float)
            ts, vs = got[i, path]; k = int(np.clip(np.searchsorted(ts, t) - 1, 0, max(0, len(ts) - 2))); 
            if len(ts) == 1: return vs[0]
            f = np.clip((t - ts[k]) / max(1e-6, ts[k + 1] - ts[k]), 0, 1); p, q = vs[k], vs[k + 1]
            if path == 'rotation' and p @ q < 0: q = -q
            v = p * (1 - f) + q * f; return unit(v) if path == 'rotation' else v
        for f in range(n):
            world = {}
            def of(i):
                if i in world: return world[i]
                k = self.nodes[i]; m = np.eye(4); m[:3, :3] = qmat(at(i, 'rotation', f / 30, k.get('rotation', [0, 0, 0, 1]))) * at(i, 'scale', f / 30, k.get('scale', [1, 1, 1])); m[:3, 3] = at(i, 'translation', f / 30, k.get('translation', [0, 0, 0])); m = of(self.up[i]) @ m if i in self.up else m; world[i] = m; return m
            out.append({k: of(self.by[k]) for k in self.rest})
        return out
def turned(m): r = m[:3, :3]; return r / np.linalg.norm(r, axis=0)

# --- MakeHuman -----------------------------------------------------------------------------------------------------
def obj(path):
    v, t, f = [], [], []
    for l in open(path, encoding='utf8', errors='replace'):
        p = l.split()
        if not p: continue
        if p[0] == 'v': v.append([float(x) for x in p[1:4]])
        elif p[0] == 'vt': t.append([float(x) for x in p[1:3]])
        elif p[0] == 'f':
            c = [tuple(int(x) - 1 if x else 0 for x in (q.split('/') + [''])[:2]) for q in p[1:]]
            for k in range(1, len(c) - 1): f.append((c[0], c[k], c[k + 1]))
    return np.array(v), np.array(t) if t else np.zeros((1, 2)), np.array(f)
def groups(path):
    out, g, n = {}, None, 0
    for l in open(path):
        if l.startswith('g '): g = l.split()[1]; out[g] = set()
        elif l.startswith('f ') and g: out[g].update(int(q.split('/')[0]) - 1 for q in l.split()[1:])
    return {k: np.array(sorted(v)) for k, v in out.items()}
BASE, _, _ = obj(f'{MP}/data/3dobjs/base.obj'); CUBES = groups(f'{MP}/data/3dobjs/base.obj'); RIG = json.load(open(f'{MP}/data/rigs/standard/rig.game_engine.json')); RIG = RIG.get('bones', RIG); WEIGHT = json.load(open(f'{MP}/data/rigs/standard/weights.game_engine.json'))['weights']
RIG_EYE = int(CUBES['joint-l-eye'][0])
HEAVY = {k: np.zeros(len(BASE)) for k in RIG}
for k, v in WEIGHT.items():
    for i, w in v: HEAVY[k][i] = w
def target(name):
    d = np.zeros_like(BASE); p = f'{MP}/data/targets/macrodetails/{name}.target.gz'
    for l in gzip.open(p, 'rt'):
        q = l.split()
        if len(q) == 4 and q[0][0] != '#': d[int(q[0])] = [float(x) for x in q[1:]]
    return d
def body(p):
    s = p['sex']; v = BASE.copy()
    for r, w in zip(('caucasian', 'asian', 'african'), p['race']): v += target(f'{r}-{s}-young') * w
    def parts(x, low, high): return [('average' + low[3:], 1 - abs(x)), ((high if x > 0 else low), abs(x))]
    for m, a in parts(p['muscle'], 'minmuscle', 'maxmuscle'):
        for g, b in parts(p['weight'], 'minweight', 'maxweight'):
            if a * b > 0:
                v += target(f'universal-{s}-young-{m}-{g}') * a * b; h = p['high']
                if h: v += target(f"height/{s}-young-{m}-{g}-{'max' if h > 0 else 'min'}height") * a * b * abs(h)
                v += target(f'proportions/{s}-young-{m}-{g}-idealproportions') * a * b * .6
    return v
def fitted(path, v):
    """A thing that is described by places on the body: its corners, which places they hang on, which part of the body it hides."""
    refs, ws, ds, size, hide, mode = [], [], [], [1, 1, 1], set(), None; where = os.path.dirname(path); shape = None
    for l in open(path, encoding='utf8', errors='replace'):
        p = l.split()
        if not p or p[0][0] == '#': continue
        if p[0] in ('x_scale', 'y_scale', 'z_scale'): a = 'xyz'.index(p[0][0]); size[a] = abs(v[int(p[1])][a] - v[int(p[2])][a]) / float(p[3])
        elif p[0] == 'obj_file': shape = os.path.join(where, p[1])
        elif p[0] == 'verts': mode = 'v'
        elif p[0] == 'delete_verts': mode = 'd'
        elif p[0] == 'weights': mode = None
        elif mode == 'v' and p[0].lstrip('-').isdigit():
            if len(p) == 1: refs.append([int(p[0])] * 3); ws.append([1, 0, 0]); ds.append([0, 0, 0])
            else: refs.append([int(x) for x in p[:3]]); ws.append([float(x) for x in p[3:6]]); ds.append([float(x) for x in p[6:9]] if len(p) > 8 else [0, 0, 0])
        elif mode == 'd':
            i = 0
            while i < len(p):
                if i + 2 < len(p) and p[i + 1] == '-': hide.update(range(int(p[i]), int(p[i + 2]) + 1)); i += 3
                else: hide.add(int(p[i])); i += 1
    refs, ws, ds = np.array(refs), np.array(ws), np.array(ds); _, t, f = obj(shape); at = (v[refs] * ws[..., None]).sum(1) + ds * np.array(size); return at, t, f, refs, ws, hide

def paint(path): return np.asarray(Image.open(path).convert('RGBA')).astype(np.float32) / 255
def picture(folder, kind):
    for n in sorted(os.listdir(folder)):
        if n.endswith('.mhmat'):
            for l in open(os.path.join(folder, n), encoding='utf8', errors='replace'):
                p = l.split()
                if len(p) > 1 and p[0].lower() == kind.lower():
                    q = os.path.normpath(os.path.join(folder, ' '.join(p[1:])))
                    if os.path.exists(q): return q
    return None
def grown(folder):
    a = paint(picture(folder, 'diffuseTexture')); ao, nm = picture(folder, 'aomapTexture'), picture(folder, 'normalmapTexture'); h, w = a.shape[:2]; fit = lambda q: np.asarray(Image.open(q).convert('RGB').resize((w, h), Image.LANCZOS)).astype(np.float32) / 255
    # Folds are painted in: the picture of directions as if light fell from above, and the dark of the folds.
    if nm: n = fit(nm) * 2 - 1; a[..., :3] *= np.clip(1 + .55 * n[..., 1:2] + .12 * n[..., :1] + .5 * (n[..., 2:3] - .97), .45, 1.5)
    if ao: a[..., :3] *= .35 + .65 * fit(ao)[..., :1]
    a[..., :3] = np.clip(a[..., :3], 0, 1); return a
def dyed(rgb, how):
    """Another hue, as colourful and as light as told, with all folds."""
    h, s, l = how; grey = rgb @ np.array([.3, .59, .11]); grey = grey / max(.05, np.median(grey)) * .42 * l; k = lambda n: np.clip(np.abs((h * 6 + n) % 6 - 3) - 1, 0, 1); hue = np.stack([k(0), k(4), k(2)], -1); return np.clip(grey[..., None] * (1 - s + s * hue * 1.6), 0, 1)

# --- One person -----------------------------------------------------------------------------------------------------
lib = Library(LIB)
def joint(v, name):
    h = RIG[name]['head']; c = h.get('cube_name')
    if h.get('strategy') == 'CUBE' and c in CUBES: return v[CUBES[c]].mean(0)
    if h.get('strategy') == 'VERTEX': return v[h['vertex_index']]
    if h.get('strategy') == 'MEAN': return v[h['vertex_indices']].mean(0)
    raise ValueError(name + ' ' + str(h))
def islands(f, uv):
    """Which triangles hang together in the picture."""
    up = np.arange(len(uv)); 
    def top(i):
        while up[i] != i: up[i] = up[up[i]]; i = up[i]
        return i
    for a, b, c in f[:, :, 1]: x = top(a); up[top(b)] = x; up[top(c)] = x
    return np.array([top(a) for a in f[:, 0, 1]])
def person(p):
    v = body(p); parts = []; hidden = set(); shelf = lambda kind, n: f'{SY}/{kind}/{n}'
    def add(kind, folder, file, img, dense, top=None, low=None, alpha=0):
        at, t, f, refs, ws, hide = fitted(os.path.join(folder, file), v); parts.append(dict(kind=kind, at=at, t=t, f=f, refs=refs, ws=ws, img=img, dense=dense, top=top, low=low)); return hide
    c = shelf('clothes', p['wear']); hidden |= add('wear', c, p['wear'] + '.mhclo', grown(c), 1.0, p['top'], p.get('low')); c = shelf('clothes', p['shoes']); hidden |= add('shoes', c, p['shoes'] + '.mhclo', grown(c), .6)
    light, dark = (paint(picture(shelf('skins', s), 'diffuseTexture')) for s in p['skin']); dark = np.asarray(Image.fromarray((dark * 255).astype('u1')).resize(light.shape[1::-1], Image.LANCZOS)).astype(np.float32) / 255; skin = light * (1 - p['dark']) + dark * p['dark']; skin[..., 3] = 1
    px = 'male1591' if p['sex'] == 'male' else 'female1605'; add('skin', shelf('proxymeshes', px), px + '.proxy', skin, 1.6)
    c = shelf('hair', p['hair']); h = paint(picture(c, 'diffuseTexture')); g = h[..., :3] @ np.array([.3, .59, .11]); h[..., :3] = np.clip(h[..., :3] * .5 + g[..., None] * .5, 0, 1) * (np.array(p['hairy']) * .55); add('hair', c, p['hair'] + '.mhclo', h, 1.0)
    c = shelf('eyebrows', 'eyebrow001' if p['sex'] == 'male' else 'eyebrow006'); e = paint(picture(c, 'diffuseTexture')); e[..., :3] *= .35; add('brow', c, os.path.basename(c) + '.mhclo', e, 1.6); c = f'{SY}/eyes'; add('eye', c + '/low-poly', 'low-poly.mhclo', paint([os.path.join(r, n) for r, _, ns in os.walk(c) for n in ns if n.startswith('brown') and n.endswith('.png')][0]), 1.4)
    # What clothes hide is taken away.
    s = [q for q in parts if q['kind'] == 'skin'][0]; skin_ = CUBES['body']; _, near = cKDTree(v[skin_]).query(s['at'], k=3); gone = np.isin(skin_[near], list(hidden)).all(1); s['f'] = s['f'][~gone[s['f'][:, :, 0]].all(1)]
    # Above the ankle the trousers are; a shoe with its sock would look through them.
    s = [q for q in parts if q['kind'] == 'shoes'][0]; s['f'] = s['f'][s['at'][s['f'][:, :, 0]][..., 1].min(1) < joint(v, 'foot_l')[1] + .12]
    # One picture for everything: each piece of each picture gets its rectangle.
    rects = []
    for q in parts:
        if not len(q['f']): continue
        q['isle'] = islands(q['f'], q['t']); H, W = q['img'].shape[:2]; boxes = []
        for i in np.unique(q['isle']):
            fs = np.where(q['isle'] == i)[0]; uv = q['t'][q['f'][fs, :, 1]].reshape(-1, 2); lo, hi = uv.min(0), uv.max(0); tri = q['at'][q['f'][fs, :, 0]]; world = np.linalg.norm(np.cross(tri[:, 1] - tri[:, 0], tri[:, 2] - tri[:, 0]), axis=1).sum() / 2; u3 = q['t'][q['f'][fs, :, 1]]; flat = abs((u3[:, 1, 0] - u3[:, 0, 0]) * (u3[:, 2, 1] - u3[:, 0, 1]) - (u3[:, 1, 1] - u3[:, 0, 1]) * (u3[:, 2, 0] - u3[:, 0, 0])).sum() / 2; boxes.append([lo, hi, list(fs), world, flat])
        joined = True
        while joined:
            joined = False
            for a in range(len(boxes)):
                for b in range(a + 1, len(boxes)):
                    A, B = boxes[a], boxes[b]; o = np.minimum(A[1], B[1]) - np.maximum(A[0], B[0])
                    if (o > 0).all() and o[0] * o[1] > .3 * min(np.prod(A[1] - A[0]), np.prod(B[1] - B[0])): boxes[a] = [np.minimum(A[0], B[0]), np.maximum(A[1], B[1]), A[2] + B[2], A[3] + B[3], A[4] + B[4]]; del boxes[b]; joined = True; break
                if joined: break
        high = lambda fs: q['at'][q['f'][fs, :, 0]].reshape(-1, 3)[:, 1].mean(); waist = v[CUBES['joint-pelvis']].mean(0)[1]
        for lo, hi, fs, world, flat in boxes:
            dens = q['dense'] * math.sqrt(world / max(flat, 1e-9)); face = q['kind'] == 'skin' and high(fs) > v[CUBES['joint-neck']].mean(0)[1] if 'joint-neck' in CUBES else False; rects.append(dict(q=q, lo=lo, hi=hi, fs=np.array(fs), w=(hi[0] - lo[0]) * dens, h=(hi[1] - lo[1]) * dens, dye=q['top'] if high(fs) > waist else q['low']))
    def packed(scale):
        x = y = row = 0; order = sorted(rects, key=lambda r: -r['h'])
        for r in order:
            w, h = max(4, int(r['w'] * scale)) + 6, max(4, int(r['h'] * scale)) + 6
            if w > SIZE: return False
            if x + w > SIZE: y += row; x = row = 0
            if y + h > SIZE: return False
            r['at'] = (x + 3, y + 3, w - 6, h - 6); x += w; row = max(row, h)
        return True
    lo_, hi_ = 1, 2000
    for _ in range(24):
        mid = (lo_ + hi_) / 2
        if packed(mid): lo_ = mid
        else: hi_ = mid
    packed(lo_); sheet = np.zeros((SIZE, SIZE, 4), np.float32); sheet[..., 3] = 1; tris = []; mask = np.zeros((SIZE, SIZE), np.float32)
    for r in rects:
        q = r['q']; img = q['img']; H, W = img.shape[:2]; x, y, w, h = r['at']; lo, hi = r['lo'], r['hi']; span = np.maximum(hi - lo, 1e-5); m = 3; X = np.arange(-m, w + m); Y = np.arange(-m, h + m); u = lo[0] + (X + .5) / w * span[0]; t_ = hi[1] - (Y + .5) / h * span[1]
        k = max(1, int(round(span[0] * W / w))); im = Image.fromarray((img * 255).astype('u1')); small = np.asarray(im.resize((max(1, W // k), max(1, H // k)), Image.BOX)).astype(np.float32) / 255 if k > 1 else img; hh, ww = small.shape[:2]; px_ = np.clip(((u % 1.0000001) * ww).astype(int), 0, ww - 1); py = np.clip(((1 - (t_ % 1.0000001)) * hh).astype(int), 0, hh - 1); part = small[np.ix_(py, px_)].copy()
        if r['dye']: part[..., :3] = dyed(part[..., :3], r['dye'])
        if q['kind'] not in ('hair', 'brow'): part[..., 3] = 1
        else: part[..., 3] = np.clip(part[..., 3] * (2.6 if q['kind'] == 'hair' else 1.25), 0, 1)
        Y_, X_ = np.clip(Y + y, 0, SIZE - 1), np.clip(X + x, 0, SIZE - 1); sheet[np.ix_(Y_, X_)] = part; uv = q['t'][q['f'][r['fs'], :, 1]]; uv = np.stack([(x + (uv[..., 0] - lo[0]) / span[0] * w) / SIZE, 1 - (y + (hi[1] - uv[..., 1]) / span[1] * h) / SIZE], -1); tris.append((q, r['fs'], uv))
    # Under the hair the skin has the colour of the hair: no bald head looks through it.
    hair = [q for q in parts if q['kind'] == 'hair'][0]; near = cKDTree(hair['at'][np.unique(hair['f'][:, :, 0])]); tone = np.array(p['hairy']) * .13; crown = v[RIG_EYE][1] + .12
    for q, fs, uv in tris:
        if q['kind'] != 'skin': continue
        d, _ = near.query(q['at']); veil = np.clip((.13 - d) / .06, 0, 1) * np.clip((q['at'][:, 1] - crown + .5) / .3, 0, 1)
        for k, i in enumerate(q['f'][fs, :, 0]):
            a = veil[i]
            if a.max() <= 0: continue
            c = uv[k] * SIZE; c[:, 1] = SIZE - c[:, 1]; x0, y0 = np.maximum(np.floor(c.min(0)).astype(int) - 1, 0); x1, y1 = np.minimum(np.ceil(c.max(0)).astype(int) + 1, SIZE - 1); gx, gy = np.meshgrid(np.arange(x0, x1 + 1) + .5, np.arange(y0, y1 + 1) + .5); D = (c[1, 0] - c[0, 0]) * (c[2, 1] - c[0, 1]) - (c[2, 0] - c[0, 0]) * (c[1, 1] - c[0, 1])
            if abs(D) < 1e-6: continue
            u = ((gx - c[0, 0]) * (c[2, 1] - c[0, 1]) - (c[2, 0] - c[0, 0]) * (gy - c[0, 1])) / D; w = ((c[1, 0] - c[0, 0]) * (gy - c[0, 1]) - (gx - c[0, 0]) * (c[1, 1] - c[0, 1])) / D; m = (u > -.08) & (w > -.08) & (u + w < 1.08); f = np.clip((1 - u - w) * a[0] + u * a[1] + w * a[2], 0, 1) * .9 * m; old = np.maximum(f, mask[y0:y1 + 1, x0:x1 + 1]); mask[y0:y1 + 1, x0:x1 + 1] = old
    sheet[..., :3] = sheet[..., :3] * (1 - mask[..., None]) + tone * mask[..., None]
    # Weights, the bones of the fingers go to the hand.
    names = [b[3] for b in BONES]; index = {n: i for i, n in enumerate(names)}; W_ = np.zeros((len(BASE), len(BONES)))
    for k, w in HEAVY.items():
        j = k
        while j not in index and RIG[j].get('parent'): j = RIG[j]['parent']
        W_[:, index.get(j, 0)] += w
    J = np.array([joint(v, n) for n in names]); pos, uvs, wei, kinds = [], [], [], []
    relaxed = fingers(v)
    for q, fs, uv in tris:
        at = relaxed(q['at'], q['refs'], q['ws']); w = (W_[q['refs']] * np.abs(q['ws'])[..., None]).sum(1); w /= np.maximum(w.sum(1, keepdims=True), 1e-9)
        if q['kind'] in ('hair', 'brow', 'eye'): w[:] = 0; w[:, index['head']] = 1
        i = q['f'][fs, :, 0]; pos.append(at[i]); uvs.append(uv); wei.append(w[i]); kinds += [q['kind']] * len(fs)
    return dict(J=J, pos=np.concatenate(pos), uv=np.concatenate(uvs), w=np.concatenate(wei), kind=np.array(kinds), sheet=sheet, v=v)

REST = lib.frames('Idle_Loop')[0]
def fingers(v):
    """Hands that hang loosely: the fingers bent as in the library's standing person."""
    moves = {}
    for s, S in (('l', 'L'), ('r', 'R')):
        hand = turned(REST['DEF-hand.' + S]) @ turned(lib.rest['DEF-hand.' + S]).T
        for f, F in (('index', 'f_index'), ('middle', 'f_middle'), ('ring', 'f_ring'), ('pinky', 'f_pinky'), ('thumb', 'thumb')):
            up = (np.eye(3), np.zeros(3))
            for k in (1, 2, 3):
                n, m = f'{f}_0{k}_{s}', f'DEF-{F}.0{k}.{S}'; d = hand.T @ (turned(REST[m]) @ turned(lib.rest[m]).T); al = between(joint(v, f'middle_01_{s}') - joint(v, f'hand_{s}'), lib.rest['DEF-f_middle.01.' + S][:3, 3] - lib.rest['DEF-hand.' + S][:3, 3]); d = al.T @ d @ al; j = joint(v, n); at = up[0] @ j + up[1]; up = (d, at - d @ j); moves[n] = up
    def go(at, refs, ws):
        out = np.zeros_like(at); rest = np.ones(len(at)); a = np.abs(ws) / np.maximum(np.abs(ws).sum(1, keepdims=True), 1e-9)
        for n, (m, t) in moves.items(): w = (HEAVY[n][refs] * a).sum(1); rest -= w; out += w[:, None] * (at @ m.T + t)
        return out + rest[:, None] * at
    return go

def smooth(pos, kind):
    """Corners that stand on the same place share their light."""
    key = np.round(pos.reshape(-1, 3) * 2000).astype(np.int64); _, i = np.unique(key, axis=0, return_inverse=True); i = i.reshape(-1); n = np.cross(pos[:, 1] - pos[:, 0], pos[:, 2] - pos[:, 0]); s = np.zeros((i.max() + 1, 3)); np.add.at(s, i, np.repeat(n, 3, 0)); s /= np.maximum(np.linalg.norm(s, axis=1, keepdims=True), 1e-12); return s[i].reshape(-1, 3, 3)
def lighter(pos, uv, w, want):
    if len(pos) <= want: return pos, uv, w
    import pymeshlab as ml
    flat = pos.reshape(-1, 3); key = np.round(flat * 5000).astype(np.int64); _, first, inv = np.unique(key, axis=0, return_index=True, return_inverse=True); f = inv.reshape(-1, 3); ok = (f[:, 0] != f[:, 1]) & (f[:, 1] != f[:, 2]) & (f[:, 0] != f[:, 2]); ms = ml.MeshSet()
    with tempfile.TemporaryDirectory() as d:
        # The decimation wants a picture at the shape, any.
        Image.new('RGB', (4, 4)).save(d + '/a.png'); open(d + '/a.mtl', 'w').write('newmtl a\nmap_Kd a.png\n'); g, c = f[ok], uv[ok].reshape(-1, 2); open(d + '/a.obj', 'w').write('mtllib a.mtl\n' + ''.join('v %.7f %.7f %.7f\n' % tuple(x) for x in flat[first]) + ''.join('vt %.6f %.6f\n' % tuple(x) for x in c) + 'usemtl a\n' + ''.join('f %d/%d %d/%d %d/%d\n' % (a + 1, 3 * i + 1, b + 1, 3 * i + 2, e + 1, 3 * i + 3) for i, (a, b, e) in enumerate(g))); ms.load_new_mesh(d + '/a.obj')
    ms.apply_filter('meshing_decimation_quadric_edge_collapse_with_texture', targetfacenum=int(want), qualitythr=.4, extratcoordw=1.0, preserveboundary=True, boundaryweight=1.5, preservenormal=True); m = ms.current_mesh(); V, F, T = m.vertex_matrix(), m.face_matrix(), m.wedge_tex_coord_matrix().reshape(-1, 3, 2); d, i = cKDTree(flat).query(V, k=4); k = 1 / (d + 1e-4); k /= k.sum(1, keepdims=True); W = (w.reshape(len(flat), -1)[i] * k[..., None]).sum(1); return V[F], T, W[F]

def shape(p, want):
    """want: how many triangles in all; hair and the face keep more than the clothes."""
    pos, uv, w = [], [], []; total = len(p['pos']); share = {}
    for k in np.unique(p['kind']): share[k] = (p['kind'] == k).sum() * {'skin': 1.0, 'hair': .8, 'eye': .5, 'brow': 1.0, 'shoes': .55, 'wear': 1}.get(k, 1)
    s = sum(share.values())
    for k in share:
        if want < 2000 and k in ('eye', 'brow'): continue
        m = p['kind'] == k; a, b, c = lighter(p['pos'][m], p['uv'][m], p['w'][m], min(m.sum(), max(40, want * share[k] / s))); pos.append(a); uv.append(b); w.append(c)
    pos, uv, w = np.concatenate(pos), np.concatenate(uv), np.concatenate(w); n = smooth(pos, None); order = np.argsort(-w, axis=-1)[..., :4]; ww = np.take_along_axis(w, order, -1); ww /= np.maximum(ww.sum(-1, keepdims=True), 1e-9); b = np.round(ww * 255).astype(int); b[..., 0] += 255 - b.sum(-1)
    rows = np.concatenate([np.round(pos * 1e4), np.round(n * 127), np.round(np.clip(uv, 0, 1) * 65535), order, b], -1).reshape(-1, 16).astype(np.int64); u, inv = np.unique(rows, axis=0, return_inverse=True); return u, inv.reshape(-1, 3)

# --- Movements on these bones -------------------------------------------------------------------------------------
def moves(J, name, foot):
    fs = lib.frames(name); names = [b[2] for b in BONES]; align = []
    for b, (n, up, src, mh, aim) in enumerate(BONES): align.append(np.eye(3) if not aim else between(J[[x[3] for x in BONES].index(aim[1])] - J[b] if aim[1] in [x[3] for x in BONES] else aim_(aim[1]) - J[b], lib.rest[aim[0]][:3, 3] - lib.rest[src][:3, 3]))
    size = J[0][1] / lib.rest['DEF-hips'][1, 3]; out = []
    for f in fs:
        W = [turned(f[s]) @ turned(lib.rest[s]).T @ a for s, a in zip(names, align)]; q = []; at = []
        for b, (n, up, *_ ) in enumerate(BONES):
            r = W[b] if up < 0 else W[up].T @ W[b]; q.append(matq(r)); at.append((J[0] + (f['DEF-hips'][:3, 3] - lib.rest['DEF-hips'][:3, 3]) * size) if up < 0 else at[up] + W[up] @ (J[b] - J[up]))
        out.append((np.array(q), np.array(at), np.array(W)))
    return out
aim_ = None
def whole(p):
    q = person(p); q['name'] = p['name']; q['sex'] = p['sex']; q['all'] = len(q['pos']); sole = q['pos'][..., 1].min(); fine = dict(q, pos=(q['pos'] - [0, sole, 0]) * .1); q['lod'] = [shape(fine, n) for n in (FINE, COARSE)]; return q
def main():
    global aim_; out = io.BytesIO(); w = lambda f, *a: out.write(struct.pack('<' + f, *a)); text = lambda s: (w('B', len(s)), out.write(s.encode())); made = []
    with multiprocessing.Pool(3) as pool: made = pool.map(whole, PEOPLE, 1)
    w('4s', b'APPL'); w('BBB', len(BONES), len(CLIPS), len(made)); [w('b', b[1]) for b in BONES]
    for sex in ('male', 'female'):
        q = [x for x in made if x['sex'] == sex][0]; aim_ = lambda n, q=q: joint(q['v'], n); sole = q['pos'][..., 1].min(); q['J0'] = q['J'] - [0, sole, 0]; J = q['J0'] * .1; aim_ = lambda n, q=q, s=sole: (joint(q['v'], n) - [0, s, 0]) * .1; feet = [i for i, b in enumerate(BONES) if b[0].startswith('ball')]
        for short, name, loop in CLIPS:
            m = moves(J, name, None); n = len(m); last = n - 1 if loop else n; speed = 0
            if short in ('walk', 'jog', 'sprint'):
                P = np.array([a[1][feet] for a in m]); V = np.gradient(P[..., 2], axis=0) * 30; low = P[..., 1] < P[..., 1].min() + .03; speed = -V[low].mean()
            if sex == 'male': print(short, n, 'frames', round(float(speed), 2), 'm/s, hips', np.round(m[0][1][0], 2))
            text(short); w('HBf', last, loop, speed); prev = None
            for a in m[:last]:
                h = a[1][0]; w('3h', *[int(np.clip(round(x * 8192), -32767, 32767)) for x in (-h[0], h[1] - J[0][1], h[2])])
                for b, r in enumerate(a[0]):
                    if prev is not None and r @ prev[b] < 0: r = -r; a[0][b] = r
                    w('4h', *[int(round(x * 32767)) for x in (r[0], -r[1], -r[2], r[3])])
                prev = a[0]
        [x.update(clips=sex) for x in made if x['sex'] == sex]
    for i, q in enumerate(made):
        sole = q['pos'][..., 1].min(); J = (q['J'] - [0, sole, 0]) * .1; text(q['name']); w('B', 0 if q['sex'] == 'male' else 1); [w('3f', -a[0], a[1], a[2]) for a in J]; 
        for u, t in q['lod']:
            w('HH', len(u), len(t))
            for r in u: w('3h3b2H4B4B', int(-r[0]), int(r[1]), int(r[2]), int(-r[3]), int(r[4]), int(r[5]), int(r[6]), int(r[7]), *[int(x) for x in r[8:12]], *[int(x) for x in r[12:16]])
            for a, b, c in t: w('3H', a, c, b)
        im = Image.fromarray((np.clip(q['sheet'], 0, 1) * 255).astype('u1')); im.save(f'{GAME}/Textures/people_{i}.png', optimize=True); print(q['name'], q['all'], [(len(a), len(b)) for a, b in q['lod']], 'high', round(float(q['pos'][..., 1].max() - sole) * .1, 2), flush=True)
    open(f'{GAME}/World/people.bytes', 'wb').write(out.getvalue()); print('people.bytes', len(out.getvalue()))
if __name__ == '__main__': main()
