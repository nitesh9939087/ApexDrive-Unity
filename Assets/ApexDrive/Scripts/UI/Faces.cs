using System;
using System.Collections.Generic;
using System.IO;
using ApexDrive.Net;
using UnityEngine;
using UnityEngine.UI;

namespace ApexDrive
{
    /// <summary>The photos of drivers who have logged in with Telegram, round and small. Each is asked of the server once; the own one stays on the phone.</summary>
    public static class Faces
    {
        const int Side = 128, Most = 100; static readonly Dictionary<uint, Texture2D> have = new Dictionary<uint, Texture2D>(); static readonly Dictionary<uint, float> asked = new Dictionary<uint, float>(); static Online on;
        static string Own => Path.Combine(Application.persistentDataPath, "own-photo.jpg");

        public static void Begin(Online o)
        {
            on = o; asked.Clear(); o.net.PhotoCame += (n, jpg) => Came(n, jpg, true); if (o.Photo == 0) return; try { if (File.Exists(Own)) { var b = File.ReadAllBytes(Own); if (Net.Photo.Number(b) == o.Photo && Net.Photo.Good(b)) Came(o.Photo, b, false); } } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Debug.LogWarning("Photo: " + e.Message); }
        }
        /// <summary>The photo with this number, null when there is none or it is still on its way.</summary>
        public static Texture2D Of(uint number)
        {
            if (number == 0) return null; if (have.TryGetValue(number, out var t) && t) return t; if (!on || on.net.link != Link.On || asked.TryGetValue(number, out float at) && Time.unscaledTime < at + 12) return null; asked[number] = Time.unscaledTime; on.net.AskPhoto(number); return null;
        }
        static void Came(uint number, byte[] jpg, bool keep)
        {
            if (!have.TryGetValue(number, out var t) || !t) { t = Round(jpg); if (!t) return; if (have.Count >= Most) { foreach (var o in new List<uint>(have.Keys)) if (o != on.Photo) { UnityEngine.Object.Destroy(have[o]); have.Remove(o); } } have[number] = t; }
            if (keep && number == on.Photo) try { File.WriteAllBytes(Own, jpg); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Debug.LogWarning("Photo: " + e.Message); } on.Fresh?.Invoke();
        }
        public static void Forget() { try { File.Delete(Own); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Debug.LogWarning("Photo: " + e.Message); } }

        /// <summary>The middle of the photo as a disc with a soft edge.</summary>
        static Texture2D Round(byte[] jpg)
        {
            var raw = new Texture2D(2, 2, TextureFormat.RGBA32, false); if (!raw.LoadImage(jpg, false)) { UnityEngine.Object.Destroy(raw); return null; } float w = raw.width, h = raw.height, s = Mathf.Min(w, h); var to = new Color32[Side * Side]; raw.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < Side; y++) for (int x = 0; x < Side; x++) { float a = (x + .5f) / Side, b = (y + .5f) / Side; var c = raw.GetPixelBilinear(.5f + (a - .5f) * s / w, .5f + (b - .5f) * s / h); c.a = Mathf.Clamp01(Side * .5f - Mathf.Sqrt((a - .5f) * (a - .5f) + (b - .5f) * (b - .5f)) * Side); to[y * Side + x] = c; }
            UnityEngine.Object.Destroy(raw); var t = new Texture2D(Side, Side, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, name = "Photo" }; t.SetPixels32(to); t.Apply(true, true); return t;
        }
    }

    /// <summary>The place of a photo in a page: the photo, or a disc with the first letter of the name.</summary>
    public sealed class Face
    {
        static readonly Color[] tones = { new Color(.16f, .45f, .62f), new Color(.55f, .29f, .5f), new Color(.2f, .5f, .36f), new Color(.66f, .36f, .18f), new Color(.36f, .36f, .62f), new Color(.6f, .24f, .28f) };
        public readonly RectTransform box; readonly Shape disc; readonly Text letter; readonly RawImage image;
        public Face(Transform to, Vector2 anchor, float x, float y, float size) { box = Ui.Box(to, "Face", anchor, new Vector2(.5f, .5f), x, y, size, size); disc = Ui.Panel(box, tones[0], size); letter = Ui.Label(Ui.Fill(box, "Letter"), "", Mathf.RoundToInt(size * .56f), Ui.Text); image = Ui.Fill(box, "Photo").gameObject.AddComponent<RawImage>(); image.raycastTarget = false; image.enabled = false; }
        /// <summary>name null: nobody.</summary>
        public void Show(string name, uint photo)
        {
            bool here = !string.IsNullOrEmpty(name); if (box.gameObject.activeSelf != here) box.gameObject.SetActive(here); if (!here) return; var t = Faces.Of(photo); if (image.texture != t) image.texture = t; image.enabled = t; letter.enabled = disc.enabled = !t; if (t) return;
            int k = 0; foreach (char c in name) k += c; disc.Tone(tones[k % tones.Length]); var l = name.Substring(0, 1); if (letter.text != l) letter.text = l;
        }
    }
}
