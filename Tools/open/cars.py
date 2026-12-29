"""Photographs every car on the plaza of the open world for the drawer CARS, five in a row.   python3 cars.py OUT.jpg [FIRST LAST]
Needs the program in dump/ (see see.py). The Formula car is made of other materials that the renderer here does not know: its place is filled from FORMULA, a picture from the game."""
import os, re, sys
import numpy as np
from PIL import Image
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__))); import see
W, H, ROW = 320, 180, 5
def main(out, first=0, last=99):
    ids = re.findall(r'new CarModel \{ id = "(\w+)"', open(see.view.ROOT + '/Scripts/Core/Cars.cs').read()); news = [int(v) for v in re.search(r'int\[\] New = \{(.*?)\}', open(see.view.ROOT + '/Scripts/Vehicle/RacerLook.cs').read()).group(1).split(',')]; x, z = -30, -40; w = see.Open(x, z, (W * 3, H * 3), 900); w.light(4); y = see.ask(x, z)[0][2]; sheet = Image.new('RGB', (W * ROW, H * -(-len(ids) // ROW)), (20, 24, 30)); half = [float(v) for v in re.findall(r'half = ([\d.]+)f', open(see.view.ROOT + '/Scripts/Core/Cars.cs').read())]
    for i, id in enumerate(ids):
        if i < first or i > last: continue
        w.things = []; name = f'/tmp/car_{i}.jpg'; long = half[i] if i < len(half) else 2.4
        if id == 'formula':
            if not os.environ.get('FORMULA'): continue
            im = Image.open(os.environ['FORMULA']).convert('RGB')
        else:
            if id in ('urus', 'g65'): w.suv(id, x, z, 146, news[i])
            else: s = w.circuit.put([x, y + .01, z], [np.sin(np.radians(146)), 0, np.cos(np.radians(146))]); w.car(id, s, 0, news[i])
            a = np.radians(184); d = 7.4 + (long - 2.3) * 2.2; eye = np.array([x + np.sin(a) * d, y + 1.55, z + np.cos(a) * d]); to = np.array([x, y + .55, z]); w.draw(eye, to - eye, 25, name); im = Image.open(name)
        sheet.paste(im.resize((W, H), Image.LANCZOS), (i % ROW * W, i // ROW * H)); print(id, flush=True)
    sheet.save(out, quality=92)
if __name__ == '__main__': main(sys.argv[1], *map(int, sys.argv[2:4]))
