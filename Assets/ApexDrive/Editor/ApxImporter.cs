using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;
using UnityEngine.Rendering;

namespace ApexDrive.Build
{
    /// <summary>Reads .apx files, made by Tools/apx.py: many meshes in one file, already in the layout of the graphics chip.</summary>
    [ScriptedImporter(3, "apx")]
    public sealed class ApxImporter : ScriptedImporter
    {
        [Serializable] sealed class Head { public Part[] meshes; }
        [Serializable] sealed class Part { public string name; public int vertices, stride, indices; public long at, indexAt; public bool wide; public string kinds; public float[] center, size; }

        public override void OnImportAsset(AssetImportContext ctx)
        {
            var file = File.ReadAllBytes(ctx.assetPath); if (Encoding.ASCII.GetString(file, 0, 4) != "APX1") throw new InvalidDataException(ctx.assetPath); int len = BitConverter.ToInt32(file, 4), data = 8 + len;
            // JsonUtility reads no lists of lists: [["Position","Float32",3],...] becomes "Position,Float32,3;..."
            string json = Encoding.UTF8.GetString(file, 8, len); var text = new StringBuilder(json.Length); int from = 0; const string key = "\"attributes\"";
            while (true) { int k = json.IndexOf(key, from, StringComparison.Ordinal); if (k < 0) break; int a = json.IndexOf("[[", k, StringComparison.Ordinal), z = json.IndexOf("]]", a, StringComparison.Ordinal); text.Append(json, from, k - from).Append("\"kinds\":\"").Append(json.Substring(a + 2, z - a - 2).Replace("\"", "").Replace(" ", "").Replace("],[", ";")).Append('"'); from = z + 2; } text.Append(json, from, json.Length - from);
            var head = JsonUtility.FromJson<Head>(text.ToString()); var root = ScriptableObject.CreateInstance<ApxFile>(); root.name = Path.GetFileNameWithoutExtension(ctx.assetPath);
            foreach (var p in head.meshes)
            {
                var kinds = p.kinds.Split(';'); var layout = new VertexAttributeDescriptor[kinds.Length];
                for (int i = 0; i < kinds.Length; i++) { var w = kinds[i].Split(','); layout[i] = new VertexAttributeDescriptor((VertexAttribute)Enum.Parse(typeof(VertexAttribute), w[0]), (VertexAttributeFormat)Enum.Parse(typeof(VertexAttributeFormat), w[1]), int.Parse(w[2])); }
                var m = new Mesh { name = p.name.Replace('/', ' ') }; const MeshUpdateFlags quiet = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontNotifyMeshUsers;
                m.SetVertexBufferParams(p.vertices, layout); if (m.GetVertexBufferStride(0) != p.stride) throw new InvalidDataException(p.name + " stride " + m.GetVertexBufferStride(0) + " instead of " + p.stride);
                m.SetVertexBufferData(file, data + (int)p.at, 0, p.vertices * p.stride, 0, quiet); int size = p.wide ? 4 : 2; m.SetIndexBufferParams(p.indices, p.wide ? IndexFormat.UInt32 : IndexFormat.UInt16);
                if (p.wide) { var ids = new uint[p.indices]; Buffer.BlockCopy(file, data + (int)p.indexAt, ids, 0, p.indices * size); m.SetIndexBufferData(ids, 0, 0, p.indices, quiet); } else { var ids = new ushort[p.indices]; Buffer.BlockCopy(file, data + (int)p.indexAt, ids, 0, p.indices * size); m.SetIndexBufferData(ids, 0, 0, p.indices, quiet); }
                var box = new Bounds(new Vector3(p.center[0], p.center[1], p.center[2]), new Vector3(p.size[0], p.size[1], p.size[2])); m.subMeshCount = 1; m.SetSubMesh(0, new SubMeshDescriptor(0, p.indices) { bounds = box, firstVertex = 0, vertexCount = p.vertices }, quiet); m.bounds = box;
                var so = new SerializedObject(m); var open = so.FindProperty("m_IsReadable"); if (open != null) { open.boolValue = false; so.ApplyModifiedPropertiesWithoutUndo(); }
                ctx.AddObjectToAsset(p.name, m);
            }
            ctx.AddObjectToAsset("file", root); ctx.SetMainObject(root);
        }
    }
}
