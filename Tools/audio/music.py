"""The music of Apex Drive, worked out note by note: no samples, no recordings of anybody. python3 synth.py menu|race out.wav"""
import sys, numpy as np
from scipy.signal import sosfilt, butter, fftconvolve
SR = 44100; rng = np.random.default_rng(8)
hz = lambda m: 440 * 2 ** ((m - 69) / 12)

_tables = {}
def table(f, kind):
    k = max(1, int(15000 / f)); key = (kind, min(k, 400))
    if key not in _tables:
        n = np.arange(1, key[1] + 1); a = 1 / n if kind == 'saw' else np.where(n % 2, 1 / n, 0); a = a * np.cos(n / (key[1] + 1) * np.pi / 2) ** .5   # soft end: no ringing
        t = np.arange(4096) / 4096; _tables[key] = np.append(w := (a[:, None] * np.sin(2 * np.pi * n[:, None] * t)).sum(0), w[0]) * (.6 if kind == 'saw' else .8)
    return _tables[key]
def osc(f, n, kind='saw', phase=0., bend=None):
    p = (phase + np.cumsum(np.full(n, f / SR) if bend is None else f * bend / SR)) % 1; return np.interp(p * 4096, np.arange(4097), table(f, kind))
def env(n, a, d, s, r, hold):
    t = np.arange(n) / SR; e = np.where(t < a, t / a, s + (1 - s) * np.exp(-(t - a) / d)); off = np.exp(-np.maximum(0, t - hold) / r); return e * off
def low(x, cut, q=.8, block=128):
    """A low pass whose edge moves: cut is one number or one for each sample."""
    if np.isscalar(cut): return sosfilt(butter(2, min(cut, 20000), fs=SR, output='sos'), x, axis=-1)
    y = np.zeros_like(x); z = np.zeros((1, 2)); L = len(x)
    for i in range(0, L, block):
        w = 2 * np.pi * min(cut[min(i, len(cut) - 1)], 18000) / SR; al = np.sin(w) / (2 * q); c = np.cos(w); b0 = (1 - c) / 2; a0 = 1 + al
        y[i:i + block], z = sosfilt(np.array([[b0 / a0, 2 * b0 / a0, b0 / a0, 1, -2 * c / a0, (1 - al) / a0]]), x[i:i + block], zi=z)
    return y
def high(x, cut, order=2): return sosfilt(butter(order, cut, 'high', fs=SR, output='sos'), x, axis=-1)
def band(x, a, b): return sosfilt(butter(2, [a, b], 'band', fs=SR, output='sos'), x, axis=-1)

class Song:
    def __init__(s, bpm, bars):
        s.beat = 60 / bpm; s.bars = bars; s.n = int(round(bars * 4 * s.beat * SR)); s.tail = SR * 4; s.bus = {}
    def at(s, beats): return int(round(beats * s.beat * SR))
    def add(s, bus, beats, x, gain=1., pan=0.):
        b = s.bus.setdefault(bus, np.zeros((2, s.n + s.tail))); i = s.at(beats); m = min(x.shape[-1], b.shape[1] - i)
        if m <= 0: return
        if x.ndim == 1: l, r = np.cos((pan + 1) * np.pi / 4) * 1.414, np.sin((pan + 1) * np.pi / 4) * 1.414; b[0, i:i + m] += x[:m] * gain * l; b[1, i:i + m] += x[:m] * gain * r
        else: b[:, i:i + m] += x[:, :m] * gain
    def wrap(s, x): y = x[:, :s.n].copy(); y[:, :s.tail] += x[:, s.n:s.n + s.tail]; return y     # what rings on after the end is heard at the start: no seam
    def duck(s, hits, depth, back):
        """Everything makes room for the kick."""
        g = np.ones(s.n + s.tail); k = int(SR * back * 3); t = np.arange(k) / SR; dip = 1 - depth * np.exp(-(t / back) ** 1.6)
        for h in hits: i = s.at(h); m = min(k, len(g) - i); g[i:i + m] = np.minimum(g[i:i + m], dip[:m])
        return low(g, 180.) if False else g

def kick(punch=1.):
    n = int(.42 * SR); t = np.arange(n) / SR; f = 46 + 130 * np.exp(-t / .028) + 420 * np.exp(-t / .004) * punch; x = np.sin(2 * np.pi * np.cumsum(f) / SR) * np.exp(-t / .16); x *= np.minimum(1, (n / SR - t) / .05); return np.tanh(x * 1.7) * .9
def snare(body=.5):
    n = int(.34 * SR); t = np.arange(n) / SR; nz = rng.standard_normal((2, n)); x = band(nz, 900, 7500) * (np.exp(-t / .075) + .35 * np.exp(-t / .16)) * .55
    for d in (.0, .011, .021): x += band(rng.standard_normal((2, n)), 1100, 4200) * np.where(t > d, np.exp(-(t - d) / .008), 0) * .5
    x += np.sin(2 * np.pi * (188 * t + 6 * (1 - np.exp(-t / .02)))) * np.exp(-t / .07) * body; return x * .7
def hat(long=False):
    n = int((.26 if long else .07) * SR); t = np.arange(n) / SR; return high(rng.standard_normal((2, n)), 7800, 4) * np.exp(-t / (.085 if long else .017)) * .5
def crash():
    n = int(2.6 * SR); t = np.arange(n) / SR; return high(rng.standard_normal((2, n)), 4200, 2) * np.exp(-t / .7) * .32
def rise(sec):
    n = int(sec * SR); t = np.arange(n) / n; x = rng.standard_normal(n); y = low(x, 300 * (30 ** t), 2.5); return high(y, 250) * t ** 2 * .6
def pad(notes, n, cut, width=1.):
    out = np.zeros((2, n))
    for m in notes:
        for i, d in enumerate((-.13, -.08, -.035, 0, .04, .085, .125)):
            x = osc(hz(m + d), n, 'saw', rng.random()); p = (i - 3) / 3 * width * (1 if i % 2 else -1); out[0] += x * np.cos((p + 1) * np.pi / 4); out[1] += x * np.sin((p + 1) * np.pi / 4)
    c = cut if np.ndim(cut) else np.full(n, float(cut)); out = np.stack([low(out[0], c, .75), low(out[1], c, .75)]); e = np.minimum(1, np.arange(n) / (SR * .06)) * np.minimum(1, (n - np.arange(n)) / (SR * .12)); return out * e / 9
def pluck(m, sec, bright, decay=.16, kind='saw'):
    n = int((sec + .35) * SR); t = np.arange(n) / SR; x = osc(hz(m), n, kind, 0) + .7 * osc(hz(m + .07), n, kind, .3) + .35 * osc(hz(m - 12), n, 'square', .1); return low(x, 180 + bright * np.exp(-t / decay), 1.5) * env(n, .002, decay * 1.6, 0, .08, sec) * .5
def bass(m, sec, bright, drive=1.6):
    n = int((sec + .05) * SR); t = np.arange(n) / SR; x = osc(hz(m), n, 'saw', 0) * .8 + osc(hz(m + .06), n, 'square', .2) * .5 + np.sin(2 * np.pi * hz(m) * t) * .9; return np.tanh(low(x, 120 + bright * np.exp(-t / .09), 1.2) * drive) * env(n, .003, .25, .55, .02, sec) * .6
def lead(m, sec, slide=None):
    n = int((sec + .3) * SR); t = np.arange(n) / SR; bend = 2 ** ((.16 * np.sin(2 * np.pi * 5.4 * t) * np.clip((t - .22) / .3, 0, 1) + (0 if slide is None else (slide - m) * np.exp(-t / .025))) / 12)
    x = np.stack([osc(hz(m - .06), n, 'saw', .1, bend) + .6 * osc(hz(m), n, 'square', .4, bend), osc(hz(m + .06), n, 'saw', .6, bend) + .6 * osc(hz(m), n, 'square', .4, bend)]); c = 900 + 3600 * np.exp(-t / .5); return np.stack([low(x[0], c, .9), low(x[1], c, .9)]) * env(n, .012, .5, .7, .09, sec) * .3

def echo(x, s, steps, back, mix, cut=3800):
    d = s.at(steps / 4); y = np.zeros_like(x); src = low(x, float(cut)); g = 1.
    for k in range(1, 7): g *= back; sh = src[::-1] if k % 2 else src; y[:, d * k:] += sh[:, :-d * k] * g
    return x + y * mix
_room = None
def room(x, sec, mix, cut=5200):
    n = int(sec * 2.2 * SR); t = np.arange(n) / SR; ir = rng.standard_normal((2, n)) * np.exp(-t / (sec / 3.2)) * np.minimum(1, t / .012); ir = high(low(ir, float(cut)), 260); ir /= np.sqrt((ir ** 2).sum(1, keepdims=True)); return x + np.stack([fftconvolve(x[i], ir[i])[:x.shape[1]] for i in (0, 1)]) * mix
def finish(s, mix, loud):
    # For the small speakers of a phone: less of what they cannot play, more of what the ear follows. The loop is a circle, so the filter may be one too.
    y = s.wrap(mix); f = np.fft.rfftfreq(y.shape[1], 1 / SR); gain = np.interp(np.log2(np.maximum(f, 10)), np.log2([10, 45, 90, 180, 500, 1000, 3000, 8000, 16000]), [-14, -5.5, -3.5, -.5, 0, 1.5, 4.5, 6, 5]); y = np.fft.irfft(np.fft.rfft(y) * 10 ** (gain / 20), y.shape[1]); y = high(np.concatenate([y[:, -SR:], y], 1), 28)[:, SR:]; y = y / np.sqrt((y ** 2).mean()) * loud; y = np.tanh(y * 1.05) / 1.05; return y * min(1, .94 / np.abs(y).max())

def menu():
    s = Song(122, 32); A, F, C, G = (57, 60, 64, 67, 71), (53, 57, 60, 64, 67), (55, 60, 64, 67, 74), (55, 59, 62, 67, 69); chords = [A, F, C, G]; roots = [33, 29, 36, 31]; kicks = []
    for b in range(32):
        c = chords[b // 2 % 4]; r = roots[b // 2 % 4]; q = b * 4; part = 'a' if b < 8 else 'b' if b < 16 else 'c' if b < 28 else 'd'
        if b % 2 == 0:
            n = s.at(8); t = np.arange(n) / n; lo, hi = {'a': (500, 1100), 'b': (1100, 1700), 'c': (2100, 2900), 'd': (2000, 700)}[part]; s.add('pad', q, pad(c[:4], n, lo + (hi - lo) * t), {'a': 1.0, 'b': .8, 'c': .85, 'd': 1.05}[part])
        # kick, clap, hats
        if part in 'bc': beats = [0, 1, 2, 3] + ([3.75] if b % 8 == 7 else [])
        elif part == 'a': beats = [0, 2.5] if b < 6 else [0, 1, 2, 3]
        else: beats = [0] if b == 28 else []
        for k in beats: kicks.append(q + k); s.add('kick', q + k, kick(.6 if part == 'a' else 1), .8 if part == 'a' else 1)
        if part in 'bc' or part == 'a' and b >= 4:
            for k in (1, 3): s.add('snare', q + k, snare(.35), .55 if part == 'a' else .85)
        if part != 'd':
            for k in range(16): s.add('hat', q + k / 4, hat(), (.5 if k % 4 == 2 else .26 if k % 2 == 0 else .17) * (.7 if part == 'a' else 1) * rng.uniform(.85, 1.1), .25 if k % 4 < 2 else -.25)
        if part in 'bc':
            for k in range(4): s.add('hat', q + k + .5, hat(True), .5)
        # bass
        if part in 'bc':
            for k in range(16):
                if k % 4 == 0: continue
                s.add('bass', q + k / 4, bass(r + (12 if k in (7, 14) else 0), s.beat * .22, (700 if part == 'b' else 1100) * (1.25 if k % 4 == 2 else .8)), 1 if k % 4 == 2 else .78)
        elif part == 'a': s.add('bass', q, bass(r, s.beat * 1.6, 260, 1.2), .9); s.add('bass', q + 2.5, bass(r, s.beat * 1.2, 260, 1.2), .8)
        elif b % 2 == 0: s.add('bass', q, bass(r, s.beat * 6, 200, 1.1), .8)
        # arp
        notes = [c[0] + 12, c[1] + 12, c[2] + 12, c[3] + 12, c[4] + 12, c[1] + 24]; way = [0, 2, 4, 1, 3, 5, 2, 4, 1, 3, 4, 2, 5, 3, 4, 1] if b % 2 == 0 else [0, 3, 1, 4, 2, 5, 3, 1, 4, 2, 5, 3, 4, 2, 3, 1]
        bright = {'a': 700 + 1500 * b / 8, 'b': 2600 + 900 * (b - 8) / 8, 'c': 3600, 'd': 2600 - 500 * (b - 28)}[part]
        for k in range(16):
            if part == 'd' and k % 2: continue
            s.add('arp', q + k / 4, pluck(notes[way[k]], s.beat * .2, bright * rng.uniform(.8, 1.15)), (1 if k % 4 == 0 else .72) * (.8 if part == 'c' else 1), np.sin(k * 1.7 + b) * .45)
    tune = [(0, 76, 1.5), (1.5, 74, .5), (2, 76, 1), (3, 79, 1), (4, 81, 2.5), (6.5, 79, .5), (7, 76, 1), (8, 72, 1.5), (9.5, 74, .5), (10, 76, 1), (11, 79, 1), (12, 76, 3), (15, 74, 1), (16, 76, 1.5), (17.5, 74, .5), (18, 76, 1), (19, 79, 1), (20, 84, 2.5), (22.5, 83, .5), (23, 79, 1), (24, 81, 1.5), (25.5, 79, .5), (26, 74, 2), (28, 71, 1), (29, 74, 1), (30, 79, 2)]
    for start, only in ((16, 32), (24, 16)):
        last = None
        for q, m, l in tune:
            if q < only: s.add('lead', start * 4 + q, lead(m, l * s.beat * .92, last)); last = m
    for m, q, l in ((76, 28 * 4, 7), (74, 30 * 4, 6)): s.add('lead', q, lead(m, l * s.beat), .7)
    for b in (8, 16, 24): s.add('fx', b * 4, crash(), .8); s.add('fx', b * 4 - 4, rise(4 * s.beat), .5)
    s.add('fx', 0, crash(), .5); d = s.duck(kicks, .72, .13); B = s.bus
    mix = B['kick'] * .62 + room(B['snare'], 1.1, .22) * .62 + B['hat'] * .46 + B['bass'] * s.duck(kicks, .55, .07) * .36 + room(B['pad'], 2.6, .5) * d * .62 + room(echo(high(B['arp'], 260), s, 3, .5, .55), 1.8, .3) * (.45 + .55 * d) * .34 + room(echo(high(B['lead'], 300), s, 3, .45, .5), 2.4, .4) * (.6 + .4 * d) * .50 + room(B['fx'], 2, .3) * .30
    return s, finish(s, mix, .19)

def race():
    s = Song(140, 32); E, C, D, B_ = (52, 59, 64, 67, 71), (52, 60, 64, 67, 71), (54, 57, 62, 66, 69), (54, 59, 62, 66, 69); chords = [E, C, D, B_]; roots = [28, 24, 26, 23]; kicks = []
    for b in range(32):
        c = chords[b // 2 % 4]; r = roots[b // 2 % 4]; q = b * 4; part = 'a' if b < 8 else 'b' if b < 16 else 'c' if b < 20 else 'd'
        if b % 2 == 0: n = s.at(8); t = np.arange(n) / n; lo, hi = {'a': (600, 900), 'b': (900, 1500), 'c': (700, 2600), 'd': (1500, 2100)}[part]; s.add('pad', q, pad(c[:4], n, lo + (hi - lo) * t), 1.2 if part == 'c' else .8)
        beats = [0, 1, 2, 3] if part != 'c' else [0] if b == 16 else []; beats = beats + ([2.75] if part in 'bd' and b % 4 == 3 else [])
        for k in beats: kicks.append(q + k); s.add('kick', q + k, kick(1.1))
        if part != 'c':
            for k in (1, 3): s.add('snare', q + k, snare(.55))
            if b % 8 == 7:
                for k in (3.25, 3.5, 3.75): s.add('snare', q + k, snare(.4), .5 + k * .1)
        elif b >= 18:
            for k in range(8 if b == 18 else 16): s.add('snare', q + k * (4 / (8 if b == 18 else 16)), snare(.3), .25 + .5 * ((b - 18) + k / (8 if b == 18 else 16)) / 2)
        for k in range(16): s.add('hat', q + k / 4, hat(), (.5 if k % 4 == 2 else .3 if k % 2 == 0 else .2) * (.5 if part == 'c' else 1) * rng.uniform(.85, 1.1), .3 if k % 4 < 2 else -.3)
        if part in 'bd':
            for k in range(4): s.add('hat', q + k + .5, hat(True), .55)
        line = [0, 0, 12, 0, 0, 12, 0, 10 if b % 2 else 7, 0, 0, 12, 0, 7, 0, 12, 10]
        if part != 'c':
            for k in range(16): s.add('bass', q + k / 4, bass(r + 12 + line[k], s.beat * .2, (500 if part == 'a' else 1000 if part == 'b' else 1400) * (1.3 if k % 4 == 2 else .85), 2.4), 1 if k % 4 else .8)
        else: s.add('bass', q, bass(r + 12, s.beat * 3.7, 200, 1.3), .8)
        # short chords against the beat
        if part in 'bd':
            for k in (0, .75, 1.5, 2.5, 3.25):
                for m in c[1:4]: s.add('stab', q + k, pluck(m + 12, s.beat * .22, 3200 if part == 'd' else 2200, .11), .8, (m % 3 - 1) * .5)
        notes = [c[1], c[2], c[3], c[4], c[1] + 12, c[2] + 12]; way = [0, 2, 1, 3, 2, 4, 3, 5, 4, 2, 3, 1, 2, 0, 1, 3]; bright = {'a': 900 + 200 * b, 'b': 2200, 'c': 900 + 900 * (b - 16), 'd': 3400}[part]
        for k in range(16): s.add('arp', q + k / 4, pluck(notes[way[(k + b) % 16]] + 12, s.beat * .16, bright, .1), (1 if k % 4 == 0 else .7) * (.6 if part in 'b' else .85), np.sin(k * 2.1 + b) * .5)
    for b in (8, 20): s.add('fx', b * 4, crash(), .9); s.add('fx', b * 4 - 8, rise(8 * s.beat), .7)
    s.add('fx', 0, crash(), .7); d = s.duck(kicks, .7, .11); B = s.bus
    mix = B['kick'] * .64 + room(B['snare'], .8, .16) * .66 + B['hat'] * .44 + B['bass'] * s.duck(kicks, .6, .06) * .38 + room(B['pad'], 2.2, .4) * d * .50 + room(echo(high(B['stab'], 280), s, 3, .4, .4), 1.2, .25) * (.5 + .5 * d) * .26 + room(echo(high(B['arp'], 320), s, 3, .45, .5), 1.4, .25) * (.5 + .5 * d) * .27 + room(B['fx'], 2, .3) * .30
    return s, finish(s, mix, .2)

if __name__ == '__main__':
    import wave; s, y = {'menu': menu, 'race': race}[sys.argv[1]](); d = (np.clip(y, -1, 1).T * 32767).astype('<i2'); w = wave.open(sys.argv[2], 'wb'); w.setnchannels(2); w.setsampwidth(2); w.setframerate(SR); w.writeframes(d.tobytes()); w.close(); print(sys.argv[1], s.n / SR, 's peak', np.abs(y).max(), 'rms', np.sqrt((y ** 2).mean()))
    np.save(sys.argv[2] + '.npy', {k: np.sqrt((v ** 2).mean()) for k, v in s.bus.items()}, allow_pickle=True)
