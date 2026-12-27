using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace ApexDrive
{
    /// <summary>World/plants.json: colours of the plants and the places of the palms next to the road.</summary>
    public sealed class PlantData
    {
        public Vector4[] leaf = new Vector4[32], bark = new Vector4[32], blooms = new Vector4[8];
        /// <summary>x y z size, turn(0 1) own shade kind, s</summary>
        public readonly List<float[]>[] palms = { new List<float[]>(), new List<float[]>() };

        static PlantData last; static string lastText;
        public static PlantData Read(string json) { if (last == null || lastText != json) { last = new PlantData(json); lastText = json; } return last; }

        PlantData(string json)
        {
            int at = 0; var all = (Dictionary<string, object>)Value(json, ref at);
            Colours(all["leaf"], leaf); Colours(all["bark"], bark); Colours(all["blooms"], blooms);
            var p = (List<object>)all["palms"]; for (int k = 0; k < 2; k++) foreach (List<object> one in (List<object>)p[k]) palms[k].Add(one.ConvertAll(v => (float)(double)v).ToArray());
        }
        static void Colours(object o, Vector4[] to) { var l = (List<object>)o; for (int i = 0; i < l.Count && i < to.Length; i++) { var c = (List<object>)l[i]; to[i] = new Vector4((float)(double)c[0], (float)(double)c[1], (float)(double)c[2], 1); } }

        // A reader for just what the file holds: lists, names, numbers, words.
        static object Value(string t, ref int i)
        {
            while (char.IsWhiteSpace(t[i]) || t[i] == ',' || t[i] == ':') i++;
            if (t[i] == '{') { i++; var d = new Dictionary<string, object>(); while (true) { while (char.IsWhiteSpace(t[i]) || t[i] == ',') i++; if (t[i] == '}') { i++; return d; } string k = (string)Value(t, ref i); d[k] = Value(t, ref i); } }
            if (t[i] == '[') { i++; var l = new List<object>(); while (true) { while (char.IsWhiteSpace(t[i]) || t[i] == ',') i++; if (t[i] == ']') { i++; return l; } l.Add(Value(t, ref i)); } }
            if (t[i] == '"') { int e = t.IndexOf('"', i + 1); var s = t.Substring(i + 1, e - i - 1); i = e + 1; return s; }
            int j = i; while (i < t.Length && "0123456789+-.eE".IndexOf(t[i]) >= 0) i++; if (i == j) throw new FormatException("plants.json at " + i); return double.Parse(t.Substring(j, i - j), CultureInfo.InvariantCulture);
        }
    }
}
