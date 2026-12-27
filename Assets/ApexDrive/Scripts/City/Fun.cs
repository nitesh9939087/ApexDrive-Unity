using UnityEngine;
using UnityEngine.Rendering;

namespace ApexDrive
{
    using N = System.Numerics;

    /// <summary>What there is to do in FREE DRIVE: jumps from ramps, things to smash, runs through gates against the clock.</summary>
    public sealed partial class Game
    {
        float jumpAir, jumpHigh, smashTime; int smashRow, smashSum; Vector3 jumpFrom; Transform[] beacon; Transform gate, gateNext; float startRest; static readonly int Glow = Shader.PropertyToID("_Colour"); MaterialPropertyBlock beaconLook;
        public static readonly string[] Broke = { "cone", "meter", "mailbox", "news", "bin", "hydrant", "fence", "barrier", "chair", "table", "table", "toilet", "lamp", "lamp", "traffic light" };

        void Broken(int kind, N.Vector3 at, float speed)
        {
            var k = Debris.Kinds[kind]; var p = F1Car.V(at); smashRow = smashTime > 0 ? smashRow + 1 : 1; smashTime = 2.2f; smashSum += k.points * Mathf.Min(8, smashRow); drift += k.points * Mathf.Min(8, smashRow); hud.Say("SMASH " + smashSum, smashRow > 1 ? smashRow + " IN A ROW" : null, 1.2f, true, Ui.Accent);
            traffic.Crime(.03f + Mathf.Min(.12f, k.mass * .0006f)); float hard = Mathf.Clamp01(k.mass / 90 * (.3f + speed / 30)); sounds.Play("wall_0", .25f + .55f * hard, k.mass > 90 ? .8f : k.mass > 30 ? 1.1f : 1.5f); rig.Hit(1.2f + hard * 5); Buzz((int)(12 + hard * 40)); effects.Burst(p + Vector3.up * .6f, me.Velocity, kind == 5, k.mass > 20); if (kind == 5) effects.fountain = p;
        }

        // Light columns: where a run begins, and the next gates of it.
        void Beacons()
        {
            beaconLook = new MaterialPropertyBlock(); var mesh = new Mesh { name = "Beacon" }; const int n = 28; var v = new Vector3[n * 2 + 2]; var u = new Vector2[v.Length]; var t = new int[n * 6]; for (int i = 0; i <= n; i++) { float a = i * Mathf.PI * 2 / n; v[i * 2] = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); v[i * 2 + 1] = v[i * 2] + Vector3.up; u[i * 2] = new Vector2(i / (float)n, 0); u[i * 2 + 1] = new Vector2(i / (float)n, 1); if (i < n) { int q = i * 6, b = i * 2; t[q] = b; t[q + 1] = b + 1; t[q + 2] = b + 2; t[q + 3] = b + 2; t[q + 4] = b + 1; t[q + 5] = b + 3; } }
            mesh.vertices = v; mesh.uv = u; mesh.triangles = t; mesh.bounds = new Bounds(Vector3.up * .5f, new Vector3(2, 1, 2)); Transform One(string name, Color c, float wide, float high) { var o = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)); o.transform.SetParent(cityView.transform, false); o.GetComponent<MeshFilter>().sharedMesh = mesh; var r = o.GetComponent<MeshRenderer>(); r.sharedMaterial = assets.beacon; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; beaconLook.SetColor(Glow, c); r.SetPropertyBlock(beaconLook); o.transform.localScale = new Vector3(wide, high, wide); return o.transform; }
            beacon = new Transform[rush.starts.Length]; for (int i = 0; i < beacon.Length; i++) { beacon[i] = One("Start", new Color(1, .74f, .08f), 4.2f, 9); beacon[i].position = new Vector3(rush.starts[i].X, 0, rush.starts[i].Y); } gate = One("Gate", new Color(.1f, 1, .45f), 6.5f, 14); gateNext = One("Next gate", new Color(.2f, .55f, 1), 5, 8); gate.gameObject.SetActive(false); gateNext.gameObject.SetActive(false);
        }

        void Fun(float dt)
        {
            var m = me.Sim; var at = me.transform.position; if (smashTime > 0) { smashTime -= dt; if (smashTime <= 0) { save.credits += smashSum / 10; smashSum = smashRow = 0; } }
            // A jump counts from half a second in the air.
            if (m.airTime > 0) { if (jumpAir == 0) jumpFrom = at; jumpAir = Mathf.Max(jumpAir, m.airTime); jumpHigh = Mathf.Max(jumpHigh, at.y); if (jumpAir > .35f) hud.Say("JUMP  " + jumpAir.ToString("0.0") + " s", null, .4f, true, Ui.Accent); }
            else if (jumpAir > 0) { if (jumpAir > .5f && me.transform.up.y > .5f) { float far = (at - jumpFrom).magnitude; int won = Mathf.RoundToInt(far * 4 + jumpAir * 100); drift += won; save.credits += won / 10; hud.Say("JUMP  " + Mathf.RoundToInt(far) + " m", "+" + won, 1.8f, false, Ui.Accent); sounds.Play("near_0", .6f, 1.2f); } if (jumpAir > .3f) { rig.Hit(3 + jumpAir * 4); Buzz(35); } jumpAir = jumpHigh = 0; }
            // Runs.
            startRest -= dt; if (!rush.on && startRest <= 0 && wander == null) for (int i = 0; i < rush.starts.Length; i++) { float dx = at.x - rush.starts[i].X, dz = at.z - rush.starts[i].Y; if (dx * dx + dz * dz > 25) continue; var f = me.transform.forward; Run(Mathf.Atan2(f.x, f.z)); break; }
            if (rush.on)
            {
                int was = rush.next, r = rush.Step(V(at), dt); if (r == 1) { sounds.Play("checkpoint_0", .8f); hud.Say((was + 1) + " / " + rush.gates.Count, null, .8f, true, Ui.Green); Buzz(18); }
                else if (r == 2) { int won = 250 + rush.level * 60 + Mathf.RoundToInt(rush.left * 12); save.credits += won; drift += won; save.Keep(); hud.Say("RUN DONE", "+" + won + " credits, " + rush.left.ToString("0.0") + " s left", 3.4f, false, Ui.Green); sounds.Play("win_0", .8f); startRest = 4; Buzz(60); } else if (r == -1) { hud.Say("TOO LATE", "Drive into a yellow light to try again", 2.6f, false, Ui.Red); sounds.Play("over_0", .7f); startRest = 4; }
            }
            bool on = rush.on; for (int i = 0; i < beacon.Length; i++) if (beacon[i].gameObject.activeSelf == on) beacon[i].gameObject.SetActive(!on); if (gate.gameObject.activeSelf != on) gate.gameObject.SetActive(on); bool more = on && rush.next + 1 < rush.gates.Count; if (gateNext.gameObject.activeSelf != more) gateNext.gameObject.SetActive(more); if (on) { var g = rush.gates[rush.next]; gate.position = new Vector3(g.X, 0, g.Y); if (more) { g = rush.gates[rush.next + 1]; gateNext.position = new Vector3(g.X, 0, g.Y); } }
        }
        /// <summary>Begins a run where the car is.</summary>
        public void Run(float heading) { rush.Begin(V(me.transform.position), heading); if (!rush.on) { startRest = 2; return; } hud.Say("GO!", rush.gates.Count + " gates, " + Mathf.RoundToInt(rush.left) + " seconds", 1.8f, false, Ui.Accent); sounds.Play("go_0", .8f); }
    }
}
