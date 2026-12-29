"""Makes the horns of the endless road out of plain tones: loop_horn (the player's, without a seam), horn_car_0, horn_truck_0 (air horn),
horn_auto_0 (small beep).   python3 horns.py    Own work, no recordings."""
import os, wave
import numpy as np
RATE = 44100; OUT = os.path.dirname(os.path.abspath(__file__)) + '/../../Assets/ApexDrive/Audio/'; rng = np.random.default_rng(4)

def tone(f, t, bright, buzz=0.0):
    """A membrane that is blown or shaken: many overtones, the loud ones around 2 to 3 kHz as with a real horn."""
    y = np.zeros_like(t); n = 1
    while f * n < 9000:
        a = 1 / n ** bright * (1 + 1.6 * np.exp(-((f * n - 2300) / 900) ** 2)); y += a * np.sin(2 * np.pi * f * n * t + n * n * .7); n += 1
    return np.tanh(y * (.8 + buzz)) if buzz else y

def save(name, y, level=.8):
    y = y / np.abs(y).max() * level; w = wave.open(OUT + name + '.wav', 'w'); w.setnchannels(1); w.setsampwidth(2); w.setframerate(RATE); w.writeframes((y * 32767).astype('<i2').tobytes()); w.close(); print(name, len(y) / RATE, 's')

def shaped(t, up, down): return np.clip(t / up, 0, 1) ** .7 * np.clip((t[-1] - t) / down, 0, 1) ** 1.5

# The player's horn: two discs, a third apart, 420 and 510 Hz. One second holds whole swings of both, so the loop has no seam.
t = np.arange(RATE) / RATE; save('loop_horn', tone(420, t, .75, .5) + .9 * tone(510, t, .75, .5), .62)
# Somebody else's car, a little lower, passing by.
t = np.arange(int(RATE * .62)) / RATE; f = 1 + .018 * np.tanh((.3 - t) * 9); p = np.cumsum(f) / RATE; save('horn_car_0', (tone(370, p, .8, .4) + .9 * tone(452, p, .8, .4)) * shaped(t, .012, .16), .7)
# The air horn of a truck: three trumpets that need a moment to speak, and air in it.
t = np.arange(int(RATE * 1.25)) / RATE; f = (1 - .05 * np.exp(-t * 26)) * (1 + .02 * np.tanh((.6 - t) * 6)); p = np.cumsum(f) / RATE; air = np.convolve(rng.normal(size=len(t)), np.ones(9) / 9, 'same') * .12; save('horn_truck_0', (tone(185, p, .55, .9) + .9 * tone(233.5, p, .55, .9) + .7 * tone(277.5, p, .6, .9) + air) * shaped(t, .05, .34), .8)
# The small beep of an auto rickshaw: twice.
t = np.arange(int(RATE * .42)) / RATE; gate = np.clip(np.minimum(t, .16 - t) / .012, 0, 1) + np.clip(np.minimum(t - .22, .42 - t) / .012, 0, 1); save('horn_auto_0', tone(610, t, .9, .3) * gate, .6)
