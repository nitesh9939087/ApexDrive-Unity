"""Street lights and road signs of Road Architect 4.0.0 (github.com/FritzsHero/RoadArchitect, MIT) for the endless road.
Reads its FBX files and writes them, small enough for a phone and without Unity, to Scripts/Core/RoadArchitect.cs. The pictures of the
signs and of the steel rail lie in roadarchitect/ and get into highway.jpg by pictures.py.   python3 roadarchitect.py CLONE_OF_THE_REPOSITORY"""
import base64, os, struct, sys
import numpy as np
import fbx
HERE = os.path.dirname(os.path.abspath(__file__)); OUT = HERE + '/../../Assets/ApexDrive/Scripts/Core/RoadArchitect.cs'
NAMES = dict(LampOne='StreetLightSingle.fbx', LampTwo='StreetLightDouble.FBX', SignTall='FedSigns/Sign330.FBX', SignWide='FedSigns/Sign396.FBX', SignSquare='FedSigns/SignSquare.FBX', SignDiamond='FedSigns/SignDiamond.FBX')

def small(path, lamp):
    """Corners that are the same become one. Lamps: only the glass keeps its place in the picture, all else is plain steel."""
    (_, v, polys, no, uv), = fbx.shapes(path)[0]; index = {}; pts = []; tris = []
    for q in polys:
        ids = []
        for i, k in q:
            p = v[i]; n = no[0][no[2][k] if no[2] is not None else k]; t = uv[0][uv[2][k] if uv[2] is not None else k]
            if lamp: glass = t.min() > .93 and n[2] < -.5; t = np.array([1., 1.]) if glass else np.array([.5, .5])
            elif p[2] < 1.4 or t[1] < .04: t = np.array([np.clip((t[0] + .21) / 2.11, 0, 1), min(t[1], .03)])                                         # the post: its picture must not run out of its cell
            key = (*np.round(p, 3), *np.round(n, 1), *np.round(t, 3)); ids.append(index.setdefault(key, len(pts)))
            if ids[-1] == len(pts): pts.append((p, n, t))
        for j in range(1, len(ids) - 1): tris.append((ids[0], ids[j], ids[j + 1]))
    return pts, [t for t in tris if len(set(t)) == 3]

def packed(pts, tris):
    b = struct.pack('<HH', len(pts), len(tris))
    for p, n, t in pts: b += struct.pack('<3h3bB2H', *[int(round(c * 1000)) for c in p], *[int(round(max(-1, min(1, c)) * 127)) for c in n], 0, *[int(round(min(1, max(0, c)) * 65535)) for c in t])
    for t in tris: b += struct.pack('<3H', *t)
    return base64.b64encode(b).decode()

if __name__ == '__main__':
    rows = []
    for name, f in NAMES.items():
        pts, tris = small(f'{sys.argv[1]}/Mesh/Signs/{f}', name.startswith('Lamp')); print(name, len(pts), 'corners', len(tris), 'triangles'); rows.append(f'        public static readonly RoadPart {name} = new RoadPart("{packed(pts, tris)}");')
    open(OUT, 'w').write('''// Made by Tools/endless/roadarchitect.py from the shapes of Road Architect 4.0.0, copyright (c) 2018 MicroGSD LLC, MIT License: Licences/RoadArchitect.txt
using System;
using System.Numerics;

namespace ApexDrive
{
    /// <summary>A street light or a road sign: corners (metres; x to the side, y towards who looks at it, z up), directions, places in its picture, triangles.</summary>
    public sealed class RoadPart
    {
        public readonly Vector3[] at, way; public readonly Vector2[] uv; public readonly ushort[] tri;
        public RoadPart(string packed)
        {
            var b = Convert.FromBase64String(packed); int n = BitConverter.ToUInt16(b, 0), m = BitConverter.ToUInt16(b, 2), p = 4; at = new Vector3[n]; way = new Vector3[n]; uv = new Vector2[n]; tri = new ushort[m * 3];
            for (int i = 0; i < n; i++, p += 14) { at[i] = new Vector3(BitConverter.ToInt16(b, p), BitConverter.ToInt16(b, p + 2), BitConverter.ToInt16(b, p + 4)) / 1000; way[i] = new Vector3((sbyte)b[p + 6], (sbyte)b[p + 7], (sbyte)b[p + 8]) / 127; uv[i] = new Vector2(BitConverter.ToUInt16(b, p + 10), BitConverter.ToUInt16(b, p + 12)) / 65535; }
            for (int i = 0; i < tri.Length; i++, p += 2) tri[i] = BitConverter.ToUInt16(b, p);
        }
    }
    static class RoadArchitect
    {
''' + '\n'.join(rows) + '\n    }\n}\n')
