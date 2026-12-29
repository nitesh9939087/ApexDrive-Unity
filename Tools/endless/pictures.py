"""Paints the pictures of the endless road: road signs and boards (highway.jpg) and the paint of trucks, buses and rickshaws (traffic.jpg).
All words and brands are made up, town names and distances are like those on Indian highways.   python3 pictures.py OUT"""
import math, os, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont
HERE = os.path.dirname(os.path.abspath(__file__)); FONTS = os.path.join(HERE, '../../Assets/ApexDrive/Fonts/'); rng = np.random.default_rng(5)
def font(size, kind='SemiBold'): return ImageFont.truetype(f'{FONTS}BarlowCondensed-{kind}.ttf', size)
def words(d, at, text, size, fill, kind='SemiBold', anchor='mm', wide=None):
    f = font(size, kind)
    while wide and d.textlength(text, font=f) > wide: size -= 2; f = font(size, kind)
    d.text(at, text, font=f, fill=fill, anchor=anchor)
def dirt(im, much=.08, streaks=True):
    """Weather: soft spots and streaks that the rain leaves."""
    w, h = im.size; a = np.asarray(im).astype(float); low = Image.fromarray((rng.random((max(2, h // 32), max(2, w // 32))) * 255).astype(np.uint8)).resize((w, h), Image.BICUBIC); a *= 1 - much * (np.asarray(low).astype(float) / 255)[..., None]
    if streaks: s = Image.fromarray((rng.random((4, w)) * 255).astype(np.uint8)).resize((w, h), Image.BICUBIC).filter(ImageFilter.GaussianBlur(1)); a *= 1 - much * .8 * np.clip((np.asarray(s).astype(float) / 255 - .55) * 3, 0, 1)[..., None]
    return Image.fromarray(np.clip(a + rng.normal(0, 1.6, a.shape[:2])[..., None], 0, 255).astype(np.uint8))

GREEN, SIGN = (0, 92, 58), (242, 245, 240)
def sign(rows, number, arrow=None):
    im = Image.new('RGB', (512, 256), GREEN); d = ImageDraw.Draw(im); d.rounded_rectangle((7, 7, 505, 249), 18, outline=SIGN, width=5); y = 62 if len(rows) > 2 else 82
    for name, km in rows: words(d, (34, y), name, 66, SIGN, anchor='lm', wide=330); words(d, (478, y), str(km), 66, SIGN, anchor='rm'); y += 66 if len(rows) > 2 else 74
    if number: d.rounded_rectangle((196, 206, 316, 243), 8, fill=(250, 208, 30)); words(d, (256, 224), number, 34, (20, 20, 20), 'BoldItalic')
    return dirt(im)
def board(paint): im = Image.new('RGB', (512, 256)); paint(ImageDraw.Draw(im), im); return dirt(im, .06)
def grade(im, a, b, box=None):
    x0, y0, x1, y1 = box or (0, 0, *im.size); t = np.linspace(0, 1, y1 - y0)[:, None, None]; im.paste(Image.fromarray((np.array(a) * (1 - t) + np.array(b) * t).repeat(x1 - x0, 1).astype(np.uint8)), (x0, y0))

def dhaba(d, im):
    grade(im, (250, 196, 30), (243, 146, 18)); d.rectangle((0, 196, 512, 256), fill=(150, 22, 20)); words(d, (180, 62), 'SHERE HIGHWAY', 58, (140, 14, 14), 'BoldItalic', wide=320); words(d, (180, 134), 'DHABA', 104, (120, 10, 10), 'BoldItalic'); words(d, (256, 226), 'GARAM KHANA    24 GHANTE    2 KM', 38, (255, 236, 190))
    d.ellipse((372, 40, 484, 152), fill=(250, 250, 244), outline=(120, 60, 20), width=5); d.ellipse((392, 60, 464, 132), fill=(206, 96, 20)); [d.arc((400 + k * 20, 6, 424 + k * 20, 44), 100, 260, fill=(255, 250, 235), width=5) for k in range(3)]
def chai(d, im):
    grade(im, (30, 84, 60), (14, 46, 36)); words(d, (322, 78), 'KADAK CHAI', 84, (255, 226, 150), 'BoldItalic', wide=340); words(d, (322, 146), 'neend bhagao, gaadi bhagao', 38, (240, 240, 225), wide=350); words(d, (322, 208), '10 RUPAYE', 50, (255, 180, 60))
    d.polygon([(48, 92), (142, 92), (128, 218), (62, 218)], fill=(196, 104, 40)); d.polygon([(44, 80), (146, 80), (142, 100), (48, 100)], fill=(236, 200, 160)); [d.arc((62 + k * 24, 26, 88 + k * 24, 78), 90, 270, fill=(230, 235, 230), width=5) for k in range(3)]
def tyres(d, im):
    grade(im, (26, 28, 32), (10, 10, 12)); d.ellipse((22, 28, 222, 228), fill=(44, 46, 50)); d.ellipse((58, 64, 186, 192), fill=(150, 154, 160)); d.ellipse((106, 112, 138, 144), fill=(30, 30, 32)); [d.line((122, 128, 122 + 60 * math.cos(k * 1.2566), 128 + 60 * math.sin(k * 1.2566)), fill=(80, 84, 90), width=14) for k in range(5)]
    words(d, (360, 92), 'TENKORA', 86, (250, 122, 30), 'BoldItalic', wide=260); words(d, (360, 156), 'PAKAD JO NA CHHUTE', 40, (235, 235, 235), wide=260); words(d, (360, 206), 'TYRES', 40, (170, 174, 180))
def fuel(d, im):
    grade(im, (196, 20, 28), (140, 8, 20)); d.polygon([(96, 34), (158, 138), (34, 138)], fill=(255, 210, 40)); d.ellipse((34, 86, 158, 210), fill=(255, 210, 40)); words(d, (96, 150), 'V', 100, (150, 10, 20), 'BoldItalic'); words(d, (338, 92), 'VELQOR', 100, (255, 255, 255), 'BoldItalic'); words(d, (338, 168), 'PETROL PUMP  5 KM', 50, (255, 224, 120), wide=300)
def bike(d, im):
    grade(im, (20, 54, 130), (10, 24, 70)); d.polygon([(300, 0), (512, 0), (512, 256), (240, 256)], fill=(240, 244, 250)); words(d, (140, 90), 'heliqo', 104, (90, 220, 210), 'BoldItalic'); words(d, (140, 168), 'har mod par network', 40, (235, 240, 250), wide=226); [d.arc((390 - k * 34, 128 - k * 34, 390 + k * 34, 128 + k * 34), 210, 330, fill=(20, 54, 130), width=14) for k in range(1, 4)]; d.ellipse((376, 114, 404, 142), fill=(20, 54, 130)); d.polygon([(384, 142), (396, 142), (416, 232), (364, 232)], fill=(20, 54, 130))
def slow(d, im):
    grade(im, (252, 214, 30), (246, 190, 10)); words(d, (256, 74), 'SPEED THRILLS', 82, (20, 20, 20), 'BoldItalic'); words(d, (256, 150), 'BUT KILLS', 82, (190, 14, 14), 'BoldItalic'); words(d, (256, 218), 'GHAR PE KOI INTEZAAR KAR RAHA HAI', 34, (30, 30, 30))
    for k in range(-1, 14): d.polygon([(k * 40, 256), (k * 40 + 20, 256), (k * 40 + 32, 242), (k * 40 + 12, 242)], fill=(20, 20, 20))
def hotel(d, im):
    grade(im, (90, 30, 96), (30, 12, 56)); d.ellipse((338, 34, 478, 174), fill=(255, 196, 90)); d.rectangle((330, 150, 512, 256), fill=(30, 12, 56)); [d.rectangle((346 + k * 34, 96 + (k * 37) % 50, 372 + k * 34, 256), fill=(16, 8, 34)) for k in range(5)]; words(d, (170, 82), 'QUORANDA', 82, (255, 224, 170), 'SemiBold', wide=300); words(d, (170, 140), 'RESORT & POOL', 42, (240, 230, 245)); words(d, (170, 200), 'EXIT 12   LEFT', 44, (255, 196, 90))
def cola(d, im):
    grade(im, (240, 60, 26), (190, 20, 20)); d.polygon([(0, 210), (512, 120), (512, 160), (0, 250)], fill=(255, 240, 225)); words(d, (210, 90), 'THANDA MANGO', 74, (255, 226, 60), 'BoldItalic', wide=380); d.rounded_rectangle((420, 50, 476, 236), 16, fill=(250, 170, 20), outline=(255, 235, 200), width=4); d.rectangle((436, 22, 460, 54), fill=(60, 140, 50)); d.rectangle((420, 110, 476, 170), fill=(255, 250, 235)); words(d, (448, 140), 'AAM', 30, (200, 60, 10), 'BoldItalic')

def highway():
    im = Image.new('RGB', (2048, 2048), (120, 122, 124)); d = ImageDraw.Draw(im)
    for i, s in enumerate([([('MUMBAI', 214), ('PUNE', 68)], 'NH 48'), ([('GOA', 96), ('RATNAGIRI', 41)], 'NH 66'), ([('JAIPUR', 152), ('AJMER', 87)], 'NH 48'), ([('MANALI', 63), ('KULLU', 22)], 'NH 3'), ([('DELHI', 308), ('AGRA', 104)], 'NH 19'), ([('BENGALURU', 176), ('MYSURU', 39)], 'NH 275'), ([('JAISALMER', 118), ('JODHPUR', 165)], 'NH 125'), ([('KOLKATA', 420), ('RANCHI', 72)], 'NH 19')]): im.paste(sign(*s), (i % 4 * 512, i // 4 * 256))
    for i, p in enumerate((dhaba, chai, tyres, fuel, bike, slow, hotel, cola)): im.paste(board(p), (i % 4 * 512, 512 + i // 4 * 256))
    # Over the start, and over the mouths of the tunnels.
    a = Image.new('RGB', (1024, 160), (16, 20, 28)); g = ImageDraw.Draw(a); [g.rectangle((x * 20 + e, y * 20, x * 20 + e + 19, y * 20 + 19), fill=(240, 240, 240) if (x + y) % 2 else (16, 16, 16)) for x in range(7) for y in range(8) for e in (0, 884)]; g.rectangle((140, 0, 883, 159), fill=(206, 22, 30)); words(g, (512, 80), 'ENDLESS ROAD', 150, (255, 255, 255), 'BoldItalic', wide=690); im.paste(dirt(a, .04), (0, 1024))
    a = Image.new('RGB', (1024, 224), GREEN); g = ImageDraw.Draw(a); g.rounded_rectangle((10, 10, 1013, 213), 26, outline=SIGN, width=8); words(g, (630, 112), 'TUNNEL   300 m', 138, SIGN, wide=700); g.pieslice((64, 44, 224, 204), 180, 360, fill=SIGN); g.rectangle((64, 122, 224, 184), fill=SIGN); g.pieslice((92, 72, 196, 176), 180, 360, fill=GREEN); g.rectangle((92, 122, 196, 184), fill=GREEN); im.paste(dirt(a, .05), (1024, 1024))
    # Small signs. Chevron: it points to the right.
    a = Image.new('RGB', (128, 128), (250, 206, 20)); g = ImageDraw.Draw(a); g.polygon([(26, 8), (66, 8), (110, 64), (66, 120), (26, 120), (70, 64)], fill=(16, 16, 16)); im.paste(dirt(a), (0, 1280))
    a = Image.new('RGB', (128, 128), (235, 236, 234)); g = ImageDraw.Draw(a); g.polygon([(64, 8), (122, 116), (6, 116)], fill=(200, 20, 24)); g.polygon([(64, 32), (102, 104), (26, 104)], fill=(245, 245, 240)); words(g, (64, 82), '!', 60, (16, 16, 16), 'BoldItalic'); im.paste(dirt(a), (128, 1280))
    a = Image.new('RGB', (128, 128), (235, 236, 234)); g = ImageDraw.Draw(a); g.ellipse((6, 6, 122, 122), fill=(200, 20, 24)); g.ellipse((22, 22, 106, 106), fill=(248, 248, 244)); words(g, (64, 64), '100', 58, (16, 16, 16)); im.paste(dirt(a), (256, 1280))
    a = Image.new('RGB', (128, 192), (236, 236, 230)); g = ImageDraw.Draw(a); g.rectangle((0, 0, 128, 66), fill=(250, 200, 20)); words(g, (64, 36), 'NH 48', 46, (16, 16, 16)); words(g, (64, 106), 'MUMBAI', 40, (20, 20, 20)); words(g, (64, 152), '214', 56, (20, 20, 20)); im.paste(dirt(a, .14), (384, 1280))
    a = Image.new('RGB', (128, 128), (176, 178, 180)); im.paste(dirt(a, .16), (512, 1280)); im.paste(dirt(Image.new('RGB', (128, 128), (238, 238, 234)), .1), (640, 1280))
    a = Image.new('RGB', (64, 192), (238, 238, 232)); g = ImageDraw.Draw(a); g.rectangle((0, 22, 64, 74), fill=(24, 24, 26)); g.rectangle((18, 30, 46, 66), fill=(220, 60, 20)); im.paste(dirt(a, .12), (832, 1280))
    # Signs and the steel rail of Road Architect (MIT, see roadarchitect.py), and galvanised steel for posts and street lights.
    import glob
    for i, f in enumerate(sorted(glob.glob(HERE + '/roadarchitect/sign-*.png'))): im.paste(Image.open(f), (i % 8 * 256, 1536 + i // 8 * 256))
    a = Image.open(HERE + '/roadarchitect/beam.png'); im.paste(a.crop((0, 0, 512, 256)), (1024, 1264)); im.paste(a.crop((0, 262, 250, 512)), (1552, 1264))
    # Kerb stones, and dark steel of the arches.
    a = np.full((64, 512, 3), 158.) + rng.normal(0, 9, (64, 512, 1)); a[:, ::128] = a[:, 1::128] = 84; a[:5] += 26; im.paste(dirt(Image.fromarray(np.clip(a, 0, 255).astype(np.uint8)), .18), (0, 1472))
    return im

if __name__ == '__main__':
    out = sys.argv[1] if len(sys.argv) > 1 else os.path.join(HERE, '../../Assets/ApexDrive/Textures'); highway().save(out + '/highway.jpg', quality=92, subsampling=0)
    # Lean of the surface (flat), how rough, how much of it is metal: the same all over.
    n = np.zeros((16, 16, 4), np.uint8); n[..., 0] = n[..., 1] = 128; n[..., 2] = 120; Image.fromarray(n).save(out + '/highway_n.png')
