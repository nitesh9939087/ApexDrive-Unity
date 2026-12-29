#if APEX_PHONE_TEST
using System.Text;
using ApexDrive.Net;
using UnityEngine;

namespace ApexDrive
{
    /// <summary>
    /// Only in the APK for the emulator (CI.Apk), never in the one for people. The emulator has no graphics chip and dies when it
    /// has to draw the world, so nothing but the pages is drawn there. What the game does stands in the log, see ci/phone-online.sh.
    /// </summary>
    [DefaultExecutionOrder(32000)]
    sealed class PhoneTest : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Begin() { var o = new GameObject("Phone test"); DontDestroyOnLoad(o); o.AddComponent<PhoneTest>(); }

        float next; int pictures; bool asked;
        void Update() => Blind();
        void LateUpdate()
        {
            Blind(); pictures++; if (Time.unscaledTime < next) return; float dt = Time.unscaledTime - next + 2; next = Time.unscaledTime + 2;
            var g = Game.I; var t = new StringBuilder("PHONE ").Append(Time.unscaledTime.ToString("0")).Append(" s, ").Append((pictures / dt).ToString("0")).Append(" fps"); pictures = 0;
            // phone-login.sh starts the game with this word once: something is reached that has to come back after the game was installed again.
            if (g && g.Ready && !asked)
            {
                asked = true; using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"); using var phone = player.GetStatic<AndroidJavaObject>("currentActivity"); using var call = phone.Call<AndroidJavaObject>("getIntent");
                if (call.Call<bool>("getBooleanExtra", "earn", false)) { g.save.credits = 5430; g.save.bought[5] = true; g.save.car = 5; g.save.Keep(); Goals.Stars = 23; g.Renew(); }
            }
            if (g) t.Append(", coins ").Append(g.save.credits).Append(" car ").Append(g.save.car).Append(" stars ").Append(Goals.Stars);
            if (g && g.me) t.Append(", ").Append(g.stage).Append(g.paused ? " PAUSED" : "").Append(' ').Append(g.me.progress.ToString("0")).Append(" m ").Append(g.me.KmH.ToString("0")).Append(" km/h, gas ").Append(g.input.gas.ToString("0.0")).Append(" brake ").Append(g.input.brake.ToString("0.0")).Append(g.input.lever ? " LEVER" : "").Append(g.input.drift ? " DRIFT" : "").Append(" wheel ").Append(g.input.Steer.ToString("0.0"));
            if (g && g.me && g.OnOpen) { var p = g.me.transform.position; t.Append(", open ").Append(g.roam.Where).Append(" at ").Append(p.x.ToString("0")).Append(' ').Append(p.y.ToString("0.0")).Append(' ').Append(p.z.ToString("0")).Append(" in ").Append(Cars.Of(g.me.model).id).Append(' ').Append(g.openOnline.State(out _)).Append(", near ").Append(g.openOnline.Near.Count).Append(", tiles ").Append(g.land.Left); }
            if (g && g.online) { var n = g.online.net; t.Append(", line ").Append(n.link).Append(' ').Append(n.trouble).Append(' ').Append(n.refused).Append(" ping ").Append(n.ping).Append(", login ").Append(n.login.state).Append(' ').Append(n.login.who).Append(" as ").Append(g.online.Name).Append(g.online.Photo == 0 ? "" : " with photo").Append(" (").Append(g.online.cloud.Word).Append(")").Append(g.online.Asking ? " " + g.online.asked.Link + " " : ""); if (n.room != null) t.Append(", room ").Append(n.room.code).Append(' ').Append(n.room.phase).Append(' ').Append(n.room.members.Count); if (n.race != null) { t.Append(", race ").Append((n.RaceNow / 1000).ToString("0.0")).Append(" own ").Append((g.online.Now / 1000).ToString("0.0")).Append(" age"); foreach (var c in g.online.others.Values) t.Append(' ').Append((c.Age(g.online.Now) * 1000).ToString("0")); } }
            Debug.Log(t.ToString());
        }
        static void Blind() { foreach (var c in Camera.allCameras) { c.cullingMask = 0; c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = new Color(.1f, .2f, .3f); } }
    }
}
#endif
