"""The five paints of the player's Formula car on the car that the others are shown with: python3 ownpaint.py [Assets/ApexDrive]
Online everybody has to see a car in the paint that its driver sees. The two cars are not the same shape, so each spot of
Rivals.apx takes the colour of the nearest spot of the player's car that looks the same way. Letters would come over in pieces: they are wiped off first and written
anew where the teams have theirs. Writes Textures/rivals_own.jpg,
laid out like rivals.jpg with the paints 0 to 4 in the places of the teams 0 to 4."""
import json, os, struct, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFont
from scipy import ndimage
from scipy.spatial import cKDTree

HOME = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(os.path.abspath(__file__)), '../Assets/ApexDrive')
KIND = {'Float32': np.float32, 'SNorm8': np.int8, 'UNorm8': np.uint8, 'UNorm16': np.uint16}; ONE = {'Float32': 1, 'SNorm8': 127, 'UNorm8': 255, 'UNorm16': 65535}
# base place of the picture of each step of detail, its size and how many stand in a row: see RivalLook.Skin
STEPS = {'near': (0, 0, 512, 4), 'mid': (0, 1536, 256, 8), 'far': (1024, 1792, 96, 8)}
AHEAD = .14     # RivalLook puts its hull so far ahead

# Of each paint: name, number, colour of the letters, colour of APEX on the rear wing, of the number on the nose, and where letters stand in its picture.
DARK, WHITE, GOLD, GREEN = (22, 24, 27), (245, 245, 243), (201, 152, 62), (8, 120, 76); BOTH = [(1215, 240, 1282, 395), (312, 1436, 468, 1512)]; SMALL = [(222, 1150, 448, 1204), (776, 1200, 1010, 1260)]
PAINTS = [('TIDE', '8', DARK, WHITE, WHITE, [(236, 45, 440, 128), (420, 296, 604, 396), (890, 145, 992, 222), (95, 920, 188, 1012)], [(1668, 168, 1712, 326)]),
          ('PAPAYA', '21', WHITE, DARK, WHITE, [(220, 50, 520, 146), (328, 304, 625, 404), (900, 186, 1006, 295), (94, 850, 192, 966)], [(1636, 200, 1742, 330)]),
          ('SCARLET', '5', WHITE, WHITE, DARK, [(184, 90, 498, 180), (346, 340, 664, 432), (934, 178, 1044, 254), (134, 894, 204, 972)], [(1640, 200, 1735, 335)]),
          ('', '27', GREEN, WHITE, GREEN, [(908, 346, 986, 444), (80, 700, 158, 816)], [(1636, 200, 1742, 330)]),
          ('BLACK GOLD', '9', GOLD, GOLD, GOLD, [(186, 90, 534, 172), (311, 336, 666, 422), (916, 264, 1000, 334), (104, 820, 182, 890)], [(1650, 205, 1730, 330)])]
# Where the teams have their letters (the number on the nose stands where the player's car has it), in the picture of the finest step: middle, height of the letters, most length, how much turned, seen in a mirror.
PLACES = [('name', (19, 311), 19, 118, 84, False), ('name', (357, 297), 19, 118, 96, True), ('wing', (167, 308), 30, 90, 90, False), ('nose', (421, 158), 21, 24, 6, False), ('number', (118, 357), 17, 30, 84, False), ('number', (321, 388), 17, 30, 104, True)]

def wiped(im, k):
    """The paint without its letters."""
    name, number, letters, wing, nose, at, front = PAINTS[k]; gone = np.zeros(im.shape[:2], bool)
    for places, colour in ((at, letters), (BOTH, wing), (front, nose), (SMALL, None)):
        for x0, y0, x1, y1 in places:
            part = im[y0:y1, x0:x1]; back = np.median(part.reshape(-1, 3), axis=0); off = np.linalg.norm(part - back, axis=2) > 60 if colour is None else np.linalg.norm(part - np.array(colour, float), axis=2) < 105; gone[y0:y1, x0:x1] |= off
    gone = ndimage.binary_dilation(gone, iterations=4); from_ = ndimage.distance_transform_edt(gone, return_distances=False, return_indices=True); return im[tuple(from_)]

def letters(tile, k):
    """Writes name, wing and numbers on the picture of the finest step."""
    name, number, colour, wing, nose, _, _ = PAINTS[k]; big = 4; tile = tile.copy(); old = tile[144:173, 408:435]; old[:] = np.median(old.reshape(-1, 3), axis=0)     # what is left of the old number
    im = Image.fromarray(np.clip(tile, 0, 255).astype(np.uint8)).resize((512 * big,) * 2, Image.BICUBIC)
    for what, (x, y), high, long, turn, mirror in PLACES:
        text = {'name': name, 'wing': 'APEX'}.get(what, number); ink = {'wing': wing, 'nose': nose}.get(what, colour)
        if not text: continue
        font = ImageFont.truetype(HOME + '/Fonts/BarlowCondensed-BoldItalic.ttf', int(high * big / .7)); box = font.getbbox(text); one = Image.new('L', (box[2] - box[0] + 8, box[3] - box[1] + 8)); ImageDraw.Draw(one).text((4 - box[0], 4 - box[1]), text, 255, font=font)
        if one.width > long * big: one = one.resize((long * big, one.height), Image.LANCZOS)
        one = one.rotate(turn if not mirror else 180 - turn, Image.BICUBIC, expand=True) if not mirror else one.rotate(180 - turn, Image.BICUBIC, expand=True).transpose(Image.FLIP_TOP_BOTTOM); im.paste(Image.new('RGB', one.size, ink), (int(x * big - one.width / 2), int(y * big - one.height / 2)), one)
    return np.asarray(im.resize((512, 512), Image.LANCZOS)).astype(np.float32)

def calm(tile, soft=2.6, big=3, many=7):
    """The edges between two colours come over frayed, since each spot takes its colour alone. Drawn smooth again: each spot goes to the colour that most of its neighbours have. soft: how far it looks round; the thin lines of BLACK GOLD bear little of it."""
    from scipy.cluster.vq import kmeans2
    im = np.asarray(Image.fromarray(np.clip(tile, 0, 255).astype(np.uint8)).resize((512 * big,) * 2, Image.BILINEAR)).astype(np.float32); flat = tile.reshape(-1, 3).astype(float); colours, _ = kmeans2(flat[::7], many, seed=3, minit='++', iter=30)
    kind = np.argmin(((im[:, :, None] - colours[None, None]) ** 2).sum(3), 2); best = np.full(kind.shape, -1.); out = im.copy()
    for k in range(many):
        mask = (kind == k).astype(np.float32); near = ndimage.gaussian_filter(mask, soft * big); more = near > best; mean = np.stack([ndimage.gaussian_filter(im[:, :, c] * mask, soft * big) for c in range(3)], 2) / np.maximum(near, 1e-5)[:, :, None]; out[more] = mean[more]; best[more] = near[more]
    return np.asarray(Image.fromarray(np.clip(out, 0, 255).astype(np.uint8)).resize((512, 512), Image.LANCZOS)).astype(np.float32)

def shapes(name):
    b = open(f'{HOME}/World/{name}.apx', 'rb').read(); n = struct.unpack('<i', b[4:8])[0]; out = {}
    for m in json.loads(b[8:8 + n])['meshes']:
        raw = np.frombuffer(b, np.uint8, m['vertices'] * m['stride'], 8 + n + m['at']).reshape(m['vertices'], m['stride']); at = 0; o = {}
        for what, kind, many in m['attributes']: w = np.dtype(KIND[kind]).itemsize * many; o[what] = np.frombuffer(raw[:, at:at + w].tobytes(), KIND[kind]).reshape(-1, many).astype(float) / ONE[kind]; at += w
        o['index'] = np.frombuffer(b, np.uint32 if m['wide'] else np.uint16, m['indices'], 8 + n + m['indexAt']).reshape(-1, 3).astype(int); out[m['name']] = o
    return out
unit = lambda v: v / np.maximum(1e-9, np.linalg.norm(v, axis=-1, keepdims=True))

def spots(m, step=.006):
    """Points all over the player's car: place, way, where in the picture, which picture."""
    keep = np.round(m['TexCoord1'][:, 1] * 8).astype(int); t = m['index']; t = t[(keep[t[:, 0]] < 4)]; p = m['Position'][t]; area = np.linalg.norm(np.cross(p[:, 1] - p[:, 0], p[:, 2] - p[:, 0]), axis=1) / 2
    many = np.maximum(1, np.ceil(area / step ** 2)).astype(int); who = np.repeat(np.arange(len(t)), many); r = np.random.default_rng(1); a, b = r.random(len(who)), r.random(len(who)); f = a + b > 1; a[f], b[f] = 1 - a[f], 1 - b[f]; w = np.stack([1 - a - b, a, b], 1)[:, :, None]
    mix = lambda k: (m[k][t[who]] * w).sum(1); return mix('Position'), unit(mix('Normal')[:, :3]), mix('TexCoord0')[:, :2], np.round(m['TexCoord1'][t[who, 0], 0] * 8).astype(int)

def look(im, uv): h, w = im.shape[:2]; x, y = uv[:, 0] % 1 * w - .5, (1 - uv[:, 1] % 1) * h - .5; return np.stack([ndimage.map_coordinates(im[:, :, c], [y, x], order=1, mode='wrap') for c in range(3)], 1)

def bend(tree, own, p, way, firm):
    """Pushes the points of the other car, softly and part by part, to where the player's car has the same thing: wings, nose and boxes do not stand in the same places."""
    r = np.random.default_rng(2); some = r.choice(len(p), min(len(p), 9000), replace=False); q = p.copy()
    for wide in (.5, .4, .3, .25, .2, .16, .13, .1, .1, .08, .08):
        far, near = tree.query(np.hstack([q[some], way[some] * firm]), workers=-1); push = own[near] - q[some]; good = far < .3; middle = cKDTree(p[some][good]); push = push[good]
        d, i = middle.query(p, k=60, workers=-1); w = np.exp(-(d / wide) ** 2 / 2) + 1e-9; q = q + (push[i] * (w / w.sum(1, keepdims=True))[:, :, None]).sum(1)
    return q

def spread(m, step, grid):
    """Where on the car each spot of a picture is: which spots there are, their places and their ways."""
    X, Y, size, row = STEPS[step]; slide = np.round(m['Color'][:, 1] * 4).astype(int); t = m['index']; t = t[slide[t[:, 0]] == 1]; q = m['TexCoord0'][t] * 2048; q = np.stack([q[..., 0] - X, (2048 - q[..., 1]) - Y], -1) * grid; n = size * grid; at = np.full((n, n, 3), np.nan); up = np.zeros((n, n, 3))
    for k in range(len(t)):
        a, b, c = q[k]; lo = np.maximum(0, np.floor(q[k].min(0) - 1)).astype(int); hi = np.minimum(n - 1, np.ceil(q[k].max(0) + 1)).astype(int); area = (b[0] - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (b[1] - a[1])
        if abs(area) < 1e-6 or (hi < lo).any(): continue
        y, x = np.mgrid[lo[1]:hi[1] + 1, lo[0]:hi[0] + 1]; px, py = x + .5, y + .5; v = ((px - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (py - a[1])) / area; w = ((b[0] - a[0]) * (py - a[1]) - (px - a[0]) * (b[1] - a[1])) / area; inside = (v >= -.02) & (w >= -.02) & (v + w <= 1.02); yy, xx = y[inside], x[inside]; s = np.stack([1 - v - w, v, w], -1)[inside]
        at[yy, xx] = s @ m['Position'][t[k]]; up[yy, xx] = s @ m['Normal'][t[k]][:, :3]
    have = ~np.isnan(at[:, :, 0]); return have, at[have], unit(up[have])

def full(have, colour, size, grid):
    """The picture, with the colours of the edges drawn out into the gaps."""
    n = size * grid; big = np.zeros((n, n, 3), np.float32); big[have] = colour; return big[tuple(ndimage.distance_transform_edt(~have, return_distances=False, return_indices=True))].reshape(size, grid, size, grid, 3).mean((1, 3))

def main():
    pic = lambda n: np.asarray(Image.open(f'{HOME}/Textures/{n}.jpg').convert('RGB')).astype(np.float32); old = pic('rivals'); out = old.copy(); rivals = shapes('Rivals'); FIRM = .12
    def place(step, k): X, Y, size, row = STEPS[step]; x, y = X + k % row * size, Y + k // row * size; return slice(y, y + size), slice(x, x + size)
    # The finest step from the player's car.
    where, way, uv, sheet = spots(shapes('CarFine')['body']); tree = cKDTree(np.hstack([where, way * FIRM])); have, p, up = spread(rivals['near'], 'near', 2); p = bend(tree, where, p + [0, 0, AHEAD], up, FIRM); far, near = tree.query(np.hstack([p, up * FIRM]), k=5, workers=-1); print(len(where), 'spots, middle distance', np.median(far[:, 0]).round(3)); parts = look(pic('car_parts'), uv)
    # How dark corners are, read from the teams that are white there: the brightest of all.
    shade = np.clip(ndimage.gaussian_filter(np.max([old[place('near', k)].max(2) for k in range(11)], 0), 3) / 250, .25, 1)[:, :, None]; done = []
    for k in range(5): c = look(wiped(pic(f'car_skin_{k + 1}'), k), uv); c[sheet > 0] = parts[sheet > 0]; out[place('near', k)] = t = letters(calm(full(have, np.median(c[near], axis=1), 512, 2), .9 if k == 4 else 2.6), k) * shade; done.append(t)
    # The coarser ones from the finest: they are the same car.
    m = rivals['near']; slide = np.round(m['Color'][:, 1] * 4).astype(int); m = dict(m, TexCoord1=np.zeros((len(slide), 4)), index=m['index'][slide[m['index'][:, 0]] == 1]); where, way, uv, _ = spots(m, .005); tree = cKDTree(np.hstack([where, way * FIRM])); uv = np.stack([uv[:, 0] * 4, (uv[:, 1] - .75) * 4], 1)
    for step in ('mid', 'far'):
        have, p, up = spread(rivals[step], step, 2); _, near = tree.query(np.hstack([p, up * FIRM]), workers=-1)
        for k in range(5): out[place(step, k)] = full(have, look(done[k], uv[near]), STEPS[step][2], 2)
    for step in STEPS:
        for k in range(5, 11): out[place(step, k)] = 20
    Image.fromarray(np.clip(out, 0, 255).round().astype(np.uint8)).save(f'{HOME}/Textures/rivals_own.jpg', quality=93, subsampling=0)

if __name__ == '__main__': main()
