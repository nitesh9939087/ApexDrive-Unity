"""Makes the sounds of the open world out of noise and plain tones: loops of mud, loose ground and water under the tyres, a car door, the camera of a speed trap,
the change of car, the way to another place, RESET, and the starter.   python3 world.py    Own work, no recordings."""
import os
import numpy as np
from horns import RATE, save
rng = np.random.default_rng(11)
def shape(x, *bands, round_=True):
    """Noise with hills in its spectrum: (middle Hz, width in octaves, how loud). On a circle, so a loop has no seam."""
    n = len(x); f = np.maximum(np.fft.rfftfreq(n, 1 / RATE), 1); g = sum(a * np.exp(-(np.log2(f / m) / w) ** 2) for m, w, a in bands); return np.fft.irfft(np.fft.rfft(x) * g, n)
def grains(n, count, low, high, long, loud=1.):
    """Many small knocks at random moments, each with a tone of its own; they go round the end of the loop."""
    y = np.zeros(n)
    for _ in range(count):
        f, d, a = np.exp(rng.uniform(np.log(low), np.log(high))), long * rng.uniform(.5, 1.6), rng.uniform(.15, 1) ** 2 * loud; m = int(RATE * d * 5); t = np.arange(m) / RATE; g = a * np.exp(-t / d) * np.sin(2 * np.pi * f * t * (1 + .25 * np.exp(-t / d)) + rng.uniform(0, 6)); at = rng.integers(n); i = (at + np.arange(m)) % n; np.add.at(y, i, g)
    return y
def slow(n, k, seed):
    r = np.random.default_rng(seed); t = np.arange(n) / n * 2 * np.pi; y = sum(r.normal() * np.sin(j * t + r.uniform(0, 6)) for j in range(1, k)); return y / y.std()
def unit(x): return x / x.std()
def fade(t, up, down): return np.clip(t / up, 0, 1) * np.clip((t[-1] - t) / down, 0, 1) ** 1.4
N = int(RATE * 2.2)
# Mud: a low squelch that comes and goes, with bubbles that burst.
w = unit(shape(rng.standard_normal(N), (190, .8, 1), (520, .7, .45))) * np.clip(.55 + .35 * slow(N, 34, 1), .08, 2); save('loop_mud', np.tanh((w + .8 * unit(grains(N, 260, 140, 620, .016))) * .55), .7)
# Loose ground: the low roll of the tyre and many small stones.
w = .75 * unit(shape(rng.standard_normal(N), (85, .7, 1), (240, .7, .5))) * np.clip(.8 + .22 * slow(N, 40, 2), .2, 2) + .9 * unit(grains(N, 2600, 900, 5200, .0022)) + .22 * unit(shape(rng.standard_normal(N), (2600, .9, 1))); save('loop_dirt', np.tanh(w * .5), .72)
# Water: a broad rush with splashes.
w = unit(shape(rng.standard_normal(N), (900, 1.3, 1), (3600, .9, .6), (260, .7, .5))) * np.clip(.7 + .4 * slow(N, 26, 3), .1, 2) + .35 * unit(grains(N, 420, 500, 2300, .009)); save('loop_water', np.tanh(w * .5), .66)
# A door: the latch lets go, a rubber seal, the hinge stops.
t = np.arange(int(RATE * .42)) / RATE; click = np.exp(-t * 260) * np.sin(2 * np.pi * 1900 * t) + .7 * np.exp(-np.clip(t - .022, 0, 9) * 190) * (t > .022) * np.sin(2 * np.pi * 950 * t); air = unit(shape(rng.standard_normal(len(t)), (700, 1, 1))) * np.clip(t / .03, 0, 1) * np.exp(-t * 16) * .10; stop = (t > .27) * np.exp(-np.clip(t - .27, 0, 9) * 45) * (np.sin(2 * np.pi * 92 * t) + .4 * np.sin(2 * np.pi * 210 * t)) * .55; save('door_0', click * .8 + air + stop, .8)
# Speed trap: the shutter opens and shuts, the flash whistles as it fills again.
t = np.arange(int(RATE * .5)) / RATE; s = np.zeros(len(t))
for at, a in ((0, 1), (.055, .8)): s += (t >= at) * a * np.exp(-np.clip(t - at, 0, 9) * 150) * unit(shape(rng.standard_normal(len(t)), (3200, .9, 1), (900, .6, .6)))
save('trap_0', s * .6 + .10 * np.sin(2 * np.pi * np.cumsum(3000 + 2600 * np.clip(t / .5, 0, 1)) / RATE) * fade(t, .15, .2), .8)
# Another car: a rush that opens, and the car sits down on its springs.
t = np.arange(int(RATE * .55)) / RATE; k = np.exp(-((t - .13) / .085) ** 2); w = unit(shape(rng.standard_normal(len(t)), (1500, 1.1, 1), (420, .8, .7))) * k * .5; b = (t > .17) * np.exp(-np.clip(t - .17, 0, 9) * 17) * np.sin(2 * np.pi * np.cumsum(120 - 60 * np.clip((t - .17) / .2, 0, 1)) / RATE); c = (t > .16) * np.exp(-np.clip(t - .16, 0, 9) * 120) * np.sin(2 * np.pi * 1300 * t) * .25; save('swap_0', w + b * .8 + c, .8)
# To another place: a long breath with a tone that climbs.
t = np.arange(int(RATE * 1.0)) / RATE; k = np.clip(t / .45, 0, 1) ** 2 * np.exp(-np.clip(t - .45, 0, 9) * 6); w = unit(shape(rng.standard_normal(len(t)), (1100, 1.2, 1), (3000, .8, .4))) * k * .45; p = np.cumsum(180 + 420 * np.clip(t / .5, 0, 1) ** 2) / RATE; save('travel_0', w + .28 * k * (np.sin(2 * np.pi * p) + .5 * np.sin(4 * np.pi * p)), .75)
# RESET: lifted and set down softly.
t = np.arange(int(RATE * .48)) / RATE; w = unit(shape(rng.standard_normal(len(t)), (800, 1, 1))) * np.exp(-((t - .09) / .06) ** 2) * .32; b = (t > .19) * np.exp(-np.clip(t - .19, 0, 9) * 20) * np.sin(2 * np.pi * 74 * t) * .9 + (t > .19) * np.exp(-np.clip(t - .19, 0, 9) * 60) * np.sin(2 * np.pi * 260 * t) * .25; save('reset_0', w + b, .8)
# The starter turns the engine over, and it catches.
t = np.arange(int(RATE * 1.05)) / RATE; turn = np.abs(np.sin(2 * np.pi * 5.6 * t)) ** .6; whine = sum(np.sin(2 * np.pi * f * t + f) / (i + 1) for i, f in enumerate((190, 380, 575, 1140))) * (.45 + .55 * turn) * (t < .56) * np.clip((.60 - t) / .05, 0, 1); go = np.clip((t - .52) / .10, 0, 1) * np.exp(-np.clip(t - .66, 0, 9) * 3.2); fire = np.cumsum(38 + 62 * np.clip((t - .52) / .13, 0, 1) - 45 * np.clip((t - .72) / .3, 0, 1)) / RATE; roar = sum(np.sin(2 * np.pi * k * fire + k * k) / k ** .8 for k in range(1, 14)) + .5 * unit(shape(rng.standard_normal(len(t)), (420, 1, 1))); save('start_0', whine * .22 + np.tanh(roar * .5) * go * .9, .8)
