"""What stands beside the road, as the paint of a car and wet asphalt mirror it: Textures/around_0.png (harbour) and around_1.png (valley).

    python3 around.py [TRACK ...]        needs the same as view.py

One column for every step along the lap, seen from the middle of the road, 0.25 m high. The middle of the picture is the horizon; upwards it goes
over the right side to the zenith, downwards over the left side. A place lies at up / (up + aside), see ApexAround in Shaders/Apex.hlsl.
Colour: light of a clear day without haze, half as bright, as a screen colour. Alpha: how much of the sky it hides.
"""
import os, sys, time
import numpy as np, moderngl
from PIL import Image
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__))); import view
COLS, ROWS, TOGETHER = 4096, 128, 1

def bake(track, first=0, last=COLS):
    w = view.World(track, (TOGETHER * 2, ROWS * 2)); w.light(4); w.V['_ApexMood'] = [0, 0, 0, w.V['_ApexMood'][3]]; w.V['_ApexSharp'] = 0.; c = w.ctx; long = w.circuit.n * w.circuit.step; step = long / COLS; W, H = w.size
    far = c.framebuffer([c.renderbuffer((W, H), 4, samples=4, dtype='f2')], c.depth_renderbuffer((W, H), samples=4)); flat = c.framebuffer([c.texture((W, H), 4, dtype='f2')]); out = np.zeros((ROWS * 2, last - first, 4), np.float32); w.draw(np.array([0., 5, 0]), np.array([0., 0, 1]), 50); near = None
    half = step * TOGETHER / 2 / (12 * np.sqrt(.5)); P = view.persp(90, half, .3, 3000)
    for k in range(first, last, TOGETHER):
        s = (k + TOGETHER / 2) * step; p, h = w.circuit.at(s, 0); eye = p + [0, .25, 0]; right = np.array([h[2], 0, -h[0]])
        if near is None or np.linalg.norm(near - eye) > 22: near = eye; w.maps(eye)
        base = dict(w.V, _WorldSpaceCameraPos=eye, _ScreenParams=[W, H, 1 + 1 / W, 1 + 1 / H], _LightDirection=w.way, _KindNone=0, _ShadowNear=w.two[0], _ShadowFar=w.two[1])
        for side in (1, -1):
            f = right * side * np.sqrt(.5) + np.array([0, np.sqrt(.5), 0]); V = view.look(eye, f); VP = P @ V; w.fine = far; far.use(); far.clear(0, 0, 0, 0, depth=1.); c.enable(moderngl.DEPTH_TEST); c.depth_func = '<'
            for n, m, k_, d in w.about(eye, right * side): w.one(n, m, np.eye(4), {}, None, None, base, VP, V, P)
            c.copy_framebuffer(flat, far); a = np.frombuffer(flat.read(components=4, dtype='f2'), np.float16).reshape(ROWS, 2, TOGETHER, 2, 4).astype(np.float32); a[..., :3] = np.minimum(a[..., :3], 4) ; a = a.mean((1, 3)); a = a if side < 0 else a[:, ::-1]
            # The first row lies at the horizon. The right side runs up from the middle of the picture, the left side down.
            out[(slice(ROWS - 1, None, -1) if side > 0 else slice(ROWS, None)), k - first:k - first + TOGETHER] = a
    return out
def maps(self, eye):
    """Shadows around a place, as World.draw makes them."""
    c = self.ctx; self.two = []; ends = [(n, m) for n, m, k in self.world if n not in ('Road', 'Marks', 'Ground', 'Sea', 'Net', 'Lace', 'People', 'Lawn')]
    for f, r in zip(self.dark, (34., 110.)):
        L = view.look(eye, -self.way); S = np.diag([1 / r, 1 / r, -1 / 260, 1.]) @ L; self.two.append(S); f.use(); f.clear(depth=1.); c.disable(moderngl.CULL_FACE)
        for n, m in ends:
            if np.linalg.norm(m.center - eye) > r * 1.5 + np.linalg.norm(m.size) / 2: continue
            p, nums, t = self.setup(n, None, None, 'Shadow')
            if p.ok: p.use({**self.V, **nums, '_WorldSpaceCameraPos': eye, '_ScreenParams': [1, 1, 1, 1], '_LightDirection': self.way, '_M': np.eye(4), '_VP': S, '_V': L, '_P': np.eye(4)}, t); m.draw(p)
def about(self, eye, way):
    for n, m, k in sorted(self.world, key=lambda q: q[0] == 'Plants'):
        if n in ('Net', 'Lace', 'Marks', 'Road') or k == 'midSide': continue
        d = np.linalg.norm(np.maximum(0, np.abs(eye - m.center) - m.size / 2))
        if d < 900 and np.dot(m.center - eye, way) > -np.linalg.norm(m.size) / 2: yield n, m, k, d
view.World.maps, view.World.about = maps, about

if __name__ == '__main__':
    a = sys.argv[1:]
    if len(a) == 4 and a[0] == 'part': np.save(a[3] , bake(int(a[1]), *[int(q) for q in a[2].split('-')])); sys.exit()
    import subprocess, tempfile
    for t in [int(q) for q in a] or [0, 1]:
        many = 4; at = [COLS * i // many for i in range(many + 1)]; files = [f'{tempfile.gettempdir()}/around_{t}_{i}.npy' for i in range(many)]; run = [subprocess.Popen([sys.executable, __file__, 'part', str(t), f'{at[i]}-{at[i + 1]}', files[i]], stdout=subprocess.DEVNULL) for i in range(many)]
        if any(r.wait() for r in run): raise SystemExit('failed')
        o = np.concatenate([np.load(f) for f in files], 1); cover = np.clip(o[..., 3:], 0, 1); c = o[..., :3] / np.maximum(cover, .02) / 2; c = np.clip(c, 0, 1)
        # Under the edge of things the colour goes on, so that small steps of the picture do not get dark there.
        import cv2; blur = lambda q: cv2.GaussianBlur(np.pad(q, ((0, 0), (60, 60), (0, 0)), 'wrap'), (0, 0), 9)[:, 60:-60]; soft = blur(c * cover) / np.maximum(blur(np.repeat(cover, 3, 2)), 1e-3); c = np.where(cover > .3, c, soft); c = np.where(c <= .0031308, c * 12.92, 1.055 * np.power(np.maximum(c, 1e-6), 1 / 2.4) - .055)
        Image.fromarray(np.clip(np.concatenate([c, cover], 2) * 255 + .5, 0, 255).astype(np.uint8)).save(f'{view.ROOT}/Textures/around_{t}.png', optimize=True); print('around', t, os.path.getsize(f'{view.ROOT}/Textures/around_{t}.png') // 1024, 'KB')
