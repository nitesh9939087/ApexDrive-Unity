"""The line of the valley circuit. Its course is that of "Race Track - C .001 - 3.3km" by Kristo.V
(CC BY-NC 4.0, https://sketchfab.com/3d-models/race-track-c-001-33km-ae5378bd1cde4f13830eec4bf71eb3bd), made 1.4 % longer so
that all patterns fit into one lap, driven clockwise, with a road as wide as the one of the harbour. Its three levels are those of the model, too; the slopes between
them are longer, so that parts of the road that pass close to each other do not need a wall like a house between them.

python3 line.py MODEL.glb   reads the model again and writes line.json. Everything else starts from line.json.

A place is (s, x): metres on the lap, metres to the right of the middle. Unity's axes: x right, y up, z ahead."""
import json, os, struct, sys
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
LAP = 3360                                                    # a whole number of 160 m (paving) and of 120 m (masts)
N = LAP
S = np.arange(N, dtype=float)
FOOT = 8.1                                                    # end of the kerb
START = 196.5                                                 # the painted line lies here (F1Car.Line)
WIDE = [0, 3, 6, 10, 16, 24, 36, 54]                          # metres over which the line is smoothed

def smooth(v, sigma):
    if sigma <= 0: return v
    f = np.fft.rfftfreq(N, 1.)
    return np.fft.irfft(np.fft.rfft(v) * np.exp(-2 * (np.pi * f * sigma) ** 2), N)

def ramp(a, b, v): t = np.clip((v - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)
def gap(a, b): return (np.asarray(a) - b + LAP / 2) % LAP - LAP / 2       # metres from b to a, the short way
def hill(at, half, ease, s=S): return 1 - ramp(half, half + ease, np.abs(gap(s, at)))     # 1 around a place, 0 away from it
def part(a, b, ease, s=S): return hill((a + (b - a) % LAP / 2) % LAP, (b - a) % LAP / 2, ease, s)   # 1 from a to b

def read(path):
    """The middle of the road in the model: both edges stand in turn in its first shape."""
    b = open(path, 'rb').read(); n = struct.unpack('<I', b[12:16])[0]; j = json.loads(b[20:20 + n]); data = b[28 + n:]
    def table(i): a = j['accessors'][i]; v = j['bufferViews'][a['bufferView']]; return np.frombuffer(data, '<f4', a['count'] * 3, v.get('byteOffset', 0) + a.get('byteOffset', 0)).reshape(-1, 3)
    q = j['meshes'][0]['primitives'][0]['attributes']; p, up = table(q['POSITION']), table(q['NORMAL']); top = p[up[:, 1] < -.9]
    keep = np.r_[True, np.linalg.norm(np.diff(top, axis=0), axis=1) > 1e-3]; top = top[keep]; mid = (top[0::2] + top[1::2]) / 2
    # The other way round, and z the other way: Unity's axes are left-handed.
    return mid[::-1] * [1, 1, -1]

def bend(x, z):
    """How hard the line bends, 1/metres, + to the right."""
    dx, dz = (np.roll(x, -1) - np.roll(x, 1)) / 2, (np.roll(z, -1) - np.roll(z, 1)) / 2; ddx, ddz = np.roll(x, -1) - 2 * x + np.roll(x, 1), np.roll(z, -1) - 2 * z + np.roll(z, 1)
    return (dz * ddx - dx * ddz) / (dx * dx + dz * dz) ** 1.5

NAMES = ['Mill Hill', 'Orchard', 'Long Meadow', 'Saddle', 'Chapel', 'Brook', 'Water Mill', 'Low Step', 'High Step', 'Forest Gate', 'Last Oak']

HEIGHTS = [(0, 10.9), (100, 11.7), (200, 13), (400, 16), (560, 17.6), (640, 17), (760, 13.8), (880, 11.2), (960, 10.8), (1060, 12.3), (1139, 14.8), (1220, 16.6), (1326, 17), (1440, 16.3), (1500, 15.6), (1560, 14.6), (1640, 13.6), (1760, 12.4), (1880, 11.3),
           (1980, 10.8), (2050, 10.4), (2150, 9.3), (2250, 9), (2380, 9.2), (2440, 8.9), (2530, 7.4), (2608, 5.6), (2700, 3), (2800, 1.6), (2890, 1), (2940, 1.8), (2990, 5), (3050, 9.4), (3117, 10.9), (3200, 11.1), (3306, 10.9)]

def make(path):
    from scipy.interpolate import CubicSpline, PchipInterpolator
    m = read(path); first = np.linalg.norm(np.diff(m[:, [0, 2]], axis=0), axis=1); m = m[np.r_[True, first > .2]]
    if np.linalg.norm(m[0] - m[-1]) < .5: m = m[:-1]
    for turn in range(3):                                     # spread evenly, soften, spread again
        q = np.concatenate([m, m[:1]]); d = np.r_[0, np.cumsum(np.linalg.norm(np.diff(q[:, [0, 2]], axis=0), axis=1))]
        m = CubicSpline(d, q, bc_type='periodic')(np.arange(N) * d[-1] / N)
        if turn < 2: m = np.stack([smooth(m[:, 0], 5), smooth(m[:, 1], 12), smooth(m[:, 2], 5)], 1)
    print('length in the model', d[-1].round(1)); m = m * (LAP / d[-1])
    # The grid lies on the long straight, right behind the last corner.
    k = bend(m[:, 0], m[:, 2]); calm = np.convolve(np.r_[np.abs(k), np.abs(k)] < 1 / 900, np.ones(420), 'valid'); at = int(np.argmax(calm[:N])) + 10; m = np.roll(m, -at, 0); print('the lap starts at', at)
    at, up = np.array(HEIGHTS, float).T; m[:, 1] = smooth(PchipInterpolator(np.r_[at - LAP, at, at + LAP], np.tile(up, 3))(S), 16)
    m[:, 0] -= m[:, 0].mean(); m[:, 2] -= m[:, 2].mean(); k = smooth(bend(m[:, 0], m[:, 2]), 3)
    corners = []; soft = np.abs(smooth(k, 6)); on = np.abs(k) > 1 / 420; i = 0; assert not on[0]
    def corner(i, j):
        deg = np.degrees(k[i:j].sum())
        if abs(deg) > 14: at = i + np.searchsorted(np.cumsum(np.abs(k[i:j])), np.abs(k[i:j]).sum() / 2); corners.append([float(at), round(float(deg), 1), round(1 / np.abs(k[i:j]).max(), 1), ''])
    while i < N:
        if not on[i]: i += 1; continue
        j = i
        while on[j] and np.sign(k[j]) == np.sign(k[i]): j += 1
        low = [m for m in range(i + 1, j - 1) if soft[m] <= soft[m - 1] and soft[m] < soft[m + 1] and soft[m] < .5 * min(soft[i:m].max(), soft[m:j].max())]     # two corners with a gentle piece between them
        for a, b in zip([i] + low, low + [j]): corner(a, b)
        i = j
    for c, n in zip(corners, NAMES): c[3] = n
    json.dump(dict(x=m[:, 0].round(4).tolist(), z=m[:, 2].round(4).tolist(), up=m[:, 1].round(4).tolist(), corners=corners), open(os.path.join(HERE, 'line.json'), 'w'), separators=(',', ':'))

class Line:
    """The road, and places beside it. Same names as in ../lay.py, whose shapes can so be laid along this line."""
    def __init__(self):
        q = json.load(open(os.path.join(HERE, 'line.json'))); self.x, self.z, self.up = (np.array(q[n]) for n in ('x', 'z', 'up')); self.corners = [tuple(c) for c in q['corners']]
        self.k = smooth(bend(self.x, self.z), 3); self.cx, self.cz, self.hx, self.hz = [], [], [], []
        for w in WIDE:
            a, b = smooth(self.x, w), smooth(self.z, w); dx, dz = np.roll(a, -1) - np.roll(a, 1), np.roll(b, -1) - np.roll(b, 1); l = np.hypot(dx, dz)
            self.cx.append(a); self.cz.append(b); self.hx.append(dx / l); self.hz.append(dz / l)
        self.cx, self.cz, self.hx, self.hz = map(np.array, (self.cx, self.cz, self.hx, self.hz)); self.bank = smooth(np.clip(self.k * 1.9, -.045, .045), 14)
        self.sides()

    def sides(self):
        """The strip between kerb and wall, left and right: how wide it is, and what it is (0 tarmac, 1 grass, 2 gravel)."""
        room, soft = np.full((2, N), 6.), np.ones((2, N))
        for at, deg, r, _ in self.corners:
            d = gap(S, at); half = abs(np.radians(deg)) * r / 2; out = 0 if deg > 0 else 1
            if r < 130:                                       # who misses the braking point runs out here
                size = 7 + 7 * np.clip((130 - r) / 90, 0, 1); room[out] = np.maximum(room[out], size * ramp(-half - 50, -half - 5, d) * (1 - ramp(half * .5, half + 45, d)))
                if r < 60: soft[out][(d > -half - 30) & (d < half + 14)] = 2
            room[1 - out] = np.minimum(room[1 - out], np.where(np.abs(d) < half + 25, 4., 99))
        # Pit wall and stands stand close to the start straight; the strip there is tarmac.
        a = part(LAP - 30, 455, 45); room[0] = room[0] * (1 - a) + 1.6 * a; room[1] = room[1] * (1 - a) + 1.2 * a; soft[:, (gap(S, 0) > -45) & (S < 475) | (S > LAP - 45)] = 0
        # Another part of the road may be near: between the two walls stay four metres.
        from scipy.spatial import cKDTree
        for side in (0, 1):
            x = (-1 if side == 0 else 1) * 40.; line = np.stack([self.x, self.z], 1); near = np.full(N, 99.)
            for off in np.arange(9, 60, 1.): 
                p = np.stack([self.x + self.hz[0] * np.sign(x) * off, self.z - self.hx[0] * np.sign(x) * off], 1); d2 = ((p[:, None] - line[None, ::3]) ** 2).sum(-1); d2[np.abs(gap(S[:, None], S[None, ::3])) < 90] = 1e9; hit = np.sqrt(d2.min(1)) < 8.1; near[hit & (near > 90)] = off
            room[side] = np.minimum(room[side], np.where(near < 90, np.maximum(1.2, (near - 8.1 - 4) / 2), 99))
        # On the inside the wall never comes near the middle of the bend.
        k = smooth(self.k, 4); room[1] = np.where(k > 1e-3, np.minimum(room[1], .62 / np.maximum(k, 1e-3) - FOOT), room[1]); room[0] = np.where(k < -1e-3, np.minimum(room[0], .62 / np.maximum(-k, 1e-3) - FOOT), room[0])
        from scipy.ndimage import minimum_filter1d
        self.room = np.array([np.maximum(smooth(minimum_filter1d(r, 13, mode='wrap'), 7), .6) for r in room]); self.soft = soft

    def at(self, table, s):
        s = np.asarray(s, float) % LAP; i = np.floor(s).astype(int); f = s - i; return table[..., i % N] * (1 - f) + table[..., (i + 1) % N] * f

    def frame(self, s, x):
        """Middle of the line that place (s, x) belongs to, and its direction. Far from the road the line is smoother."""
        s = np.asarray(s, float) % LAP; w = np.clip(np.abs(np.asarray(x, float)) - 24, 0, WIDE[-1]); j = np.clip(np.searchsorted(WIDE, w, 'right') - 1, 0, len(WIDE) - 2); g = (w - np.array(WIDE)[j]) / np.diff(WIDE)[j]
        i = np.floor(s).astype(int); f = s - i; i0, i1 = i % N, (i + 1) % N
        def pick(t): return (t[j, i0] * (1 - f) + t[j, i1] * f) * (1 - g) + (t[j + 1, i0] * (1 - f) + t[j + 1, i1] * f) * g
        hx, hz = pick(self.hx), pick(self.hz); l = np.hypot(hx, hz); return pick(self.cx), pick(self.cz), hx / l, hz / l

    def wide(self, s, x):
        """The place with the strip beside the road."""
        x = np.asarray(x, float); return x + self.at(self.room[1], s) * ramp(7.6, 8.1, x) * (x > 0) - self.at(self.room[0], s) * ramp(7.6, 8.1, -x) * (x < 0)

    def lift(self, s, x):
        """Height of the road and of what lies level with it."""
        return self.at(self.up, s) - self.at(self.bank, s) * np.clip(x, -11, 11)

    def flat(self, s, x, y):
        cx, cz, hx, hz = self.frame(s, x); return np.stack([cx + hz * x, y + self.lift(s, x), cz - hx * x], -1)

    def bend(self, s, x, y):
        """Points (s, x, y), as they lie at the harbour with its walls at 8.1, to points of the world."""
        return self.flat(s, self.wide(s, x), np.asarray(y, float))

    def turn(self, s, x, n):
        _, _, hx, hz = self.frame(s, self.wide(s, x)); r, u, f = n[..., 0], n[..., 1], n[..., 2]; return np.stack([hz * r + hx * f, u, -hx * r + hz * f], -1)

    def nearest(self, p):
        from scipy.spatial import cKDTree
        if not hasattr(self, 'tree'): self.tree = cKDTree(np.stack([self.x, self.z], 1))
        return self.tree.query(p)

if __name__ == '__main__':
    if len(sys.argv) > 1: make(sys.argv[1])
    L = Line(); [print(*c) for c in L.corners]; print('heights', L.up.min().round(1), L.up.max().round(1), 'steepest', np.abs(np.gradient(L.up)).max().round(3), 'room', L.room.min(1).round(1), L.room.max(1).round(1))
