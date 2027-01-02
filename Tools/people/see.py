"""Draws the people out of World/people.bytes, without Unity:  python Tools/people/see.py OUT.png [clip] [picture] [fine 0|1] [turn] [only head 0|1]"""
import os, struct, sys
import numpy as np
from PIL import Image
GAME = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'Assets', 'ApexDrive')
class Read:
    def __init__(s, b): s.b, s.i = b, 0
    def __call__(s, f): r = struct.unpack_from('<' + f, s.b, s.i); s.i += struct.calcsize('<' + f); return r if len(r) > 1 else r[0]
    def text(s): n = s('B'); t = s.b[s.i:s.i + n].decode(); s.i += n; return t
def load():
    r = Read(open(f'{GAME}/World/people.bytes', 'rb').read()); assert r('4s') == b'APPL'; nb, nc, np_ = r('BBB'); up = [r('b') for _ in range(nb)]; sets = []
    for s in range(2):
        d = {}
        for c in range(nc):
            n = r.text(); k, loop, speed = r('HBf'); a = np.frombuffer(r.b, '<i2', k * (3 + nb * 4), r.i).reshape(k, -1).astype(float); r.i += k * (3 + nb * 4) * 2; d[n] = (a[:, :3] / 8192, a[:, 3:].reshape(k, nb, 4) / 32767, speed)
        sets.append(d)
    people = []
    for p in range(np_):
        n = r.text(); s = r('B'); J = np.array([r('3f') for _ in range(nb)]); lod = []
        for l in range(2):
            v, t = r('HH'); a = np.frombuffer(r.b, np.dtype([('p', '<i2', 3), ('n', 'i1', 3), ('pad', 'i1'), ('uv', '<u2', 2), ('b', 'u1', 4), ('w', 'u1', 4)]) if False else np.dtype([('p', '<i2', 3), ('n', 'i1', 3), ('uv', '<u2', 2), ('b', 'u1', 4), ('w', 'u1', 4)]), v, r.i); r.i += v * 21; f = np.frombuffer(r.b, '<u2', t * 3, r.i).reshape(-1, 3); r.i += t * 6; lod.append((a, f))
        people.append((n, s, J, lod))
    return up, sets, people
def qm(q): x, y, z, w = q; return np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)], [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)], [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])
def posed(up, clips, person, clip, frame, lod):
    n, s, J, l = person; a, f = l[lod]; p = a['p'] / 1e4; nn = a['n'] / 127.; hips, q, _ = clips[s][clip]; k = frame % len(hips); W = []; at = []
    for b, u in enumerate(up): m = qm(q[k, b] / np.linalg.norm(q[k, b])); W.append(m if u < 0 else W[u] @ m); at.append(J[0] + hips[k] if u < 0 else at[u] + W[u] @ (J[b] - J[u]))
    out = np.zeros_like(p); no = np.zeros_like(p)
    for i in range(4): b = a['b'][:, i]; w = a['w'][:, i:i + 1] / 255.; R = np.array(W)[b]; out += w * (np.einsum('nij,nj->ni', R, p - J[b]) + np.array(at)[b]); no += w * np.einsum('nij,nj->ni', R, nn)
    return out, no, a['uv'] / 65535., f
def draw(buf, z, P, N, uv, F, tex, sx, cx, cy, turn, high):
    c, s = np.cos(turn), np.sin(turn); R = np.array([[c, 0, s], [0, 1, 0], [-s, 0, c]]); P = P @ R.T; N = N @ R.T; X = cx - P[:, 0] * sx; Y = cy - (P[:, 1] - high) * sx; Z = P[:, 2]; L = np.array([-.4, .6, .7]); L /= np.linalg.norm(L); sh = .45 + .65 * np.clip(N @ L, 0, 1); H, W = z.shape; th, tw = tex.shape[:2]
    for a, b, d in F:
        x0, x1 = int(max(0, np.floor(min(X[a], X[b], X[d])))), int(min(W - 1, np.ceil(max(X[a], X[b], X[d])))); y0, y1 = int(max(0, np.floor(min(Y[a], Y[b], Y[d])))), int(min(H - 1, np.ceil(max(Y[a], Y[b], Y[d]))))
        if x1 < x0 or y1 < y0: continue
        D = (X[b] - X[a]) * (Y[d] - Y[a]) - (X[d] - X[a]) * (Y[b] - Y[a])
        if abs(D) < 1e-9: continue
        gx, gy = np.meshgrid(np.arange(x0, x1 + 1) + .5, np.arange(y0, y1 + 1) + .5); u = ((gx - X[a]) * (Y[d] - Y[a]) - (X[d] - X[a]) * (gy - Y[a])) / D; v = ((X[b] - X[a]) * (gy - Y[a]) - (gx - X[a]) * (Y[b] - Y[a])) / D; m = (u >= -1e-4) & (v >= -1e-4) & (u + v <= 1.0001)
        if not m.any(): continue
        w = 1 - u - v; zz = w * Z[a] + u * Z[b] + v * Z[d]; yy, xx = gy.astype(int), gx.astype(int); m &= zz > z[yy, xx]
        if not m.any(): continue
        t = w[..., None] * uv[a] + u[..., None] * uv[b] + v[..., None] * uv[d]; col = tex[np.clip(((1 - t[..., 1]) * th).astype(int), 0, th - 1), np.clip((t[..., 0] * tw).astype(int), 0, tw - 1)]; m &= col[..., 3] > .5; s_ = (w * sh[a] + u * sh[b] + v * sh[d])[..., None]; buf[yy[m], xx[m]] = np.clip(col[..., :3] * s_, 0, 1)[m]; z[yy[m], xx[m]] = zz[m]
if __name__ == '__main__':
    a = sys.argv[2:] + [None] * 5; up, sets, people = load(); clip = a[0] or 'idle'; fr = [int(x) for x in (a[1] or '0').split(',')]; lod = 1 - int(a[2] or 1); turn = float(a[3] or .5); head = a[4] == '1'; n = len(people); W, H = (190, 400) if not head else (230, 260); im = np.ones((H * len(fr), W * n, 3)) * .55; z = np.full(im.shape[:2], -1e9)
    for i, p in enumerate(people):
        tex = np.asarray(Image.open(f'{GAME}/Textures/people_{i}.png').convert('RGBA')).astype(np.float32) / 255
        for k, f in enumerate(fr): P, N, uv, F = posed(up, sets, p, clip, f, lod); draw(im, z, P, N, uv, F, tex, 700 if head else 195, W * i + W / 2, H * (k + 1) - (30 if head else 15), turn, p[2][5][1] - .1 if head else 0)
    Image.fromarray((im * 255).astype('u1')).save(sys.argv[1]); print({k: (len(v[0]), round(v[2], 2)) for k, v in sets[0].items()})
