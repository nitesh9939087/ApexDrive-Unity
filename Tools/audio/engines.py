"""Makes the engine loops of the closed cars: python3 engines.py ../../Assets/ApexDrive/Audio [kind ...]

No recordings: each cylinder sends a pulse of pressure into the exhaust of its bank, in the firing order of the real engine. The pipes send part of it back,
the silencer and the body take away and add what they do, the rushing gas makes noise. All of it lives on a circle of whole engine cycles, so the loops have no seam.
A clip is named after its place on the scale of the recordings of the Formula car, where 13200 is the limiter: engine_v8_on_07400 is a V8 under load at 56 % of its highest revs."""
import os, sys, uuid, wave
import numpy as np
FS = 44100; ON = (1720, 2640, 3960, 5540, 7390, 9500, 11600, 13200); OFF = (1980, 4600, 8200, 12000)

def order(text, step): return [(i * step, 0 if c == 'L' else 1) for i, c in enumerate(text)]
# Highest revs that the loops are made for; angle and bank of each cylinder; sharing of the banks; length of the pipes, m; softness of the silencer, Hz; body tones (Hz, width, dB); noise; roughness.
KINDS = dict(
    v8=dict(revs=6800, fire=order('LRRLRLLR', 90), banks=(1, .36), pipe=(3.9, 4.4), soft=1700, body=((95, .8, 7), (215, .8, 7), (430, .6, 3)), noise=.17, rough=.10, bite=2.0),
    v10=dict(revs=9800, fire=order('LRLRLRLRLR', 72), banks=(1, .8), pipe=(1.5, 1.62), soft=5200, body=((310, .7, 3), (900, .6, 4), (2300, .5, 3)), noise=.16, rough=.05, bite=2.2),
    v12=dict(revs=8900, fire=order('LRLRLRLRLRLR', 60), banks=(1, .9), pipe=(1.7, 1.78), soft=4600, body=((260, .7, 3), (700, .6, 4), (1700, .5, 4)), noise=.13, rough=.035, bite=2.0),
    flat=dict(revs=9200, fire=order('LRLRLR', 120), banks=(1, .62), pipe=(1.35, 1.6), soft=4300, body=((210, .7, 4), (560, .5, 5), (1500, .5, 4)), noise=.22, rough=.07, bite=2.3),
    # The two SUVs: big engines with two turbos each. The turbos swallow the sharp edge, what is left is deep, and they whistle a little.
    v8turbo=dict(revs=6900, fire=order('LRLLRLRR', 90), banks=(1, .55), pipe=(3.0, 3.5), soft=2300, body=((88, .8, 8), (190, .8, 7), (520, .6, 5), (1500, .5, 2)), noise=.19, rough=.085, bite=2.3, whistle=.045),
    v12turbo=dict(revs=6200, fire=order('LRLRLRLRLRLR', 60), banks=(1, .82), pipe=(2.7, 2.9), soft=2000, body=((105, .8, 7), (250, .8, 6), (640, .6, 4)), noise=.16, rough=.045, bite=2.1, whistle=.035),
    turbo=dict(revs=8200, fire=order('LLLL', 180), banks=(1, 0), pipe=(2.4, 2.4), soft=2100, body=((130, .8, 4), (430, .6, 5), (1200, .5, 2)), noise=.26, rough=.08, bite=2.1, whistle=.10),
    electric=dict(revs=10500))

def bell(f, at, width, db): return 10 ** (db / 20 * np.exp(-(np.log2(np.maximum(f, 1) / at) / width) ** 2))
def phone(X, f): return X * (f ** 2 / (f ** 2 + 300. ** 2))      # what the small speaker of a phone lets through
def level(y, want=-17., top=.62):
    f = np.fft.rfftfreq(len(y), 1 / FS)
    for _ in range(6):
        y = y * 10 ** ((want - 20 * np.log10(np.fft.irfft(phone(np.fft.rfft(y), f), len(y)).std() + 1e-9)) / 20); y = np.tanh(y / top * .9) * top / .9 if abs(y).max() > top else y
    return y

def loop(k, turns, load, seed):
    rng = np.random.default_rng(seed); rpm = turns / 13200 * k['revs']; cycles = max(6, round(1.12 * rpm / 120)); n = int(round(cycles * 120 / rpm * FS)); t = np.arange(n) / FS; f = np.fft.rfftfreq(n, 1 / FS); per = n / cycles; w = 2j * np.pi * f
    if 'fire' not in k:   # electric: teeth and magnets sing, the current of the inverter hums on top
        turn = cycles * 2 / (n / FS); y = np.zeros(n); wob = 1 + .10 * np.sin(2 * np.pi * 7 * cycles / cycles * t / (n / FS)); share = turns / 13200
        for m, a in ((4, .5), (8, 1.), (12, .55), (16, .38), (24, .5), (36, .16), (48, .2)):
            if m * turn < 9000: y += a * (.35 + .65 * load if m > 8 else 1) / (1 + (m * turn / 3800) ** 2) * np.sin(2 * np.pi * m * turn * t + rng.uniform(0, 6.3) + .15 * np.sin(2 * np.pi * 5 * t / (n / FS))) * wob
        N = np.fft.rfft(rng.standard_normal(n)); hiss = np.fft.irfft(N * (f / 700) / (1 + (f / 700) ** 2) / (1 + (f / 5000) ** 2), n); return level(y + hiss / hiss.std() * (.10 + .10 * share))
    amount = .24 + .76 * load; out = np.zeros(len(f), complex); cyl = 1 + rng.normal(0, k['rough'], len(k['fire'])); flow = np.zeros(n)
    width = 1 / (3300 + 700 * (rpm / 1000) ** .8) * (1.7 - .7 * load)      # seconds until the valve has let most of it out
    for bank in (0, 1):
        x = np.zeros(n)
        for c in range(cycles):
            for i, (deg, b) in enumerate(k['fire']):
                if b != bank: continue
                at = (c + deg / 720) * per + rng.normal(0, .0035 * per / len(k['fire'])); j = int(at) % n; r = at - int(at); a = cyl[i] * (1 + rng.normal(0, k['rough'] * (1.2 - .6 * load))); x[j] += a * (1 - r); x[(j + 1) % n] += a * r
        X = np.fft.rfft(x) * (1 / (1 + w * width) + 2.2 / (1 + w * width * 6) ** 2) * (1 - np.exp(-w * width * 9) * .5)       # the sharp crack, the push after it, and the pull behind
        d = 2 * k['pipe'][bank] / 520; back = -.36 / (1 + w / (2 * np.pi * 2600)); X = X * (1 + .38 * np.exp(-w * d * .37) - .22 * np.exp(-w * d * .213)) / (1 - back * np.exp(-w * d))
        out += X * k['banks'][bank]; flow += np.fft.irfft(np.fft.rfft(x) / (1 + w * width * 1.6), n) * k['banks'][bank]
    y = np.fft.irfft(out, n); y -= y.mean(); y /= y.std(); flow = np.clip(flow / flow.std(), -1, 6)
    N = np.fft.irfft(np.fft.rfft(rng.standard_normal(n)) * (f / 900) / (1 + (f / 900) ** 2) / (1 + (f / 5200) ** 2), n); y += N / N.std() * (.35 + .65 * (flow - flow.min()) / np.ptp(flow)) * k['noise'] * (.6 + .9 * load) * 1.6
    y = np.tanh(y * k['bite'] * .26 * (.7 + .3 * load))      # loud gas is not a clean wave any more
    soft = k['soft'] * (.42 + .58 * amount) * (.75 + .5 * turns / 13200); Y = np.fft.rfft(y) / np.sqrt(1 + (f / soft) ** 3) * (f ** 2 / (f ** 2 + 55. ** 2))
    for at, wide, db in k['body']: Y = Y * bell(f, at, wide, db)
    # Air that the engine draws in: a hollow tone at the firing rate, only under load.
    fire = len(k['fire']) * rpm / 120; a = np.fft.irfft(Y, n); a /= a.std(); take = np.sin(2 * np.pi * fire * t) + .6 * np.sin(4 * np.pi * fire * t + .7) + .3 * np.sin(np.pi * fire * t + 2) if abs(round(fire * n / FS / 2) - fire * n / FS / 2) < 1e-6 else np.sin(2 * np.pi * round(fire * n / FS) / n * FS * t)
    a += take * .07 * load
    if k.get('whistle'): p = round((2600 + 5200 * turns / 13200) * n / FS) * FS / n; a += k['whistle'] * load * np.sin(2 * np.pi * p * t + 1.2 * np.sin(2 * np.pi * 9 / (n / FS) * t)) * (1 + .3 * np.sin(2 * np.pi * 4 / (n / FS) * t))
    return level(a, -17 if load > .5 else -18)

META = open(os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../Assets/ApexDrive/Audio/engine_on_09900.wav.meta')).read()
def save(out, name, y):
    with wave.open(f'{out}/{name}.wav', 'wb') as w: w.setnchannels(1); w.setsampwidth(2); w.setframerate(FS); w.writeframes((np.clip(y, -1, 1) * 32767).round().astype('<i2').tobytes())
    p = f'{out}/{name}.wav.meta'
    if not os.path.exists(p): old = META.split('guid: ')[1].split('\n')[0]; open(p, 'w').write(META.replace(old, uuid.uuid5(uuid.NAMESPACE_URL, 'apex-drive/' + name).hex))

if __name__ == '__main__':
    out = sys.argv[1]
    for name, k in KINDS.items():
        if sys.argv[2:] and name not in sys.argv[2:]: continue
        for i, turns in enumerate(ON): save(out, f'engine_{name}_on_{turns:05d}', loop(k, turns, 1., 100 + i))
        for i, turns in enumerate(OFF): save(out, f'engine_{name}_off_{turns:05d}', loop(k, turns, 0., 200 + i))
        print(name, 'done')
