"""The siren of the police: python3 siren.py OUT. A wail that goes up and down, through a horn, as a loop and as one short yelp."""
import sys, wave
import numpy as np
FS = 32000
def save(name, y):
    with wave.open(f'{sys.argv[1]}/{name}.wav', 'wb') as w: w.setnchannels(1); w.setsampwidth(2); w.setframerate(FS); w.writeframes((np.clip(y, -1, 1) * 32767).round().astype('<i2').tobytes())
def voice(f, ring):
    n = len(f); turns = f.sum() / FS; f = f * (round(turns) / turns); ph = np.cumsum(f) / FS * 2 * np.pi; y = sum(np.sin(k * ph) * a * (k * f < 9000) for k, a in ((1, 1), (2, .28), (3, .5), (4, .14), (5, .26), (7, .12), (9, .06))); y = np.tanh(y * 1.5)
    # The horn lets the middle through; the street answers late. In a ring, so that the loop has no seam.
    F = np.fft.rfftfreq(n, 1 / FS); Y = np.fft.rfft(y) / np.sqrt((1 + (420 / np.maximum(F, 1)) ** 4) * (1 + (F / 3400) ** 4)); Y *= 1 + .30 * np.exp(-2j * np.pi * F * .113) + .18 * np.exp(-2j * np.pi * F * .207) / (1 + F / 2500); y = np.fft.irfft(Y, n); return y if ring else y * np.minimum(1, np.arange(n) / 300) * np.minimum(1, (n - np.arange(n)) / 6000)
t = np.arange(int(FS * 4.2)) / FS; u = t / 4.2; up = .5 - .5 * np.cos(2 * np.pi * u ** .82); y = voice(620 * (1480 / 620) ** up, True); save('loop_siren', y / np.sqrt((y ** 2).mean()) * .16)
t = np.arange(int(FS * .95)) / FS; y = voice(700 * (1700 / 700) ** (.5 - .5 * np.cos(2 * np.pi * np.minimum(t / .32, 2.6) % (2 * np.pi)))[:len(t)], False); save('siren_0', y / np.sqrt((y ** 2).mean()) * .18)
