"""Shows the open world without Unity, with the renderer of ../view.   python3 see.py OUT.jpg SKY X Z HIGH TURN TILT FOV [car=ID] [ahead=7] [aside=0] [turned=0] [size=1280x720] [reach=1200]
HIGH: metres over the ground, TURN: degrees from north. The shapes come from the program in dump/, which runs the C# of the game: dotnet build -c Release dump -o /tmp/openw"""
import os, struct, subprocess, sys, json
import numpy as np
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE + '/../view')
import view
TMP = '/tmp/openw'; MAP = os.environ.get('OPEN', view.ROOT + '/World/open.bytes')
def ask(*xz):
    """Height and direction of the ground at places."""
    t = subprocess.run(['dotnet', TMP + '/dump.dll', MAP, 'ask', *[str(float(v)) for v in xz]], check=True, capture_output=True, text=True).stdout.split('\n'); return [[float(v) if v.replace('.', '').replace('-', '').replace('E', '').isdigit() else v for v in l.split()] for l in t if l]
class Spot:
    """Stands in for a circuit: s counts places that one named before."""
    n, step = 1000, 1.
    def __init__(self): self.all = []
    def put(self, p, h): self.all.append((np.array(p, float), np.array(h, float))); return len(self.all) - 1
    def at(self, s, x): return self.all[int(s)]
class Open(view.World):
    def __init__(self, x, z, size=(1280, 720), reach=1200):
        super().__init__(1, size); self.world = []; out = f'{TMP}/{os.getpid()}'; print(subprocess.run(['dotnet', TMP + '/dump.dll', MAP, str(x), str(z), out, str(reach)], check=True, capture_output=True, text=True).stdout.strip()); self.circuit = Spot(); raw = open(out + '.apx', 'rb').read(); n = struct.unpack('<i', raw[4:8])[0]
        self.mats['Window'] = ('Glass', {}, dict(_Tint=[.006, .008, .010, .46], _Cull=0.), []); self.mats['Highway'] = ('Side', {'_Main': 'highway', '_Relief': 'highway_n'}, dict(self.mats['Side'][2]), list(self.mats['Side'][3])); self.mats['Neon'] = ('Neon', {}, dict(_Power=[3.0, .5, .5, .42]), []); self.mats['Flat'] = self.mats['Ground']; names = dict(flat='Flat', road='Road', marks='Marks', ground='Ground', side='Side', signs='Highway', plants='Plants', town='Town', sea='Sea', den='Tunnel', neon='Neon')
        for m in json.loads(raw[8:8 + n])['meshes']: k = m['name'].split(' ')[0]; self.world.append((names[k], view.Mesh(self.ctx, m, raw[8 + n:]), k + 'open'))
        lane = open(out + '.lane', 'rb').read(); self.lane = self.ctx.texture((256, 256), 4, lane, dtype='f2'); self.lane.repeat_x = self.lane.repeat_y = False; os.remove(out + '.apx'); os.remove(out + '.lane')
    def light(self, i, *a, **k):
        super().light(i, *a, **k); self.T['_ApexLaneMap'] = self.lane; self.V['_ApexLane'] = [-1024, -1024, 1 / 2048, 1 / 2048]; self.V['_ApexMood'][0] *= 1.15 / .55; self.V['_ApexDenSun'] = [0, 0, 0, 1]; self.V['_ApexDenSky'] = view.four(np.array(self.w['denSky'])[:3] * .55); self.V['_ApexOpen'] = 1.
    def tracks(self, x, z, way, bend=.02, long=26, deep=.9):
        """Prints of two wheels that came along here, as Shaders/Print.shader draws them."""
        N, S = 2048, 102.4; at = (np.arange(N) + .5) * S / N; X = (at - x + S / 2) % S - S / 2; Z = ((at - z + S / 2) % S - S / 2)[:, None]; a = np.radians(way); f = X * np.sin(a) + Z * np.cos(a); r = X * np.cos(a) - Z * np.sin(a) - bend * f * f; m = np.zeros((N, N, 2))
        for o in (-.82, .82):
            q = np.abs((r - o) / .25); step = lambda a, b, t: (lambda t: t * t * (3 - 2 * t))(np.clip((t - a) / (b - a), 0, 1)); bar = (f * 5.5 + q * .7) % 1; lug = step(0, .2, bar) * (1 - step(.5, .7, bar)); on = (f > -4) & (f < long) & (q < 1); m[..., 0] = np.maximum(m[..., 0], on * (1 - step(.58, .72, q)) * deep * (.62 + .38 * lug)); m[..., 1] = np.maximum(m[..., 1], on * step(.62, .78, q) * (1 - step(.82, 1, q)) * deep * .8)
        t = self.ctx.texture((N, N), 2, (m * 255).astype(np.uint8).tobytes()); t.repeat_x = t.repeat_y = True; self.T['_ApexTracks'] = t; self.V['_ApexTracksAt'] = [x, z, 1 / S, S / N]
    def park(self, id, x, z, way, coat=0, **k):
        y = ask(x, z)[0][2]; a = np.radians(way); s = self.circuit.put([x, y, z], [np.sin(a), 0, np.cos(a)]); self.car(id, s, 0, coat, near=True, **k)
    def folk(self, who, clip, frame, x, z, way, high=None):
        """One of the people of the town in a pose."""
        import importlib.util; s = importlib.util.spec_from_file_location('people_see', HERE + '/../people/see.py'); m = importlib.util.module_from_spec(s); s.loader.exec_module(m); up, sets, people = self.all_people = getattr(self, 'all_people', None) or m.load(); P, N, uv, F = m.posed(up, sets, people[who], clip, frame, 0)
        q = view.Mesh.__new__(view.Mesh); q.name, q.ctx, q.k, q.i, q.made = 'Folk', self.ctx, 2, self.ctx.buffer(F.astype('<u2').tobytes()), {}; q.center, q.size = np.array([0, .9, 0]), np.array([2, 2, 2.]); q.parts = {'POSITION': P.astype('f4'), 'NORMAL': N.astype('f4'), 'TEXCOORD0': uv.astype('f4')}
        y = ask(x, z)[0][2] if high is None else high; M = view.move([x, y, z]) @ view.rot('y', way); self.things = getattr(self, 'things', []); self.things.append(('Folk', q, M, {}, (), {'_Main': f'people_{who}'}))
    def suv(self, id, x, z, way, coat=0, open_=(0,) * 6, steer=0., high=None, lights=0, beam=False):
        """A car with doors, bonnet and tailgate of its own. open_: how far each of them stands open, 0 to 1."""
        import re
        g = ask(x, z)[0]; y = g[2] if high is None else high; a = np.radians(way); f = np.array([np.sin(a), 0, np.cos(a)]); up = np.array(g[3:6]) if high is None else np.array([0, 1, 0.]); f = f - up * np.dot(f, up); f /= np.linalg.norm(f); M = np.eye(4); M[:3, 0], M[:3, 1], M[:3, 2], M[:3, 3] = np.cross(up, f), up, f, [x, y, z]
        s = self.circuit.put([x, y, z], f); before = len(getattr(self, 'things', [])); self.car(id, s, 0, coat, steer=steer); body = self.things[before]; self.things[before:] = [(n, m, M @ np.linalg.inv(body[2]) @ M_, dict(v, _Signals=[0, 0, 0, lights], _Body=[0, 0, 0, 0]), d, p) for n, m, M_, v, d, p in self.things[before:]]; base = self.things[before][3]; sh = self.cars[id]; self.shades[-1] = (M, *self.shades[-1][1:])
        if not beam: self.V['_ApexBeams'] = 0.
        src = open(view.ROOT + '/Scripts/Vehicle/CarParts.cs').read(); hinge = re.findall(r'new Hinge\((-?[\d.]+)f?, (-?[\d.]+)f?, (-?[\d.]+)f?, Vector3\.(\w+), (-?[\d.]+)f?\)', re.search(r'Hinge\[\] %s = \{(.*?)\};' % ('Urus' if id == 'urus' else 'G65'), src).group(1)); hub = [float(q) for q in re.findall(r'Vector3\((-?[\d.]+)f?, (-?[\d.]+)f?, (-?[\d.]+)f?\)', src.split('Vector3 Hub(')[1])[0 if id == 'urus' else 1]]
        def add(k, M_, glass=False): self.things.append(('Window' if glass else 'Racer', sh[k], M_, {} if glass else base, (), {}))
        for k in ('inside',): add(k, M)
        add('steer', M @ view.move(hub)); add('glass', M, True)
        for i, (hx, hy, hz, axis, turn) in enumerate(hinge): k = ['door0', 'door1', 'door2', 'door3', 'bonnet', 'tail'][i]; T = M @ view.move([float(hx), float(hy), float(hz)]) @ view.rot('y' if axis == 'up' else 'x', float(turn) * open_[i]); add(k, T); (k + 'glass' in sh) and add(k + 'glass', T, True)
def main(a):
    o = dict(q.split('=') for q in a if '=' in q); p = [q for q in a if '=' not in q]; out, sky = p[0], int(p[1]); x, z, high, turn, tilt, fov = map(float, p[2:8]); size = tuple(map(int, o.get('size', '1280x720').split('x'))); w = Open(x, z, size, float(o.get('reach', 1200))); w.light(sky); yaw, t = np.radians(turn), np.radians(-tilt); f = np.array([np.sin(yaw), 0, np.cos(yaw)])
    if 'tracks' in o: w.tracks(x + f[0] * 4, z + f[2] * 4, turn + float(o['tracks']))
    if 'car' in o: d, e = float(o.get('ahead', 7)), float(o.get('aside', 0)); w.park(o['car'], x + f[0] * d + f[2] * e, z + f[2] * d - f[0] * e, turn + float(o.get('turned', 0)), int(o.get('coat', 0)))
    # folk=WHO:CLIP:PICTURE:AHEAD:ASIDE:TURNED,...   people before the viewer
    for q in o.get('folk', '').split(',') if 'folk' in o else []: k = q.split(':'); d, e = float(k[3]), float(k[4]); w.folk(int(k[0]), k[1], int(k[2]), x + f[0] * d + f[2] * e, z + f[2] * d - f[0] * e, turn + float(k[5]))
    y = ask(x, z)[0][2]; w.draw(np.array([x, y + high, z]), [f[0] * np.cos(t), np.sin(t), f[2] * np.cos(t)], fov, out)
if __name__ == '__main__': main(sys.argv[1:])
