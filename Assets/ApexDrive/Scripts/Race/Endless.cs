using System.Collections;
using UnityEngine;

namespace ApexDrive
{
    using N = System.Numerics;

    /// <summary>
    /// A ride on the endless road: a highway that never stops, with everyday traffic. Points for the metres, for overtaking and for passing
    /// closely; three crashes end it. The road is laid by EndlessRoad and shown by EndlessWorld, the others are driven by Traffic, and the
    /// rules stand in EndlessScore. Here they come together with the car of the person.
    /// </summary>
    public sealed partial class Game
    {
        /// <summary>The endless road is on the screen, and not a circuit.</summary>
        public bool OnRoad { get; private set; }
        public EndlessWorld highway { get; private set; } public Traffic traffic { get; private set; } public EndlessScore ride { get; private set; }
        public static int rideSeed;                                                   // for tests: always the same road; 0: a new one for each ride
        TrafficView others; double along; float alongS, crashAt, hornFor; bool banked = true, triedRoad, hornWas; int leg, turnSky; Renderer[] seenParts; bool faint;
        const double From = EndlessRoad.First * EndlessRoad.Step; const int Borrowed = 1;   // Borrowed: the circuit whose plants grow here too

        /// <summary>The record of this kind of road before this ride, metres; whether it is broken; what the ride has earned.</summary>
        public float FarBefore { get; private set; } public bool Farther { get; private set; } public int Earned { get; private set; }
        /// <summary>The sea lies beside the road just now.</summary>
        public bool Shore => OnRoad && highway.road.LegAt(Row).country == Country.Coast;
        int Row => (int)(along / EndlessRoad.Step);
        static readonly int[] Turns = { 0, 1, 3, 2, 0, 4 };                            // the skies one after the other: day, sunset, night, sunrise, day, rain
        static readonly string[] Lands = { "COAST ROAD", "OPEN FIELDS", "FOREST HILLS", "DESERT", "CITY HIGHWAY" };

        // --- Start ------------------------------------------------------------------------------------------------
        // The picture is dark. Lays the first two kilometres, and shows everything once so that nothing jolts later.
        IEnumerator StartRide()
        {
            Pause(false); Bank(); Solid(); LeaveOpen(); stage = Stage.Lights; Brought(); black.raycastTarget = true; bringing = Ui.Label(coverCanvas.transform, "ENDLESS ROAD", 64, Ui.Text, new Vector2(.5f, .5f), 0, 20, 900, 90, TextAnchor.MiddleCenter, Ui.Face.Title).rectTransform; yield return null;
            if (!highway) { var world = views[0].transform.parent; highway = EndlessWorld.Make(assets, world, views[0].sky, views[0].farLand, light_); others = TrafficView.Make(assets, world); }
            int seed = rideSeed != 0 ? rideSeed : System.Environment.TickCount & 0xfffff; traffic = null; others.Close(); highway.Begin(seed, save.rideFrom > 0 ? (Country?)(save.rideFrom - 1) : null, save.oneWay, EndlessRoad.First); while (!highway.Fill()) yield return null;
            ClearRivals(); ghost.Stop(); view.gameObject.SetActive(false); OnRoad = true; circuit = highway.road.ring; light_.Show(Borrowed, highway.Own); quality.road = highway; quality.Reach();
            traffic = new Traffic(highway.road, seed, save.oneWay, save.dense); along = From; traffic.Begin(along); ride = new EndlessScore(); missions = new EndlessMissions(seed, save.oneWay); missionAt = 0; missions.Done += m => { ride.Bonus(m.prize); me.Sim.Fill(.25f); hud.ride.Won(m.prize); sounds.Play("combo_0", .8f, 1.12f); }; ride.Mended += () => { hud.Toast("LIFE BACK", Ui.Green, false); sounds.Play("combo_0", .7f); }; banked = false; Farther = false; Earned = 0; FarBefore = save.far[save.oneWay ? 1 : 0]; others.Show(traffic, circuit);
            mode = Mode.Endless; laps = 0; told = save.hand; fit = 1; lights = light_.startLights = 0; light_.yellow = false; hasBest = false; delta = 0; drs = false; lost = wrong = crashAt = hornFor = 0; hornWas = false; MakeMine(); seenParts = me.GetComponentsInChildren<Renderer>(true); faint = false; order.Clear(); order.Add(me); me.place = 1; me.go = true; PlaceAt(Traffic.Lane * .5f, 24); me.StartRace(); leg = highway.road.LegAt(Row).number; turnSky = 0; SkyOver(save.rideSky < 5 ? save.rideSky : Turns[0]);
            input.drift = false; rig.show = false; rig.view = (View)Mathf.Clamp(save.view, 0, 4); rig.turning = false; rig.sway = 0; rig.Fresh(); effects.Clear(); effects.line = false; effects.racing = true; sounds.racing = true; input.Free(); input.Level(); brakeHint = 0; menuCanvas.gameObject.SetActive(false); hudCanvas.gameObject.SetActive(true); hud.Fresh(); rewards.Fresh(); EndOpening(); ViewSet();
            if (!triedRoad)
            {
                triedRoad = true; rig.enabled = false; for (int i = 0; i < 6; i++) { float s = circuit.Wrap((float)From + i * 220); var p = circuit.Point(s, 0); var h = circuit.Heading(s); cam.fieldOfView = 60; cam.transform.SetPositionAndRotation(new Vector3(p.X, circuit.Height(s, 0) + 2.3f, p.Z), Quaternion.LookRotation(new Vector3(h.X, -.05f, h.Z))); highway.Try(i < 2, cam.transform); others.Try(i < 2, cam.transform); yield return null; }
                highway.Try(false, null); others.Try(false, null); rig.enabled = true; rig.Fresh();
            }
            // While the picture was dark the car has already rolled: back to the place where the ride begins.
            PlaceAt(Traffic.Lane * .5f, 24); along = From; traffic.Begin(along); others.Show(traffic, circuit); rig.Fresh(); yield return null; Brought(); quality.measure = true; quality.Fresh(); AudioDuck(1); driven = 0; stage = Stage.Racing; fadeTo = 0;
            hud.Say(save.rides == 0 ? "PASS THEM CLOSELY" : Lands[(int)highway.road.LegAt(Row).country], save.rides == 0 ? "Close passes give the most points. Three crashes end the ride" : FarBefore > 0 ? "RECORD  " + Km(FarBefore) : "Three crashes end the ride", save.rides == 0 ? 2.6f : 1.5f);
        }

        /// <summary>Metres as the person reads them: "12.4 KM" or miles.</summary>
        public string Km(float metres, bool unit = true) { float v = metres / (save.km ? 1000 : 1609.34f); return v.ToString(v < 100 ? "0.0" : "0", System.Globalization.CultureInfo.InvariantCulture) + (unit ? save.km ? " KM" : " MI" : ""); }

        void PlaceAt(float x, float speed) { float s = circuit.Wrap((float)(along % circuit.Length)); me.Place(s, x, speed); alongS = s; }

        void SkyOver(int i) { light_.Set(Weather.Order[Mathf.Clamp(i, 0, 4)]); float wet = light_.Look.wet > .5f ? 1 : light_.Look.wet * .4f; me.Sim.wet = wet; }

        /// <summary>Back to the circuits: the road goes, and the next Show brings a circuit.</summary>
        void LeaveRoad()
        {
            if (!OnRoad && !(highway && highway.gameObject.activeSelf)) return; Bank(); Solid(); OnRoad = false; traffic = null; others.Close(); highway.Close(); quality.road = null; input.horn = false; Track = -1; Sky(save.weather);
        }

        // --- While driving ------------------------------------------------------------------------------------------
        static N.Vector3 N3(Vector3 v) => new N.Vector3(v.x, v.y, v.z);

        // A hundred times a second: where the car is on the road, the traffic, and who touches whom.
        void RoadStep(float dt)
        {
            if (traffic == null || !me || stage != Stage.Racing && stage != Stage.Over) return; var b = me.Body; var place = b.position; float s = alongS; circuit.Locate(N3(place), ref s, out float x); float step = circuit.Ahead(alongS, s); if (Mathf.Abs(step) < 60) along += step; alongS = s;
            var v = me.Velocity; var spin = b.angularVelocity; var ahead = b.rotation * Vector3.forward; ahead.y = 0; ahead = ahead.sqrMagnitude > .01f ? ahead.normalized : F1Car.V(circuit.Heading(s)); float speed = Vector3.Dot(v, F1Car.V(circuit.Heading(s))); var spec = me.Sim.spec;
            var mine = new Bumper { place = N3(place), speed = N3(v), ahead = N3(ahead), spin = spin.y, mass = b.mass, inertia = spec.inertiaYaw, wide = spec.halfWidth, half = spec.halfLength }; var was = mine;
            traffic.ghost = ride.safe > 0 || stage == Stage.Over; others.Before(); traffic.Step(ref mine, along, x, speed, dt); others.After();
            if (mine.speed != was.speed) me.Velocity = F1Car.V(mine.speed); if (mine.spin != was.spin) { spin.y = mine.spin; b.angularVelocity = spin; } if (mine.place != was.place) b.position = F1Car.V(mine.place);
            if (stage != Stage.Racing) return; foreach (var h in traffic.news) Happen(h); ride.Drive(along - From, speed, !save.oneWay && x < -.3f, dt);
        }

        void Happen(in Happened h)
        {
            int had = ride.lives, won = ride.Count(h); missions.Count(h); float side = h.side * .75f; bool big = h.who.ride.heavy;
            switch (h.what)
            {
                case Feat.Near:
                    me.Sim.Fill(h.oncoming ? .16f : .1f); sounds.Play("pass_" + Random.Range(0, 3), .75f, big ? .8f : 1.05f, side); sounds.Play("near_0", .45f, 1 + .05f * Mathf.Min(ride.chain, 8)); if (h.oncoming && Random.value < .7f) sounds.Play(big ? "horn_truck_0" : "horn_car_0", .22f, Random.Range(.94f, 1.06f), side);
                    hud.Toast((h.gap < .4f ? "TOO CLOSE " : h.oncoming ? "ONCOMING " : "NEAR MISS ") + "+" + won, h.gap < .4f ? new Color(1, .6f, .25f) : h.oncoming ? new Color(.45f, .8f, 1) : Ui.Green); break;
                case Feat.Overtake: sounds.Play("pass_" + Random.Range(0, 3), h.oncoming ? .5f : .32f, big ? .75f : 1, side); if (!h.oncoming) me.Sim.Fill(.02f); break;
                case Feat.Knock: Hurt(h, h.power * .9f); break;
                default:
                    Hurt(h, Mathf.Max(9, h.power)); input.BoostOff(); if (ride.lives >= had) break; crashAt = 1.15f; if (ride.Over) { StartCoroutine(RideOver()); break; }
                    hud.Say("CRASH", ride.lives == 1 ? "LAST LIFE" : ride.lives + " LIVES LEFT", 1.8f, false, Ui.Red); if (h.oncoming) sounds.Play(big ? "horn_truck_0" : "horn_car_0", .28f, 1, side); break;
            }
        }
        void Hurt(in Happened h, float power) { if (power > me.hit) { me.hit = power; me.hitAt = F1Car.V(h.at); me.hitSide = h.side >= 0 ? 1 : -1; } }

        /// <summary>The small tasks of this ride.</summary>
        public EndlessMissions missions { get; private set; } double missionAt;

        // In every picture.
        void Riding(float dt)
        {
            missions.Step(dt, (float)(ride.metres - missionAt), me.Sim.forward, rewards.cleanDrift, rewards.spoiled, ride.chain); missionAt = ride.metres;
            highway.Follow(Row); if (crashAt > 0 && (crashAt -= dt) <= 0) { float along_ = Vector3.Dot(me.transform.forward, F1Car.V(circuit.Heading(me.Sim.s))); if (me.KmH < 55 || along_ < .75f) PutBack(); } Lost(dt);
            // The horn: whoever is right before the car makes room if he can.
            if (input.horn) { if (!hornWas || hornFor > .5f) { hornFor = 0; var m = traffic.Honk(); if (m != null && m.ride.id == "auto") sounds.Play("horn_auto_0", .16f, Random.Range(.95f, 1.08f), .3f); } hornFor += dt; } hornWas = input.horn;
            // In the middle of a tunnel another country begins, and if the person wants it so another sky.
            var l = highway.road.LegAt(Row); if (l.number != leg) { leg = l.number; if (save.rideSky >= 5) { turnSky++; SkyOver(Turns[turnSky % Turns.Length]); fade = Mathf.Max(fade, .7f); } hud.Toast(Lands[(int)l.country], Ui.Text, false); }
            if (!Farther && FarBefore > 0 && ride.metres > FarBefore) { Farther = true; hud.Say("NEW RECORD", Km((float)ride.metres), 2.4f, false, Ui.Violet); sounds.Play("win_0", .6f); }
            // Who has just crashed cannot be touched for a moment, and one sees it.
            bool pale = ride.safe > 0 && Mathf.Repeat(ride.safe * 5, 1) > .62f; if (pale != faint) { faint = pale; foreach (var r in seenParts) if (r) r.forceRenderingOff = pale; }
        }
        void Solid() { faint = false; if (seenParts != null) foreach (var r in seenParts) if (r) r.forceRenderingOff = false; }

        // Less air behind a bus.
        float RoadAir() { float best = 0; foreach (var m in traffic.all) { if (!m.on || m.way < 0) continue; float gap = (float)(m.at - along) - m.ride.half; if (gap > 2 && gap < 40 && Mathf.Abs(m.x - me.Sim.x) < 1.6f) best = Mathf.Max(best, (1 - gap / 40) * (m.ride.heavy ? 1 : .8f)); } return best; }

        // Back on the road after a crash: into the lane with the most room, rolling, and safe for a moment.
        void BackOnRoad()
        {
            lost = wrong = crashAt = 0; fade = 1; fadeTo = 0; traffic.Clear(); float best = -1, x = 0; for (int i = save.oneWay ? 0 : 2; i < 4; i++) { float at = (i - 1.5f) * Traffic.Lane, room = 400; foreach (var m in traffic.all) { if (!m.on || Mathf.Abs(m.x - at) > 2.4f) continue; float d = (float)(m.at - along); if (d > -35 && d < 0) room = Mathf.Min(room, -d); else if (d >= 0) room = Mathf.Min(room, d); } if (room > best) { best = room; x = at; } }
            PlaceAt(x, 21); ride.safe = Mathf.Max(ride.safe, 3.2f); rig.Fresh();
        }

        // --- End ------------------------------------------------------------------------------------------------------
        /// <summary>The person has had enough: the ride counts as it is.</summary>
        public void EndRide() { if (!OnRoad || stage != Stage.Racing) { ToMenu(); return; } Pause(false); StartCoroutine(RideOver()); }

        IEnumerator RideOver()
        {
            stage = Stage.Over; Bank(); Solid(); hud.Say(Farther ? "NEW RECORD" : "RIDE OVER", Km((float)ride.metres), 3, false, Farther ? Ui.Accent : Ui.Text); sounds.Play(Farther ? "win_0" : "over_0", .9f); input.Free(); me.controls = new Controls { brake = 1 }; me.go = false; Look(me)?.Inside(false); Look(me)?.Close(true); rig.Finish();
            Time.timeScale = .4f; yield return new WaitForSecondsRealtime(1.1f); if (!paused) Time.timeScale = 1; yield return new WaitForSeconds(1.7f);
            hudCanvas.gameObject.SetActive(false); rig.show = true; rig.turning = false; rig.sway = 14; rig.turn = 200; rig.high = 14; rig.away = 9; rig.showFov = 42; rig.side = 0; rig.look = new Vector3(0, .5f, 0); effects.racing = false; menuCanvas.gameObject.SetActive(true); menus.Ride(); AudioDuck(.5f);
        }

        /// <summary>The phone may close the game while it is in the background: the record is kept at once.</summary>
        void KeepFar() { if (OnRoad && !banked && ride != null && ride.metres > 150) { int i = save.oneWay ? 1 : 0; save.far[i] = Mathf.Max(save.far[i], (float)ride.metres); save.points[i] = Mathf.Max(save.points[i], ride.points); } }

        // What was driven counts, however the ride ends. Once for each ride.
        void Bank()
        {
            if (banked || ride == null) return; banked = true; int i = save.oneWay ? 1 : 0; if (ride.metres < 150) return; float far = (float)ride.metres; Farther = FarBefore > 0 ? far > FarBefore : far > 1000; save.far[i] = Mathf.Max(save.far[i], far); save.points[i] = Mathf.Max(save.points[i], ride.points); Earned = ride.Credits; save.credits += Earned; save.rides++; save.Keep();
        }
    }
}
