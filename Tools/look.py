"""Pictures and light for Unity. python3 look.py WEB/www/assets OUT(Assets/ApexDrive) [pictures] [skies] [lane]"""
import os, struct, sys
import numpy as np
from PIL import Image
import lay
from circuit import LAP

W, OUT = sys.argv[1], sys.argv[2]; what = sys.argv[3:] or ['pictures', 'skies', 'lane']; T = OUT + '/Textures'; os.makedirs(T, exist_ok=True)
pic = lambda f: Image.open(f'{W}/{f}')
def jpg(im, name, q=95): im.convert('RGB').save(f'{T}/{name}.jpg', quality=q, subsampling=0)
def png(im, name): im.save(f'{T}/{name}.png', optimize=True)

def pictures():
    # Towers of tiles, one below the other: Unity cuts them into the layers of an array.
    day = pic('city/town_day.webp').convert('RGB'); glass = pic('city/town_glass.webp').convert('L').resize(day.size, Image.BICUBIC); day.putalpha(glass); png(day, 'town_day'); jpg(pic('city/town_night.webp'), 'town_night')
    g = pic('coast/ground.webp').convert('RGB'); k = g.width // 2; tower = Image.new('RGB', (k, k * 8)); [tower.paste(g.crop((i % 2 * k, i // 2 * k, i % 2 * k + k, i // 2 * k + k)), (0, i * k)) for i in range(8)]; jpg(tower, 'ground', 93)
    for a, b in dict(trackside='trackside/trackside.webp', things='coast/things.webp', stands='stands/stands.webp', lawn='stands/lawn.jpg', tunnel='stands/tunnel.webp', far_land='city/far_land.webp', far_edge='city/far_edge.webp', waves='coast/waves.jpg',
                     asphalt_grain='textures/asphalt_grain.jpg', asphalt_wide='textures/asphalt_wide.jpg', car_parts='cars/rb16b_parts.webp', car_parts_info='cars/rb16b_parts_info.jpg', car_skin_info='cars/rb16b_skin_info.jpg', rivals='cars/rivals.webp', rivals_n='cars/rivals_n.jpg',
                     sky_day='hdri/day.webp', sky_golden='hdri/golden.webp', sky_sunrise='hdri/sunrise.webp', sky_rain='hdri/rain.webp', sky_night='hdri/night.webp', fx='fx/fx_sheet.jpg').items(): jpg(pic(b), a)
    # The liveries of invented teams only.
    for i in range(1, 6): jpg(pic(f'cars/rb16b_skin_{i}.webp'), f'car_skin_{i}')
    for a, b in dict(crowd='stands/crowd.webp', lace='coast/lace.webp', plants='trees/plants.webp').items(): png(pic(b).convert('RGBA'), a)
    png(pic('textures/asphalt_marks.png').convert('L'), 'asphalt_marks')
    # The grain drawn out along the road, as the eye sees it at speed.
    a = np.asarray(pic('textures/asphalt_grain.jpg').convert('RGB'), float) / 255; n = a.shape[0]; f = np.fft.rfft(a, axis=0); m = int(n * .5 / 3.2); box = np.zeros(n); box[:m] = 1. / m; box = np.roll(box, -m // 2); s = np.fft.irfft(f * np.fft.rfft(box)[:, None, None], n, axis=0); mean = a.mean((0, 1)); s = np.clip(mean + (s - mean) * 2.1, 0, 1)
    jpg(Image.fromarray((s * 255).round().astype(np.uint8)).resize((1024, 256), Image.BOX), 'asphalt_streaks', 96)
    # The catch fence: thin wires, thicker ones between, posts.
    net = np.zeros((1024, 2048), np.uint8); H, V = net.shape
    for i in range(68): x = int(i * V / 68); net[:, x:x + 3] = 216
    for i in range(42): y = int(i * H / 42); net[y:y + 3] = 216
    for i in range(7): y = min(H - 8, int(i * H / 6)); net[y:y + 8] = 255
    net[:, :28] = 255; net[:, -28:] = 255; png(Image.fromarray(net).resize((1024, 512), Image.BOX), 'net')
    # Fibres of the carbon, see weaveMap of the web version.
    n = 256; c = n // 4; r = np.random.default_rng(7); y, x = np.mgrid[:n, :n]; i, j = x // c, y // c; u, v = (x + .5) / c - i - .5, (y + .5) / c - j - .5; along = (i - j + 4) % 4 < 2; ac, wy = np.where(along, u, v), np.where(along, v, u); lean, fall = ac * 1.5, wy * .35; edge = 1 - np.maximum(0, np.abs(ac) - .38) * 5; g = r.random((n, n)); g = (g + np.roll(g, 1, 0) + np.roll(g, 1, 1)) / 3
    png(Image.fromarray(np.stack([127.5 + 127 * np.clip(np.where(along, lean, fall), -1, 1), 127.5 + 127 * np.clip(np.where(along, fall, lean), -1, 1), 255 * np.clip(np.where(along, .78, .5) * edge, 0, 1), 255 * g], -1).astype(np.uint8), 'RGBA'), 'weave')
    print('pictures', sum(os.path.getsize(f'{T}/{f}') for f in os.listdir(T)) >> 20, 'MB')

# --- Skies: a cube picture for reflections, each smaller step for a rougher surface, and ten colours for the light on matt surfaces.
SIZE, STEPS = 128, 5
def way(size):
    """Directions of the six sides as Unity counts them: +x -x +y -y +z -z, rows from the top."""
    b, a = np.mgrid[:size, :size]; a, b = (a + .5) * 2 / size - 1, 1 - (b + .5) * 2 / size; o = np.ones_like(a)
    d = np.stack([np.stack(s, -1) for s in ((o, b, -a), (-o, b, a), (a, o, -b), (a, -o, b), (a, b, o), (-a, b, -o))]); return d / np.linalg.norm(d, axis=-1)[..., None]
def rgb9e5(c):
    c = np.clip(c, 0, 65408.); m = c.max(-1); e = np.maximum(-16, np.floor(np.log2(np.maximum(m, 1e-9)))) + 16; d = 2. ** (e - 24); e = np.where(np.floor(m / d + .5) == 512, e + 1, e); d = 2. ** (e - 24); q = np.floor(c / d[..., None] + .5).astype(np.uint32)
    return q[..., 0] | q[..., 1] << 9 | q[..., 2] << 18 | e.astype(np.uint32) << 27
def skies():
    out = b''; terms = []
    for name in ('golden', 'night', 'rain', 'sunrise', 'day'):
        im = np.asarray(pic(f'hdri/{name}_light.jpg').convert('RGB'), float) / 255; L = im * im * 8; H, V = L.shape[:2]
        def look(d):
            u = (.5 + np.arctan2(d[..., 0], d[..., 2]) / 2 / np.pi) * V - .5; v = np.clip((.5 - np.arcsin(np.clip(d[..., 1], -1, 1)) / np.pi) * H - .5, 0, H - 1.001); i, j = np.floor(u).astype(int), np.floor(v).astype(int); f, g = (u - i)[..., None], (v - j)[..., None]
            return (L[j, i % V] * (1 - f) + L[j, (i + 1) % V] * f) * (1 - g) + (L[j + 1, i % V] * (1 - f) + L[j + 1, (i + 1) % V] * f) * g
        def small(k): return L.reshape(H // k, k, V // k, k, 3).mean((1, 3))
        levels = []
        for step in range(8):
            size = SIZE >> step; d = way(size)
            if step == 0: levels.append(look(d)); continue
            rough = min(1, step / STEPS); k = {1: 2, 2: 4}.get(step, 8); S = small(k); h, w = S.shape[:2]; az = ((np.arange(w) + .5) / w - .5) * 2 * np.pi; el = (.5 - (np.arange(h) + .5) / h) * np.pi
            q = np.stack([np.cos(el)[:, None] * np.sin(az), np.repeat(np.sin(el)[:, None], w, 1), np.cos(el)[:, None] * np.cos(az)], -1).reshape(-1, 3); area = np.repeat(np.cos(el), w); a2 = rough ** 4; r = []
            for part in np.array_split(d.reshape(-1, 3), max(1, size * size * 6 // 2048)):
                c = np.clip(part @ q.T, -1, 1); nh2 = (1 + c) / 2; g = np.maximum(c, 0) * a2 / (nh2 * (a2 - 1) + 1) ** 2 * area; r.append(g @ S.reshape(-1, 3) / g.sum(1)[:, None])
            levels.append(np.concatenate(r).reshape(6, size, size, 3))
        d = way(4); x, y, z = d.reshape(-1, 3).T; A = np.stack([0 * x + 1, x, y, z, x * y, y * z, x * z, x * x, y * y, y ** 3], 1); t = np.linalg.lstsq(A, levels[5].reshape(-1, 3), rcond=None)[0]; terms.append(t)
        # Unity wants a side with all its steps, one side after the other, rows from the bottom... as SetPixelData takes them: side by side for each step.
        for l in levels: out += rgb9e5(l).astype('<u4').tobytes()
        print(name, 'mean', levels[5].mean((0, 1, 2)).round(3), 'up', levels[5][2].mean((0, 1)).round(3), 'fit off by', np.abs(A @ t - levels[5].reshape(-1, 3)).max().round(4))
    open(OUT + '/World/skies.bytes', 'wb').write(b'SKY1' + struct.pack('<iii', 5, SIZE, 8) + np.array(terms, np.float32).tobytes() + out)

def lane():
    """Where a point of the world lies on the circuit: metres to the right of its middle, height of the road, turn of the floodlight masts, metres from the middle of the tunnel."""
    C = lay.load(); PAD, NX, NY = 90., 640, 840; x0, x1, z0, z1 = C.x.min() - PAD, C.x.max() + PAD, C.z.min() - PAD, C.z.max() + PAD
    gx, gz = x0 + (np.arange(NX) + .5) / NX * (x1 - x0), z0 + (np.arange(NY) + .5) / NY * (z1 - z0); X, Z = np.meshgrid(gx, gz); p = np.stack([X.ravel(), Z.ravel()], 1); d, i = C.nearest(p)
    s = i.astype(float); hx, hz = C.hx[0][i], C.hz[0][i]; dx, dz = p[:, 0] - C.x[i], p[:, 1] - C.z[i]; s = s + dx * hx + dz * hz; side = dx * hz - dz * hx; side = np.where(np.abs(side) < .3, side, np.sign(side) * d)
    a = np.stack([np.clip(side, -200, 200), C.up[i], np.cos((s - 30) * np.pi / 60), np.clip(-(s - 2750), -400, 400)], 1).astype(np.float16)
    open(OUT + '/World/lane.bytes', 'wb').write(b'LAN1' + struct.pack('<iiffff', NX, NY, x0, z0, x1 - x0, z1 - z0) + a.tobytes()); print('lane', x0, x1, z0, z1, 'pixel', (x1 - x0) / NX, (z1 - z0) / NY)

for w in what: globals()[w]()
