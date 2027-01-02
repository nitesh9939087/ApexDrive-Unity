"""Makes light shapes of everyday cars, trucks and buses that stand at the kerbs of the town and never move: Core/Parked.cs, from World/Traffic.apx.
The far shape of each vehicle is simplified until so many triangles are left (edges that cost the least of its form go first), and made a little smaller:
World/ParkedView.cs puts the full shape over it when one comes near.   python3 parked.py"""
import base64, heapq, json, os, struct
import numpy as np
from PIL import Image
HERE = os.path.dirname(os.path.abspath(__file__)); GAME = HERE + '/../../Assets/ApexDrive/'
WANT = [('sedan 0 far', 150), ('hatch 0 far', 145), ('suv 0 far', 150), ('pickup 0 far', 155), ('mover 0 far', 140), ('auto 0 far', 120), ('bus 0 far', 150), ('truck 1 far', 165), ('box 0 far', 145), ('sport 0 far', 155)]
DT = {'Float32': '<f4', 'SNorm8': 'i1', 'UNorm8': 'u1'}

def load():
    raw = open(GAME + 'World/Traffic.apx', 'rb').read(); n = struct.unpack('<i', raw[4:8])[0]; head = json.loads(raw[8:8 + n]); body = raw[8 + n:]; out = {}
    for m in head['meshes']:
        v = np.frombuffer(body, np.uint8, m['vertices'] * m['stride'], m['at']).reshape(-1, m['stride']); o = 0; d = {}
        for name, fmt, k in m['attributes']: s = np.dtype(DT[fmt]).itemsize * k; d[name] = np.frombuffer(v[:, o:o + s].tobytes(), DT[fmt]).reshape(-1, k).astype(float); o += s
        d['tri'] = np.frombuffer(body, '<u4' if m.get('wide') else '<u2', m['indices'], m['indexAt']).reshape(-1, 3).astype(int); out[m['name']] = d
    return out

def simple(P, T, kind, want):
    """P: places, T: triangles, kind: what each triangle is made of. Edge collapse with quadrics; borders and lines between two materials hold on."""
    P = P.copy(); T = [list(t) for t in T]; kind = list(kind); n = len(P); Q = np.zeros((n, 4, 4)); use = [set() for _ in range(n)]
    def plane(a, b, c):
        m = np.cross(P[b] - P[a], P[c] - P[a]); l = np.linalg.norm(m); return None if l < 1e-10 else (np.append(m / l, -np.dot(m / l, P[a])), l / 2)
    edges = {}
    for i, t in enumerate(T):
        for k in range(3): use[t[k]].add(i); edges.setdefault(tuple(sorted((t[k], t[(k + 1) % 3]))), []).append(i)
        q = plane(*t)
        if q is None: continue
        for v in t: Q[v] += np.outer(q[0], q[0]) * q[1]
    for (a, b), f in edges.items():
        if len(f) == 2 and kind[f[0]] == kind[f[1]]: continue
        for i in f:
            q = plane(*T[i])
            if q is None: continue
            e = P[b] - P[a]; m = np.cross(e, q[0][:3]); l = np.linalg.norm(m)
            if l > 1e-9: m /= l; w = np.append(m, -np.dot(m, P[a])); Q[a] += np.outer(w, w) * np.dot(e, e) * 2.5; Q[b] += np.outer(w, w) * np.dot(e, e) * 2.5
    stamp = [0] * n; heap = []
    def cost(a, b):
        M = Q[a] + Q[b]; best = None; cand = [P[a], P[b], (P[a] + P[b]) / 2]
        A = M[:3, :3]
        if np.linalg.cond(A) < 1e5: x = np.linalg.solve(A, -M[:3, 3]); (np.linalg.norm(x - cand[2]) < np.linalg.norm(P[a] - P[b]) * 1.2) and cand.append(x)
        for x in cand: h = np.append(x, 1); e = float(h @ M @ h); best = (e, x) if best is None or e < best[0] else best
        return best
    def push(a, b): e, x = cost(a, b); heapq.heappush(heap, (e + 1e-7 * np.dot(P[a] - P[b], P[a] - P[b]), a, b, stamp[a], stamp[b], tuple(x)))
    for a, b in edges: push(a, b)
    live = len(T)
    while live > want and heap:
        e, a, b, sa, sb, x = heapq.heappop(heap)
        if stamp[a] != sa or stamp[b] != sb or not use[a] or not use[b]: continue
        x = np.array(x); bad = False
        for i in use[a] ^ use[b]:
            t = T[i]; old = np.cross(P[t[1]] - P[t[0]], P[t[2]] - P[t[0]]); q = [x if v in (a, b) else P[v] for v in t]; new = np.cross(q[1] - q[0], q[2] - q[0])
            if np.dot(old, new) < .35 * np.linalg.norm(old) * np.linalg.norm(new): bad = True; break
        if bad: continue
        P[a] = x; Q[a] = Q[a] + Q[b]
        for i in list(use[b]):
            t = T[i]
            if a in t:
                for v in t: use[v].discard(i)
                T[i] = None; live -= 1
            else: t[t.index(b)] = a; use[a].add(i)
        use[b] = set(); stamp[a] += 1; stamp[b] += 1; near = {v for i in use[a] for v in T[i]} - {a}
        for v in near: push(*sorted((a, v)))
    keep = [i for i, t in enumerate(T) if t]; return P, np.array([T[i] for i in keep]), [kind[i] for i in keep]

def main():
    all_ = load(); skin = np.asarray(Image.open(GAME + 'Textures/traffic.jpg').convert('RGB')).astype(float) / 255; rows = []; say = []
    for name, want in WANT:
        m = all_[name]; P = m['Position']; look = m['TexCoord0'] / 255; c = (m['Color'][:, :3] / 255) ** 2; uv = m['TexCoord1']; what = np.round(look[:, 3] * 16).astype(int); painted = name.split()[0] not in ('auto', 'bus', 'truck')
        T = m['tri']; mid = c[T].mean(1); share = look[T, 2].mean(1); kind = []
        for i, t in enumerate(T):
            w = np.bincount(what[t]).argmax()
            if not painted and share[i] > .5:
                u = uv[t].mean(0); h, w_ = skin.shape[:2]; x, y = int(u[0] % 1 * w_), int((1 - u[1] % 1) * h); s = (skin[max(0, y - 5):y + 6, max(0, x - 5):x + 6].reshape(-1, 3).mean(0)) ** 2.2; mid[i] = mid[i] * s; share[i] = 0
            hue = mid[i]; code = 4 if w == 4 or hue.max() < .03 and w < 8 else 1 if w == 1 else 2 if w == 2 else 3 if share[i] > .5 else 0; kind.append((code,) + (() if code else tuple(np.round(np.sqrt(np.clip(hue, 0, 1)) * 5).astype(int))))
        # One corner for each place.
        key = {}; at = np.array([key.setdefault(tuple(np.round(p * 400).astype(int)), len(key)) for p in P]); W = np.zeros((len(key), 3)); W[at] = P; T2 = at[T]; good = [i for i, t in enumerate(T2) if len(set(t)) == 3]; seen = set(); g2 = []
        for i in good:
            k = tuple(sorted(T2[i]))
            if k not in seen: seen.add(k); g2.append(i)
        P2, T3, K = simple(W, T2[g2], [kind[i] for i in g2], want)
        # Directions: soft where the surface is, hard at its edges and between materials.
        P2[:, 0] *= .955; P2[:, 2] *= .982; P2[:, 1] = P2[:, 1] * .965 + .01; N = np.cross(P2[T3[:, 1]] - P2[T3[:, 0]], P2[T3[:, 2]] - P2[T3[:, 0]]); area = np.linalg.norm(N, axis=1); N /= np.maximum(area, 1e-12)[:, None]; round_ = {}
        for i, t in enumerate(T3): [round_.setdefault(v, []).append(i) for v in t]
        corners = {}; verts = []; tri = []
        for i, t in enumerate(T3):
            if area[i] < 1e-7: continue
            for v in t:
                n = sum((N[j] * area[j] for j in round_[v] if np.dot(N[j], N[i]) > .72 and K[j][0] == K[i][0]), np.zeros(3)); n /= np.linalg.norm(n); k = (v, K[i], tuple(np.round(n * 12).astype(int)))
                if k not in corners: corners[k] = len(verts); verts.append((P2[v], n, K[i]))
                tri.append(corners[k])
        b = struct.pack('<HH', len(verts), len(tri) // 3)
        for p, n, k in verts: b += struct.pack('<hhhbbbBBBBx', *np.round(p * 1000).astype(int), *np.round(n * 127).astype(int), k[0], *([int(q * 51) for q in k[1:]] if k[0] == 0 else (255, 255, 255)))
        b += struct.pack('<%dH' % len(tri), *tri); lo, hi = P2[np.unique(T3)].min(0), P2[np.unique(T3)].max(0); rows.append((name.split()[0], base64.b64encode(b).decode(), len(tri) // 3, len(verts), (hi[0] - lo[0]) / 2, (hi[2] - lo[2]) / 2, hi[1])); say.append(f'{name}: {len(T)} -> {len(tri) // 3} triangles, {len(verts)} corners')
    print('\n'.join(say)); out = open(GAME + 'Scripts/Core/Parked.cs', 'w')
    out.write('''// Made by Tools/open/parked.py from World/Traffic.apx.
using System;
using System.Numerics;

namespace ApexDrive
{
    /// <summary>A vehicle that only stands there, light enough to be part of the shape of a street: corners (metres, z ahead), directions, what each is made of, triangles.</summary>
    public sealed class ParkedShape
    {
        /// <summary>of: 0 a colour of its own, 1 head lamp, 2 rear lamp, 3 paint, 4 glass.</summary>
        public readonly Vector3[] at, way, tone; public readonly byte[] of; public readonly ushort[] tri; public readonly string id; public readonly float wide, half, high;
        public ParkedShape(string id, float wide, float half, float high, string packed)
        {
            this.id = id; this.wide = wide; this.half = half; this.high = high; var b = Convert.FromBase64String(packed); int n = BitConverter.ToUInt16(b, 0), m = BitConverter.ToUInt16(b, 2), p = 4;
            at = new Vector3[n]; way = new Vector3[n]; tone = new Vector3[n]; of = new byte[n]; tri = new ushort[m * 3];
            for (int i = 0; i < n; i++, p += 14)
            {
                at[i] = new Vector3(BitConverter.ToInt16(b, p), BitConverter.ToInt16(b, p + 2), BitConverter.ToInt16(b, p + 4)) / 1000; way[i] = new Vector3((sbyte)b[p + 6], (sbyte)b[p + 7], (sbyte)b[p + 8]) / 127;
                of[i] = b[p + 9]; var c = new Vector3(b[p + 10], b[p + 11], b[p + 12]) / 255; tone[i] = c * c;
            }
            for (int i = 0; i < tri.Length; i++, p += 2) tri[i] = BitConverter.ToUInt16(b, p);
        }
    }
    public static class Parked
    {
        public const int Sedan = 0, Hatch = 1, Suv = 2, Pickup = 3, Mover = 4, Auto = 5, Bus = 6, Truck = 7, Box = 8, Sport = 9;
        public static readonly ParkedShape[] All =
        {
''')
    for id, s, _, _, w, h, y in rows: out.write(f'            new ParkedShape("{id}", {w:.2f}f, {h:.2f}f, {y:.2f}f, "{s}"),\n')
    out.write('        };\n    }\n}\n'); out.close()
if __name__ == '__main__': main()
