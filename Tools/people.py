"""People of the city: the mannequins of Quaternius' Universal Animation Library (CC0), made light, dressed by colour and frozen in steps
of their walk. Each step also knows the next one, so the graphics chip can glide between them. python3 people.py UAL1.glb MANNEQUIN_F.glb OUT"""
import json, math, struct, sys
import numpy as np
from scipy.spatial import cKDTree
import fast_simplification
import apx, kit
kit.SIZE['MAT4'] = 16
WHITE = (990.5 / 1024, 1 - 990.5 / 1024)

def load(path): b = open(path, 'rb').read(); n = struct.unpack('<I', b[12:16])[0]; return json.loads(b[20:20 + n]), b[28 + n:]
def quat(q): x, y, z, w = q; return np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)], [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)], [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])
class Body:
    def __init__(self, path):
        g, b = self.g, self.b = load(path); s = g['skins'][0]; self.joints = s['joints']; self.names = [g['nodes'][j]['name'] for j in self.joints]; self.inv = kit.accessor(g, b, s['inverseBindMatrices']).reshape(-1, 4, 4).transpose(0, 2, 1).astype(float); self.up = {c: i for i, n in enumerate(g['nodes']) for c in n.get('children', [])}
        P, N, J, W, T = [], [], [], [], []; m = 0
        for q in g['meshes'][0]['primitives']: a = q['attributes']; p = kit.accessor(g, b, a['POSITION']).astype(float); P.append(p); N.append(kit.accessor(g, b, a['NORMAL']).astype(float)); J.append(kit.accessor(g, b, a['JOINTS_0']).astype(int)); W.append(kit.accessor(g, b, a['WEIGHTS_0']).astype(float)); T.append(kit.accessor(g, b, q['indices']).reshape(-1, 3).astype(int) + m); m += len(p)
        self.P, self.N, self.J, self.W, self.T = map(np.concatenate, (P, N, J, W, T))
    def pose(self, turns, moves):
        """turns: name -> matrix, moves: name -> place (only the pelvis)."""
        nodes = self.g['nodes']; done = {}
        def world(i):
            if i in done: return done[i]
            n = nodes[i]; name = n.get('name'); M = np.eye(4); M[:3, :3] = (turns[name] if name in turns else quat(n.get('rotation', (0, 0, 0, 1)))) * np.array(n.get('scale', (1, 1, 1))); M[:3, 3] = moves[name] if name in moves else n.get('translation', (0, 0, 0)); done[i] = world(self.up[i]) @ M if i in self.up else M; return done[i]
        return np.stack([world(j) for j in self.joints]) @ self.inv
def frame(g, b, name, t):
    a = next(a for a in g['animations'] if a['name'] == name); turns, moves = {}, {}; end = 0
    for c in a['channels']:
        s = a['samplers'][c['sampler']]; k = kit.accessor(g, b, s['input']).ravel(); end = max(end, k[-1]); v = kit.accessor(g, b, s['output']); n = g['nodes'][c['target']['node']]['name']; w = c['target']['path']; i = int(np.clip(np.searchsorted(k, t) - 1, 0, max(0, len(k) - 2))); f = 0 if len(k) < 2 else float(np.clip((t - k[i]) / (k[i + 1] - k[i]), 0, 1)); p, q = v[i].astype(float), v[min(i + 1, len(k) - 1)].astype(float)
        if w == 'rotation': q = -q if (p * q).sum() < 0 else q; r = p * (1 - f) + q * f; turns[n] = quat(r / np.linalg.norm(r))
        elif w == 'translation' and n == 'pelvis': moves[n] = p * (1 - f) + q * f
    return turns, moves, end

HEAD = [0, 0]   # its highest point, its middle
root = lambda *c: tuple(math.sqrt(x) for x in c)
def dress(name, lead, p, woman):
    """Kind of part: 8 trousers, 9 skin, 10 hair, 0 shirt (painted), shoes dark."""
    if lead in ('Head', 'neck_01'):
        down = HEAD[0] - p[1]; hair = down < .055 or (p[2] < HEAD[1] + (.012 if woman else -.002) and down < (.30 if woman else .165)) or (woman and down < .10 and p[2] < HEAD[1] + .045); return 10 if hair and (lead == 'Head' or woman) else 9
    if lead.startswith(('hand', 'index', 'middle', 'ring', 'pinky', 'thumb')): return 9
    if lead.startswith('lowerarm'): return 9 if woman else 0
    if lead.startswith(('foot', 'ball')): return 11
    if lead.startswith(('pelvis', 'thigh', 'calf')): return 8
    return 0
out = apx.File(); man = Body(sys.argv[1]); woman = Body(sys.argv[2]); A, B = man.g, man.b; info = {}
for who, body in (('m', man), ('f', woman)):
    P, inv = np.unique(np.round(body.P, 5), axis=0, return_inverse=True); T = inv.ravel()[body.T]; T = T[(T[:, 0] != T[:, 1]) & (T[:, 1] != T[:, 2]) & (T[:, 0] != T[:, 2])]; hands = np.array([n.startswith(('index', 'middle', 'ring', 'pinky', 'thumb')) for n in body.names]); v, t = fast_simplification.simplify(P.astype(np.float32), T.astype(np.int32), target_reduction=1 - 820 / len(T), agg=6); v = v.astype(float)
    # Weights of the nearest points of the full body.
    tree = cKDTree(body.P); d, near = tree.query(v, k=3); w = 1 / (d + 1e-4); w /= w.sum(1, keepdims=True); S = np.zeros((len(v), len(body.names)))
    for k in range(3):
        for c in range(4): np.add.at(S, (np.arange(len(v)), body.J[near[:, k], c]), w[:, k] * body.W[near[:, k], c])
    S /= S.sum(1, keepdims=True); lead = S.argmax(1)
    if who == 'm': print(who, 'points', len(v), 'triangles', len(t), 'height', v.max(0).round(2), v.min(0).round(2))
    q = v[lead == body.names.index('Head')]; HEAD[:] = q[:, 1].max(), (q[:, 2].max() + q[:, 2].min()) / 2; face = [np.bincount([dress(who, body.names[lead[i]], v[i], who == 'f') for i in tri]).argmax() for tri in t]; face = np.array(face); hair = np.unique(t[face == 10]); c = np.array([0, 1.62, 0]); v2 = v.copy(); v2[hair] += (v[hair] - c) / np.linalg.norm(v[hair] - c, axis=1, keepdims=True) * (.014 if who == 'm' else .024)
    # Loose corners where the clothes change.
    key = t.ravel() * 16 + np.repeat(face, 3); _, one, tri = np.unique(key, return_index=True, return_inverse=True); src = t.ravel()[one]; kind = np.repeat(face, 3)[one]; tri = tri.reshape(-1, 3); print(who, 'corners', len(src))
    def posed(name, at):
        turns, moves, end = frame(A, B, name, at)
        M = body.pose(turns, moves); q = np.c_[v2, np.ones(len(v2))]; return np.einsum('vj,jab,vb->va', S, M, q)[:, :3], end
    def normals(p): n = np.zeros_like(p); f = np.cross(p[t[:, 1]] - p[t[:, 0]], p[t[:, 2]] - p[t[:, 0]]); [np.add.at(n, t[:, k], f) for k in range(3)]; return n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9)
    for name, clip, steps in (('walk', 'Walk_Loop', 8), ('run', 'Jog_Fwd_Loop', 6), ('idle', 'Idle_Loop', 1)):
        _, end = posed(clip, 0); poses = [posed(clip, end * k / steps)[0] for k in range(steps)]; low = min(p[:, 1].min() for p in poses)
        if name != 'idle': foot = np.array([p[lead == body.names.index('foot_l')].mean(0) for p in poses]); fw = np.diff(np.r_[foot, foot[:1]], axis=0)[:, 2] / (end / steps); info[who + name] = (round(float(end), 3), round(float(-np.sort(fw)[:steps // 2 - 1].mean()), 2))
        for k, p in enumerate(poses):
            p = p - [0, low, 0]; q = poses[(k + 1) % steps] - [0, low, 0]; n = normals(p); mir = np.array([-1, 1, 1]); a = .55 + .45 * np.clip(p[:, 1] / .9, 0, 1); C = np.ones((len(src), 4)); C[:, 3] = .85; C[kind == 11, :3] = root(.03, .028, .026); C[kind == 9, 3] = .6
            O = np.zeros((len(src), 4)); O[:, 2] = kind == 0; O[:, 3] = np.where(np.isin(kind, (8, 9, 10)), kind, 0) / 16
            out.mesh(f'{who}{name}/{k}', [('Position', 'f4', (p * mir)[src]), ('Normal', 's1', np.c_[(n * mir)[src], a[src]]), ('Color', 'u1', C), ('TexCoord0', 'f2', np.tile(WHITE, (len(src), 1))), ('TexCoord1', 'u1', O), ('TexCoord2', 'f2', np.zeros((len(src), 2))), ('TexCoord3', 'f2', np.c_[((q - p) * mir)[src], np.zeros(len(src))])], tri[:, ::-1], .5)
print(info, round(out.save(sys.argv[3] + '/People.apx') / 1e6, 2), 'MB', len(out.meshes))
