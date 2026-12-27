"""Writes every sound of the web version as a WAV of its own. python3 export.py WEB/scripts/audio OUT"""
import sys, wave, json, os
import numpy as np
from concurrent.futures import ProcessPoolExecutor
SRC, OUT = sys.argv[1], sys.argv[2]; sys.path.insert(0, SRC); os.chdir(SRC)
import engine, world
from dsp import *
from pack import ON, OFF, nice, peak_loud, tame

def save(name, y):
    y = np.asarray(y, float); d = (np.clip(y, -1, 1) * 32767).round().astype('<i2')
    with wave.open(f'{OUT}/{name}.wav', 'wb') as w: w.setnchannels(1); w.setsampwidth(2); w.setframerate(FS); w.writeframes(d.tobytes())
    return name, round(len(y) / FS, 3), round(float(abs(y).max()), 2)

def one(job):
    kind, a, b = job
    if kind == 'engine':
        long = nice(b, 1.1); y, rpm = engine.loop(b, 1 if a == 'on' else 0, long); return [save(f'engine_{a}_{b:05d}', engine.level(y, -17)) + (round(rpm),)]
    if kind == 'loop': f = next(f for f in world.LOOPS if f.__name__ == a); return [save(f'loop_{a}', tame(engine.level(world.unit(f()), -20), .85))]
    return [save(f'{a}_{i}' , tame(y * amp(-14 - peak_loud(y)), .9)) for i, y in enumerate(world.SHORT[a]())]

if __name__ == '__main__':
    jobs = [('engine', 'on', r) for r in ON] + [('engine', 'off', r) for r in OFF] + [('loop', f.__name__, 0) for f in world.LOOPS] + [('short', n, 0) for n in world.SHORT]
    with ProcessPoolExecutor(4) as p: rows = [r for q in p.map(one, jobs) for r in q]
    print(len(rows), 'sounds'); print(' '.join(f'{r[0]}:{r[1]}' for r in rows))
