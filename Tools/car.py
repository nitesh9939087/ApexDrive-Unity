"""The player's car (a light shape for the race, a fine one for the garage) and the cars of the others.
python3 car.py RAW WEB/www/assets/cars OUT"""
import json, struct, sys
import numpy as np
import apx

RAW, CARS, OUT = sys.argv[1:4]; meta = json.load(open(RAW + '/meta.json'))
KIND = {5120: np.int8, 5121: np.uint8, 5122: np.int16, 5123: np.uint16, 5125: np.uint32, 5126: np.float32}

def glb(path):
    b = open(path, 'rb').read(); n = struct.unpack('<I', b[12:16])[0]; return json.loads(b[20:20 + n]), b[28 + n:]

def raw(name):
    m = meta[name]; g = lambda k, T, c: np.fromfile(f"{RAW}/{m['attr'][k]['file']}", T).reshape(-1, c)
    index = m['attr']['index']['type'] == 'Uint32Array'
    return dict(p=g('position', np.float32, 3), n=g('normal', np.float32, 3), t=g('index', np.uint32 if index else np.uint16, 3).astype(np.int64), **({'u': g('uv', np.float32, 2)} if 'uv' in m['attr'] else {}))

def fine(path):
    import DracoPy
    j, b = glb(path); out = {}
    for m in j['meshes']:
        q = m['primitives'][0]; v = j['bufferViews'][q['extensions']['KHR_draco_mesh_compression']['bufferView']]; d = DracoPy.decode(b[v.get('byteOffset', 0):v.get('byteOffset', 0) + v['byteLength']])
        o = dict(p=np.asarray(d.points, float), n=np.asarray(d.normals, float) if d.normals is not None and len(d.normals) else np.tile([0., 1., 0.], (len(d.points), 1)), t=np.asarray(d.faces).reshape(-1, 3).astype(np.int64))
        if 'TEXCOORD_0' in q['attributes']: o['u'] = np.asarray(d.tex_coord, float)
        out[m['name']] = o
    return out

def both(o):
    """Every face from both sides, for shapes that were drawn that way."""
    n = len(o['p']); return dict(p=np.r_[o['p'], o['p']], n=np.r_[o['n'], -o['n']], t=np.r_[o['t'], o['t'][:, ::-1] + n], **({'u': np.r_[o['u'], o['u']]} if 'u' in o else {}))

def put(f, name, o, grow=.05):
    # Unity looks along +z and counts the other way round.
    p, n = o['p'] * [1, 1, -1], o['n'] * [1, 1, -1]; n = n / (np.linalg.norm(n, axis=1)[:, None] + 1e-9); a = [('Position', 'f4', p), ('Normal', 's1', np.c_[n, 0 * n[:, 0]])]
    if 'u' in o:
        u = o['u']; sheet = np.floor(u[:, 0] + 1e-4); part = np.floor(u[:, 1] + 1e-4); a.append(('TexCoord0', 'f4', np.stack([u[:, 0] - sheet, 1 - (u[:, 1] - part)], 1))); a.append(('TexCoord1', 'u1', np.stack([sheet / 8, part / 8, 0 * part, 0 * part], 1)))
    a, t = apx.compact(a, o['t']); f.mesh(name, a, t[:, ::-1], grow); print(f'{name:16s} {len(t):7d} triangles', p.min(0).round(2), p.max(0).round(2))

f = apx.File(); g = fine(CARS + '/2021_redbull_rb16b.glb')
put(f, 'body', raw('group_3_0'), .3); put(f, 'glass', both(g['m_glass'])); put(f, 'shadow', g['m_shadow'], .3); put(f, 'wheelFront', raw('group_3_3')); put(f, 'wheelRear', raw('group_3_5'))
f.save(OUT + '/Car.apx')
f = apx.File(); g = fine(CARS + '/2021_redbull_rb16b_garage.glb')
put(f, 'body', g['m_body'], .3); put(f, 'glass', both(g['m_glass'])); put(f, 'wheelFront', g['m_wheel_FL']); put(f, 'wheelRear', g['m_wheel_RL'])
f.save(OUT + '/CarFine.apx')

# --- The other cars: three steps of detail. Colour (r) kind of part/16, (g) which place it slides to/4, (b) right copy, (a) roughness.
j, b = glb(CARS + '/rivals.glb'); f = apx.File()
def acc(i):
    a = j['accessors'][i]; v = j['bufferViews'][a['bufferView']]; T = np.dtype(KIND[a['componentType']]); c = dict(SCALAR=1, VEC2=2, VEC3=3, VEC4=4)[a['type']]; at = v.get('byteOffset', 0) + a.get('byteOffset', 0); st = v.get('byteStride', T.itemsize * c)
    r = np.stack([np.frombuffer(b, T, c, at + st * k) for k in range(a['count'])]).astype(float); return r / np.iinfo(T).max if a.get('normalized') else r
for node in j['nodes']:
    q = j['meshes'][node['mesh']]['primitives'][0]; A = q['attributes']; p = acc(A['POSITION']) * node['scale'] * [1, 1, -1]; n = acc(A['NORMAL']) * [1, 1, -1]; n /= np.linalg.norm(n, axis=1)[:, None]
    u, w, part, t = acc(A['TEXCOORD_0']), acc(A['TEXCOORD_1']), acc(A['_PART']), acc(q['indices']).astype(np.int64).reshape(-1, 3)
    f.mesh(node['name'], [('Position', 'f4', p), ('Normal', 's1', np.c_[n, 0 * n[:, 0]]), ('Color', 'u1', np.stack([part[:, 0] / 16, part[:, 1] / 4, part[:, 2], part[:, 3] / 255], 1)), ('TexCoord0', 'u2', np.stack([u[:, 0], 1 - u[:, 1]], 1)), ('TexCoord1', 'u2', np.stack([w[:, 0], 1 - w[:, 1]], 1))], t[:, ::-1], .1)
    print('rival', node['name'], len(t), p.min(0).round(2), p.max(0).round(2), sorted(set(part[:, 0].astype(int))))
f.save(OUT + '/Rivals.apx')
