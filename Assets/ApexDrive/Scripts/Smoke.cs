using System.Collections;
using System.IO;
using UnityEngine;

namespace ApexDrive
{
    public class Smoke : MonoBehaviour
    {
        public static string Out;

        IEnumerator Start()
        {
            if (Out == null) yield break;
            var cam = Camera.main;
            var rt = new RenderTexture(960, 540, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            for (int k = 0; k < 3; k++)
            {
                yield return null;
                var t = System.Diagnostics.Stopwatch.StartNew();
                cam.targetTexture = rt; cam.Render(); cam.targetTexture = null;
                RenderTexture.active = rt; var tex = new Texture2D(960, 540, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 960, 540), 0, 0); tex.Apply();
                File.WriteAllBytes(Out + "/smoke" + k + ".jpg", tex.EncodeToJPG(90));
                Debug.Log("CI picture " + k + " " + t.ElapsedMilliseconds + " ms");
            }
#if UNITY_EDITOR
            UnityEditor.EditorApplication.Exit(0);
#endif
        }
    }
}
