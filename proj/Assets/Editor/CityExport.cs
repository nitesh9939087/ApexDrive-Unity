using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Reads the open city scene and writes its meshes and where they stand into plain files.
public static class CityExport
{
    static readonly Dictionary<Mesh, int> meshes = new(); static readonly List<Mesh> order = new();
    static readonly Dictionary<Material, int> mats = new(); static readonly List<Material> matOrder = new();

    static int Id(Mesh m) { if (!m) return -1; if (!meshes.TryGetValue(m, out int i)) { meshes[m] = i = order.Count; order.Add(m); } return i; }
    static int Id(Material m) { if (!m) return -1; if (!mats.TryGetValue(m, out int i)) { mats[m] = i = matOrder.Count; matOrder.Add(m); } return i; }

    static string Way(Transform t) { var s = t.name; int n = 0; while (t.parent && n++ < 6) { t = t.parent; s = t.name + "/" + s; } return s.Replace('\t', ' '); }

    static string F(float v) => v.ToString("R", CultureInfo.InvariantCulture);
    static string Mat(Matrix4x4 m) { var b = new StringBuilder(); for (int r = 0; r < 3; r++) for (int c = 0; c < 4; c++) { if (b.Length > 0) b.Append(' '); b.Append(F(m[r, c])); } return b.ToString(); }

    public static void Run()
    {
        Directory.CreateDirectory("out"); AssetDatabase.Refresh();
        var scene = EditorSceneManager.OpenScene("Assets/SF/SanFrancisco.unity");
        Debug.Log("CITY roots " + scene.rootCount);
        var level = new Dictionary<Renderer, (int group, int lod)>(); int groups = 0;
        foreach (var root in scene.GetRootGameObjects()) foreach (var g in root.GetComponentsInChildren<LODGroup>(true))
        { var ls = g.GetLODs(); for (int i = 0; i < ls.Length; i++) foreach (var r in ls[i].renderers) if (r && !level.ContainsKey(r)) level[r] = (groups, i); groups++; }
        int drawn = 0, hidden = 0;
        using (var w = new StreamWriter("out/things.tsv")) foreach (var root in scene.GetRootGameObjects())
        {
            Debug.Log("CITY root " + root.name + " active " + root.activeSelf);
            foreach (var f in root.GetComponentsInChildren<MeshFilter>(true))
            {
                var r = f.GetComponent<MeshRenderer>(); if (!r || !f.sharedMesh) continue;
                bool on = r.enabled && f.gameObject.activeInHierarchy; if (on) drawn++; else hidden++;
                var (g, l) = level.TryGetValue(r, out var v) ? v : (-1, 0);
                var ms = new List<string>(); foreach (var m in r.sharedMaterials) ms.Add(Id(m).ToString());
                w.WriteLine(string.Join("\t", "R", on ? 1 : 0, Id(f.sharedMesh), g, l, string.Join(",", ms), Mat(f.transform.localToWorldMatrix), Way(f.transform)));
            }
            foreach (var c in root.GetComponentsInChildren<Collider>(true))
            {
                bool on = c.enabled && c.gameObject.activeInHierarchy;
                string what = c is BoxCollider b ? $"box {F(b.center.x)} {F(b.center.y)} {F(b.center.z)} {F(b.size.x)} {F(b.size.y)} {F(b.size.z)}" : c is MeshCollider m ? "mesh " + Id(m.sharedMesh) : c.GetType().Name;
                w.WriteLine(string.Join("\t", "C", on ? 1 : 0, what, c.isTrigger ? 1 : 0, 0, "", Mat(c.transform.localToWorldMatrix), Way(c.transform)));
            }
        }
        Debug.Log($"CITY drawn {drawn} hidden {hidden} groups {groups} meshes {order.Count} materials {matOrder.Count}");
        using (var w = new StreamWriter("out/materials.tsv")) for (int i = 0; i < matOrder.Count; i++)
        { AssetDatabase.TryGetGUIDAndLocalFileIdentifier(matOrder[i], out string guid, out long id); w.WriteLine($"{i}\t{guid}\t{id}\t{matOrder[i].name}\t{AssetDatabase.GetAssetPath(matOrder[i])}"); }
        long tris = 0;
        using (var list = new StreamWriter("out/meshes.tsv")) using (var o = new BinaryWriter(File.Create("out/meshes.bin"))) for (int i = 0; i < order.Count; i++)
        {
            var m = order[i]; var v = m.vertices; var n = m.normals; var t = m.uv; var c = m.colors32; long at = o.BaseStream.Position;
            o.Write(v.Length); o.Write(m.subMeshCount); o.Write(n.Length == v.Length ? 1 : 0); o.Write(t.Length == v.Length ? 1 : 0); o.Write(c.Length == v.Length ? 1 : 0);
            foreach (var p in v) { o.Write(p.x); o.Write(p.y); o.Write(p.z); }
            if (n.Length == v.Length) foreach (var p in n) { o.Write(p.x); o.Write(p.y); o.Write(p.z); }
            if (t.Length == v.Length) foreach (var p in t) { o.Write(p.x); o.Write(p.y); }
            if (c.Length == v.Length) foreach (var p in c) { o.Write(p.r); o.Write(p.g); o.Write(p.b); o.Write(p.a); }
            int all = 0; for (int s = 0; s < m.subMeshCount; s++) { var x = m.GetTopology(s) == MeshTopology.Triangles ? m.GetTriangles(s) : new int[0]; o.Write(x.Length); foreach (int k in x) o.Write(k); all += x.Length / 3; }
            tris += all; list.WriteLine($"{i}\t{at}\t{v.Length}\t{all}\t{m.subMeshCount}\t{m.name}\t{AssetDatabase.GetAssetPath(m)}");
        }
        Debug.Log("CITY unique triangles " + tris);
    }
}
