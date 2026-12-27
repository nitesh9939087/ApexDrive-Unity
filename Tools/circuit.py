"""The circuit: a closed street course of 4,800 metres by the sea, sea on the right, town on the left.

The course is written down as a list of corners. The solver changes them as little as it can until the
road meets its own start. Everything beside the road is laid along this line by world.py.
Unity's axes: x right, y up, z forward; heading 0 looks along +z and grows to the right.
"""
import json, os, sys
import numpy as np
from scipy.optimize import least_squares

LAP = 4800.
STEP = 1.
N = int(LAP / STEP)
S = np.arange(N) * STEP

# metres from the line, degrees (+ to the right), radius, name
CORNERS = [
    ( 745,  -78,  38, 'Harbour Gate'),
    ( 905,   46,  60, 'Quay'),
    (1090,  -52, 210, 'Yacht Bend'),
    (1330,   44,  80, 'Lighthouse'),
    (1455, -104,  30, 'Old Town Hairpin'),
    (1640,   40,  70, 'Market'),
    (1805,  -88,  30, 'Tower Left'),
    (1940,   84,  32, 'Tower Right'),
    (2370,  -72,  46, 'Plaza'),
    (2540,   30, 110, 'Arch'),
    (2750,  -36, 420, 'Tunnel'),
    (3010,   50, 100, 'Cliff One'),
    (3170,  -76,  84, 'Cliff Two'),
    (3335,   46, 120, 'Cliff Three'),
    (3490,  -62,  78, 'Eagle'),
    (3640,   56,  64, 'Lookout'),
    (3800, -132,  25, 'Sea Hairpin'),
    (3985,   62,  70, 'Park Entry'),
    (4150,  -64,  82, 'Pines'),
    (4345,   40,  56, 'Chicane'),
    (4545,  -94,  40, 'Last Corner'),
]

def curvature(corners):
    """Curvature for every metre: each corner is an arc with a clothoid before and after it."""
    k = np.zeros(N)
    for at, deg, radius, *_ in corners:
        a = np.radians(deg)
        ease = min(34., .55 * abs(a) * radius + 6.)          # length of one clothoid
        arc = max(abs(a) * radius - ease, .1)
        peak = a / (arc + ease)
        d = np.abs((S - at + LAP / 2) % LAP - LAP / 2)
        k += peak * np.clip((arc / 2 + ease - d) / ease, 0, 1)
    return k

def trace(k):
    h = np.concatenate([[0], np.cumsum(k) * STEP])
    mid = (h[:-1] + h[1:]) / 2
    x = np.concatenate([[0], np.cumsum(np.sin(mid)) * STEP]); z = np.concatenate([[0], np.cumsum(np.cos(mid)) * STEP])
    return x, z, h

def solve():
    base = np.array([[c[0], c[1], c[2]] for c in CORNERS], float); n = len(base)
    def corners(v): return [(base[i, 0] + v[i] * 30, base[i, 1] + v[n + i] * 14, base[i, 2]) for i in range(n)]
    def cost(v):
        x, z, h = trace(curvature(corners(v)))
        ends = [x[-1] / 4, z[-1] / 4, (h[-1] + 2 * np.pi) * 120]
        # Two parts of the road that are not neighbours keep apart.
        p = np.stack([x[:-1:16], z[:-1:16]], 1); m = len(p)
        d = np.hypot(*(p[:, None] - p[None]).transpose(2, 0, 1)); gap = np.abs(np.arange(m)[:, None] - np.arange(m)[None]) * 16
        gap = np.minimum(gap, LAP - gap); close = np.where(gap > 330, np.clip(230 - d, 0, None), 0)
        return np.concatenate([ends, v * .5, [close.sum() * .004]])
    best = least_squares(cost, np.zeros(2 * n), method='trf', max_nfev=200)
    c = corners(best.x)
    return [(round(a, 2), round(b, 3), r, CORNERS[i][3]) for i, (a, b, r) in enumerate(c)]

if __name__ == '__main__':
    c = solve(); x, z, h = trace(curvature(c))
    print('gap', np.hypot(x[-1], z[-1]), 'heading', np.degrees(h[-1]))
    for q in c: print(q)
    import matplotlib; matplotlib.use('Agg'); import matplotlib.pyplot as plt
    f, a = plt.subplots(figsize=(9, 9)); col = np.interp(S, [0, 700, 1700, 2600, 2900, 3900, 4800], range(7))
    a.scatter(x[:-1], z[:-1], c=np.floor(col), s=6, cmap='tab10'); a.set_aspect('equal')
    for i, q in enumerate(c): j = int(q[0]) % N; a.annotate(f'{i+1} {q[3]}', (x[j], z[j]), fontsize=7)
    a.plot(0, 0, 'k^', ms=10); f.savefig(sys.argv[1] if len(sys.argv) > 1 else 'circuit.png', dpi=80)
