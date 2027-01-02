"""Pictures of the game without Unity: runs its shaders (Assets/ApexDrive/Shaders) on its shapes and pictures, on any computer with Mesa.
Good for work on materials and light, one picture takes seconds. What counts in the end is Unity (ci/pictures.txt).

    apt-get install glslang-tools spirv-tools spirv-cross libegl-mesa0 libgl1-mesa-dri; pip install moderngl numpy pillow
    python3 view.py OUT.jpg TRACK SKY S X HEIGHT TURN TILT FOV [car=ID] [coat=N] [ahead=M] [aside=M] [turned=DEGREES] [others=S:X:ID:COAT,...] [size=1280x720]
    python3 view.py check        compiles all shaders and tells what a pixel costs
    HALF=1 python3 view.py ...   half numbers are really cut to half, as phones do it (Unity on a computer never shows that)
"""
import json, os, re, struct, subprocess, sys, tempfile
import numpy as np, moderngl
from PIL import Image
HERE = os.path.dirname(os.path.abspath(__file__)); ROOT = os.environ.get('APEX') or os.path.join(HERE, '../../Assets/ApexDrive'); Image.MAX_IMAGE_PIXELS = None
TMP = os.path.join(tempfile.gettempdir(), 'apex-view'); os.makedirs(TMP, exist_ok=True)

# --- Shaders: ShaderLab -> HLSL -> SPIR-V -> GLSL ------------------------------------------------------
def source(name, which):
    t = open(f'{ROOT}/Shaders/{name}.shader').read(); shared = re.search(r'HLSLINCLUDE(.*?)ENDHLSL', t, re.S); shared = shared.group(1) if shared else ''
    for p in re.finditer(r'Name "(\w+)"(.*?)HLSLPROGRAM(.*?)ENDHLSL', t, re.S):
        if p.group(1) == which: return shared + p.group(3), p.group(2)
    return None, None
def run(cmd, what):
    r = subprocess.run(cmd, capture_output=True, text=True)
    if r.returncode: raise SystemExit(f'{what}\n{r.stdout[-3500:]}\n{r.stderr[-1500:]}')
    return r.stdout
def included(text):
    def one(m):
        n = m.group(1)
        if n.startswith('Packages/'):
            b = os.path.basename(n); f = f'{HERE}/urp/{b}'; return open(f).read() if os.path.exists(f) else ''
        return included(open(f'{ROOT}/Shaders/{n}').read())
    return re.sub(r'#include\s+"([^"]+)"', one, text)

def halved(spv):
    """Every number that is kept in a half one is rounded to one; what is worked out from a full number stays full."""
    s = run(['spirv-dis', '--raw-id', spv], spv); f = lambda p: re.findall(p, s); marked = set(f(r'OpDecorate (%\S+) RelaxedPrecision')); soft_part = set(f(r'OpMemberDecorate (%\S+) (\d+) RelaxedPrecision')); number = dict(f(r'(%\S+) = OpConstant %\S+ (\d+)\s*\n'))
    floats = set(f(r'(%\S+) = OpTypeFloat 32')); floats |= {a for a, b in f(r'(%\S+) = OpTypeVector (%\S+)') if b in floats}; at = {a: b for a, b in f(r'(%\S+) = OpTypePointer \w+ (%\S+)')}; kind = {a: at[b] for a, b in f(r'(%\S+) = Op(?:Variable|FunctionParameter) (%\S+)') if b in at}
    soft = {v for v in kind if v in marked} | {r for r, v, i in f(r'(%\S+) = OpAccessChain %\S+ (%\S+) (%\S+)') if v in marked or (kind.get(v), number.get(i)) in soft_part}; full = set(); out = []; k = int(re.search(r'Bound: (\d+)', s).group(1)); late = []
    for l in s.split('\n'):
        m = re.match(r'\s*(%\S+) = Op(\w+) (%\S+)(.*)', l)
        if late and not re.search(r'OpPhi|OpVariable', l): out += late; late = []
        if not m or m.group(3) not in floats or m.group(2) in ('Variable', 'FunctionParameter', 'Function', 'Undef', 'Constant', 'ConstantComposite'): out.append(l); continue
        name, op, type_, rest = m.groups(); half_ = rest.split()[0] in soft if op == 'Load' else name in marked and not full & set(rest.split())
        if half_: k += 1; out.append(f'%{k} = Op{op} {type_}{rest}'); late.append(f'{name} = OpQuantizeToF16 {type_} %{k}')
        else: full.add(name); out.append(l)
    open(spv + '.txt', 'w').write('\n'.join(out)); run(['spirv-as', '--preserve-numeric-ids', '--target-env', 'vulkan1.1', spv + '.txt', '-o', spv], spv); os.remove(spv + '.txt')

SIZES = {'float': 4, 'vec2': 8, 'vec3': 12, 'vec4': 16, 'mat4': 64, 'int': 4}
class Program:
    made = {}
    def __new__(cls, ctx, name, which='Forward', defs=()):
        key = (name, which, tuple(sorted(defs)))
        if key not in cls.made: o = object.__new__(cls); o.build(ctx, *key); cls.made[key] = o
        return cls.made[key]
    def build(self, ctx, name, which, defs):
        text, self.state = source(name, which); self.ok = text is not None
        if not self.ok: return
        text = re.sub(r'^\s*#pragma.*$', '', text, flags=re.M); text = ''.join(f'#define {d} 1\n' for d in defs) + '#define _MAIN_LIGHT_SHADOWS 1\n#define MAIN_LIGHT_CALCULATE_SHADOWS 1\n' + included(text)
        if os.environ.get('HALF'): text = re.sub(r'#define half(\d?) float\d?', r'#define half\1 min16float\1', text)
        base = f'{TMP}/{os.getpid()}-{name}-{which}-{abs(hash(defs)) % 9999}'; open(base + '.hlsl', 'w').write(text); glsl = []; self.blocks = {}
        for stage in ('vert', 'frag'):
            entry = stage if re.search(rf'\b{stage}\s*\(', text) else 'Vert'
            run(['glslangValidator', '-D', '-V', *(['-Od'] if os.environ.get('HALF') else []), '--auto-map-bindings', '--auto-map-locations', '-e', entry, '-S', stage, base + '.hlsl', '-o', f'{base}.{stage}.spv'], name + ' ' + which)
            if os.environ.get('HALF'): halved(f'{base}.{stage}.spv')
            glsl.append(run(['spirv-cross', '--version', '430', '--no-es', f'{base}.{stage}.spv'], name)); info = json.loads(run(['spirv-cross', f'{base}.{stage}.spv', '--reflect'], name))
            for u in info.get('ubos', []): self.blocks[stage + u['name'].replace('$', '_')] = [(m['name'], m['type'], m['offset'], m.get('array', [0])[0]) for m in info['types'][u['type']]['members']]
        # The same block may be packed differently in both stages: each gets its own.
        for i, stage in enumerate(('vert', 'frag')):
            glsl[i] = re.sub(r'layout\(binding = \d+, (std140|std430)\) uniform (\w+)', lambda m: f'layout({m.group(1)}) uniform {stage}{m.group(2)}', glsl[i]); glsl[i] = re.sub(r'layout\(binding = \d+\) ', '', glsl[i])
        # Inputs of the vertex shader by their meaning.
        m = re.search(r'struct In\s*\{(.*?)\};', self.chosen(text, defs), re.S); self.kinds = {}
        if m:
            for n, s in re.findall(r'float\d?\s+(\w+)\s*:\s*(\w+)', m.group(1)): self.kinds['v_' + n] = s
        for e in ('.hlsl', '.vert.spv', '.frag.spv'): os.remove(base + e)
        try: self.p = ctx.program(vertex_shader=glsl[0], fragment_shader=glsl[1])
        except Exception as e: open(TMP + '/bad.txt', 'w').write('\n=====\n'.join(glsl)); raise SystemExit(f'{name} {which}: {e}')
        self.ctx = ctx; self.buffers = {}; self.samplers = {}
        for i, n in enumerate([n for n in self.p if isinstance(self.p[n], moderngl.UniformBlock)]):
            b = self.p[n]; b.binding = i; self.buffers[n] = (ctx.buffer(reserve=b.size), i, b.size)
        for i, n in enumerate([n for n in self.p if isinstance(self.p[n], moderngl.Uniform)]): self.p[n].value = i; self.samplers[n] = i
    @staticmethod
    def chosen(text, defs):
        """Only the branches of #if defined(...) that count."""
        out, stack = [], []
        for l in text.split('\n'):
            s = l.strip(); m = re.match(r'#(if|elif)\s+defined\((\w+)\)', s)
            if s.startswith('#ifdef') or s.startswith('#ifndef') or s.startswith('#if') and not m: stack.append([True, True]); continue
            if m and m.group(1) == 'if': on = m.group(2) in defs; stack.append([on, on]); continue
            if m: on = m.group(2) in defs and not stack[-1][1]; stack[-1] = [on, on or stack[-1][1]]; continue
            if s.startswith('#else'): stack[-1] = [not stack[-1][1] or stack[-1] == [True, True] and False, True]; continue
            if s.startswith('#endif'): stack.pop(); continue
            if all(a for a, _ in stack): out.append(l)
        return '\n'.join(out)
    def use(self, values, textures, missing=set()):
        for n, (buf, i, size) in self.buffers.items():
            raw = bytearray(size)
            for m, kind, at, count in self.blocks.get(n, []):
                if m not in values:
                    if m not in missing and not m.startswith('_Spare'): missing.add(m); print('  no value for', m)
                    continue
                v = np.asarray(values[m], np.float32)
                if kind == 'mat4': v = v.reshape(-1, 4, 4).transpose(0, 2, 1)
                elif count: v = np.pad(v.reshape(count, -1), ((0, 0), (0, 4 - v.reshape(count, -1).shape[1])))
                b = v.tobytes(); w = SIZES[kind] * (count or 1); b = b[:w]; raw[at:at + len(b)] = b
            buf.write(bytes(raw)); buf.bind_to_uniform_block(i)
        for n, i in self.samplers.items():
            t = next((k for k in sorted(textures, key=len, reverse=True) if n.startswith('SPIRV_Cross_Combined' + k)), None)
            if t is None: raise SystemExit('no picture for ' + n)
            textures[t].use(i)

# --- Shapes and pictures -------------------------------------------------------------------------------
FORMS = {'Float32': (np.float32, 1), 'Float16': (np.float16, 1), 'UNorm8': (np.uint8, 255), 'SNorm8': (np.int8, 127), 'UNorm16': (np.uint16, 65535)}
MEANS = {'Position': 'POSITION', 'Normal': 'NORMAL', 'Color': 'COLOR', 'TexCoord0': 'TEXCOORD0', 'TexCoord1': 'TEXCOORD1', 'TexCoord2': 'TEXCOORD2'}
class Mesh:
    def __init__(self, ctx, m, data):
        self.name = m['name'].replace('/', ' '); self.ctx = ctx; self.k = 4 if m['wide'] else 2; self.i = ctx.buffer(data[m['indexAt']:m['indexAt'] + m['indices'] * self.k]); self.made = {}; self.center, self.size = np.array(m['center']), np.array(m['size']); self.parts = {}; raw = np.frombuffer(data, np.uint8, m['vertices'] * m['stride'], m['at']).reshape(m['vertices'], -1); at = 0
        for a, f, n in m['attributes']: kind, whole = FORMS[f]; w = np.dtype(kind).itemsize * n; self.parts[MEANS[a]] = np.maximum(raw[:, at:at + w].copy().view(kind).astype(np.float32) / whole, -1 if whole == 127 else -1e9); at += w
    def draw(self, prog):
        if prog not in self.made:
            used = [(n, self.parts[s]) for n, s in prog.kinds.items() if n in prog.p and s in self.parts]; lost = [n for n in prog.p if isinstance(prog.p[n], moderngl.Attribute) and n not in [u[0] for u in used]]
            if lost: print('  ', self.name, 'has no', lost)
            self.made[prog] = self.ctx.vertex_array(prog.p, [(self.ctx.buffer(np.concatenate([u[1] for u in used], 1).astype(np.float32).tobytes()), ' '.join(f'{u[1].shape[1]}f' for u in used), *[u[0] for u in used])], self.i, index_element_size=self.k)
        self.made[prog].render()
def shapes(ctx, file):
    b = open(f'{ROOT}/World/{file}.apx', 'rb').read(); n = struct.unpack('<i', b[4:8])[0]; return [Mesh(ctx, m, b[8 + n:]) for m in json.loads(b[8:8 + n])['meshes']]

LINEAR = np.where(np.arange(256) / 255 <= .04045, np.arange(256) / 255 / 12.92, ((np.arange(256) / 255 + .055) / 1.055) ** 2.4).astype(np.float32)
def picture(ctx, name, srgb=True, layers=0, alpha=False, wrap='rr', mips=True, aniso=8):
    f = next(f for f in (f'{ROOT}/Textures/{name}{e}' for e in ('.png', '.jpg')) if os.path.exists(f)); a = np.asarray(Image.open(f).convert('RGBA'))
    if layers:
        h = a.shape[0] // layers; a = np.stack([a[i * h:i * h + h][::-1] for i in range(layers)]); d = a.astype(np.float32) / 255
        if srgb: d[..., :3] = LINEAR[a[..., :3]]
        t = ctx.texture_array((a.shape[2], h, layers), 4, d.astype(np.float16).tobytes(), dtype='f2')
    else:
        a = a[::-1]; t = ctx.texture((a.shape[1], a.shape[0]), 4, a.tobytes(), internal_format=0x8C43 if srgb else None)
    if mips: t.build_mipmaps(); t.filter = (moderngl.LINEAR_MIPMAP_LINEAR, moderngl.LINEAR)
    t.anisotropy = aniso; t.repeat_x, t.repeat_y = wrap[0] == 'r', wrap[1] == 'r'; return t

# --- The world as Scripts/World sets it ------------------------------------------------------------------
def weather(i):
    t = open(f'{ROOT}/Scripts/World/Weather.cs').read(); part = re.split(r'new Weather \{', t)[1 + i]; w = {}
    num = lambda s: float(eval(s.replace('f', ''))); hx = lambda h: np.array([int(h[k:k + 2], 16) / 255 for k in (0, 2, 4)])
    for n, a in re.findall(r'(\w+) = (new\w*\[\] \{[^}]*\}|new Vector\d\([^)]*\)|Vector4\.one \* [\d.]+f?|Hex\(0x\w+\)|new Color\([^)]*\)|[-\d.]+f?)', part):
        if a.startswith('Hex'): w[n] = hx(a[6:12])
        elif a.startswith('Vector4'): w[n] = np.ones(4) * num(a.split('*')[1])
        elif a[0] == 'n': w[n] = np.array([num(x) for x in re.findall(r'-?[\d.]+f?', a[a.index('{') if '{' in a else a.index('('):])])
        else: w[n] = num(a)
    return w
linear = lambda c: np.where(np.asarray(c) <= .04045, np.asarray(c) / 12.92, ((np.asarray(c) + .055) / 1.055) ** 2.4)
def four(v, w=0.): v = np.asarray(v, float).ravel(); return np.concatenate([v[:4], [0] * (4 - len(v[:4]))]) if len(v) != 3 else np.append(v, w)
class Circuit:
    def __init__(self, file):
        b = open(file, 'rb').read(); self.n, c, self.step, _ = struct.unpack('<iifi', b[4:20]); self.v = np.frombuffer(b, np.float32, self.n * c, 20).reshape(self.n, c)
    def at(self, s, x):
        s = s / self.step % self.n; i = int(s); f = s - i; a = self.v[i] * (1 - f) + self.v[(i + 1) % self.n] * f; h = a[3:5] / np.linalg.norm(a[3:5]); return np.array([a[0] + h[1] * x, a[2] - a[5] * x if abs(x) < 9 else a[2], a[1] - h[0] * x]), np.array([h[0], 0, h[1]])

def look(eye, forward, up=(0, 1, 0)):
    f = forward / np.linalg.norm(forward); r = np.cross(up, f); r /= np.linalg.norm(r); u = np.cross(f, r); m = np.eye(4); m[0, :3], m[1, :3], m[2, :3] = r, u, -f; m[:3, 3] = -m[:3, :3] @ eye; return m
def persp(fov, aspect, n, f): t = 1 / np.tan(np.radians(fov) / 2); m = np.zeros((4, 4)); m[0, 0], m[1, 1], m[2, 2], m[2, 3], m[3, 2] = t / aspect, t, -(f + n) / (f - n), -2 * f * n / (f - n), -1; return m
def rot(axis, deg):
    c, s = np.cos(np.radians(deg)), np.sin(np.radians(deg)); m = np.eye(4); i, j = {'x': (1, 2), 'y': (2, 0), 'z': (0, 1)}[axis]; m[i, i] = m[j, j] = c; m[i, j], m[j, i] = -s, s; return m
def move(p): m = np.eye(4); m[:3, 3] = p; return m

class World:
    def __init__(self, track=0, size=(1280, 720)):
        self.ctx = c = moderngl.create_standalone_context(backend='egl'); self.size = size; self.track = track; self.folder = 'Valley/' if track else ''; self.circuit = Circuit(f'{ROOT}/World/{self.folder}circuit.bytes'); P = lambda *a, **k: picture(c, *a, **k)
        self.T = {}; self.pics = P; builder = open(f'{ROOT}/Editor/Builder.cs').read(); self.mats = {}
        for name, shader, sets in re.findall(r'Mat\("([^"]+)", "(\w+)"((?:, \((?:[^()]|\([^()]*\))*\))*)\)', builder): self.mats[name] = (shader, dict(re.findall(r'\("(_\w+)", Pic\("([^"]+)"\)\)', sets)), dict(re.findall(r'\("(_\w+)", (-?[\d.]+)f?\)', sets)), re.findall(r'\("([A-Z]\w+|_KIND\w+)", true\)', sets))
        self.cache = {}; self.world = []; mat = dict(road='Road', marks='Marks', sea='Sea', ground='Ground', net='Net', lace='Lace', coast_hi='Coast', plants='Plants', woods='Plants', blades='Blades', town='Town')
        for f in ('Road', 'Ground', 'Roadside', 'Stands', 'Town', 'Coast', 'Plants', 'Grass'):
            if not os.path.exists(f'{ROOT}/World/{self.folder}{f}.apx'): continue
            for m in shapes(c, self.folder + f):
                k = m.name.split(' ')[0]
                if k.startswith('palm') or k == 'coast_lo': continue
                n = mat.get(k) or ('Side' if 'Side' in k else 'People' if k.startswith('people') else 'Stands' if k.startswith('stands') else 'Lawn' if k.startswith('lawn') else 'Tunnel' if k.startswith('tunnel') else None); self.world.append((n, m, k))
        self.cars = {}
    # Rules of Editor/ImportRules.cs, as far as they matter here.
    def tex(self, n):
        if n not in self.cache:
            data = n == 'waves' or n.startswith('asphalt_') or n.endswith(('_info', '_n', '_pbr')) or n in ('plants', 'net', 'weave', 'far_edge', 'blades'); tower = {'town_day': 16, 'town_night': 16, 'ground': 10, 'ground_n': 10, 'town_n': 16}.get(n, 0); hold = n.startswith(('sky_', 'far_')) or n in ('asphalt_marks', 'plants', 'fx')
            self.cache[n] = self.pics(n, srgb=not data, layers=tower, wrap='cc' if hold else 'rr', mips=not n.startswith('sky_'), aniso=1 if n in ('fx', 'plants', 'blades') or n.startswith('around_') else 8)
        return self.cache[n]
    def light(self, i, time=3., smear=0.):
        w = self.w = weather(i); c = self.ctx; b = open(f'{ROOT}/World/skies.bytes', 'rb').read(); n, size, steps = struct.unpack('<iii', b[4:16]); rounds = np.frombuffer(b, np.float32, n * 30, 16).reshape(n, 10, 3); at = 16 + n * 120; whole = sum(6 * (size >> m) ** 2 * 4 for m in range(steps)); at += whole * i
        cube = c.texture_cube((size, size), 3, None, dtype='f2'); cube.build_mipmaps()
        import ctypes; gl = ctypes.CDLL('libGL.so.1') if False else None
        faces = []
        for m in range(steps):
            s = size >> m; q = np.frombuffer(b, np.uint32, 6 * s * s, at).reshape(6, s, s); at += 6 * s * s * 4; e = 2. ** ((q >> 27).astype(float) - 24); faces.append(np.stack([(q & 511) * e, (q >> 9 & 511) * e, (q >> 18 & 511) * e], -1).astype(np.float16))
        self.cube = self.stack(faces); a, e = np.radians(w['sunAt']); way = self.way = np.array([np.sin(a) * np.cos(e), np.sin(e), np.cos(a) * np.cos(e)]); L = lambda k, p: four(linear(w[k]) * w[p])
        lane = open(f'{ROOT}/World/{self.folder}lane.bytes', 'rb').read(); lw, lh = struct.unpack('<ii', lane[4:12]); x0, z0, sx, sz = struct.unpack('<ffff', lane[12:28]); t = c.texture((lw, lh), 4, lane[28:28 + lw * lh * 8], dtype='f2'); t.repeat_x = t.repeat_y = False
        p = json.load(open(f'{ROOT}/World/{self.folder}plants.json')); dark = np.clip((w['lamps'] - 1.3) / 3.2, 0, 1); G = w['grade']; haze = .55 if self.track else 1; up = .115 * (1 - .35 * w['wet']); flat = max(0, np.sin(e)) * w['power'] / np.pi; sun = linear(w['sun']); air = w['air']
        fill = lambda k, n: np.array([four(x) for x in (p[k] + [[0, 0, 0]] * n)[:n]]); night = 1 if w['floods'] >= .9 else 0
        self.V = dict(_ApexSun=L('sun', 'power'), _ApexSunWay=four(way), _ApexHemiHigh=L('high', 'soft'), _ApexHemiLow=L('low', 'soft'), _ApexRound=np.array([four(r) for r in rounds[i]]), _ApexAirs=np.array([four(air[k * 3:k * 3 + 3]) for k in range(4)] + [four([air[12], air[13]])]), _ApexWater=w['water'], _ApexMood=[w['haze'] * haze, w['floods'], w['wet'], w['lamps']], _ApexNight=[w['lit'], *w['stand'], w['coast']], _ApexBounce=four(w['bounce']),
            _ApexLane=[x0, z0, 1 / sx, 1 / sz], _ApexDenLamps=w['denLamps'], _ApexDenSky=four(w['denSky']), _ApexDenSun=w['denSun'], _ApexTime=[time, 0, 0, 0], _ApexGrade=np.array([four(G, 0), four(w['tintLow']), four(w['tintHigh']), [w['exposure'], .22 + .2 * dark, smear, 0]]), _ApexLeaf=fill('leaf', 32), _ApexBark=fill('bark', 32), _ApexBloom=fill('blooms', 8), _ApexPalmFar=0., _ApexGrass=60., _ApexRoadLight=np.append(up * (w['level'] + w['floods'] * .75 + flat * sun), 1), _ApexRoadWay=[0, 1, 0, 0], _ApexCarNow=[0, 0, 0, 0], _ApexAroundAt=[0, 0, 0, 1], _ApexBeam=[0, 0, 0, 1], _ApexBeams=0., _ApexOpen=0., _ApexTracksAt=[0, 0, 0, 0], _ApexFine=float(os.environ.get('FINE', 1)), _ApexAroundLight=self.beside(w, flat, sun),
            _Lit=[max(.1, dark * .4), .12 + (w['lamps'] * .34 - .12) * min(1, dark * 4), 1.5 - dark * .4, 0], _Flag=[.05, .95, .22, 1], _Street=four(np.array([1, .64, .34]) * w['street']), _Rooms=[w['rooms'], w['dull'], 0, 0], _FarHaze=[w['farHaze'], .3 if i == 2 else 1, w['farLamps'], 0], _ApexSharp=0.)
        self.T.update(_ApexSky=self.cube, _ApexTracks=c.texture((1, 1), 4, b'\0\0\0\0'), _ApexLaneMap=t, _ApexAround=self.tex(f'around_{self.track}')); self.sky = 'sky_' + ('golden', 'night', 'rain', 'sunrise', 'day')[i]
    def beside(self, w, flat, sun):
        # WorldLight.CarSees
        return np.append((w['level'] + w['floods'] * .3 + .6 * flat * (1 - .55 * w['floods']) * sun) / 1.0, 1)
    def stack(self, faces):
        """A cube picture with its smaller steps. moderngl writes only the first step, so all steps go through plain OpenGL."""
        import ctypes, ctypes.util
        egl = ctypes.CDLL('libEGL.so.1'); get = egl.eglGetProcAddress; get.restype = ctypes.c_void_p; get.argtypes = [ctypes.c_char_p]; F = lambda n, *a: ctypes.CFUNCTYPE(None, *a)(get(n)); I, V = ctypes.c_int, ctypes.c_void_p; bind = F(b'glBindTexture', I, I); image = F(b'glTexImage2D', I, I, I, I, I, I, I, I, V); par = F(b'glTexParameteri', I, I, I); active = F(b'glActiveTexture', I)
        t = self.ctx.texture_cube((faces[0].shape[1],) * 2, 3, None, dtype='f2'); active(0x84C0); bind(0x8513, t.glo)
        for m, f in enumerate(faces):
            for k in range(6): d = f[k].astype(np.float16).tobytes(); image(0x8515 + k, m, 0x881B, f.shape[1], f.shape[1], 0, 0x1907, 0x140B, d)
        par(0x8513, 0x813D, len(faces) - 1); par(0x8513, 0x2801, 0x2703); par(0x8513, 0x2800, 0x2601); F(b'glEnable', I)(0x884F); return t
    def car(self, id, s, x, coat=0, steer=0., near=False, turned=0.):
        """Puts a closed car on the road."""
        if id not in self.cars:
            for f in ('W17',) if id == 'w17' else ('Suv',) if id in ('urus', 'g65') else ('Cars',):
                for m in shapes(self.ctx, f): a, b = m.name.replace('/', ' ').split(' ')[:2]; self.cars.setdefault(a, {})[b] = m
        cs = open(f'{ROOT}/Scripts/Core/Cars.cs').read(); line_ = next(l for l in cs.split('\n') if f'id = "{id}"' in l); g = lambda k: float(re.search(rf'\b{k} = (-?[\d.]+)f?', line_).group(1)); look_ = open(f'{ROOT}/Scripts/Vehicle/RacerLook.cs').read()
        rows = lambda k: [[float(q.replace('f', '')) for q in v.split(',')] for v in re.findall(r'new Vector4\(([^)]*)\)', re.search(rf'Vector4\[\] {k} = (.*?);', look_).group(1))]; first, second = rows('First')[coat], rows('Second')[coat]
        p, h = self.circuit.at(s, x); long = self.circuit.n * self.circuit.step; self.V['_ApexAroundAt'] = [(s - p[0] * h[0] - p[2] * h[2]) / long, 1 / long, h[0], h[2]] if not near else self.V['_ApexAroundAt']; self.V.update({} if near or id == 'w17' else dict(_ApexBeam=[p[0], p[2], h[0], h[2]], _ApexBeams=7.5 * max(np.clip((self.w['lamps'] - 1.3) / 3.2, 0, 1), self.w['wet'] * .4))); M = move(p) @ rot('y', np.degrees(np.arctan2(h[0], h[2])) + turned); front, rear = [g('frontX'), g('radiusFront'), g('frontZ'), g('radiusFront')], [g('rearX'), g('radiusRear'), g('rearZ'), g('radiusRear')]; rim = [g('rim')] * 3 + [0]; base = dict(_Paint=first, _Second=second, _Rim=rim, _Motion=[0, 0, 0, 0]); sh = self.cars[id]; defs = ('APEX_SKIN',) if id == 'w17' else (); pic = {'_Skin': 'w17_skin' if id == 'w17' else None}
        out = []
        if near: out.append((sh['near'], M, dict(base, _Front=front, _Rear=rear, _Alone=0)))
        else:
            out.append((sh['body'], M, dict(base, _Front=front, _Rear=rear, _Alone=0)))
            for k in ('driver',):
                if k in sh: out.append((sh[k], M, dict(base, _Front=front, _Rear=rear, _Alone=0)))
            for i in range(4):
                f, r = i < 2, i & 1; a = front if f else rear; W = M @ move([a[0] * (1 if r else -1), a[1], a[2]]) @ (rot('y', steer) if f else np.eye(4)) @ rot('y', 0 if r else 180); out.append((sh['wheelF' if f else 'wheelR'], W, dict(base, _Front=[0, 0, 0, a[1]], _Rear=rear, _Alone=1)))
        self.things = getattr(self, 'things', []) + [('Racer', m, M_, v, defs, pic) for m, M_, v in out]; self.shades = getattr(self, 'shades', []) + [(M, g('wide') * 2 + .3, g('half') * 2 + .45)]; return p, h

    def items(self, eye, fwd):
        """What Unity would draw, in its order."""
        for n, m, k in self.world:
            far = {'nearSide': 125, 'midSide': 220, 'net': 330, 'lace': 330, 'people': 700, 'plants': 520, 'blades': 60}.get(re.sub(r'\d+$', '', k), 9999); d = np.linalg.norm(np.maximum(0, np.abs(eye - m.center) - m.size / 2)); near = np.dot(m.center - eye, fwd) > -np.linalg.norm(m.size) / 2
            if d < far: yield n, m, np.eye(4), {}, None, None, d, near
        for n, m, M, v, defs, pic in getattr(self, 'things', []): yield n, m, M, v, defs, pic, np.linalg.norm(M[:3, 3] - eye), True
    def setup(self, n, defs=None, pic=None, which='Forward'):
        shader, pics, nums, on = self.mats[n]; on = tuple(on) + tuple(defs or ()); p = Program(self.ctx, shader, which, on); t = dict(self.T); [t.__setitem__(k, self.tex(v)) for k, v in pics.items()]
        for k, v in (pic or {}).items(): t[k] = self.tex(v) if v else self.white
        return p, {k: v if isinstance(v, list) else float(v) for k, v in nums.items()}, t
    def draw(self, eye, fwd, fov, name=None, up=(0, 1, 0), quality=92):
        c = self.ctx; W, H = self.size; c.enable(moderngl.DEPTH_TEST); fwd = np.asarray(fwd, float) / np.linalg.norm(fwd); V = look(eye, fwd, up); P = persp(fov, W / H, .12, 4200); self.white = getattr(self, 'white', None) or c.texture((1, 1), 4, b'\xff' * 4); ORDER = dict(Car=-20, Racer=-15, Side=0, Stands=0, Lawn=0, People=0, Coast=0, Town=10, Tunnel=10, Road=20, Flat=22, Marks=25, Ground=40, Sea=60, Window=80)
        base = dict(self.V, _WorldSpaceCameraPos=eye, _ScreenParams=[W, H, 1 + 1 / W, 1 + 1 / H], _LightDirection=self.way, _KindNone=0)
        # Shadows, two steps.
        self.dark = getattr(self, 'dark', None) or [c.framebuffer(depth_attachment=c.depth_texture((2048, 2048))) for _ in range(2)]; maps = []; things = sorted(self.items(eye, fwd), key=lambda q: ORDER.get(q[0], 50))
        for f, r in zip(self.dark, (14., 76.)):
            mid = eye + fwd * r * .82 * np.array([1, 0, 1]); L = look(mid, -self.way); O = np.diag([1 / r, 1 / r, -1 / 260, 1.]); step = 2 * r / 2048; o = (L @ np.append([0, 0, 0], 1))[:2]; L[:2, 3] -= o % step; S = O @ L; maps.append(S); f.use(); f.clear(depth=1.); c.disable(moderngl.CULL_FACE)
            for n, m, M, v, defs, pic, d, near in things:
                if n in ('Road', 'Marks', 'Ground', 'Sea', 'Net', 'Lace', 'People', 'Lawn', 'Neon') or np.linalg.norm((M @ np.append(m.center, 1))[:3] - mid) > r * 1.5 + np.linalg.norm(m.size) / 2: continue
                p, nums, t = self.setup(n, defs, pic, 'Shadow')
                if not p.ok: continue
                p.use({**base, **nums, **v, '_M': M, '_VP': S, '_V': L, '_P': O}, t); m.draw(p)
        for f, k in zip(self.dark, ('_ShadeNear', '_ShadeFar')): t = f.depth_attachment; t.compare_func = ''; t.filter = (moderngl.NEAREST, moderngl.NEAREST); self.T[k] = t
        base.update(_ShadowNear=maps[0], _ShadowFar=maps[1])
        if not hasattr(self, 'fine'): self.fine = c.framebuffer([c.renderbuffer((W, H), 4, samples=4, dtype='f2')], c.depth_renderbuffer((W, H), samples=4)); self.flat = c.framebuffer([c.texture((W, H), 4, dtype='f2')]); self.out = c.framebuffer([c.texture((W, H), 4)]); self.half = [c.framebuffer([c.texture((max(1, W >> (2 + i)), max(1, H >> (2 + i))), 4, dtype='f2')]) for i in range(5)]
        self.fine.use(); self.fine.clear(0, 0, 0, 1, depth=1.); VP = P @ V
        for n, m, M, v, defs, pic, d, near in things:
            if not near or n in ('Net', 'Lace', 'Plants', 'Neon'): continue
            self.one(n, m, M, v, defs, pic, base, VP, V, P)
        for M, w, l in getattr(self, 'shades', []): self.shade(M, w, l, base, VP)
        for g in ("Plants", "Lace", "Net"):
            for n, m, M, v, defs, pic, d, near in sorted(things, key=lambda q: -q[6]):
                if n == g and near: self.one(n, m, M, v, defs, pic, base, VP, V, P)
        self.backdrop(base, eye, VP, V, P)
        for n, m, M, v, defs, pic, d, near in things:
            if n == "Neon" and near: self.one(n, m, M, v, defs, pic, base, VP, V, P)
        c.copy_framebuffer(self.flat, self.fine); return self.film(name, quality)
    def one(self, n, m, M, v, defs, pic, base, VP, V, P):
        c = self.ctx; p, nums, t = self.setup(n, defs, pic); s = p.state; c.front_face = 'cw'; c.cull_face = 'back'
        (c.disable if 'Cull Off' in s or n in ('Lawn', 'People') or self.mats[n][0] == 'Stands' and n != 'Stands' else c.enable)(moderngl.CULL_FACE); blend = n in ('Marks', 'Net', 'Lace', 'Far') or 'Blend' in s and '[_Src]' not in s; first = moderngl.ONE if 'Blend One OneMinus' in s else moderngl.SRC_ALPHA
        if blend: c.enable(moderngl.BLEND); c.blend_func = (moderngl.ONE, moderngl.ONE) if 'Blend One One' in s else (first, moderngl.ONE_MINUS_SRC_ALPHA); self.fine.depth_mask = False
        if 'AlphaToMask On' in s: c.enable_direct(0x809E)
        p.use({**base, **nums, **v, '_M': M, '_VP': VP, '_V': V, '_P': P}, t); m.draw(p); c.disable(moderngl.BLEND); c.disable_direct(0x809E); self.fine.depth_mask = True
    def shade(self, M, wide, long, base, VP):
        c = self.ctx; p, nums, t = self.setup('Shade')
        if not hasattr(self, 'quad'): self.quad = c.buffer(np.array([[-.5, 0, -.5, 0, 0], [.5, 0, -.5, 1, 0], [-.5, 0, .5, 0, 1], [.5, 0, .5, 1, 1]], np.float32).tobytes())
        if not hasattr(self, 'quadv'): self.quadv = c.vertex_array(p.p, [(self.quad, '3f 2f', 'v_at', 'v_uv')])
        p.p['v_colour'] if 'v_colour' in p.p else None; self.quadv.program; loc = p.p['v_colour'].location
        import ctypes; egl = ctypes.CDLL('libEGL.so.1'); get = egl.eglGetProcAddress; get.restype = ctypes.c_void_p; ctypes.CFUNCTYPE(None, ctypes.c_uint, *[ctypes.c_float] * 4)(get(b'glVertexAttrib4f'))(loc, 0, 0, 0, .82)
        c.enable(moderngl.BLEND); c.disable(moderngl.CULL_FACE); c.blend_func = moderngl.ZERO, moderngl.ONE_MINUS_SRC_ALPHA; self.fine.depth_mask = False; p.use({**base, **nums, '_M': M @ move([0, .014, 0]) @ np.diag([wide, 1, long, 1.]), '_VP': VP}, t); self.quadv.render(moderngl.TRIANGLE_STRIP); c.disable(moderngl.BLEND); self.fine.depth_mask = True
    def backdrop(self, base, eye, VP, V, P):
        c = self.ctx
        if not hasattr(self, 'ring'):
            t = open(f'{ROOT}/Editor/Builder.cs').read(); g = lambda n: np.array([float(q.replace('f', '')) for q in re.search(rf'{n} = \{{ ([^}}]*) \}}', t).group(1).split(',')]); side, u, up, vv = g('RingSide'), g('RingU'), g('RingUp'), g('RingV'); n = len(side) * 2 - 1; pts, ids = [], []
            for j in range(len(up)):
                for i in range(n):
                    right = i >= len(side); k = 2 * len(side) - 2 - i if right else i; a = np.radians(-side[k] if right else side[k]); pts.append([np.sin(a), up[j], np.cos(a), 1 - u[k] if right else u[k], vv[j]])
                    if i and j: q = j * n + i; l = q - n; ids += [l - 1, l, q, l - 1, q, q - 1]
            self.ring = (np.array(pts, np.float32), np.array(ids, np.uint32)); pts, ids = [], []
            for j in range(2):
                for i in range(129):
                    a = np.radians(i / 128 * 360 - 150); high = .04 if j == 0 else 14.3; pts.append([np.sin(a) * 2600, np.tan(np.radians(high)) * 2600, np.cos(a) * 2600, i / 64, 224 / 512 + high * 20 / 512])
                    if i and j: q = 129 + i; l = i; ids += [l - 1, q, l, l - 1, q - 1, q]
            self.far = (np.array(pts, np.float32), np.array(ids, np.uint32)); self.rings = {}
        c.disable(moderngl.CULL_FACE); c.depth_func = '<='
        for n, (pts, ids) in (('Sky', self.ring), ('Far', self.far)):
            p, nums, t = self.setup(n)
            if n == 'Sky': x = self.pics(self.sky, srgb=False, wrap='cc', mips=False, aniso=1); t['_Main'] = x; self.lastsky = x
            else: x = t['_Main']; x.repeat_x = True; t['_Edge'].repeat_x = True; c.enable(moderngl.BLEND); c.blend_func = moderngl.SRC_ALPHA, moderngl.ONE_MINUS_SRC_ALPHA
            p.use({**base, **nums, '_M': move([eye[0], 0, eye[2]]) if n == 'Far' else move(eye), '_VP': VP, '_V': V, '_P': P}, t); 
            if n not in self.rings: self.rings[n] = c.vertex_array(p.p, [(c.buffer(pts.tobytes()), '3f 2f', *[a for a in ('v_at', 'v_uv')])], c.buffer(ids.tobytes()))
            self.rings[n].render(); c.disable(moderngl.BLEND)
        c.depth_func = '<'
    def film(self, name, quality=92):
        c = self.ctx; c.disable(moderngl.DEPTH_TEST | moderngl.CULL_FACE); size = lambda t: [1 / t.width, 1 / t.height, t.width, t.height]
        def step(which, source_, to, add=False, glow=None):
            p = Program(c, 'Film', which); p.p; v = getattr(p, 'v', None) or c.vertex_array(p.p, []); p.v = v; to.use(); source_.repeat_x = source_.repeat_y = False; t = {'_BlitTexture': source_, '_ApexGlow': glow or source_}; p.use(dict(self.V, _BlitTexture_TexelSize=size(source_), _ApexFilmSize=size(source_)), t)
            if add: c.enable(moderngl.BLEND); c.blend_func = moderngl.ONE, moderngl.ONE
            v.render(moderngl.TRIANGLES, 3); c.disable(moderngl.BLEND)
        src = self.flat.color_attachments[0]; g = [h.color_attachments[0] for h in self.half]
        for i in range(5): step('Bright' if i == 0 else 'Down', src if i == 0 else g[i - 1], self.half[i])
        for i in range(4, 0, -1): step('Up', g[i], self.half[i - 1], True)
        step('Film', src, self.out, glow=g[0]); a = np.frombuffer(self.out.read(components=3), np.uint8).reshape(self.size[1], self.size[0], 3)[::-1]; a = np.clip(np.where(a / 255 <= .0031308, a / 255 * 12.92, 1.055 * np.power(a / 255, 1 / 2.4) - .055) * 255 + .5, 0, 255).astype(np.uint8); im = Image.fromarray(a)
        if name: im.save(name, quality=quality)
        return im
    def place(self, s, x, high, turn=0, tilt=4, fov=54, name=None):
        p, h = self.circuit.at(s, x); p = p + [0, high, 0]; a = np.arctan2(h[0], h[2]) + np.radians(turn); t = np.radians(tilt); return self.draw(p, np.array([np.sin(a) * np.cos(t), -np.sin(t), np.cos(a) * np.cos(t)]), fov, name)

KINDS = dict(Road=[(), ('APEX_MARKS',)], Racer=[(), ('APEX_SKIN',)], Car=[(), ('APEX_CLOSE',), ('APEX_WHEEL',), ('APEX_WHEEL', 'APEX_CLOSE')], Plants=[(), ('APEX_PALM',)], Veil=[('_KIND_NET',), ('_KIND_LACE',), ('_KIND_FAR',)], Mark=[(), ('APEX_SHADE',)], Fx=[(), ('APEX_GLOW',)])
def check():
    """Does every shader compile? And what does a pixel cost: instructions and pictures read, after the usual tidying up."""
    for f in sorted(os.listdir(f'{ROOT}/Shaders')):
        if not f.endswith('.shader') or f == 'Film.shader': continue
        n = f[:-7]
        for defs in KINDS.get(n, [()]):
            text, _ = source(n, 'Forward')
            if text is None: print(n, 'has no Forward'); continue
            base = f'{TMP}/{os.getpid()}'; open(base + '.hlsl', 'w').write(''.join(f'#define {d} 1\n' for d in defs) + '#define _MAIN_LIGHT_SHADOWS 1\n#define MAIN_LIGHT_CALCULATE_SHADOWS 1\n' + included(re.sub(r'^\s*#pragma.*$', '', text, flags=re.M))); s = {}
            for stage in ('vert', 'frag'): run(['glslangValidator', '-D', '-V', '--auto-map-bindings', '--auto-map-locations', '-e', stage, '-S', stage, base + '.hlsl', '-o', base + '.spv'], n); run(['spirv-opt', '-O', base + '.spv', '-o', base + '.spv'], n); s[stage] = run(['spirv-dis', base + '.spv'], n)
            ops = lambda q: sum(1 for l in q.split('\n') if re.search(r'= Op(F|Dot|Ext|Vector|Matrix|Composite|Select|Image|DP|Any|All|Convert|I|S)', l)); print(f"{n + ' ' + ' '.join(defs):28}  corner {ops(s['vert']):4}   pixel {ops(s['frag']):4}   pictures {len(re.findall('OpImageSample', s['frag'])):2}")

if __name__ == '__main__':
    if sys.argv[1:] == ['check']: check(); sys.exit()
    a = sys.argv[1:]; opt = dict(q.split('=', 1) for q in a if '=' in q); a = [q for q in a if '=' not in q]; w = World(int(a[1]), tuple(int(q) for q in opt.get('size', '1280x720').split('x'))); w.light(int(a[2])); f = [float(q) for q in a[3:9]]
    if 'car' in opt: w.car(opt['car'], f[0] + float(opt.get('ahead', 6)), f[1] + float(opt.get('aside', 0)), int(opt.get('coat', 0)), turned=float(opt.get('turned', 0)))
    for q in opt.get('others', '').split(','):
        if q: s, x, i, k = q.split(':'); w.car(i, float(s), float(x), int(k), near=True)
    w.place(*f, a[0])
