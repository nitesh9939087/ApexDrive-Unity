"""The lowest points of each car's body, for Assets/ApexDrive/Scripts/Vehicle/Low.cs: python3 low.py [Assets/ApexDrive]
Run it after a car was added or its shape was changed. The order is that of Cars.All (Scripts/Core/Cars.cs)."""
import json, os, re, struct, sys
import numpy as np

HOME = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(os.path.abspath(__file__)), '../Assets/ApexDrive')

def places(path):
    """Corner points of every shape in an .apx file (see apx.py): the place is always the first attribute, three Float32."""
    b = open(path, 'rb').read(); n = struct.unpack('<i', b[4:8])[0]; out = {}
    for m in json.loads(b[8:8 + n])['meshes']:
        raw = np.frombuffer(b, np.uint8, m['vertices'] * m['stride'], 8 + n + m['at']).reshape(m['vertices'], m['stride']); assert m['attributes'][0] == ['Position', 'Float32', 3]
        out[m['name']] = np.frombuffer(raw[:, :12].tobytes(), np.float32).reshape(-1, 3).astype(float)
    return out

def dressed(path):
    """The vehicles of the work (livery.py) are one piece: here without their wheels, whose kind is 8 to 11."""
    import livery
    return {k.split(' ')[0]: m['Position'][np.floor(m['TexCoord0'][:, 3] * 16 + .5) < 8] for k, m in livery.read(path).items() if k.endswith(' near')}

# Every way a body can lean (either side is the same) and nod, in radians.
LEAN, NOD = [a.ravel() * np.pi / 180 for a in np.meshgrid(np.arange(0, 9, .5), np.arange(-5, 5.1, .5))]

def low(p):
    """The few points that say to 3 mm how low the body hangs, however it leans and nods: millimetres to the side, up, ahead."""
    q = np.stack([abs(p[:, 0]), p[:, 1], p[:, 2]], 1); q = q[q[:, 1] < .6]; q = np.unique(np.round(q * 1000), axis=0) / 1000; high = q[:, 1:2] - q[:, 0:1] * LEAN - q[:, 2:3] * NOD
    best = high.min(0); have = np.full(len(LEAN), 9.); pick = []
    while (have - best).max() > .003: i = high[:, (have - best).argmax()].argmin(); pick.append(i); have = np.minimum(have, high[i])
    return (q[pick] * 1000).round().astype(int)

if __name__ == '__main__':
    shapes = {}; names = ['formula']; table = HOME + '/Scripts/Core/Cars.cs'
    for f in ('Car', 'Cars', 'W17', 'Suv'):
        if os.path.exists(f'{HOME}/World/{f}.apx'): shapes.update(places(f'{HOME}/World/{f}.apx'))
    if os.path.exists(table): names = re.findall(r'new CarModel \{ id = "(\w+)"', open(table).read())
    if os.path.exists(HOME + '/World/Livery.apx'): shapes.update({k + '/body': v for k, v in dressed(HOME + '/World/Livery.apx').items()})
    for k in names: print('            new short[] { ' + ', '.join(str(v) for v in low(shapes['body' if k == 'formula' else k + '/body']).ravel()) + ' },   // ' + k)
