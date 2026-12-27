"""Writes shapes for Unity: Assets/ApexDrive/Editor/ApxImporter.cs reads them."""
import json, struct
import numpy as np

FORMATS = {'f4': ('Float32', np.float32), 'f2': ('Float16', np.float16), 'u1': ('UNorm8', np.uint8), 's1': ('SNorm8', np.int8), 'u2': ('UNorm16', np.uint16)}

def pack(a, kind):
    a = np.asarray(a)
    if kind == 'u1': return np.clip(np.round(a * 255), 0, 255).astype(np.uint8)
    if kind == 's1': return np.clip(np.round(a * 127), -127, 127).astype(np.int8)
    if kind == 'u2': return np.clip(np.round(a * 65535), 0, 65535).astype(np.uint16)
    return a.astype(FORMATS[kind][1])

class File:
    def __init__(self): self.meshes = []; self.data = []; self.size = 0
    def _put(self, b): at = self.size; b += b'\0' * (-len(b) % 4); self.data.append(b); self.size += len(b); return at
    def mesh(self, name, attributes, index, grow=0.):
        """attributes: [(Unity's name, kind, array)], index: triangles, corners as Unity wants them (clockwise)."""
        n = len(attributes[0][2]); cols = []; info = []
        for what, kind, a in attributes:
            a = np.asarray(a); a = a.reshape(n, -1); p = pack(a, kind); raw = p.tobytes(); w = p.itemsize * p.shape[1]
            assert w % 4 == 0, (name, what, w)
            cols.append(np.frombuffer(raw, np.uint8).reshape(n, w)); info.append([what, FORMATS[kind][0], int(p.shape[1])])
        pos = np.asarray(attributes[0][2], float); lo, hi = pos.min(0) - grow, pos.max(0) + grow
        index = np.asarray(index).reshape(-1); wide = n > 65535
        self.meshes.append(dict(name=name, vertices=n, attributes=info, stride=sum(c.shape[1] for c in cols), at=self._put(np.concatenate(cols, 1).tobytes()),
            indices=len(index), wide=wide, indexAt=self._put(index.astype(np.uint32 if wide else np.uint16).tobytes()), center=[float(v) for v in (lo + hi) / 2], size=[float(v) for v in hi - lo]))
    def save(self, path):
        head = json.dumps(dict(meshes=self.meshes)).encode(); head += b' ' * (-len(head) % 4)
        with open(path, 'wb') as f:
            f.write(b'APX1' + struct.pack('<i', len(head)) + head)
            for d in self.data: f.write(d)
        return self.size

def compact(attrs, tri):
    """Only the points that the triangles use."""
    used, inv = np.unique(tri, return_inverse=True); return [(a, k, np.asarray(v)[used]) for a, k, v in attrs], inv.reshape(tri.shape)
