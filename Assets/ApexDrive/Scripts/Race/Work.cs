using System.Collections;
using UnityEngine;

namespace ApexDrive
{
    /// <summary>
    /// The vehicle of the work. A job says by Life.vehicle what it is done with; here the person gets it in the yard, behind a dark picture, and his own car back beside him when the work is over.
    /// The save never knows of it: save.car stays what it was, and whoever closes the app in the middle of a shift sits in his own car the next time.
    /// </summary>
    public sealed partial class Game
    {
        // Number in Cars.cs of the vehicle that the company has lent him, -1: none. show: what his own car showed before, tank: how full it was.
        int workCar = -1; bool changing, called; CarShow ownShow; float tank; string board; float shownAgo;
        /// <summary>How far he may walk from the vehicle of the company before it is fetched, metres.</summary>
        const float FarOff = 320, CallHim = 150;

        /// <summary>Blue and red light and the siren of the vehicle of the work: whoever makes the job or the button sets it. It goes out by itself with the work.</summary>
        public bool siren;
        /// <summary>He sits in a vehicle that has a siren: then there can be a button for it.</summary>
        public bool HasSiren => OnOpen && workCar > 0 && !walks && Cars.Of(workCar).siren;
        /// <summary>He has a vehicle of the company now.</summary>
        public bool AtWork => OnOpen && workCar > 0;

        partial void WorkArrive() { changing = called = siren = false; }
        partial void WorkTravel(ref string no) { if (changing) no = "ONE MOMENT"; }
        partial void WorkLeave()
        {
            bool had = workCar > 0; workCar = -1; changing = siren = false; if (!had) return;
            // Out of this world he goes in his own car, and the others hear of it.
            if (life != null) life.save.fuel = tank; var p = me.transform.position; float way = Turned; MakeMine(); me.PlaceOpen(p, way); me.go = true; order.Clear(); order.Add(me); me.place = 1; if (online) online.Tell();
        }

        // A heavy diesel has no boost: its store stays empty.
        partial void WorkPhysics(float dt) { if (workCar > 0 && me.Sim != null && Cars.Of(workCar).large > .5f) me.Sim.charge = 0; }

        partial void WorkStep(float dt)
        {
            int want = Wanted; if (stage == Stage.Racing && !changing && want != workCar)
            {
                // Carried to another place: in the dark of that, without a second one. Else it gets dark for it, and for a new vehicle only in the yard.
                if (moving) { if (fade >= 1 && want < 0) Hand(want); } else if (want < 0 || MayTake()) StartCoroutine(Handover());
            }
            if (workCar < 0) { siren = false; if (me.show.Siren || me.show.Free) me.show.Siren = me.show.Free = false; return; }
            // The company pays for the fuel, so his own tank stays as it was.
            life.save.fuel = tank; siren &= Cars.Of(workCar).siren; me.show.Siren = siren; me.show.Free = life.job == Job.Taxi && life.mood < 0 && !walks;
            if ((shownAgo += dt) > .3f) { shownAgo = 0; if (me.Look is WorkLook look) look.Board("1", life.hasGoal && life.job == Job.Bus ? life.title : "NOT IN SERVICE"); }
            if (!walks || changing) { called = false; return; } float far = (me.transform.position - Here).magnitude; if (far > CallHim && !called) { called = true; hud.Toast("GO BACK TO THE " + Cars.Of(workCar).name, Ui.Accent, false); } else if (far < CallHim * .7f) called = false; if (far > FarOff) Enough();
        }

        // What the job asks for: a number of Cars.cs, -1 for his own car.
        int Wanted { get { if (life == null || string.IsNullOrEmpty(life.vehicle)) return -1; int c = Cars.Find(life.vehicle); return Cars.Work(c) && assets.Work(life.vehicle) != null ? c : -1; } }
        // In the yard and standing, or the job has already begun there.
        bool MayTake() { if (Pace > 2.5f) return false; if (life.step > 0) return true; var y = life.Yard(life.job); var p = Here; return Mathf.Abs(p.x - y.x) < y.a + 3 && Mathf.Abs(p.z - y.z) < y.b + 3; }
        float Pace => walks ? walker.Pace : me.Sim.speed;

        IEnumerator Handover()
        {
            changing = true; while (fade < 1) { fadeTo = 1; yield return null; } int want = Wanted; if (OnOpen && life != null && want != workCar) Hand(want); yield return null; fadeTo = 0; changing = false;
        }

        // The change itself, in the dark.
        void Hand(int to)
        {
            bool begins = to > 0, had = workCar > 0; var p = me.transform.position; float way = Turned, v = begins || walks ? 0 : Mathf.Clamp(me.Sim.forward, 0, 50); bool lies = me.transform.up.y < .4f; if (!had) { ownShow = me.show; tank = life.save.fuel; } else life.save.fuel = tank; int lamps_ = me.show.Lights;
            workCar = begins ? to : -1; pick = -1; siren = false; MakeMine(); me.show = had && !begins ? ownShow : default; me.show.Lights = lamps_; me.show.Doors = me.show.Bonnet = me.show.Tail = me.show.Horn = me.show.Siren = me.show.Free = false; me.show.EngineOff = walks; me.go = true; order.Clear(); order.Add(me); me.place = 1;
            if (begins) { YardPlace(ref p, ref way); p = Spot(p, ref way); }
            else if (walks) { way = walker.way; p = Here + Quaternion.Euler(0, way * Mathf.Rad2Deg, 0) * new Vector3(2.6f, 0, 1); p = Spot(p, ref way); }
            else if (lies || map.Around(p.x, p.z, 1.4f, beside) > 0) p = Spot(p, ref way);
            me.PlaceOpen(p, way, v); me.StartRace(); me.Sim.helpers = Mine; rig.Fresh(); ViewSet(); roam.Moved(); input.BoostOff(); hud.CarChanged(); openOnline?.Changed(); openOnline?.Jumped(); called = false; shownAgo = 1; lost = wrong = drowned = flippedFor = 0; sounds.Play(begins ? "door_0" : "swap_0", .7f);
            if (walks) { Aside(); if (begins) hud.Toast("GET INTO THE " + Cars.Of(to).name, Ui.Text, false); }
        }

        // Where the vehicle waits in the yard of this job; nothing changes when he is somewhere else.
        void YardPlace(ref Vector3 p, ref float way)
        {
            var here = Here; var place = map.Places.Of(Life.YardOf[(int)life.job]); Vector3 at; float to; if (place != null) { at = F1Car.V(place.spot); to = place.spotWay; } else { var y = life.Yard(life.job); if (y.name == null) return; at = new Vector3(y.x, y.y, y.z); to = way; } if ((at - here).sqrMagnitude > 90 * 90) return; p = at; way = to;
        }

        /// <summary>How far somebody stands from the body of the own vehicle, metres: beside a bus one may be seven metres from its middle and still at its door.</summary>
        float Beside(Vector3 p) { var q = me.transform.InverseTransformPoint(p); var s = me.Sim.spec; float x = Mathf.Max(0, Mathf.Abs(q.x) - s.halfWidth), z = Mathf.Max(0, Mathf.Abs(q.z) - s.halfLength); return Mathf.Abs(q.y) > 3 ? 99 : Mathf.Sqrt(x * x + z * z); }
        // The vehicle has come to stand where he stood: he steps aside.
        void Aside()
        {
            if (Beside(Here) > .5f) return; var s = me.Sim.spec; for (int i = 0; i < 4; i++)
            {
                var off = i < 2 ? new Vector3((s.halfWidth + .7f) * (i == 0 ? -1 : 1), 0, 0) : new Vector3(0, 0, (s.halfLength + .8f) * (i == 2 ? 1 : -1)); var p = me.transform.TransformPoint(off); p.y = map.Height(p.x, p.z, me.transform.position.y + 1); if (i < 3 && map.Around(p.x, p.z, .4f, beside) > 0 && Wall(p)) continue; walker.Put(Num(p), walker.way); return;
            }
        }

        // He takes his own car from the list, or has left the vehicle behind: that is the end of this work.
        void QuitWork() { if (workCar < 0) return; life.save.fuel = tank; workCar = -1; siren = false; life.Stop(false); hud.Toast("WORK IS OVER", Ui.Text, false); }
        void Enough() { life.Stop(false); hud.Toast("THE COMPANY TOOK IT BACK", Ui.Text, false); }
    }
}
