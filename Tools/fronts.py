"""The house fronts of the city: 16 pictures of 16 x 16 metres, put together from the pieces of the kit.
From below: 4 m ground floor, 6 m of floors that go on upwards, 3 m top floor, 1 m cornice, 1 m plain wall, 1 m signs.
python3 fronts.py OUT"""
import sys
from multiprocessing import Pool
import numpy as np
from PIL import Image
from scipy.ndimage import uniform_filter, gaussian_filter
import kit
from kit import Canvas, lin, srgb

PX, FINE = 64, 3                                # pixels for a metre, drawn this much finer
OUT = sys.argv[1] if len(sys.argv) > 1 else '/tmp/city'
rng = np.random.default_rng(7)
room = [lin(np.asarray(Image.open(kit.KIT + f'T_{n}.png').convert('RGB').resize((192, 192), Image.LANCZOS), np.float32) / 255.) for n in ('dark_interior', 'lit_interior_1', 'lit_interior_2')]
hang = []                                       # curtains and blinds: picture and how much they cover
def cut(name, box):
    im = Image.open(kit.KIT + f'../../Textures/T_{name}.png').crop(box).resize((192, 192), Image.LANCZOS); a = np.asarray(im, np.float32) / 255.; hang.append((lin(a[..., :3]), a[..., 3:]))
for b in ((0, 0, 512, 512), (520, 0, 1016, 512), (0, 520, 512, 1024)): cut('Curtains', b)
for b in ((16, 0, 178, 520), (176, 0, 342, 520), (340, 0, 508, 520), (16, 512, 176, 1010), (520, 512, 680, 1010)): cut('Blinds', b)

RED, PALE = (1.15, .92, .88), (2.0, 2.35, 2.3)
CREAM, DARKTRIM, GREEN = (1.25, 1.28, 1.5), (.16, .16, .17), (.12, .30, .22)
def look(brick=RED, pale=PALE, trim=CREAM, metal=(1, 1, 1), green=GREEN, dark=DARKTRIM): return {'MI_RedBrick': brick, 'MI_RedBrick_Pale': pale, 'MI_Trim': trim, 'MI_Trim_MetalConcrete': metal, 'MI_Trim_Green': green, 'MI_Trim_Dark': dark, 'MI_InteriorWall': (.2, .2, .2), 'MI_Roof_Slate': (1, 1, 1)}

def row(c, y, parts, h=1., **o):
    """Pieces side by side until 16 metres are full."""
    x = 0.; i = 0
    while x < 16 - 1e-6:
        p = parts[i % len(parts)]; i += 1; w = 4. if any(k in p for k in ('Inset', 'Double', 'Metal_Window')) and 'Half' not in p else 2.; wall = o.get('wall')
        if p.startswith('Door'):
            c.put(p, x + 1, y, **{k: v for k, v in o.items() if k != 'wall'}); c.put('Door_2' if 'Metal' in p else 'Door_1', x + 1.48, y, out=-.1)
            c.put([('MI_FakeInterior', np.array([[[x + .3, y, -.3], [x + 1.7, y, -.3], [x + 1.7, y + 2.7, -.3]], [[x + .3, y, -.3], [x + 1.7, y + 2.7, -.3], [x + .3, y + 2.7, -.3]]], float), np.tile([0., 0, 1], (2, 3, 1)), np.zeros((2, 3, 2)))], 0, 0)
        else: c.put(p, x + w / 2, y, stretch=(1, h), **{k: v for k, v in o.items() if k != 'wall'})
        x += w

def band(c, y, high, mat, out=.02, v=(0., .2)):
    P = np.array([[[0, y, out], [16, y, out], [16, y + high, out]], [[0, y, out], [16, y + high, out], [0, y + high, out]]], float); U = np.array([[[0, v[1]], [4, v[1]], [4, v[0]]], [[0, v[1]], [4, v[0]], [0, v[0]]]], float); c.put([(mat, P, np.tile([0., 0, 1], (2, 3, 1)), U)], 0, 0)

def posts(c, every, name, y0, y1, first=0., out=.06, mid=None):
    for x in np.arange(first, 16, every):
        for y in np.arange(y0, y1 - .01, 3): c.put(name, x, y, out=out, stretch=(1, min(3, y1 - y) / 3))

def house(ground, mids, top, cornice, tint, sign=True, door='DoorFrame_Trim', piers=None, ledge=None, blank='Brick_Plain_1'):
    c = Canvas(16, 16, PX * FINE); g = list(ground); row(c, 0, g); band(c, 3, 1, 'MI_Trim' if sign else 'MI_Trim_MetalConcrete', .05, (.0, .12)); band(c, 3, .1, 'MI_Trim', .14, (.3, .32)); band(c, 3.86, .14, 'MI_Trim', .16, (.3, .32))
    row(c, 4, mids[0]); row(c, 7, mids[-1]); row(c, 10, top); row(c, 13, [cornice]); row(c, 14, [blank]); row(c, 15, [blank])
    if ledge: 
        for y in (4, 7, 10): band(c, y, .12, 'MI_Trim', .10, (.3, .33))
    if piers: posts(c, piers[1], piers[0], 4, 13, piers[2] if len(piers) > 2 else 0.)
    return c, tint

B, M, T = 'Brick_', 'Metal_', 'Trim_'
SHOP = ['Trim_FirstFloor_Window_001'] * 3 + ['DoorFrame_Trim']; MSHOP = ['Metal_FirstFloor_Window'] * 3 + ['DoorFrame_Metal_Single']; GLASSY = ['Metal_FullWindow'] * 3 + ['DoorFrame_Metal_Single']
STONE = ['Trim_FirstFloor_Wall', 'Trim_FirstFloor_Window_001', 'Trim_FirstFloor_Window_001', 'DoorFrame_Trim']
steel = lambda r, g, b: (r, g, b)
FRONTS = [
    house(SHOP, [[B + 'Window_Trim', B + 'Window_Trim_Single']], [B + 'Window_Trim_Single'], 'Cornice_Trim_Center', look(), ledge=True),
    house(MSHOP, [[B + 'Inset_Window']], [B + 'Inset_Window_Curved'], 'Cornice_Trim_Center', look(), piers=(B + 'HalfColumn_Center', 4)),
    house(STONE, [[B + 'RedWhite_DoubleWindow']], [B + 'RedWhite_DoubleWindow'], 'Cornice_Trim_Center', look(pale=(1.0, .72, .66)), ledge=True),
    house(GLASSY, [[M + 'Window']], [M + 'Window'], 'Cornice_Metal_Center', look(brick=(.75, .62, .6), metal=(1.1, 1.1, 1.15)), sign=False, piers=(M + 'Column_Center', 4)),
    house(STONE, [[T + 'Window']], [T + 'Window'], 'Cornice_Trim_Center', look(trim=(1.35, 1.42, 1.75)), piers=(T + 'Column_Center', 4)),
    house(SHOP, [[B + 'Inset_Window_Curved'], [B + 'Inset_Window_Curved_Small']], [B + 'Inset_Window_Curved'], 'Cornice_Trim_Center', look(pale=(2.6, 2.5, 2.1), green=(.30, .10, .09))),
    house(MSHOP, [[B + 'Window_CurvedDouble']], [B + 'Window_CurvedDouble'], 'Cornice_Metal_Center', look(pale=(1.5, 1.35, 1.25), dark=(.30, .12, .10)), piers=(B + 'HalfColumn_Center', 4)),
    house(SHOP, [[B + 'Window_Square_Single']], [B + 'Window_Square_Single'], 'Cornice_Trim_Center', look(pale=(1.05, 1.02, 1.05), green=(.10, .16, .32))),
    house(GLASSY, [[M + 'FullWindow']], [M + 'FullWindow'], 'Cornice_Metal_Center', look(metal=(.9, 1.0, 1.2)), sign=False, piers=(M + 'Column_Small_Center', 4)),
    house(GLASSY, [[M + 'Window_Half']], [M + 'Window_Half'], 'Cornice_Metal_Center', look(metal=(6.5, 7.2, 8.6)), sign=False),
    house(STONE, [[T + 'Plain_3', M + 'FullWindow', M + 'FullWindow', M + 'FullWindow']], [T + 'Plain_3', T + 'Window', T + 'Window', T + 'Window'], 'Cornice_Trim_Center', look(trim=(1.15, 1.22, 1.5), metal=(1.4, 1.3, 1.2)), piers=(T + 'Column_Center', 8, 1.)),
    house(GLASSY, [[M + 'FullWindow', M + 'Plain_3'], [M + 'FullWindow', M + 'FullWindow']], [M + 'FullWindow'], 'Cornice_Metal_Center', look(metal=(7.5, 7.6, 7.8)), sign=False),
    house([B + 'Plain_3', M + 'Plain_3', M + 'Plain_3', B + 'Plain_3'], [[B + 'Plain_3', B + 'Window_Square_Single', B + 'Plain_3', B + 'Plain_3']], [B + 'Plain_3'], 'Cornice_Brick_Center', look(brick=(1.0, .82, .78), pale=(1.0, .82, .78)), sign=False),
    house([B + 'Plain_3', M + 'FirstFloor_Wall', M + 'FirstFloor_Wall', B + 'Plain_3'], [[B + 'Plain_3', B + 'Plain_3', M + 'Window', B + 'Plain_3', B + 'Plain_3']], [B + 'TopTrim'], 'Cornice_Brick_Center', look(brick=(2.2, 2.3, 2.1), pale=(2.2, 2.3, 2.1)), sign=False),
]

def slates():
    """Roofs: slates with windows 0 to 3 m, gravel 4 to 8, concrete 8 to 12, metal 12 to 16."""
    c = Canvas(16, 16, PX * FINE); row(c, 0, ['Roof_Slate_Center', 'Roof_Slate_Window_1']); row(c, 3, ['Cornice_Trim_Center'])
    for y, m, k in ((4, 'MI_Asphalt', 4.), (8, 'MI_Concrete', 4.), (12, 'MI_Dirt', 4.)):
        P = np.array([[[0, y, 0], [16, y, 0], [16, y + 4, 0]], [[0, y, 0], [16, y + 4, 0], [0, y + 4, 0]]], float); U = np.array([[[0, 1], [k, 1], [k, 0]], [[0, 1], [k, 0], [0, 0]]], float); c.put([(m, P, np.tile([0., 0, 1], (2, 3, 1)), U)], 0, 0)
    return c, {**look(), 'MI_Asphalt': (1.6, 1.6, 1.7), 'MI_Concrete': (1.5, 1.45, 1.35), 'MI_Dirt': (1, 1, 1)}
FRONTS.append(slates())
FRONTS.append(house(MSHOP, [[B + 'RedWhite_DoubleWindow'], [B + 'Inset_Window']], [B + 'RedWhite_DoubleWindow'], 'Cornice_Trim_Center', look(pale=(.62, .60, .62), trim=(.95, .92, 1.0)), ledge=True))

# Names over the shops: general words, no brands.
import os; FACE = os.path.dirname(os.path.abspath(__file__)) + '/../Assets/ApexDrive/Fonts/BarlowCondensed-'
SIGNS = {0: [('BAKERY', '#f2e6c8', '#7a2a1c'), ('FLOWERS', '#1f4a36', '#f0e8d0')], 1: [('CORNER DELI', '#a8261e', '#fff2dc'), ('LAUNDRY', '#1d3d63', '#eaf2fa')], 2: [('BOOKS', '#23233a', '#e8c878')], 3: [('GALLERY', '#d8d4ca', '#1a1a1a')], 4: [('PHARMACY', '#e9efe9', '#1c6a3c'), ('CAFE', '#3a2418', '#f0dcb4')],
         5: [('PIZZA', '#b8281c', '#fbe9b8'), ('BARBER', '#f0eee6', '#24386a')], 6: [('MUSIC', '#1a1a1e', '#e8a020'), ('BICYCLES', '#d8a628', '#1c1c1c')], 7: [('NOODLES', '#c23a1a', '#ffe9b0'), ('HARDWARE', '#24486a', '#f4ead0')], 8: [('CITY BANK', '#14243a', '#d8e2ec')], 10: [('HOTEL', '#1c2a24', '#e6cf94')], 11: [('FASHION', '#121214', '#f2f2f2')], 15: [('DINER', '#1c5a6a', '#ffe6b8'), ('TOYS', '#e0b020', '#3a1a5a')]}
def signs(k, col, li):
    from PIL import ImageDraw, ImageFont
    for i, (word, back, front) in enumerate(SIGNS.get(k, [])):
        font = ImageFont.truetype(FACE + 'BoldItalic.ttf' if k % 2 else FACE + 'SemiBold.ttf', 74); w = int(font.getlength(word)) + 60; im = Image.new('RGB', (w, 88), back); d = ImageDraw.Draw(im); d.rectangle((3, 3, w - 4, 84), outline=front, width=3); d.text((w / 2, 45), word, fill=front, font=font, anchor='mm'); im = im.resize((w // 2, 44), Image.LANCZOS)
        a = np.asarray(im, np.float32) / 255.; x = int((3.1 + 8 * i if k not in (2, 4, 10) else 5.2 + 8 * i) * PX) - w // 4; y = int((16 - 3.84) * PX); s = np.s_[y:y + 44, x:x + w // 2]; col[s] = a * .92; li[s] = np.clip(a * 1.15 + .04, 0, 1)
        col[y + 44:y + 48, x:x + w // 2] *= .55

def finish(c, tint, k):
    base, n = c.paint(tint); h, w = c.z.shape; s = c.scale; z = np.where(c.z < -5, -.3, c.z); glass = np.zeros((h, w), np.float32); pane = np.isin(c.mat, [kit.MATS.index(m) for m in kit.MATS if m == 'MI_Glass']); open_ = np.isin(c.mat, [i for i, m in enumerate(kit.MATS) if m.startswith('MI_FakeInterior')]) | (c.mat < 0)
    lit = np.zeros((h, w, 3), np.float32); seen = pane | open_
    # Behind each window lies a room of 2 x 3 metres, most with curtains or blinds.
    for j in range(16 // 3 + 2):
        for i in range(8):
            y0, y1 = ((0, 4) if j == 0 else (4 + 3 * (j - 1), min(16, 4 + 3 * j))); 
            if y0 >= 16: continue
            sl = np.s_[y0 * s:y1 * s, i * 2 * s:(i * 2 + 2) * s]; on = seen[sl]
            if not on.any(): continue
            hh, ww = on.shape; pick = (j * 3 + i * 5 + k) % 7; r = room[1 + (i + j + k) % 2]; ys = np.linspace(191, 0, hh).astype(int); xs = np.linspace(0, 191, ww).astype(int); inside = r[np.ix_(ys, xs)] * np.array([1.25, 1.0, .72]); dim = room[0][np.ix_(ys, xs)] * .8
            if j and pick < 5:
                yy, xx = np.nonzero(on); a, b, p, q = yy.min(), yy.max() + 1, xx.min(), xx.max() + 1; cl, al = hang[(i * 3 + j + k) % len(hang)]; ty = np.linspace(191, 0, b - a).astype(int); tx = np.linspace(0, 191, q - p).astype(int); m = al[np.ix_(ty, tx)]; cc = cl[np.ix_(ty, tx)]
                dim[a:b, p:q] = dim[a:b, p:q] * (1 - m) + cc * 2.6 * m; inside[a:b, p:q] = inside[a:b, p:q] * (1 - m) + cc * np.array([5.5, 4.2, 2.6]) * m
            base[sl][on] = dim[on]; lit[sl][on] = inside[on]
    n[seen] = (0, 0, 1); glass[seen] = 1.
    # Shade in the corners, out of the depth.
    ao = np.ones((h, w), np.float32)
    for r, f in ((.10, 1.1), (.35, .55), (1.2, .16)): size = int(r * s) | 1; ao -= np.clip(uniform_filter(np.clip(z, -.35, .6), size, mode='wrap') - z, 0, .5) * f * (1.8 if r < .2 else 1.2)
    ao = np.clip(ao, .25, 1); ao[seen] = np.clip(ao[seen] + .25, 0, 1); base *= ao[..., None] ** 1.25
    dirt = gaussian_filter(rng.random((h // 24, w // 24)), 3, mode='wrap'); dirt = np.asarray(Image.fromarray(((dirt - dirt.min()) / np.ptp(dirt) * 255).astype(np.uint8)).resize((w, h), Image.BICUBIC), np.float32) / 255.; base *= np.where(seen, 1, .86 + .28 * dirt)[..., None]
    f = lambda a: a.reshape(h // FINE, FINE, w // FINE, FINE, -1).mean((1, 3)); col, nn, gl, li = f(base), f(n), f(glass[..., None]), f(lit); col, li = srgb(col)[::-1].copy(), srgb(li)[::-1].copy(); signs(k, col, li); return col, nn[::-1], gl[::-1], li

def one(k): return finish(*FRONTS[k], k)

def main():
    day, dirs, night = [], [], []
    with Pool(4) as p: done = p.map(one, range(len(FRONTS)), 1)
    for col, n, g, li in done:
        day.append(np.concatenate([col, g], -1)); n = n / np.maximum(np.linalg.norm(n, axis=-1, keepdims=True), 1e-6); dirs.append(np.stack([n[..., 0] * .5 + .5, n[..., 1] * .5 + .5, g[..., 0]], -1)); night.append(li)
    put = lambda a, name, **o: Image.fromarray((np.clip(np.concatenate(a), 0, 1) * 255 + .5).astype(np.uint8)).save(f'{OUT}/{name}', **o); put(day, 'city_day.png'); put(dirs, 'city_n.png')
    put([np.asarray(Image.fromarray((np.clip(a, 0, 1) * 255).astype(np.uint8)).resize((512, 512), Image.BOX)) / 255. for a in night], 'city_night.jpg', quality=88)

if __name__ == '__main__': main()
