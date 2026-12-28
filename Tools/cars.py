"""The closed cars of the garage: free models (see Credits in README.md) made light enough for a phone.
python3 cars.py MODELS OUT [car ...] [-v]      needs numpy scipy numba meshoptimizer pillow

MODELS holds one folder for each source as plain glTF, without Draco (gltf-transform copies one that way). For each car it writes
  body         for the player's own car, about as heavy as a third of the Formula car, without what nobody can see
  wheelF/R     one wheel around its hub, its outer side to the right; holdF/R: the brake, which does not turn
  near mid far the car of another driver in one piece, wheels included
n.w: sky that a corner sees; colour: root of the light, roughness; look: metal, lacquer, share of the paint, kind / 16.
kind: 1 front lamp, 2 rear lamp, 3 turn lamp, 4 glass, 5 second paint, 8 9 10 11 wheels front left, front right, rear left, rear right, 12 to 15 the same in the second paint."""
import ctypes, json, math, os, sys
import numpy as np
from numba import njit
from scipy.spatial import cKDTree
import meshoptimizer as mo
import apx

from meshoptimizer.simplifier import lib
_f, _u, _n = ctypes.POINTER(ctypes.c_float), ctypes.POINTER(ctypes.c_uint), ctypes.c_size_t; fewer = lib.meshopt_simplifyWithAttributes; fewer.argtypes = [_u, _u, _n, _f, _n, _n, _f, _n, _f, _n, ctypes.c_void_p, _n, ctypes.c_float, ctypes.c_uint, _f]; fewer.restype = _n
def simplify(t, p, m, weights, want, error, options):
    t, p, m, w = t.astype(np.uint32).ravel(), np.ascontiguousarray(p, np.float32), np.ascontiguousarray(m, np.float32), np.asarray(weights, np.float32); out = np.zeros(len(t), np.uint32)
    n = fewer(out.ctypes.data_as(_u), t.ctypes.data_as(_u), len(t), p.ctypes.data_as(_f), len(p), 12, m.ctypes.data_as(_f), 4 * m.shape[1], w.ctypes.data_as(_f), len(w), None, int(want) * 3, error, options, None); return out[:n].reshape(-1, 3).astype(np.int64)

# --- Reading --------------------------------------------------------------------------------------------
TYPES = {5126: np.float32, 5125: np.uint32, 5123: np.uint16, 5121: np.uint8, 5122: np.int16, 5120: np.int8}; SIZE = {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3, 'VEC4': 4}
def accessor(g, blob, i):
    a = g['accessors'][i]; v = g['bufferViews'][a['bufferView']]; t = TYPES[a['componentType']]; n = SIZE[a['type']]; at = v.get('byteOffset', 0) + a.get('byteOffset', 0); step = v.get('byteStride', 0) or n * t().itemsize
    raw = np.frombuffer(blob, np.uint8, step * (a['count'] - 1) + n * t().itemsize, at); idx = np.arange(a['count'])[:, None] * step + np.arange(n * t().itemsize); out = raw[idx].copy().view(t).reshape(-1, n); return out / np.iinfo(t).max if a.get('normalized') else out
def matrix(n):
    if 'matrix' in n: return np.array(n['matrix'], float).reshape(4, 4).T
    M = np.eye(4); x, y, z, w = n.get('rotation', [0, 0, 0, 1]); R = np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)], [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)], [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]]); M[:3, :3] = R * np.array(n.get('scale', [1, 1, 1])); M[:3, 3] = n.get('translation', [0, 0, 0]); return M
def read(path):
    """All parts where they stand in the car, x to the right, z ahead, corners as Unity wants them."""
    here = os.path.dirname(path); g = json.load(open(path)); blob = open(os.path.join(here, g['buffers'][0]['uri']), 'rb').read(); out = []
    def picture(q):
        if 'baseColorTexture' not in q: return None
        t = g['textures'][q['baseColorTexture']['index']]; return os.path.join(here, g['images'][t.get('source', t.get('extensions', {}).get('EXT_texture_webp', {}).get('source', 0))]['uri'])
    def walk(i, M, up):
        n = g['nodes'][i]; W = M @ matrix(n); name = up + '/' + n.get('name', '')
        for p in g['meshes'][n['mesh']]['primitives'] if 'mesh' in n else []:
            a = p['attributes']; v = accessor(g, blob, a['POSITION']).astype(float) @ W[:3, :3].T + W[:3, 3]; m = accessor(g, blob, a['NORMAL']).astype(float) @ np.linalg.inv(W[:3, :3]); m /= np.maximum(np.linalg.norm(m, axis=1, keepdims=True), 1e-9)
            t = accessor(g, blob, p['indices']).reshape(-1, 3).astype(np.int64) if 'indices' in p else np.arange(len(v)).reshape(-1, 3); mat = g['materials'][p['material']]; t = t[:, ::-1] if np.linalg.det(W[:3, :3]) > 0 else t
            out.append(dict(name=name, mat=mat.get('name', ''), v=v * [-1, 1, 1], n=m * [-1, 1, 1], t=t, u=accessor(g, blob, a['TEXCOORD_0']).astype(float) if 'TEXCOORD_0' in a else None, c=accessor(g, blob, a['COLOR_0']).astype(float)[:, :3] if 'COLOR_0' in a else None, pic=picture(mat.get('pbrMetallicRoughness', {}))))
        for c in n.get('children', []): walk(c, W, name)
    for r in g['scenes'][g.get('scene', 0)]['nodes']: walk(r, np.eye(4), '')
    return out

# --- Looks: colour as light, roughness, metal, lacquer, share of the paint, kind ---------------------------------
L = dict(paint=(1, 1, 1, .30, 0, 1, 1, 0), second=(1, 1, 1, .30, 0, 1, 1, 5), carbon=(.016, .016, .018, .36, 0, .55, 0, 0), black=(.012, .012, .013, .55, 0, .12, 0, 0), matt=(.010, .010, .011, .85, 0, 0, 0, 0), glass=(.005, .006, .008, .05, 0, 1, 0, 4), gloss=(.012, .012, .014, .30, 0, .9, 0, 0),
         chrome=(.72, .72, .74, .12, 1, 0, 0, 0), alu=(.36, .36, .38, .34, 1, 0, 0, 0), steel=(.12, .12, .125, .42, .9, 0, 0, 0), engine=(.20, .20, .21, .45, .8, 0, 0, 0), rim=(.055, .055, .06, .30, .8, .4, 0, 0), silver=(.55, .55, .57, .24, 1, .3, 0, 0), white=(.75, .75, .74, .32, 0, .8, 0, 0),
         tyre=(.018, .018, .019, .84, 0, 0, 0, 0), disc=(.32, .31, .30, .40, 1, 0, 0, 0), brake=(.50, .02, .012, .38, 0, .7, 0, 0), front=(.62, .65, .68, .12, .1, 1, 0, 1), rear=(.30, .006, .006, .16, 0, 1, 0, 2), turn=(.55, .20, .01, .2, 0, 1, 0, 3), seat=(.03, .03, .032, .9, 0, 0, 0, 0))
NAMES = list(L); TABLE = np.array([L[k] for k in NAMES], float); ID = {k: i for i, k in enumerate(NAMES)}

def tint(q):
    """Colour of each triangle in the picture of its material."""
    from PIL import Image
    im = np.asarray(Image.open(q['pic']).convert('RGB'), np.float32) / 255.; h, w = im.shape[:2]; u = q['u'][q['t']]; got = []
    for a in ((1 / 3, 1 / 3, 1 / 3), (.6, .2, .2), (.2, .6, .2), (.2, .2, .6)): p = (u * np.array(a)[None, :, None]).sum(1) % 1; got.append(im[np.minimum((p[:, 1] * h).astype(int), h - 1), np.minimum((p[:, 0] * w).astype(int), w - 1)])
    return np.median(got, 0)

# Which look a part has. A function of car, part gives a name, an array of names for its triangles, or None: leave it out.
def by(table, default='black'):
    def f(q):
        for k, v in table:
            if q['mat'].startswith(k): return v
        return default
    return f

def goblin(q):
    # The dark glass over its rear lamps goes: glass is not see-through here, and one could not see it brake.
    if q['mat'] == 'car_glass': q['t'] = q['t'][q['v'][q['t']][:, :, 2].mean(1) > -1.9]
    return by([('car_paint', 'paint'), ('car_body', 'gloss'), ('car_mirror', 'chrome'), ('car_metal', 'steel'), ('car_headlights', 'front'), ('car_taillights', 'rear'), ('car_glass', 'glass'), ('metal', 'rim'), ('tire', 'tyre')])(q)
def abyss(q):
    if q['mat'] == 'CarPaintMain': return 'paint' if q['name'].rsplit('_', 1)[-1] in ('48', '55', '67', '78') else 'carbon'
    return by([('CarPaintSecondary', 'second'), ('Carbon', 'carbon'), ('Glass', 'glass'), ('RedTint', 'rear'), ('TailLight', 'rear'), ('Headlight', 'front'), ('ReverseLight', 'white'), ('Chrome', 'chrome'), ('Mirror', 'chrome'), ('AluminumInterior', None), ('Interior', None), ('SteeringWheel', None), ('Sticker', None), ('Aluminum', 'steel'), ('EngineMetal', 'engine'), ('DarkMetal', 'steel'), ('LightMetal', 'alu'), ('EngineCover', 'black'), ('Radiator', 'matt'), ('Suspension', None), ('RimAccent', 'second'), ('RimMain', 'silver'), ('RimSecondary', 'gloss'), ('TireTread', 'tyre'), ('Black', 'black')])(q)
def concept(q):
    if any(s in q['name'].rsplit('/', 1)[-1] for s in ('Wiper', 'Interior', 'Steering', 'License')) or 'License' in q['mat']: return None
    # Its rear lamps hide in a slot below the window. One follows this car for a whole race, so a light strip runs across the tail.
    if q['name'].endswith('BodyRearPanelsColor1'):
        back = lambda c: (c[:, :, 2].max(1) < -1.70) & (np.abs(c[:, :, 0]).min(1) < .87)
        for axis, at in ((1, .690), (1, .716), (1, .756), (1, .782), (0, -.84), (0, .84), (0, -.80), (0, .80)): cut(q, axis, at, back)
        c = q['v'][q['t']]; m = c.mean(1); inside = lambda x, y0, y1: back(c) & (np.abs(m[:, 0]) < x) & (m[:, 1] > y0) & (m[:, 1] < y1); return np.where(inside(.80, .716, .756), 'rear', np.where(inside(.84, .690, .782), 'gloss', 'paint'))
    return by([('Paint 1', 'paint'), ('Paint 2', 'second'), ('Glass', 'glass'), ('Rim1', 'rim'), ('Rim2', 'silver'), ('Tire', 'tyre'), ('Headlight', 'front'), ('Brakelight', 'rear'), ('Signal', 'turn'), ('Mirror', 'chrome'), ('Mechanical', 'black'), ('Hardware', 'alu'), ('Disc', 'disc'), ('Brake', 'brake')])(q)
def cheetah(q):
    if q['mat'] == 'Cheetah_Glass' and '/nose' in q['name']: return 'front'
    if q['mat'] != 'Cheetah_Textures': return by([('paint', 'paint'), ('Cheetah_Black', 'matt'), ('Cheetah_Plastic', 'black'), ('Cheetah_Chrome', 'silver'), ('Cheetah_Glass_Red', 'rear'), ('Cheetah_Glass', 'glass')])(q)
    c = tint(q); red = c[:, 0] > c[:, 1:].max(1) + .25; light = c.max(1); return np.where(red, 'brake', np.where(light < .22, 'black', np.where(light < .5, 'steel', 'alu')))
def coupe(q):
    if q['mat'] == 'paint': c = tint(q); red = c[:, 0] > c[:, 1:].max(1) + .15; light = c.max(1); return np.where(red, 'paint', np.where(light > .62, 'white', np.where(light > .4, 'front', 'gloss')))
    if q['mat'] == 'wheel-brake-disc': c = tint(q); red = c[:, 0] > c[:, 1:].max(1) + .15; return np.where(red, 'brake', np.where(np.abs(c[:, 2] - c[:, 0]) < .04, 'disc', 'silver'))
    return by([('interior', None), ('media', None), ('mechanics', 'steel'), ('Glass_-_Red', 'rear'), ('Glass_-_Clear', 'front'), ('Glass_ext', 'glass'), ('mirror', 'chrome'), ('tire', 'tyre'), ('front-grille', 'matt'), ('black-metal', 'black'), ('Rubber', 'matt'), ('wiper', None)])(q)
def cut(q, axis, at, which):
    """Cuts triangles along a plane, so that a colour ends in a clean line there."""
    c = q['v'][q['t']]; d = c[:, :, axis] - at; far = (d > 1e-5).any(1) & (d < -1e-5).any(1) & which(c); v, n, t = [q['v']], [q['n']], [q['t'][~far]]; m = len(q['v'])
    for i in np.where(far)[0]:
        s = d[i] > 0; j = int(np.argmax(s if s.sum() == 1 else ~s)); a, b, e = q['t'][i][[j, (j + 1) % 3, (j + 2) % 3]]; da, db, de = d[i][[j, (j + 1) % 3, (j + 2) % 3]]; f, g = da / (da - db), da / (da - de)
        for k, to in ((q['v'], v), (q['n'], n)): to.append(np.stack([k[a] + (k[b] - k[a]) * f, k[a] + (k[e] - k[a]) * g]).astype(k.dtype))
        t.append(np.array([[a, m, m + 1], [m, b, e], [m, e, m + 1]], q['t'].dtype)); m += 2
    q.update(v=np.concatenate(v), n=np.concatenate(n), t=np.concatenate(t), c=None)
def vanguard(q): return by([('paint', 'paint'), ('CarGlass', 'glass'), ('Shiny_Metal.001', 'chrome'), ('Shiny_Metal', 'chrome'), ('Metallic_White', 'second'), ('Palubovka', 'matt'), ('Interier', None), ('Wood', None), ('Mirror', 'chrome'), ('material_0', None), ('Yellow_E', 'front'), ('White_E', 'front'), ('Red_E', 'rear')])(q)
def proto(q):
    if q['name'].startswith('/far'): return None
    # Its fin, a band over the roof and the ends of its wing wear the second colour.
    if q['mat'] == 'body':
        for x in (-.1, .1): cut(q, 0, x, lambda c: (c[:, :, 1].min(1) > .7) & (c[:, :, 2].min(1) > -.34))
        cut(q, 2, -1.91, lambda c: np.abs(c[:, :, 0]).min(1) > .90); c = q['v'][q['t']]; m = c.mean(1); x = np.abs(c[:, :, 0])
        return np.where((x.max(1) < .012) & (m[:, 1] > .3) | (x.max(1) < .101) & (c[:, :, 1].min(1) > .7) & (c[:, :, 2].min(1) > -.34) | (x.min(1) > .90) & (c[:, :, 2].max(1) < -1.90), 'second', 'paint')
    if q['c'] is not None: c = q['c'][q['t']].mean(1).max(1); return np.where(c < .12, 'tyre', np.where(c < .3, 'rim', 'silver'))
    return by([('light', 'front'), ('body', 'paint'), ('glass', 'glass'), ('dark', 'carbon'), ('taillight', 'rear')])(q)

# The five by vinish.dev name what each part is made of. What is inside the car is left out: the glass is dark here.
INSIDE = 'Skin Seat Carpet Headliner Belt Trim Screen Speaker Pedal Wood Boot_ Bay Engine Hose Reservoir Fluid Radiator Spring Damper Pad Wiper Plate Mirror_Case Frit Bolt Cast Chassis'.split()
def lamps(parts):
    """Glass is not see-through here, so what stands behind the glass of a lamp only costs triangles and comes through at its edges."""
    for outer, inner in (('Lens_Red', ('Lamp_RedDark',)), ('Lens', ('LED', 'Projector', 'Lamp_Wall'))):
        glass = cKDTree(np.concatenate([sampled(q['v'], q['t'], .01)[0] for q in parts if q['mat'] == outer]))
        for q in parts:
            if q['mat'] in inner: q['t'] = q['t'][glass.query(q['v'][q['t']].mean(1))[0] > .06]
    return [q for q in parts if len(q['t']) and q['mat'] != 'LED_Red']
def vinish(q):
    if any(q['mat'].startswith(k) for k in INSIDE): return None
    if q['mat'] == 'Chrome' and q['v'][:, 1].max() > .9: return np.where(q['v'][q['t']].mean(1)[:, 1] > .93, 'gloss', 'chrome')        # the thin frames of its windows
    return by([('Paint_Black', 'second'), ('Paint', 'paint'), ('Glass', 'glass'), ('Lens_Red', 'rear'), ('Lamp_RedDark', 'rear'), ('Reflector', 'brake'), ('Lens', 'front'), ('LED', 'front'), ('Projector', 'front'), ('Lamp_Amber', 'turn'), ('Lamp', 'gloss'), ('Chrome_Dark', 'steel'), ('Chrome', 'chrome'), ('Mirror', 'chrome'), ('Alloy_Dark', 'rim'), ('Alloy_Gun', 'rim'), ('Alloy_Black', 'gloss'), ('Alloy', 'silver'), ('Disc_Hat', 'steel'), ('Disc', 'disc'), ('Caliper', 'brake'), ('Tyre', 'tyre'), ('Tread', 'tyre'), ('Sidewall', 'tyre'), ('Exhaust', 'alu'), ('Alu', 'alu'), ('Steel', 'steel'), ('Bolt', 'steel'), ('Carbon', 'carbon'), ('Piano', 'gloss'), ('Cap', 'gloss'), ('Gap', 'matt'), ('Seal', 'gloss'), ('Under', 'matt'), ('Arch', 'matt'), ('Mesh', 'matt'), ('Dark', 'matt')])(q)
def azura(q):
    if q['mat'] == 'Azura_Plastic': q['t'] = q['t'][q['v'][q['t']][:, :, 1].max(1) < (1.33 if '/roof' in q['name'] else 9)]      # its aerial
    if q['mat'] == 'Azura_Glass' and ('/nose' in q['name'] or '/tail' in q['name']): return 'front' if '/nose' in q['name'] else 'rear'
    if q['mat'] == 'Azura_Textures': c = tint(q); red = c[:, 0] > c[:, 1:].max(1) + .25; return np.where(red, 'brake', 'disc' if '/wheel' in q['name'] else 'matt')
    return by([('paint', 'paint'), ('Azura_Tire', 'tyre'), ('Azura_Black', 'matt'), ('Azura_Glass_Orange', 'turn'), ('Azura_Glass_Red', 'rear'), ('Azura_Glass', 'glass'), ('Azura_Alloy', 'silver'), ('Azura_Chrome', 'chrome')])(q)
def kiri(q):
    if q['mat'].startswith(('UCB_Interiors', 'Carbadges', 'Numberplates')) or q['mat'] == 'UCB_BOTTOM' and '/wheel' in q['name']: return None
    if q['mat'] == 'RB1c_Tire_1k': c = tint(q); red = c[:, 0] > c[:, 1:].max(1) + .15; return np.where(red, 'brake', np.where(c.max(1) > .22, 'silver', 'tyre'))
    if q['mat'].startswith('UCB_Lights'):
        m = q['v'][q['t']].mean(1); c = tint(q); orange = (c[:, 0] > .35) & (c[:, 1] > c[:, 2] * 1.6) & (c[:, 1] > c[:, 0] * .4); return np.where((m[:, 1] > .74) & (np.abs(m[:, 2]) < 1.7), 'glass', np.where(orange, 'turn', np.where(m[:, 2] > 0, 'front', 'rear')))
    return by([('paint', 'paint'), ('UCB_BOTTOM', 'matt')])(q)
def comet(q):
    if q['mat'] == 'Material.213' and '/wheel' in q['name']: return None
    if q['mat'] == 'Material.214' and '/door' in q['name']: return np.where(q['v'][q['t']].mean(1)[:, 1] > .74, 'glass', 'carbon')
    # Its rear lamps are two slivers at the ends of a dark band: a light strip runs through that band. The plates in front are dark.
    if q['mat'] == 'Material.213' and '/tail' in q['name']:
        back = lambda c: (c[:, :, 2].max(1) < -1.94) & (c[:, :, 1].min(1) > .5)
        for at in (.622, .652): cut(q, 1, at, back)
        c = q['v'][q['t']]; m = c.mean(1); return np.where(back(c) & (m[:, 1] > .622) & (m[:, 1] < .652), 'rear', 'matt')
    if q['mat'] == 'paint' and '/nose' in q['name']: c = q['v'][q['t']]; return np.where((np.abs(c[:, :, 0]).max(1) < .3) & (c[:, :, 1].max(1) < .5) & (c[:, :, 1].min(1) > .2) & (c[:, :, 2].min(1) > 2), 'black', 'paint')
    return by([('paint', 'paint'), ('Material.213', 'matt'), ('Material.214', 'gloss'), ('Material.216', 'glass'), ('Material.215', 'front'), ('Material.211', None), ('light', None), ('Material.210', None), ('brake', 'rear'), ('Material.212', 'alu'), ('Material.228', 'tyre'), ('Material.227', 'silver')])(q)
def zero(q):
    if q['mat'] == 'red_deco': return np.where(q['v'][q['t']].mean(1)[:, 2] < -1.9, 'rear', 'second')
    return 'gloss' if q['mat'] == 'glass' and '/wheel' in q['name'] else by([('paint', 'paint'), ('plastic_smooth', 'black'), ('glass', 'glass'), ('grill', 'matt'), ('blocker', 'matt'), ('lights', 'front'), ('taillights', 'rear'), ('tire_protector', 'tyre'), ('rubber', 'tyre'), ('rims', 'rim')])(q)

def number(q): return int((q['mat'].rsplit('_', 1)[-1]).replace('leather', '0') or 0) if q['mat'] != 'steer_circle_leather' else -1
def skins(parts):
    """The Aventador has whole black shells right below its panels. What lies that near below them would come through when both lose triangles."""
    outer = cKDTree(np.concatenate([sampled(q['v'], q['t'], .012)[0] for q in parts if number(q) in (7, 69, 72, 15)]))
    for q in parts:
        if number(q) in (9, 11, 41): q['t'] = q['t'][outer.query(q['v'][q['t']].mean(1))[0] > (.045 if number(q) == 9 else .012)]
    return [q for q in parts if len(q['t'])]
def aventador(q):
    k = number(q); front = q['v'][:, 2].mean() > 0
    if k == -1: return 'chrome' if front else None
    for look, those in dict(paint=(7, 69), gloss=(11, 67, 41, 10 ** 6), matt=(9, 24, 1, 2, 17, 33), carbon=(72,), glass=(15,), alu=(10,), rear=(37, 16, 32, 86), front=(13, 18, 12, 89), turn=(8,), chrome=(70,), rim=(82, 31), tyre=(83, 84), disc=(79, 85), brake=(73,), steel=(77, 78, 81)).items():
        if k in those: return look
    return None

one = lambda *names: (lambda q: any(n in q['name'] for n in names))
BIG = (18000, 14700, 2600, 700)
CARS = {
    'goblin': dict(body=['goblin_chassis', 'goblin_windows'], look=goblin, edges=38, up=.35, scale=.95, wheels=[('goblin_wheel', (.86, .35, 1.30), -1), ('goblin_rear_wheel', (.95, .35, -1.44), -1)]),
    'abyss': dict(body=['tokii_abyss_chassis', 'tokii_abyss_windows'], look=abyss, layers=True, edges=36, up=.35, scale=.90, wheels=[('tokii_abyss_front_wheel', (.93, .35, 1.43), -1), ('tokii_abyss_rear_wheel', (.98, .35, -1.53), -1)]),
    'concept': dict(body=['CarConcept'], look=concept, edges=40, scale=.97, wheel=one('/WheelRearR'), other=one('/WheelRearL', '/WheelFront'), brake=one('BrakePad'), front=(.982, None, 1.4835)),
    'cheetah': dict(body=['gn_cheetah'], look=cheetah, edges=34, round=[(.837, .3105, 1.1865, .3105), (.88, .3105, -1.2405, .3105)]),
    'coupe': dict(body=['gn_gt-coupe'], look=coupe, edges=40, wheel=one('/wheel.front.R', '/wheel.rear.R'), other=one('/wheel.')),
    'vanguard': dict(body=['gn_vanguard'], look=vanguard, edges=38, round=[(.8485, .3485, 1.43, .3485), (.8485, .3485, -1.469, .3485)]),
    'proto': dict(body=['pe_lmp2'], look=proto, edges=34, turn=True, wheel=one('/wheel_fr', '/wheel_rr'), other=one('/wheel_', '/brakes')),
    'muscle': dict(body=['vin_muscle'], look=vinish, first=lamps, budget=BIG, edges=36, wheel=one('/Wheel_FR', '/Wheel_RR'), other=one('/Wheel_', '/Steering_Wheel')),
    'volta': dict(body=['vin_electric'], look=vinish, first=lamps, budget=BIG, edges=36, wheel=one('/Wheel_FR', '/Wheel_RR'), other=one('/Wheel_', '/Steering_Wheel')),
    'regent': dict(body=['vin_tourer'], look=vinish, first=lamps, budget=BIG, edges=36, wheel=one('/Wheel_FR', '/Wheel_RR'), other=one('/Wheel_', '/Steering_Wheel')),
    'kestrel': dict(body=['vin_rear'], look=vinish, first=lamps, budget=BIG, edges=36, wheel=one('/Wheel_FR', '/Wheel_RR'), other=one('/Wheel_', '/Steering_Wheel')),
    'talon': dict(body=['vin_mid'], look=vinish, first=lamps, budget=BIG, edges=36, wheel=one('/Wheel_FR', '/Wheel_RR'), other=one('/Wheel_', '/Steering_Wheel')),
    'azura': dict(body=['gn_azura'], look=azura, edges=36, round=[(.74, .3505, 1.2555, .3505), (.74, .3505, -1.3195, .3505)]),
    'kiri': dict(body=['gn_kiri'], look=kiri, edges=36, wheel=one('/wheel.front.R', '/wheel.rear.R'), other=one('/wheel.')),
    'comet': dict(body=['gn_sport-lp'], look=comet, edges=50, wheel=one('/wheel.front.R', '/wheel.rear.R'), other=one('/wheel.')),
    'aventador': dict(body=['aventador'], look=aventador, first=skins, budget=(24000, 17000, 2800, 800), rare=1, edges=36, wheel=lambda q: number(q) in (82, 83, 84, 79, 85, 73, 77, 78, 81) and q['v'][:, 0].mean() > 0, other=lambda q: number(q) in (82, 83, 84, 79, 85, 73, 77, 78, 81) or 'wheel_logo' in q['name'], brake=lambda q: number(q) == 73),
    'zero': dict(body=['velo_050'], look=zero, scale=.95, budget=(24000, 17000, 2800, 800), edges=36, wheel=one('/wheel.front.R', '/wheel.rear.R'), other=one('/wheel.')),
}

@njit(cache=True)
def crease(tri, fn, area, start, faces, inv, least):
    out = np.zeros((len(tri), 3, 3))
    for i in range(len(tri)):
        for j in range(3):
            q = inv[tri[i, j]]
            for k in range(start[q], start[q + 1]):
                f = faces[k]
                if fn[i, 0] * fn[f, 0] + fn[i, 1] * fn[f, 1] + fn[i, 2] * fn[f, 2] >= least: out[i, j] += fn[f] * area[f]
    return out
def rounded(P, T, angle):
    """New directions: a corner takes the mean of all triangles around its place that do not turn away by more than this angle. For models that come with edges everywhere."""
    key = np.round(P * 5000).astype(np.int64); _, inv = np.unique(key, axis=0, return_inverse=True); inv = inv.ravel(); c = P[T]; fn = -np.cross(c[:, 1] - c[:, 0], c[:, 2] - c[:, 0]); area = np.linalg.norm(fn, axis=1); fn /= np.maximum(area, 1e-12)[:, None]; at = inv[T].ravel(); order = np.argsort(at, kind='stable'); start = np.searchsorted(at[order], np.arange(inv.max() + 2)); n = crease(T, fn, area, start, order // 3, inv, math.cos(math.radians(angle))).reshape(-1, 3)
    return c.reshape(-1, 3), n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12), np.arange(len(T) * 3).reshape(-1, 3)

def gather(parts, look):
    """One heap of triangles: corners' places and directions, look of each triangle."""
    P, N, T, K, m = [], [], [], [], 0
    for q in parts:
        k = look(q)
        if k is None: continue
        P.append(q['v']); N.append(q['n']); T.append(q['t'] + m); K.append(np.array([ID[x] for x in np.broadcast_to(np.asarray(k), len(q['t']))])); m += len(q['v'])
    return np.concatenate(P), np.concatenate(N), np.concatenate(T), np.concatenate(K)

# --- What one sees of it ----------------------------------------------------------------------------------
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
def ways(n, low): 
    for i in range(n): y = 1 - (i + .5) / n * (1 - low); r = math.sqrt(max(0., 1 - y * y)); a = i * 2.399963; yield np.array([r * math.cos(a), y, r * math.sin(a)])
def frame(d): e = np.cross(d, [0, 0, 1.] if abs(d[2]) < .9 else [1., 0, 0]); e /= np.linalg.norm(e); return np.stack([e, np.cross(d, e), d], 1)
def seen(P, T, look, rays=150, S=1100):
    """For each triangle: from how many sides it can be seen, in front and from behind."""
    c = P[T]; spots = [c.mean(1)] + [c.mean(1) * .25 + c[:, i] * .75 for i in range(3)]; fn = np.cross(c[:, 1] - c[:, 0], c[:, 2] - c[:, 0]); a, b = np.zeros(len(T)), np.zeros(len(T))
    for d in ways(rays, -.22):
        M = frame(d); Q = P @ M; lo = Q[:, :2].min(0) - .02; k = (S - 2) / (np.ptp(Q[:, :2], axis=0).max() + .04); z = depth(Q, T, S, lo, k); hit = np.zeros(len(T), bool)
        for s in spots: R = s @ M; x = np.clip(((R[:, 0] - lo[0]) * k).astype(int), 0, S - 1); y = np.clip(((R[:, 1] - lo[1]) * k).astype(int), 0, S - 1); hit |= z[y, x] < R[:, 2] + .004
        side = fn @ d; a += hit & (side < 0); b += hit & (side > 0)          # Unity's corners run clockwise: the normal of the cross product points inwards here
    return a, b
def under(P, T, K, safe=(), deep=.012, step=.005, sink=.016):
    """What lies right below another look, such as carbon below a painted panel: with fewer triangles it would come through. Gives the triangles that are hidden as a whole, and the places of all corners, where hidden ones of the rest are pushed further in. safe: looks that are never below another one."""
    c = P[T]; fn, _ = faces(P, T); q, who = sampled(P, T, step, seed=2); paint = np.isin(K, [ID['paint'], ID['second']]); looks = [(k, np.where(K[who] == k)[0]) for k in np.unique(K)]; trees = {k: cKDTree(q[i]) for k, i in looks}
    def hidden(p, which, up=1):
        hit = np.zeros(len(p), bool); n = fn[which] * up
        for k, of in looks:
            mine = np.where((K[which] != k) & ~hit)[0]
            if not len(mine): continue
            m = n[mine]; d, i = trees[k].query(p[mine] + m * deep * .5, k=24, distance_upper_bound=deep * .5 + step * 2, workers=-1); ok = np.isfinite(d); i = of[np.minimum(i, len(of) - 1)]; g = q[i] - p[mine][:, None]; h = (g * m[:, None]).sum(-1); side = np.linalg.norm(g - h[..., None] * m[:, None], axis=-1); same = (fn[who[i]] * m[:, None]).sum(-1) > .75
            hit[mine] = (ok & same & (side < step * 2.2) & ((h > .0004) | (h > -.0004) & paint[who[i]] & ~paint[which[mine]][:, None])).any(1)
        return hit & ~np.isin(K[which], [ID[x] for x in safe])
    gone = np.arange(len(T))
    for w in ((1 / 3, 1 / 3, 1 / 3), (.94, .03, .03), (.03, .94, .03), (.03, .03, .94), (.48, .48, .04), (.04, .48, .48), (.48, .04, .48)): gone = gone[hidden(np.einsum('i,nij->nj', w, c[gone]), gone)]
    low = np.zeros(len(T), bool); low[gone] = True; rest = np.repeat(np.where(~low)[0], 3); at = T[~low].ravel(); at_ = np.bincount(at, minlength=len(P)); way = np.zeros_like(P); np.add.at(way, at, fn[rest]); way /= np.maximum(np.linalg.norm(way, axis=1, keepdims=True), 1e-9); P0, P = P, P.copy()
    # The inner side of a panel looks inwards, so the layer above it is behind it.
    for up in (1, -1): some = np.bincount(at, hidden(P0[at], rest, up), len(P)); move = (some > 0) & (some >= at_ * .5); P[move] -= way[move] * sink * up
    return low, P
def shade(P, T, v, n, rays=110, S=420):
    """How much of the sky each corner sees; the road below counts for a little."""
    q = len(P); P = np.r_[P, [[-7, 0, -7], [7, 0, -7], [7, 0, 7], [-7, 0, 7]]]; T = np.r_[T, [[q, q + 1, q + 2], [q, q + 2, q + 3]]]; got, all_, at = np.zeros(len(v)), np.zeros(len(v)), v + n * .014
    for d in ways(rays, -.25): w = np.maximum(n @ d, 0) * (1 if d[1] > 0 else .35); M = frame(d); Q = P @ M; R = at @ M; lo = R[:, :2].min(0) - .05; k = (S - 2) / (np.ptp(R[:, :2], axis=0).max() + .1); z = depth(Q, T, S, lo, k); x = np.clip(((R[:, 0] - lo[0]) * k).astype(int), 0, S - 1); y = np.clip(((R[:, 1] - lo[1]) * k).astype(int), 0, S - 1); got += w * (z[y, x] < R[:, 2] + .012); all_ += w
    return np.clip(got / np.maximum(all_, 1e-6), 0, 1)

# --- Fewer triangles ----------------------------------------------------------------------------------------
def directions(P, N, T, c, w, reach):
    """Each corner takes a direction that the full shape has near there, the one that fits its triangle best."""
    used = np.unique(T); d, near = cKDTree(P[used]).query(c, k=12); cand = N[used][near]; fit = (cand * w[:, None]).sum(-1) - np.minimum(d / reach, 6); best = fit.argmax(1); m = cand[np.arange(len(c)), best]; bad = (m * w).sum(1) < .2; m[bad] = w[bad]; return m
def faces(p, t): fn = -np.cross(p[t[:, 1]] - p[t[:, 0]], p[t[:, 2]] - p[t[:, 0]]); size = np.linalg.norm(fn, axis=1); return fn / np.maximum(size, 1e-12)[:, None], size
def even(p, t, fn, size):
    m = np.zeros_like(p)
    for i in range(3): np.add.at(m, t[:, i], fn * size[:, None])
    return m / np.maximum(np.linalg.norm(m, axis=1, keepdims=True), 1e-12)

def lighter(P, N, T, K, want, error=.05, weight=.35):
    """Fewer triangles, as loose corners. Joined where places and looks are the same, so that no gap opens and each look keeps its edge."""
    key = np.c_[np.round(P[T.ravel()] * 8000).astype(np.int64), np.repeat(K, 3)]; _, one_, inv = np.unique(key, axis=0, return_index=True, return_inverse=True); t = inv.reshape(-1, 3); t = t[(t[:, 0] != t[:, 1]) & (t[:, 1] != t[:, 2]) & (t[:, 0] != t[:, 2])]; p = P[T.ravel()[one_]]; look = np.repeat(K, 3)[one_]
    if len(t) > want: t = simplify(t, p, even(p, t, *faces(p, t)), [weight] * 3, want, error, 0)
    fn, size = faces(p, t); t, fn = t[size > 1e-9], fn[size > 1e-9]; c = p[t].reshape(-1, 3); return c, directions(P, N, T, c, np.repeat(fn, 3, 0), .0003), np.repeat(look[t[:, 0]], 3)

def sampled(P, T, step, most=20000, seed=1):
    """Points spread over triangles, and the triangle of each."""
    c = P[T]; size = np.linalg.norm(np.cross(c[:, 1] - c[:, 0], c[:, 2] - c[:, 0]), axis=1) / 2; many = np.clip(np.ceil(size / step ** 2).astype(int), 1, most); who = np.repeat(np.arange(len(T)), many); rnd = np.random.default_rng(seed); a, b = rnd.random(len(who)), rnd.random(len(who)); over = a + b > 1; a[over], b[over] = 1 - a[over], 1 - b[over]
    return c[who, 0] * (1 - a - b)[:, None] + c[who, 1] * a[:, None] + c[who, 2] * b[:, None], who
def ring(P, T, K, parts, side, tread):
    """The tyre as an even ring with the outline of the real one: round with few triangles. Gives its corners and which triangles it stands for, None if there is no whole ring."""
    is_ = K == ID['tyre']; q, who = sampled(P, T[is_], .004); r = np.hypot(q[:, 1], q[:, 2]); R = r.max(); turn = ((np.arctan2(q[:, 2], q[:, 1]) / (2 * np.pi) + .5) * 36).astype(int) % 36; lo, hi = q[r > R * .9][:, 0].min(), q[r > R * .9][:, 0].max(); mid = (lo + hi) / 2
    # Height by height: how far the tyre stands out on both sides, as long as it goes all the way round.
    edges = np.linspace(.45 * R, R, 45); out, inn, heights = [], [], []
    for a, b in zip(edges[:-1][::-1], edges[1:][::-1]):
        m = (r >= a) & (r < b); o, i = m & (q[:, 0] > mid), m & (q[:, 0] <= mid)
        if len(np.unique(turn[o])) < 34: break
        heights.append((a + b) / 2); out.append(np.median([q[o & (turn == k), 0].max() for k in np.unique(turn[o])])); inn.append(np.median([q[i & (turn == k), 0].min() for k in np.unique(turn[i])]) if i.any() else lo)
    if len(heights) < 5: return None
    heights, out, inn = np.array(heights)[::-1], np.array(out)[::-1], np.array(inn)[::-1]; low = heights[0]; wall = np.linspace(low, R * .965, side); flat = [(x, np.quantile(r[np.abs(q[:, 0] - x) < (hi - lo) * .06], .98)) for x in np.linspace(hi - (hi - lo) * .10, lo + (hi - lo) * .10, tread)]
    line = np.array([(np.interp(h, heights, out), h) for h in wall] + flat + [(np.interp(h, heights, inn), h) for h in (R * .965, low)]); d = np.gradient(line, axis=0); m = np.c_[d[:, 1], -d[:, 0]]; m /= np.linalg.norm(m, axis=1, keepdims=True); m *= -1 if m[side + tread // 2, 1] < 0 else 1
    c, n, a = [], [], np.arange(parts + 1) / parts * 2 * np.pi; at = lambda l, k: np.array([l[0], l[1] * math.cos(a[k]), l[1] * math.sin(a[k])])
    for i in range(len(line) - 1):
        for k in range(parts):
            for x, y, z in (((i, k), (i, k + 1), (i + 1, k)), ((i + 1, k), (i, k + 1), (i + 1, k + 1))): c += [at(line[x[0]], x[1]), at(line[y[0]], y[1]), at(line[z[0]], z[1])]; n += [at(m[x[0]], x[1]), at(m[y[0]], y[1]), at(m[z[0]], z[1])]
    c, n = np.array(c), np.array(n); f, _ = faces(c, np.arange(len(c)).reshape(-1, 3)); f = np.repeat(f, 3, 0)
    if (f * n).sum() < 0: c, n = (v.reshape(-1, 3, 3)[:, ::-1].reshape(-1, 3) for v in (c, n))
    deep = np.hypot(P[T][:, :, 1], P[T][:, :, 2]).max(1); return c, n, is_ & (deep > low * .99)
def wheel(w, want, error, weight, parts, side, tread):
    """A wheel with fewer triangles: the tyre as an even ring, the rest simplified."""
    P, N, T, K = w; got = ring(P, T, K, parts, side, tread)
    if got is None: print('  the tyre is no whole ring'); return lighter(P, N, T, K, want, error, weight)
    c, n, own = got; p, m, k = lighter(P, N, T[~own], K[~own], want - len(c) // 3, error, weight); return np.r_[c, p], np.r_[n, m], np.r_[np.full(len(c), ID['tyre']), k]

def shell(P, N, T, K, hubs, radius, cell=.02):
    """The skin of the car as one closed shape, for cars that are far away: it can lose nearly all its triangles without holes."""
    from scipy import ndimage; from skimage.measure import marching_cubes
    c = P[T]; fn, size = faces(P, T); many = np.maximum(1, np.ceil(size / 2 / (cell * .5) ** 2).astype(int)); many = np.minimum(many, 4000); who = np.repeat(np.arange(len(T)), many); rnd = np.random.default_rng(1); a, b = rnd.random(len(who)), rnd.random(len(who)); over = a + b > 1; a[over], b[over] = 1 - a[over], 1 - b[over]
    q = c[who, 0] * (1 - a - b)[:, None] + c[who, 1] * a[:, None] + c[who, 2] * b[:, None]; tree = cKDTree(np.r_[q, c.reshape(-1, 3)]); who = np.r_[who, np.repeat(np.arange(len(T)), 3)]; lo = P[np.unique(T)].min(0) - cell * 5; n = np.ceil((P[np.unique(T)].max(0) + cell * 5 - lo) / cell).astype(int)
    grid = np.stack(np.meshgrid(*[np.arange(k) for k in n], indexing='ij'), -1).reshape(-1, 3) * cell + lo; d, _ = tree.query(grid, distance_upper_bound=cell * 4, workers=-1); d = np.minimum(d, cell * 4).reshape(n); off = cell * .8; free = d > off
    # Below the car it is solid down to a hand above the road, but not where the wheels stand: nobody sees in there from far away.
    x, y, z = (np.arange(k) * cell + o for k, o in zip(n, lo)); roof = np.flip(np.cumsum(np.flip(~free, 1), 1), 1) > 0; hole = np.zeros((n[0], n[2]), bool)
    for h, r in zip(hubs, radius): hole |= (np.abs(x)[:, None] > h[0] - .16) & (np.abs(z - h[2])[None] < r * 1.22)
    first = np.where((~free).any(1), (~free).argmax(1), n[1]); under = first * cell + lo[1] < .42; free &= ~(roof & (y > .14)[None, :, None] & (under & ~hole)[:, None, :]); lab, _ = ndimage.label(free); out = lab == lab[0, 0, 0]; d = np.where(free, d, 0); near = ndimage.binary_dilation(out, iterations=2); f = np.where(near, d - off, -cell)
    v, t, _, _ = marching_cubes(f, 0); v = v * cell + lo; t = t.astype(np.int64); d, i = tree.query(v); i = who[i]; near_ = tree.data[tree.query(v)[1]]; v = np.where((np.linalg.norm(near_ - v, axis=1) < cell * 1.6)[:, None], near_ * .9 + v * .1, v); w, _ = faces(v, t); m = even(v, t, *faces(v, t))
    if (m * (v - v.mean(0))).sum() < 0: t = t[:, ::-1]; m = -m
    return v, t, m, K[i], (P, N, T, K, tree, who, fn)
def far(S, want, weight):
    v, t, m, k, (P, N, T, K, tree, who, full) = S; t = simplify(t, v, np.c_[m, TABLE[k][:, [0, 1, 6]] * .5, TABLE[k][:, 7] == 5], [weight] * 3 + [weight * 1.5] * 4, want, 1., mo.SIMPLIFY_PRUNE); fn, size = faces(v, t); t, fn = t[size > 1e-9], fn[size > 1e-9]; c = v[t]
    votes = np.stack([K[who[tree.query(sum(c[:, j] * a[j] for j in range(3)))[1]]] for a in ((1 / 3, 1 / 3, 1 / 3), (.6, .2, .2), (.2, .6, .2), (.2, .2, .6), (.46, .46, .08), (.08, .46, .46), (.46, .08, .46))], 1); k = np.array([np.bincount(r).argmax() for r in votes]); k = np.where(tree.query(c.mean(1))[0] > .04, ID['matt'], k); c, m, _ = rounded(v, t, 48); return c, m, np.repeat(k, 3)

def write(f, name, P, N, K, A, kind=None, grow=.03):
    """Joins equal corners. kind: replaces the kind, for the wheels of the others. The shader turns the light round on the back of a triangle, so the corners go clockwise here."""
    C = TABLE[K]; own = C[:, 7] if kind is None else np.where(kind > 0, kind + 4 * (C[:, 7] == 5), C[:, 7]); col = np.c_[np.sqrt(C[:, :3]), C[:, 3]]; look = np.c_[C[:, 4], C[:, 5], C[:, 6], own / 16]
    row = np.concatenate([np.round(P * 8192), np.round(N * 63), np.round(A * 63)[:, None], np.round(col * 255), np.round(look * 255)], 1); _, one_, inv = np.unique(row, axis=0, return_index=True, return_inverse=True); t = inv.reshape(-1, 3); t = t[(t[:, 0] != t[:, 1]) & (t[:, 1] != t[:, 2]) & (t[:, 0] != t[:, 2])]
    idx = np.zeros(t.size, np.uint32); mo.optimize_vertex_cache(idx, t.astype(np.uint32).ravel(), vertex_count=len(one_)); f.mesh(name, [('Position', 'f4', P[one_]), ('Normal', 's1', np.c_[N, A][one_]), ('Color', 'u1', col[one_]), ('TexCoord0', 'u1', look[one_])], idx.reshape(-1, 3)[:, ::-1], grow); print(f'  {name:18s} {len(t):6d} triangles {len(one_):6d} points', flush=True)

def turned(P): return P * [-1, 1, -1]      # half a turn around the upright axis

def disk(w, r, n):
    """A wheel far away: tyre and rim as plain rings, in the mean colours of the real one."""
    P, N, T, K = w; x = P[np.unique(T), 0].max(); wide = x - P[np.unique(T), 0].min(); rim = K[K != ID['tyre']]; rim = np.bincount(rim).argmax() if len(rim) else ID['rim']; a = np.arange(n + 1) / n * 2 * np.pi; ring = lambda x_, r_: np.c_[np.full(n + 1, x_), np.cos(a) * r_, np.sin(a) * r_]; out, inn, back = ring(x - .01, r), ring(x - .03, r * .72), ring(x - wide, r); c, k = [], []
    for i in range(n):
        c += [out[i], inn[i + 1], out[i + 1], out[i], inn[i], inn[i + 1], [x - .05, 0, 0], inn[i + 1], inn[i], back[i], out[i + 1], back[i + 1], back[i], out[i], out[i + 1]]; k += [ID['tyre']] * 6 + [rim] * 3 + [ID['tyre']] * 6
    c, k = np.array(c, float), np.array(k); fn, _ = faces(c, np.arange(len(c)).reshape(-1, 3)); m = np.repeat(fn, 3, 0); side = np.abs(m[:, 0]) < .5; m[side] = np.c_[np.zeros(side.sum()), c[side][:, 1:] / r]
    rear = np.array([k_ != ID['tyre'] or m_[0] > .5 for k_, m_ in zip(k, m)]); print(end='') if rear.any() else print('  the disk is turned inside out'); return c, m, k

def make(f, name, src):
    c = CARS[name]; k = c.get('scale', 1.); parts = [q for b in c['body'] for q in read(f'{src}/{b}/{b}.gltf')]; look = c['look']; parts = c.get('first', lambda p: p)(parts)
    if c.get('turn'):
        for q in parts: q['v'] = np.stack([-q['v'][:, 2], q['v'][:, 1], q['v'][:, 0]], 1); q['n'] = np.stack([-q['n'][:, 2], q['n'][:, 1], q['n'][:, 0]], 1)
    hubs, wheels, holds = [], [], []
    if 'wheels' in c:
        body = parts
        for q in body: q['v'] = q['v'] + [0, c['up'], 0]
        for w, hub, side in c['wheels']: g = gather(read(f'{src}/{w}/{w}.gltf'), look); g = g if side > 0 else (turned(g[0]), turned(g[1]), *g[2:]); wheels.append(g); hubs.append(np.array(hub))
    elif 'wheel' in c:
        mine = [q for q in parts if c['wheel'](q)]; body = [q for q in parts if not c['wheel'](q) and not c['other'](q)]; brake = c.get('brake', lambda q: False)
        for front in (True, False):
            group = [q for q in mine if (q['v'][:, 2].mean() > 0) == front]
            if not group: continue
            g = gather([q for q in group if not brake(q)], look); ty = np.unique(g[2][g[3] == ID['tyre']]); lo, hi = g[0][ty].min(0), g[0][ty].max(0); hub = (lo + hi) / 2; wheels.append((g[0] - hub, *g[1:])); hubs.append(hub); h = [q for q in group if brake(q)]
            if h: h = gather(h, look); holds.append((h[0] - hub, *h[1:]))
        if len(hubs) == 1: hubs = [np.array([c['front'][0], hubs[0][1], c['front'][2]]), hubs[0]]; wheels *= 2; holds *= 2
    else: body = parts
    B = gather(body, look)
    if 'round' in c: B, wheels, hubs, holds = split(B, c['round'])
    # The middle of the car on the ground is its origin.
    radius = [float(np.linalg.norm(w[0][np.unique(w[2][w[3] == ID['tyre']])][:, 1:], axis=1).max()) for w in wheels]; mid = np.array([(B[0][:, 0].min() + B[0][:, 0].max()) / 2, 0, (B[0][:, 2].min() + B[0][:, 2].max()) / 2]); low = min(h[1] - r for h, r in zip(hubs, radius)); mid[1] = low
    P = (B[0] - mid) * k; hubs = [(h - mid) * k for h in hubs]; wheels = [(w[0] * k, *w[1:]) for w in wheels]; holds = [(w[0] * k, *w[1:]) for w in holds]; radius = [r * k for r in radius]; N, T, K = B[1:]; full = len(T)
    # Each wheel stands on the ground, also where the model lets it hang.
    for h, r in zip(hubs, radius): h[1] = r
    allP, allT, m = [P], [T], len(P)
    for i, (w, h) in enumerate(zip(wheels, hubs)):
        for side in (1, -1): q = w[0] if side > 0 else turned(w[0]); allP.append(q + h * [side, 1, 1]); allT.append(w[2] + m); m += len(q)
    WP, WT = np.concatenate(allP), np.concatenate(allT).astype(np.int64); a, b = seen(WP, WT, None); a, b = a[:len(T)], b[:len(T)]; flip = b > a; T = np.where(flip[:, None], T[:, ::-1], T); many = a + b; keep = many > 1
    # Corners of a turned part need turned directions of their own.
    n0 = len(P); T = np.where(flip[:, None], T + n0, T); P2, N2 = np.r_[P, P], np.r_[N, -N]; fn = -np.cross(P2[T[:, 1]] - P2[T[:, 0]], P2[T[:, 2]] - P2[T[:, 0]]); T, K, many = T[keep], K[keep], many[keep]
    # layers: a car with whole second skins below its panels. Pushing those in frays the borders of all others. The directions stay those of the shape as it was.
    was = P2
    if c.get('layers'): low, P2 = under(P2, T, K, c.get('safe', ())); T, K, many = T[~low], K[~low], many[~low]; print(f'  {low.sum()} triangles lie right under another layer')
    if 'edges' in c: _, N2, loose = rounded(was, T, c['edges']); P2, T = P2[T].reshape(-1, 3), loose
    lo, hi = P2[np.unique(T)].min(0), P2[np.unique(T)].max(0); print(f'{name}: {full} triangles, seen {len(T)}; size {np.round(hi - lo, 3)}, wheels at {[np.round(h, 3).tolist() for h in hubs]}, radius {np.round(radius, 3)}', flush=True)
    info = dict(half=[round(float(max(-lo[0], hi[0])), 3), round(float(hi[1]), 3), round(float(max(-lo[2], hi[2])), 3)], front=[round(float(v), 4) for v in hubs[0]], rear=[round(float(v), 4) for v in hubs[1]], radius=[round(r, 4) for r in radius])
    # Height of the car along its middle, from the nose backwards every 20 cm: for the cameras on it.
    c3 = P2[T]; mid_ = c3[(np.abs(c3[:, :, 0]).min(1) < .06) | (c3[:, :, 0].min(1) * c3[:, :, 0].max(1) < 0)]; info['top'] = [(lambda g: round(float(g[:, :, 1].max()), 2) if len(g) else 0)(mid_[(mid_[:, :, 2].min(1) < z + .1) & (mid_[:, :, 2].max(1) > z - .1) & (np.ptp(mid_[:, :, 2], axis=1) < .5)]) for z in np.arange(hi[2], lo[2], -.2)]
    # Cars of the others: what is seldom seen goes, and looks that are nearly the same become one.
    seldom = many > c.get('rare', 6); plain = np.arange(len(NAMES)); plain[[ID[k_] for k_ in ('carbon', 'matt', 'gloss', 'steel', 'engine', 'seat')]] = ID['black']; plain[[ID[k_] for k_ in ('alu', 'chrome', 'white')]] = ID['silver']; TN, KN = T[seldom], plain[K[seldom]]
    budget = c.get('budget', (13000, 8600, 2600, 700)); wheel_budget = c.get('wheel_budget', (2200, 640))
    p, n, q = lighter(P2, N2, T, K, budget[0], .01); write(f, f'{name}/body', p, n, q, shade(WP, WT, p, n), grow=.2)
    dish = lambda P_, K_: np.clip(.32 + .68 * np.clip(np.hypot(P_[:, 1], P_[:, 2]) / (r * .72), 0, 1), 0, 1) * np.where(P_[:, 0] < P_[:, 0].max() - .16, .55, 1)
    small = []
    for i, tag in enumerate('FR'):
        w, r = wheels[i], radius[i]; p, n, q = wheel(w, wheel_budget[0], .02, .35, 36, 4, 3); write(f, f'{name}/wheel{tag}', p, n, q, dish(p, q))
        if holds: p, n, q = lighter(*holds[i], 260, .05); write(f, f'{name}/hold{tag}', p, n, q, np.full(len(p), .7))
        small.append([wheel(w, wheel_budget[1], .1, .3, 18, 2, 2), disk(w, r, 12), disk(w, r, 8)])
    skin = shell(P2, N2, TN, KN, hubs, radius)
    for step, tag in enumerate(('near', 'mid', 'far')):
        p, n, q = far(skin, budget[1 + step], (0, .06, .03)[step]) if step else lighter(P2, N2, TN, KN, budget[1], .03, .6); A = shade(WP, WT, p, n); kinds = np.zeros(len(p))
        for i in range(2):
            wp, wn, wq = small[i][step]; r = radius[i]; wa = dish(wp, wq)
            for side in (1, -1): s = 1 if side > 0 else -1; q2 = wp if s > 0 else turned(wp); p = np.r_[p, q2 + hubs[i] * [s, 1, 1]]; n = np.r_[n, wn if s > 0 else turned(wn)]; q = np.r_[q, wq]; A = np.r_[A, wa]; kinds = np.r_[kinds, np.full(len(wp), 8 + 2 * i + (s > 0))]
        write(f, f'{name}/{tag}', p, n, q, A, kinds, .1)
    return info

def split(B, round_):
    """A model whose wheels are not parts of their own: pieces that lie within the round boxes of the wheels. round_: places of the right wheels and their radius."""
    from scipy.sparse import coo_matrix; from scipy.sparse.csgraph import connected_components
    P, N, T, K = B; _, inv = np.unique(np.round(P * 3000).astype(np.int64), axis=0, return_inverse=True); t = inv.ravel()[T]; n = inv.max() + 1; g = coo_matrix((np.ones(len(t) * 2), (np.r_[t[:, 0], t[:, 1]], np.r_[t[:, 1], t[:, 2]])), (n, n)); piece = connected_components(g, False)[1][t[:, 0]]; c = P[T]; lo = np.full((piece.max() + 1, 3), 9.); hi = -lo
    for i in range(3): np.minimum.at(lo, piece, c[:, i]); np.maximum.at(hi, piece, c[:, i])
    body = np.ones(len(T), bool); wheels, holds, dark = [], [], np.isin(K, [ID['black'], ID['matt']])
    for x, y, z, r in round_:
        for side in (1, -1):
            far_ = np.hypot(np.maximum(np.abs(lo[:, 1] - y), np.abs(hi[:, 1] - y)), 0) < r * 1.03; deep = np.maximum(np.abs(lo[:, 2] - z), np.abs(hi[:, 2] - z)) < r * 1.03; a, b = (lo[:, 0], hi[:, 0]) if side > 0 else (-hi[:, 0], -lo[:, 0]); mine = (far_ & deep & (a > x - .22) & (b < x + .22))[piece]; body &= ~mine
            if side > 0:
                red = mine & (K == ID['brake']); w = mine & ~red; wheels.append((P - [x, y, z], N, T[w], np.where(dark[w], ID['tyre'], K[w])))
                if red.any(): holds.append((P - [x, y, z], N, T[red], K[red]))
    return (P, N, T[body], K[body]), wheels, [np.array(h[:3], float) for h in round_], holds

class Kept(list):
    """Keeps the shapes of one car until all of them go into one file."""
    def mesh(self, *a): self.append(a)
def alone(name, src): k = Kept(); return k, make(k, name, src)

if __name__ == '__main__':
    from concurrent.futures import ProcessPoolExecutor
    src, out = sys.argv[1:3]; names = [a for a in sys.argv[3:] if a[0] != '-'] or list(CARS); f = apx.File(); info = {}
    with ProcessPoolExecutor(3) as pool:
        for n, (kept, i) in zip(names, pool.map(alone, names, [src] * len(names))):
            info[n] = i
            for m in kept: f.mesh(*m)
    print(round(f.save(out) / 1e6, 2), 'MB'); print(json.dumps(info))
