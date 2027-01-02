"""Paints the signs of the town under the road signs of highway.jpg: boards over the doors of all places, billboards, bus stops, street names, pumps, shop windows.
All names and brands are made up. The upper 2048 lines stay as Tools/endless/pictures.py has made them.   python3 signs.py [TEXTURES]
The cells are those of Core/TownShapes.cs (Cell)."""
import math, os, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE + '/../endless')
from pictures import words, dirt, grade, font, rng
WIDE, OLD, HIGH = 2048, 2048, 3840

# --- Boards over doors: 1024 x 112 ------------------------------------------------------------------------------
def fascia(text, back, fore, icon=None, kind='BoldItalic', line=None, small=None):
    im = Image.new('RGB', (1024, 112), back); d = ImageDraw.Draw(im); grade(im, [min(255, c + 16) for c in back], [max(0, c - 14) for c in back]); d.rectangle((0, 0, 1023, 5), fill=line or fore); d.rectangle((0, 106, 1023, 111), fill=line or fore)
    x = 512
    if icon: icon(d, 72, 56); x = 560
    if small: words(d, (x, 42), text, 74, fore, kind, wide=840); words(d, (x, 88), small, 30, fore, 'SemiBold', wide=800)
    else: words(d, (x, 58), text, 98, fore, kind, wide=840)
    return dirt(im, .05)
def star(d, x, y, r=42, fill=(255, 214, 90)):
    d.polygon([(x - r, y - r * .8), (x + r, y - r * .8), (x + r * .9, y + r * .3), (x, y + r), (x - r * .9, y + r * .3)], fill=fill); q = [(x + math.sin(k * math.pi / 5) * r * (.55 if k % 2 == 0 else .24), y - r * .06 - math.cos(k * math.pi / 5) * r * (.55 if k % 2 == 0 else .24)) for k in range(10)]; d.polygon(q, fill=(16, 44, 110))
def letter_h(d, x, y, r=40, back=(255, 255, 255), fore=(20, 110, 190)): d.rounded_rectangle((x - r, y - r, x + r, y + r), r * .25, fill=back); w = r * .28; d.rectangle((x - r * .55, y - r * .62, x - r * .55 + w, y + r * .62), fill=fore); d.rectangle((x + r * .55 - w, y - r * .62, x + r * .55, y + r * .62), fill=fore); d.rectangle((x - r * .5, y - w / 2, x + r * .5, y + w / 2), fill=fore)
def burger(d, x, y): d.pieslice((x - 42, y - 44, x + 42, y + 30), 180, 360, fill=(236, 160, 60)); d.rectangle((x - 44, y - 6, x + 44, y + 4), fill=(90, 170, 60)); d.rectangle((x - 42, y + 4, x + 42, y + 18), fill=(110, 50, 24)); d.rounded_rectangle((x - 42, y + 20, x + 42, y + 38), 8, fill=(236, 160, 60))
def cup(d, x, y): d.polygon([(x - 32, y - 18), (x + 32, y - 18), (x + 22, y + 38), (x - 22, y + 38)], fill=(255, 250, 240)); d.arc((x + 18, y - 12, x + 48, y + 20), 270, 90, fill=(255, 250, 240), width=7); [d.arc((x - 26 + k * 18, y - 46, x - 8 + k * 18, y - 20), 90, 270, fill=(255, 250, 240), width=4) for k in range(3)]
def pillars(d, x, y): d.polygon([(x - 44, y - 16), (x, y - 44), (x + 44, y - 16)], fill=(240, 214, 140)); [d.rectangle((x - 36 + k * 20, y - 10, x - 26 + k * 20, y + 28), fill=(240, 214, 140)) for k in range(4)]; d.rectangle((x - 44, y + 30, x + 44, y + 40), fill=(240, 214, 140))
def car(d, x, y): d.rounded_rectangle((x - 50, y - 4, x + 50, y + 22), 10, fill=(255, 255, 255)); d.polygon([(x - 30, y - 4), (x - 18, y - 28), (x + 16, y - 28), (x + 34, y - 4)], fill=(255, 255, 255)); [d.ellipse((x + k - 12, y + 10, x + k + 12, y + 34), fill=(30, 30, 34), outline=(255, 255, 255), width=3) for k in (-28, 28)]
def hanger(d, x, y): d.arc((x - 10, y - 40, x + 10, y - 20), 180, 90, fill=(255, 255, 255), width=5); d.line((x, y - 20, x - 46, y + 20), fill=(255, 255, 255), width=6); d.line((x, y - 20, x + 46, y + 20), fill=(255, 255, 255), width=6); d.line((x - 48, y + 20, x + 48, y + 20), fill=(255, 255, 255), width=6)
def spanner(d, x, y): d.line((x - 28, y + 30, x + 22, y - 20), fill=(255, 210, 40), width=15); d.ellipse((x + 4, y - 46, x + 48, y - 2), fill=(255, 210, 40)); d.polygon([(x + 20, y - 24), (x + 42, y - 50), (x + 56, y - 34)], fill=(28, 30, 36)); d.ellipse((x - 42, y + 14, x - 12, y + 44), fill=(255, 210, 40)); d.ellipse((x - 33, y + 23, x - 21, y + 35), fill=(28, 30, 36))
def bus(d, x, y, fill=(255, 255, 255), dark=(20, 70, 160)): d.rounded_rectangle((x - 50, y - 30, x + 50, y + 24), 9, fill=fill); [d.rectangle((x - 43 + k * 22, y - 21, x - 26 + k * 22, y - 3), fill=dark) for k in range(4)]; [d.ellipse((x + k - 11, y + 12, x + k + 11, y + 34), fill=(24, 24, 28), outline=fill, width=3) for k in (-28, 28)]
def box(d, x, y): d.polygon([(x, y - 42), (x + 42, y - 22), (x, y - 2), (x - 42, y - 22)], fill=(244, 200, 130)); d.polygon([(x - 42, y - 20), (x - 2, y), (x - 2, y + 44), (x - 42, y + 22)], fill=(206, 150, 80)); d.polygon([(x + 42, y - 20), (x + 2, y), (x + 2, y + 44), (x + 42, y + 22)], fill=(176, 122, 60))
def drop(d, x, y): d.polygon([(x, y - 46), (x + 30, y + 6), (x - 30, y + 6)], fill=(255, 210, 40)); d.ellipse((x - 32, y - 20, x + 32, y + 44), fill=(255, 210, 40))
def sun(d, x, y): d.ellipse((x - 24, y - 24, x + 24, y + 24), fill=(255, 220, 90)); [d.line((x + math.cos(a) * 30, y + math.sin(a) * 30, x + math.cos(a) * 44, y + math.sin(a) * 44), fill=(255, 220, 90), width=6) for a in np.arange(8) * math.pi / 4]
FASCIAS = [fascia('POLICE STATION', (18, 46, 120), (255, 255, 255), star, line=(255, 214, 90)), fascia('CITY HOSPITAL', (238, 244, 248), (16, 92, 170), lambda d, x, y: letter_h(d, x, y, 42, (16, 100, 184), (255, 255, 255)), line=(40, 170, 150)),
    fascia('KESTRIN BANK', (20, 52, 44), (240, 214, 140), pillars, 'SemiBold'), fascia('APEX MOTORS', (24, 25, 30), (255, 200, 30), car, line=(226, 30, 40), small='NEW AND USED CARS'),
    fascia('BURGER CORNER', (196, 28, 32), (255, 226, 90), burger), fascia('COAST CAFE', (16, 110, 130), (255, 246, 220), cup), fascia('ROSE STYLE', (200, 50, 110), (255, 255, 255), hanger, 'SemiBold'), fascia('GARAGE', (28, 30, 36), (255, 210, 40), spanner, small='REPAIR   TYRES   PAINT'),
    fascia('BUS DEPOT', (20, 70, 160), (255, 255, 255), bus), fascia('CARGO YARD', (70, 56, 40), (255, 214, 120), box), fascia('VELQOR  FUEL', (200, 24, 32), (255, 255, 255), drop, line=(255, 210, 40)), fascia('CHAI  SNACKS  24 H', (236, 130, 24), (60, 20, 10), sun)]

# --- Billboards: 512 x 256 ---------------------------------------------------------------------------------------
def board(paint): im = Image.new('RGB', (512, 256)); paint(ImageDraw.Draw(im), im); return dirt(im, .06)
def jugaad(d, im): grade(im, (36, 120, 170), (16, 58, 96)); d.rectangle((0, 190, 512, 256), fill=(250, 200, 30)); words(d, (256, 62), 'JUGAAD MOTORS', 88, (255, 255, 255), 'BoldItalic', wide=470); words(d, (256, 138), 'CHALE TOH CHAAND TAK', 54, (255, 226, 120), wide=470); words(d, (256, 224), 'NAHI TOH SHAAM TAK', 50, (30, 30, 34), wide=470)
def pizza(d, im): grade(im, (250, 236, 206), (244, 206, 150)); d.polygon([(40, 46), (214, 66), (96, 232)], fill=(250, 196, 70)); d.polygon([(34, 30), (226, 50), (216, 78), (34, 58)], fill=(190, 110, 50)); [d.ellipse((x - 15, y - 15, x + 15, y + 15), fill=(200, 40, 30)) for x, y in ((80, 92), (146, 98), (98, 146), (106, 190))]; words(d, (366, 76), 'PAISA', 92, (190, 26, 26), 'BoldItalic'); words(d, (366, 150), 'PIZZA', 92, (190, 26, 26), 'BoldItalic'); words(d, (366, 218), '30 MINUTE YA SORRY', 36, (60, 30, 20), wide=270)
def calm(d, im): grade(im, (240, 246, 250), (190, 220, 236)); d.ellipse((38, 46, 202, 210), fill=(255, 206, 60)); d.arc((74, 96, 108, 124), 200, 340, fill=(40, 40, 44), width=8); d.arc((132, 96, 166, 124), 200, 340, fill=(40, 40, 44), width=8); d.arc((80, 110, 160, 180), 20, 160, fill=(40, 40, 44), width=9); words(d, (356, 72), 'NO TENSION', 74, (16, 80, 130), 'BoldItalic', wide=290); words(d, (356, 130), 'INSURANCE', 52, (16, 80, 130)); words(d, (356, 200), 'TENSION HUM LENGE', 38, (50, 60, 70), wide=290)
def gym(d, im): grade(im, (30, 30, 36), (12, 12, 16)); d.rectangle((60, 118, 200, 134), fill=(170, 174, 180)); [d.rounded_rectangle((a, b, c, e), 8, fill=(224, 40, 50)) for a, b, c, e in ((34, 80, 58, 172), (62, 62, 90, 190), (170, 62, 198, 190), (202, 80, 226, 172))]; words(d, (370, 80), 'CHAAND GYM', 74, (255, 255, 255), 'BoldItalic', wide=260); words(d, (370, 148), 'KAL SE PAKKA', 48, (255, 196, 40), wide=260); words(d, (370, 206), 'AAJ REST DAY', 38, (190, 192, 198), wide=260)
def milk(d, im): grade(im, (120, 200, 240), (200, 236, 250)); d.ellipse((-60, 170, 572, 380), fill=(90, 180, 80)); d.rounded_rectangle((60, 92, 196, 176), 30, fill=(250, 250, 250)); d.ellipse((160, 62, 222, 122), fill=(250, 250, 250)); d.ellipse((84, 104, 122, 138), fill=(30, 30, 34)); d.ellipse((132, 130, 168, 160), fill=(30, 30, 34)); d.ellipse((176, 82, 188, 94), fill=(20, 20, 24)); d.ellipse((194, 94, 226, 118), fill=(250, 180, 180)); [d.rectangle((x, 168, x + 14, 212), fill=(250, 250, 250)) for x in (76, 104, 150, 176)]; words(d, (366, 76), 'AALSI GAAY', 78, (20, 60, 110), 'BoldItalic', wide=270); words(d, (366, 136), 'DOODH  DAHI  LASSI', 40, (20, 60, 110), wide=270); words(d, (366, 218), 'HAR GHAR MOO', 46, (255, 255, 255), wide=270)
def teeth(d, im): grade(im, (20, 150, 140), (8, 92, 96)); d.rounded_rectangle((60, 60, 190, 150), 40, fill=(255, 255, 255)); d.rounded_rectangle((66, 110, 112, 214), 20, fill=(255, 255, 255)); d.rounded_rectangle((138, 110, 184, 214), 20, fill=(255, 255, 255)); d.arc((92, 84, 158, 130), 20, 160, fill=(20, 150, 140), width=7); words(d, (360, 76), 'DR DAANT', 90, (255, 255, 255), 'BoldItalic', wide=280); words(d, (360, 144), 'HASO PEHLE', 48, (255, 236, 130)); words(d, (360, 200), 'BILL BAAD MEIN', 44, (220, 244, 240), wide=280)
def taxi(d, im): grade(im, (255, 206, 30), (246, 176, 10)); [d.rectangle((k * 32, 216 + k % 2 * 20, k * 32 + 32, 236 + k % 2 * 20), fill=(20, 20, 22)) for k in range(16)]; words(d, (256, 66), 'MEET PLAZA TAXI', 84, (20, 20, 22), 'BoldItalic', wide=470); words(d, (256, 146), 'BAITHO TO SAHI', 62, (150, 20, 20), wide=470)
def fan(d, im): grade(im, (110, 60, 150), (50, 24, 90)); [d.pieslice((40, 48, 200, 208), k * 120, k * 120 + 62, fill=(230, 220, 246)) for k in range(3)]; d.ellipse((104, 112, 136, 144), fill=(255, 196, 90)); words(d, (360, 74), 'HAWABAAZ', 84, (255, 255, 255), 'BoldItalic', wide=290); words(d, (360, 138), 'PANKHE', 56, (255, 196, 90)); words(d, (360, 204), 'BIJLI AAYE TOH CHALE', 38, (226, 214, 246), wide=290)
BOARDS = [board(p) for p in (jugaad, pizza, calm, gym, milk, teeth, taxi, fan)]

# --- Squares: 192 x 192 ------------------------------------------------------------------------------------------
def square(back, paint): im = Image.new('RGB', (192, 192), back); paint(ImageDraw.Draw(im), im); return dirt(im, .05)
def sq_h(d, im): d.rectangle((8, 8, 183, 183), outline=(255, 255, 255), width=7); letter_h(d, 96, 96, 66, (16, 100, 184), (255, 255, 255))
def sq_police(d, im): d.rectangle((6, 6, 185, 185), outline=(255, 214, 90), width=6); star(d, 96, 78, 56); words(d, (96, 160), 'POLICE', 46, (255, 255, 255), 'BoldItalic')
def sq_park(d, im): d.rounded_rectangle((8, 8, 183, 183), 18, outline=(255, 255, 255), width=7); words(d, (96, 100), 'P', 170, (255, 255, 255))
def sq_bus(d, im): d.rounded_rectangle((8, 8, 183, 183), 18, outline=(255, 255, 255), width=7); bus(d, 96, 76); words(d, (96, 146), 'BUS STOP', 42, (255, 214, 60), 'BoldItalic')
def sq_pump(d, im): d.rectangle((0, 0, 191, 26), fill=(255, 210, 40)); d.rectangle((24, 40, 168, 96), fill=(16, 26, 22)); words(d, (96, 68), '120.00', 50, (120, 255, 150)); d.rectangle((24, 104, 90, 130), fill=(240, 240, 236)); d.rectangle((102, 104, 168, 130), fill=(240, 240, 236)); words(d, (57, 117), 'PETROL', 22, (20, 20, 20)); words(d, (135, 117), 'DIESEL', 22, (20, 20, 20)); [d.rounded_rectangle((34 + k * 50, 142, 58 + k * 50, 184), 5, fill=(28, 28, 32)) for k in range(3)]
def sq_atm(d, im): words(d, (96, 34), 'ATM', 60, (240, 214, 140), 'BoldItalic'); d.rectangle((30, 62, 162, 128), fill=(120, 190, 230)); d.rectangle((30, 62, 162, 76), fill=(240, 250, 255)); d.rectangle((52, 138, 140, 148), fill=(10, 10, 12)); [d.rectangle((58 + k % 4 * 20, 158 + k // 4 * 14, 72 + k % 4 * 20, 168 + k // 4 * 14), fill=(180, 184, 190)) for k in range(8)]
def sq_style(d, im): grade(im, (250, 220, 230), (230, 150, 180)); d.ellipse((78, 20, 114, 58), fill=(110, 70, 50)); d.polygon([(70, 62), (122, 62), (150, 170), (42, 170)], fill=(190, 30, 90)); d.polygon([(70, 62), (48, 112), (60, 118), (80, 80)], fill=(190, 30, 90)); d.polygon([(122, 62), (144, 112), (132, 118), (112, 80)], fill=(190, 30, 90)); words(d, (96, 180), 'NEW', 30, (255, 255, 255))
def sq_menu(d, im): d.rectangle((6, 6, 185, 185), outline=(150, 100, 50), width=8); words(d, (96, 32), 'MENU', 38, (255, 220, 120), 'BoldItalic'); [(words(d, (22, 64 + k * 27), a, 25, (240, 240, 235), anchor='lm'), words(d, (172, 64 + k * 27), b, 25, (255, 220, 120), anchor='rm')) for k, (a, b) in enumerate((('CHAI', '10'), ('COFFEE', '25'), ('BURGER', '45'), ('FRIES', '30'), ('LASSI', '20')))]
def sq_wheel(d, im): d.ellipse((16, 16, 176, 176), fill=(50, 52, 56)); d.ellipse((44, 44, 148, 148), fill=(190, 194, 200)); [d.line((96, 96, 96 + 48 * math.cos(k * 1.2566), 96 + 48 * math.sin(k * 1.2566)), fill=(90, 94, 100), width=12) for k in range(5)]; d.ellipse((82, 82, 110, 110), fill=(60, 62, 66))
def sq_taxi(d, im): [d.rectangle((x * 24, y * 24, x * 24 + 23, y * 24 + 23), fill=(20, 20, 22)) for x in range(8) for y in (0, 1, 6, 7) if (x + y) % 2]; words(d, (96, 98), 'TAXI', 88, (20, 20, 22), 'BoldItalic')
SQUARES = [square((16, 100, 184), sq_h), square((18, 46, 120), sq_police), square((20, 84, 190), sq_park), square((20, 70, 160), sq_bus), square((200, 24, 32), sq_pump), square((24, 54, 48), sq_atm), square((240, 200, 214), sq_style), square((36, 30, 26), sq_menu), square((255, 210, 40), sq_wheel), square((255, 206, 30), sq_taxi)]

# --- Small plates: 256 x 40 ----------------------------------------------------------------------------------------
STREETS = ['MAIN STREET', 'PORT ROAD', 'AIRPORT ROAD', 'HILL PASS', 'OAK AVENUE', 'LIME AVENUE', 'ROSE AVENUE', 'ELM STREET', 'KING STREET', 'PARK STREET', '', '']
STOPS = ['AIRPORT', 'OAK AVENUE', 'ELM STREET', 'MEET PLAZA', 'ROSE AVENUE', 'KING STREET', 'HOSPITAL', 'COAST CAFE', 'BEACH', 'RIVER BRIDGE', 'PORT ROAD', 'POLICE']
WORDS = ['AMBULANCE', 'POLICE ONLY', 'CUSTOMERS', 'TEST DRIVE', 'AIR  WATER', 'OPEN', 'NO PARKING', 'TAXI']
def plate(t, back, fore): im = Image.new('RGB', (256, 40), back); d = ImageDraw.Draw(im); d.rectangle((2, 2, 253, 37), outline=fore, width=2); words(d, (128, 21), t, 32, fore, wide=236); return im
PLATES = [plate(t, (10, 84, 60), (244, 246, 240)) for t in STREETS] + [plate(t, (20, 70, 160), (255, 255, 255)) for t in STOPS] + [plate(t, (244, 244, 238), (190, 26, 30)) for t in WORDS]

# --- Things: 256 high ------------------------------------------------------------------------------------------------
def prices():
    im = Image.new('RGB', (256, 256), (200, 24, 32)); d = ImageDraw.Draw(im); drop(d, 44, 42); words(d, (158, 40), 'VELQOR', 56, (255, 255, 255), 'BoldItalic', wide=170); d.rectangle((0, 78, 255, 82), fill=(255, 210, 40))
    for k, (a, b) in enumerate((('PETROL', '1.20'), ('DIESEL', '1.05'), ('AIR', 'FREE'))): d.rectangle((14, 92 + k * 54, 242, 138 + k * 54), fill=(16, 18, 20)); words(d, (24, 116 + k * 54), a, 34, (240, 240, 236), anchor='lm'); words(d, (232, 116 + k * 54), b, 44, (255, 190, 50), anchor='rm')
    return dirt(im, .05)
def crates():
    im = Image.new('RGB', (256, 256), (120, 82, 48)); d = ImageDraw.Draw(im); hues = ((226, 60, 40), (250, 160, 30), (110, 180, 50), (250, 220, 60))
    for k in range(4):
        x, y = k % 2 * 128, k // 2 * 128; d.rectangle((x + 3, y + 3, x + 124, y + 124), fill=(70, 46, 28)); r = 15 if k != 2 else 12
        for j in range(5):
            for i in range(5): cx, cy = x + 16 + i * 24 + (j % 2) * 8, y + 16 + j * 23; h = np.array(hues[k]) * (.8 + .25 * rng.random()); d.ellipse((cx - r, cy - r, cx + r, cy + r), fill=tuple(int(min(255, c)) for c in h)); d.ellipse((cx - r * .5, cy - r * .6, cx, cy - r * .1), fill=tuple(int(min(255, c * 1.3 + 30)) for c in h))
        d.rectangle((x + 1, y + 1, x + 126, y + 126), outline=(168, 122, 74), width=5)
    return im
def kiosk():
    im = Image.new('RGB', (384, 256), (40, 34, 34)); d = ImageDraw.Draw(im); [d.rectangle((0, 62 + k * 62, 383, 68 + k * 62), fill=(150, 100, 60)) for k in range(4)]
    for k in range(4):
        x = 6
        while x < 372: w = int(rng.integers(14, 36)); h = int(rng.integers(30, 50)); c = tuple(int(v) for v in rng.integers(60, 255, 3)); d.rectangle((x, 62 + k * 62 - h, min(380, x + w), 61 + k * 62), fill=c); d.rectangle((x + 3, 62 + k * 62 - h + 8, min(377, x + w - 3), 62 + k * 62 - h + 15), fill=(245, 245, 240)); x += w + 3
    return im
def glass():
    # A shop front: panes, a warm room behind them, a double door in the middle.
    im = Image.new('RGB', (384, 256)); grade(im, (70, 98, 118), (34, 48, 60)); d = ImageDraw.Draw(im); a = Image.new('L', (384, 256), 0); g = ImageDraw.Draw(a); [g.polygon([(x, 256), (x + 90, 0), (x + 130, 0), (x + 40, 256)], fill=46) for x in (-60, 110, 280)]; im.paste(Image.new('RGB', im.size, (210, 226, 236)), (0, 0), a.filter(ImageFilter.GaussianBlur(4)))
    d.rectangle((0, 196, 383, 255), fill=(30, 40, 48)); [d.rectangle((x - 3, 0, x + 3, 255), fill=(214, 218, 222)) for x in (2, 74, 140, 192, 244, 310, 381)]; d.rectangle((0, 0, 383, 7), fill=(214, 218, 222)); d.rectangle((0, 46, 383, 51), fill=(214, 218, 222)); d.rectangle((0, 246, 383, 255), fill=(130, 134, 138)); [d.rectangle((x, 130, x + 4, 176), fill=(240, 200, 90)) for x in (180, 200)]
    return im
def ridges(): a = np.zeros((256, 256, 3)) + 205; x = np.arange(256); a += (18 * np.sign(np.sin(x * 2 * math.pi / 21.33)) + 20 * np.cos(x * 2 * math.pi / 21.33 + 1))[None, :, None]; a[:10] *= .7; a[-10:] *= .7; a[:, :6] *= .7; a[:, -6:] *= .7; return dirt(Image.fromarray(np.clip(a, 0, 255).astype(np.uint8)), .14)
def stripes(c): im = Image.new('RGB', (128, 256), (248, 246, 240)); d = ImageDraw.Draw(im); [d.rectangle((k * 32, 0, k * 32 + 15, 255), fill=c) for k in range(4)]; return im
def shutter(): a = np.zeros((256, 128, 3)) + 190; y = np.arange(256); a += (26 * np.cos(y * 2 * math.pi / 16))[:, None, None]; a[::16] *= .6; a[:, :4] *= .6; a[:, -4:] *= .6; return dirt(Image.fromarray(np.clip(a, 0, 255).astype(np.uint8)), .12)
def wood(): a = np.zeros((128, 128, 3)) + np.array([150, 104, 64.]); a += rng.normal(0, 7, (128, 1, 1)) + rng.normal(0, 4, (128, 128, 1)); a[::26] *= .5; return Image.fromarray(np.clip(a, 0, 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(.6))

def town(top):
    im = Image.new('RGB', (WIDE, HIGH), (120, 122, 124)); im.paste(top, (0, 0)); y = OLD
    for i, p in enumerate(FASCIAS): im.paste(p, (i % 2 * 1024, y + i // 2 * 112))
    y += 672
    for i, p in enumerate(BOARDS): im.paste(p, (i % 4 * 512, y + i // 4 * 256))
    y += 512
    for i, p in enumerate(SQUARES): im.paste(p, (i * 192, y))
    im.paste(stripes((206, 34, 36)).crop((0, 0, 128, 192)), (1920, y)); y += 192
    for i, p in enumerate(PLATES): im.paste(p, (i % 8 * 256, y + i // 8 * 40))
    y += 160; assert y == 3584; d = ImageDraw.Draw(im)
    for x, p in ((0, prices()), (256, crates()), (512, kiosk()), (896, glass()), (1280, ridges()), (1536, stripes((40, 130, 70))), (1664, stripes((30, 90, 170))), (1920, shutter()), (1792, wood())): im.paste(p, (x, y))
    # Paint, glass and rubber: one colour each, they differ in how they mirror (below).
    for k, c in enumerate(((250, 250, 250), (22, 28, 34), (26, 26, 28), (206, 208, 210))): d.rectangle((1792 + k % 2 * 64, 3712 + k // 2 * 64, 1855 + k % 2 * 64, 3775 + k // 2 * 64), fill=c)
    return im
def relief():
    """Lean of the surface (flat), how rough, how much of it is metal, for every 8 dots of the picture."""
    n = np.zeros((HIGH // 8, WIDE // 8, 4), np.uint8); n[..., 0] = n[..., 1] = 128; n[..., 2] = 120
    def put(x, y, w, h, rough, metal): n[y // 8:(y + h) // 8, x // 8:(x + w) // 8, 2:] = (rough, metal)
    put(896, 3584, 384, 256, 40, 60); put(1792, 3712, 64, 64, 62, 0); put(1856, 3712, 64, 64, 34, 30); put(1792, 3776, 64, 64, 200, 0); put(1856, 3776, 64, 64, 80, 190); put(1792, 3584, 128, 128, 170, 0); put(1536, 3584, 256, 256, 210, 0); put(1920, 3232, 128, 192, 210, 0); put(1280, 3584, 256, 256, 130, 40); return Image.fromarray(n)
if __name__ == '__main__':
    out = sys.argv[1] if len(sys.argv) > 1 else HERE + '/../../Assets/ApexDrive/Textures'; old = Image.open(out + '/highway.jpg').convert('RGB').crop((0, 0, WIDE, OLD)); town(old).save(out + '/highway.jpg', quality=90, subsampling=0); relief().save(out + '/highway_n.png')
