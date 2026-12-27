import sys, os
from concurrent.futures import ProcessPoolExecutor
from PIL import Image
Image.MAX_IMAGE_PIXELS = None
src, out = sys.argv[1:]
os.makedirs(out, exist_ok=True)

def one(p):
    try:
        im = Image.open(p); w, h = im.size; mode = im.mode
        if im.mode in ('I;16', 'I', 'F'): im = im.convert('L')
        if im.mode == 'P': im = im.convert('RGBA')
        k = min(1, 1024 / max(w, h)); im = im.resize((max(1, round(w * k)), max(1, round(h * k))), Image.LANCZOS) if k < 1 else im
        alpha = im.mode in ('RGBA', 'LA') and im.getchannel('A').getextrema()[0] < 250
        name = os.path.relpath(p, src).replace('/', '__')
        if alpha: im.convert('RGBA').save(os.path.join(out, name + '.png'), optimize=True)
        else: im.convert('RGB').save(os.path.join(out, name + '.jpg'), quality=90)
        return f'{name}\t{w}x{h}\t{mode}\t{"alpha" if alpha else ""}'
    except Exception as e: return f'{p}\tBAD {e}'

if __name__ == '__main__':
    fs = [os.path.join(d, f) for d, _, n in os.walk(src) for f in n if f.lower().endswith(('.png', '.jpg'))]
    with ProcessPoolExecutor() as ex: rows = list(ex.map(one, fs))
    open(os.path.join(out, 'list.txt'), 'w').write('\n'.join(sorted(rows)))
    print(len(rows), 'pictures', sum('BAD' in r for r in rows), 'bad')
