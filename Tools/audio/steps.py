"""Makes the sound of a shoe on a pavement, step_0: a dull heel and a short scrape of the sole.   python3 steps.py    Own work, no recordings."""
import numpy as np
from horns import RATE, save

r = np.random.default_rng(4); n = int(RATE * .16); t = np.arange(n) / RATE
def low(x, hz): # one pole, both ways
    k = np.exp(-2 * np.pi * hz / RATE); y = np.empty_like(x); a = 0
    for i, v in enumerate(x): a = v * (1 - k) + a * k; y[i] = a
    return y
noise = r.normal(size=n); heel = (np.sin(2 * np.pi * (92 * t - 160 * t * t)) * .9 + low(noise, 420) * 3.2) * np.exp(-t * 62); sole = (low(noise, 3400) - low(noise, 700)) * np.exp(-((t - .045) / .026) ** 2) * .55
save('step_0', (heel + sole) * np.minimum(1, t / .0012) * np.minimum(1, (t[-1] - t) / .02), .5)
