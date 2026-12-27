"""Lays things along the circuit. A place is (s, x, y): metres on the lap, metres to the right of the middle
of the road, metres up. What stands far from the road follows a smoother line than the road itself, so that
nothing folds over on the inside of a tight corner."""
import numpy as np
import circuit
from circuit import LAP, N, S

WIDE = [0, 3, 6, 10, 16, 24, 36, 54, 80, 120, 180, 270]          # metres over which the line is smoothed

def smooth(v, sigma):
    if sigma <= 0: return v
    f = np.fft.rfftfreq(N, 1. / N) / LAP
    return np.fft.irfft(np.fft.rfft(v) * np.exp(-2 * (np.pi * f * sigma) ** 2), N)

def ramp(a, b, v): t = np.clip((v - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)

def around(points):
    """A soft closed line through (metres, value)."""
    from scipy.interpolate import CubicSpline
    p = sorted(points); return CubicSpline([a for a, _ in p] + [p[0][0] + LAP], [b for _, b in p] + [p[0][1]], bc_type='periodic')

# Height of the road above the level of the web version, whose road lies flat.
CLIMB = around([(0, 0), (350, 0), (700, .2), (1090, 1.6), (1300, 2.4), (1460, 4.2), (1640, 3.4), (1810, 1.4), (1950, .8), (2200, 1.4), (2370, 2.6),
                (2560, 1.2), (2750, 1.0), (2900, 2.4), (3010, 4.6), (3170, 7.4), (3335, 9.4), (3490, 6.4), (3640, 8.2), (3790, 5.0), (3985, 1.6),
                (4150, 3.4), (4345, 2.0), (4545, .5), (4680, 0)])

class Line:
    def __init__(self, corners):
        self.corners = corners
        k = circuit.curvature(corners); x, z, h = circuit.trace(k)
        # The last millimetres to the start are shared out over the lap.
        t = np.arange(N) / N
        self.x = x[:-1] - x[-1] * t; self.z = z[:-1] - z[-1] * t; self.k = k
        self.cx = []; self.cz = []; self.hx = []; self.hz = []
        for w in WIDE:
            a, b = smooth(self.x, w), smooth(self.z, w)
            dx, dz = np.roll(a, -1) - np.roll(a, 1), np.roll(b, -1) - np.roll(b, 1); l = np.hypot(dx, dz)
            self.cx.append(a); self.cz.append(b); self.hx.append(dx / l); self.hz.append(dz / l)
        self.cx, self.cz, self.hx, self.hz = map(np.array, (self.cx, self.cz, self.hx, self.hz))
        self.up = CLIMB(S) + 3.6 * ramp(2620, 2880, S) * (1 - ramp(3790, 3990, S))
        self.up = smooth(self.up, 12)
        # The road leans into the corner, three parts in a hundred at most.
        self.bank = smooth(np.clip(k * 1.7, -.032, .032), 14)
        # Room to miss the braking point: the wall steps back outside of the slow corners.
        self.room = np.zeros((2, N))                              # left, right
        for at, deg, r, *_ in corners:
            if r > 90: continue
            size = np.clip((95 - r) / 60, 0, 1) * 6.5; long = abs(np.radians(deg)) * r
            d = (S - at + LAP / 2) % LAP - LAP / 2
            self.room[0 if deg > 0 else 1] = np.maximum(self.room[0 if deg > 0 else 1], size * ramp(-long * .5 - 46, -long * .5 - 4, d) * (1 - ramp(long * .35, long * .5 + 40, d)))
        self.room = np.array([smooth(r, 9) for r in self.room])

    def at(self, table, s):
        i = np.floor(s).astype(int); f = s - i
        return table[..., i % N] * (1 - f) + table[..., (i + 1) % N] * f

    def soft(self, x):
        a = np.abs(x); return np.clip((a - 13) * np.where(np.asarray(x) < 0, 1.5, 1.0), 0, WIDE[-1])

    def frame(self, s, x):
        """Middle of the line that place (s, x) belongs to, and its direction."""
        s = np.asarray(s, float) % LAP; w = self.soft(np.asarray(x, float))
        j = np.clip(np.searchsorted(WIDE, w, 'right') - 1, 0, len(WIDE) - 2); g = (w - np.array(WIDE)[j]) / np.diff(WIDE)[j]
        i = np.floor(s).astype(int); f = s - i; i0, i1 = i % N, (i + 1) % N
        def pick(t): return (t[j, i0] * (1 - f) + t[j, i1] * f) * (1 - g) + (t[j + 1, i0] * (1 - f) + t[j + 1, i1] * f) * g
        hx, hz = pick(self.hx), pick(self.hz); l = np.hypot(hx, hz)
        return pick(self.cx), pick(self.cz), hx / l, hz / l

    def wide(self, s, x):
        """The place with the extra room outside of corners."""
        x = np.asarray(x, float); s = np.asarray(s, float) % LAP
        return x + np.where(x > 0, 1, -1) * self.at(self.room[1], s) * ramp(7.2, 8.0, x) * (x > 0) + np.where(x < 0, -1, 0) * self.at(self.room[0], s) * ramp(7.2, 8.0, -x) * (x < 0)

    def lift(self, s, x):
        """How much higher the ground lies than in the web version. The sea is flat and stays at -1.6."""
        s = np.asarray(s, float) % LAP; x = np.asarray(x, float)
        up = self.at(self.up, s)
        far = ramp(60, 260, -x); up = up * (1 - far) + 4. * far
        up = np.where(x > 0, up * (1 - ramp(15, 34, x)), up)
        edge = np.clip(x, -11, 11)
        return up + self.at(self.bank, s) * -edge * (1 - ramp(11, 22, np.abs(x)))

    def bend(self, s, x, y):
        """Points of the web world (s, x, y) to points of the circuit."""
        x = self.wide(s, x); cx, cz, hx, hz = self.frame(s, x)
        return np.stack([cx + hz * x, y + self.lift(s, x), cz - hx * x], -1)

    def turn(self, s, x, n):
        """The same for directions (right, up, ahead)."""
        _, _, hx, hz = self.frame(s, self.wide(s, x)); r, u, f = n[..., 0], n[..., 1], n[..., 2]
        return np.stack([hz * r + hx * f, u, -hx * r + hz * f], -1)

    def nearest(self, p):
        """Distance to the middle of the road and the place there, for points (x, z)."""
        from scipy.spatial import cKDTree
        if not hasattr(self, 'tree'): self.tree = cKDTree(np.stack([self.x, self.z], 1))
        return self.tree.query(p)

def load():
    import json, os
    f = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'circuit.json')
    if not os.path.exists(f): json.dump([[float(a), float(b), float(r), n] for a, b, r, n in circuit.solve()], open(f, 'w'), indent=1)
    return Line([tuple(c) for c in json.load(open(f))])
