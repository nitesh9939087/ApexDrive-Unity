"""Shows a piece of the endless road without Unity, with the renderer of ../view.   python3 see.py OUT.jpg SEED COUNTRY SKY METRES X HEIGHT TURN TILT FOV [car=ID] [others=S:X:ID:COAT,...] [size=1280x720]
COUNTRY 0 to 4 as in EndlessRoad.cs. The shapes come from the program in dump/, which runs the C# of the game: dotnet build -c Release dump -o /tmp/endless"""
import os, struct, subprocess, sys
import numpy as np
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE + '/../view')
import view, moderngl
TMP = '/tmp/endless'

class Road(view.World):
    """The world of view.py with the shapes of the endless road in it. at: metres of the road where the picture is taken."""
    def __init__(self, seed, country, at, size=(1280, 720), oneway=0, reach=1500):
        self.world = []; super().__init__(1, size); self.world = []; out = f'{TMP}/{seed}-{country}-{os.getpid()}'; subprocess.run(['dotnet', TMP + '/dump.dll', str(seed), str(country), str(int(at)), out, str(oneway), str(reach)], check=True)
        self.circuit = view.Circuit(out + '.circuit'); root = view.ROOT; view_shapes = open(out + '.apx', 'rb').read(); import json; n = struct.unpack('<i', view_shapes[4:8])[0]
        self.mats['Highway'] = ('Side', {'_Main': 'highway', '_Relief': 'highway_n'}, dict(self.mats['Side'][2]), list(self.mats['Side'][3])); self.mats['Neon'] = ('Neon', {}, dict(_Power=[3.0, .5, .5, .42]), []); names = dict(road='Road', marks='Marks', ground='Ground', side='Side', signs='Highway', plants='Plants', town='Town', sea='Sea', den='Tunnel', neon='Neon')
        for m in json.loads(view_shapes[8:8 + n])['meshes']: k = m['name'].split(' ')[0]; self.world.append((names[k], view.Mesh(self.ctx, m, view_shapes[8 + n:]), k))
        lane = open(out + '.lane', 'rb').read(); self.lane = self.ctx.texture((256, 256), 4, lane, dtype='f2'); self.lane.repeat_x = self.lane.repeat_y = True
    def ride(self, id, s, x, coat, turned=0, far=False):
        """One of the trucks and buses of vehicles.py."""
        import re
        if not hasattr(self, 'rides'): self.rides = {m.name: m for m in view.shapes(self.ctx, 'Traffic')}
        src = open(view.ROOT + '/Scripts/Core/Traffic.cs').read(); plain = re.search(rf'Plain\("{id}", ([^)]*)\)', src)
        if plain:                                                   # a car of Car Studio: any paint
            q = [float(v.strip(' f')) for v in plain.group(1).split(',')[:14]]; look = open(view.ROOT + '/Scripts/Vehicle/RacerLook.cs').read(); rows = lambda k: [[float(c.strip(' f')) for c in v.split(',')] for v in re.findall(r'new Vector4\(([^)]*)\)', re.search(rf'Vector4\[\] {k} = (.*?);', look).group(1))]; p, h = self.circuit.at(s, x); M = view.move(p) @ view.rot('y', np.degrees(np.arctan2(h[0], h[2])) + turned); hub = [q[7], q[9], q[8], q[9]], [q[7], q[9], -q[8], q[9]]
            self.things = getattr(self, 'things', []) + [('Racer', self.rides[f'{id} 0 ' + ('far' if far else 'near')], M, dict(_Front=hub[0], _Rear=hub[1], _Rim=[.4, .4, .4, 0], _Motion=[.4, 0, 0, 0], _Alone=0, _Paint=rows('First')[int(coat)], _Second=rows('Second')[int(coat)]), (), {})]; self.shades = getattr(self, 'shades', []) + [(M, q[3] * 2 + .3, q[4] * 2 + .5)]; return
        row = next(l for l in open(view.ROOT + '/Scripts/Core/Traffic.cs') if f'id = "{id}"' in l); g = lambda k: float(re.search(rf'\b{k} = (-?[\d.]+)f?', row).group(1)); p, h = self.circuit.at(s, x); M = view.move(p) @ view.rot('y', np.degrees(np.arctan2(h[0], h[2])) + turned); r = g('radius')
        self.things = getattr(self, 'things', []) + [('Racer', self.rides[f'{id} {coat} ' + ('far' if far else 'near')], M, dict(_Front=[g('frontX'), r, g('frontZ'), r], _Rear=[g('rearX'), r, g('rearZ'), r], _Rim=[.4, .4, .4, 0], _Motion=[.4, 0, 0, 0], _Alone=0, _Paint=[1, 1, 1, 0], _Second=[1, 1, 1, 0]), ('APEX_SKIN',), {'_Skin': 'traffic'})]; self.shades = getattr(self, 'shades', []) + [(M, g('wide') * 2 + .3, g('half') * 2 + .5)]
    def light(self, i, *a, **k):
        super().light(i, *a, **k); self.T['_ApexLaneMap'] = self.lane; self.V['_ApexLane'] = [0, 0, 1 / 2048, 1 / 2048]; self.V['_ApexMood'][0] *= 1.35 / .55; self.V['_ApexDenSun'] = [0, 0, 0, 1]; self.V['_ApexDenSky'] = view.four(np.array(self.w['denSky'])[:3] * .55)

RIDES = ('auto', 'van', 'truck', 'tanker', 'bus', 'sedan', 'hatch', 'suv', 'sport', 'pickup', 'mover', 'box')
def main(a):
    o = dict(x.split('=') for x in a if '=' in x); p = [x for x in a if '=' not in x]; out, seed, country, sky, s, x, h, turn, tilt, fov = p[0], int(p[1]), int(p[2]), int(p[3]), *map(float, p[4:10]); size = tuple(map(int, o.get('size', '1280x720').split('x')))
    w = Road(seed, country, s, size, int(o.get('oneway', 0)), int(o.get('reach', 1500))); w.light(sky); q, d = w.circuit.at(s % 3200, x); yaw = np.arctan2(d[0], d[2]) + np.radians(turn); t = np.radians(-tilt)
    if 'car' in o: w.car(o['car'], (s + float(o.get('ahead', 7))) % 3200, x, 0, near=True)
    for c in filter(None, o.get('others', '').split(',')): cs, cx, i, k = c.split(':')[:4]; back = 180 if float(cx) > 0 and not int(o.get('oneway', 0)) else 0; (w.ride if i in RIDES else w.car)(i, (s + float(cs)) % 3200, float(cx), int(k), turned=back, **({'far': c.endswith(':far')} if i in RIDES else {'near': True}))
    w.draw(np.array(q) + [0, h, 0], [np.sin(yaw) * np.cos(t), np.sin(t), np.cos(yaw) * np.cos(t)], fov, out)
if __name__ == '__main__': main(sys.argv[1:])
