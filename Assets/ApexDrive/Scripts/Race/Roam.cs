using System;
using UnityEngine;

namespace ApexDrive
{
    /// <summary>What there is to do in the open world besides driving: speed traps, jumps over the ramps and places to drift. Each keeps the best of the person and pays coins for beating it.</summary>
    public sealed class Roam
    {
        /// <summary>The name of the place where the car is; the drift zone that it is in, -1 for none, and what has been collected there; metres in the air so far, 0 on the ground.</summary>
        public string Where { get; private set; } = ""; public int Slide { get; private set; } = -1; public float Slid { get; private set; } public float Jump { get; private set; }
        /// <summary>The sign of a trap or a jump that shows now: big number, small words, how long it stays.</summary>
        public string Sign { get; private set; } public string Under { get; private set; } public float Shows { get; private set; } public bool Best { get; private set; } public int earned, trapsHit, jumps;
        Vector3 was, off; bool began, flew; float air, look, away, high; int ramp = -1; float rampAt = -99; readonly float[] trapAt = new float[16];

        public void Fresh() { began = flew = false; air = look = away = Jump = Shows = Slid = 0; Slide = ramp = -1; rampAt = -99; earned = trapsHit = jumps = 0; for (int i = 0; i < trapAt.Length; i++) trapAt[i] = -99; }
        /// <summary>The car stands somewhere else now, nothing was driven or jumped.</summary>
        public void Moved() { began = flew = false; air = Jump = 0; ramp = -1; }

        static float[] Room(ref float[] a, int n) { if (a == null || a.Length < n) Array.Resize(ref a, n); return a; }
        void Pay(Game g, int coins) { if (coins <= 0) return; earned += coins; g.save.credits += coins; }
        void Show(string big, string small, bool best, float seconds = 1.5f) { Sign = big; Under = small; Best = best; Shows = seconds; }

        public void Step(Game g, float dt)
        {
            var map = g.map; var me = g.me; var sim = me.Sim; var p = me.transform.position; var save = g.save; float now = Time.time; Shows = Mathf.Max(0, Shows - dt); if (!began) { began = true; was = p; }
            // Speed traps: the plane between their posts.
            for (int i = 0; i < map.traps.Count; i++)
            {
                var t = map.traps[i]; float hx = Mathf.Sin(t.way), hz = Mathf.Cos(t.way), a = (was.x - t.x) * hx + (was.z - t.z) * hz, b = (p.x - t.x) * hx + (p.z - t.z) * hz; if (a * b > 0 || a == b || Mathf.Abs(b) > 12) continue; float side = (p.x - t.x) * hz - (p.z - t.z) * hx; if (Mathf.Abs(side) > t.wide * .5f + .8f || now - trapAt[i] < 1.5f) continue;
                trapAt[i] = now; trapsHit++; float kmh = sim.speed * 3.6f; var best = Room(ref save.openFast, map.traps.Count); bool more = kmh > best[i] + 1; if (kmh < 50) continue; float unit = save.km ? 1 : .62137f; string word = save.km ? " KM/H" : " MPH";
                if (more) { Pay(g, Mathf.RoundToInt(Mathf.Min(400, (kmh - best[i]) * 2))); best[i] = kmh; save.Keep(); } Show(Mathf.RoundToInt(kmh * unit) + word, more ? t.name + "  NEW BEST" : t.name + "  BEST " + Mathf.RoundToInt(best[i] * unit), more, 1.8f); g.sounds.Play("trap_0", .8f); g.Flash(); if (more) g.sounds.Play("win_0", .35f);
            }
            // Jumps: from where the wheels leave the ground to where they come down again.
            if (map.OnRamp(p.x, p.z, -100, out int on) > 0 && on >= 0) { ramp = on; rampAt = now; }
            if (sim.airborne) { if (!flew) { flew = true; off = p; air = 0; high = p.y; } air += dt; high = Mathf.Max(high, p.y); var d = p - off; d.y = 0; Jump = air > .3f ? d.magnitude : 0; }
            else if (flew)
            {
                flew = false; var d = p - off; d.y = 0; float far = d.magnitude; Jump = 0; if (air > .35f && far > 7)
                {
                    bool ours = ramp >= 0 && now - rampAt - air < .6f, more = false; jumps++; sim.Fill(Mathf.Min(.35f, far * .006f)); if (ours) { var best = Room(ref save.openFar, map.ramps.Count); more = far > best[ramp] + .5f; if (more) { Pay(g, Mathf.RoundToInt(Mathf.Min(300, (far - best[ramp]) * 4 + 20))); best[ramp] = far; save.Keep(); } }
                    if (ours || far > 14) { string metres = (save.km ? far : far * 3.28084f).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + (save.km ? " M" : " FT"); Show(metres, more ? "JUMP  NEW BEST" : ours ? "JUMP  BEST " + (save.km ? save.openFar[ramp] : save.openFar[ramp] * 3.28084f).ToString("0") : "BIG AIR", more); g.sounds.Play(more ? "win_0" : "combo_0", .45f); }
                }
                air = 0; ramp = -1;
            }
            // Places to drift: what is won in one stay counts.
            int zone = -1; for (int i = 0; i < map.drifts.Count; i++) if (InDrift(map, map.drifts[i], p, sim)) zone = i; if (zone >= 0) { if (Slide != zone && away <= 0) { Slide = zone; Slid = 0; } away = 1.5f; } else if (Slide >= 0 && (away -= dt) <= 0 && g.rewards.score < 40) { Leave(g); Slide = -1; }
            look -= dt; if (look <= 0) { look = .4f; Where = Name(map, p); } was = p;
        }

        /// <summary>Where is this?</summary>
        public void Look(OpenMap map, Vector3 p) { Where = Name(map, p); look = .4f; }

        /// <summary>A slide has ended well: it counts where drifting counts, and pays a little everywhere.</summary>
        public void Drifted(Game g, int points) { if (Slide >= 0) Slid += points; Pay(g, points / (Slide >= 0 ? 25 : 60)); }
        void Leave(Game g)
        {
            if (Slid < 100) return; var best = Room(ref g.save.openSlide, g.map.drifts.Count); bool more = Slid > best[Slide]; if (more) { Pay(g, Mathf.RoundToInt(Mathf.Min(500, (Slid - best[Slide]) * .05f))); best[Slide] = Slid; g.save.Keep(); } Show(Mathf.RoundToInt(Slid).ToString("N0", System.Globalization.CultureInfo.InvariantCulture), g.map.drifts[Slide].name + (more ? "  NEW BEST" : "  BEST " + Mathf.RoundToInt(best[Slide]).ToString("N0", System.Globalization.CultureInfo.InvariantCulture)), more, 2); g.sounds.Play(more ? "win_0" : "combo_0", .5f); Slid = 0;
        }
        static bool InDrift(OpenMap map, OpenMap.Drift d, Vector3 p, CarSim sim)
        {
            if (d.road < 0) return Mathf.Abs(p.x - d.x) < d.a && Mathf.Abs(p.z - d.z) < d.b; if (!map.Along(p.x, p.z, p.y, out _, out var s, 3)) return false; return s.road == d.road && s.row >= d.from && s.row <= d.to;
        }

        static string Name(OpenMap map, Vector3 p)
        {
            string near = null; float least = 95 * 95; foreach (var z in map.zones) { float d = (z.x - p.x) * (z.x - p.x) + (z.z - p.z) * (z.z - p.z); if (d < least) { least = d; near = z.name; } } if (near != null) return near; foreach (var a in map.pads) if (Mathf.Abs(p.x - a.x) < a.a && Mathf.Abs(p.z - a.z) < a.b) { if (a.name == "runway" || a.name == "apron") return "AIRPORT"; if (a.name == "drift") return "DRIFT PAD"; if (a.name == "plaza") return "MEET PLAZA"; }
            if (map.Inside(p.x, p.z, p.y) > 0) return "NEON TUNNEL"; if (map.Along(p.x, p.z, p.y, out _, out var s, 6)) switch (map.roads[s.road].name) { case "ring": return "HIGHWAY RING"; case "main": return "MAIN STREET"; case "port": return "PORT ROAD"; case "air": return "AIRPORT ROAD"; case "hill": return "HILL PASS"; case "woods": return "FOREST TRAIL"; case "mud": return "MUD TRAIL"; case "ford": return "RIVER TRAIL"; case "top": return "SUMMIT TRAIL"; case "quarry": return "QUARRY ROAD"; case "beach": return "BEACH ROAD"; case "back": return "BACK TRAIL"; }
            switch (map.At(p.x, p.z)) { case OpenMap.Cover.Mud: return "MUD PARK"; case OpenMap.Cover.Sand: return p.x < -600 ? "BEACH" : "QUARRY"; case OpenMap.Cover.Leaves: return "FOREST"; case OpenMap.Cover.Rock: return "ROCKY HILLS"; default: return "OPEN COUNTRY"; }
        }
    }
}
