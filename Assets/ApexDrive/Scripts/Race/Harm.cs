using UnityEngine;

namespace ApexDrive
{
    /// <summary>The condition of the own car in the open world: what the physics did to it comes here, goes into Core/Harm.cs, and from there to the dents, the smoke, the pedals and the save.</summary>
    public sealed partial class Game
    {
        readonly Harm harm = new Harm(); readonly Dents dents = new Dents(); readonly Dents.Marks[] dented = new Dents.Marks[32]; F1Car harmed; int harmBlows, harmRepairs, harmWord; float harmRest, harmLast; Felled felled;
        /// <summary>For tests and pictures: the dents of the own car.</summary>
        public Dents Dented => dents;

        // A car that is not his own, one that he tries out or one of an employer, comes whole and is not remembered.
        bool HarmKept => pick < 0 && save.health != null && Car < save.health.Length;

        partial void HarmArrive() { Harm.Now = harm; harmed = null; HarmFit(); felled?.Close(); felled = new Felled(land, land.ground.posts); }
        partial void HarmLeave() { HarmNote(); Harm.Now = null; harmed = null; dents.Free(); effects.tired = 0; felled?.Close(); felled = null; }

        // The car has become another one (or the same one was made anew, with another paint): its own condition and its own dents.
        void HarmFit()
        {
            if (harmed == me || !me || me.Sim == null) return; harmed = me; var spec = me.Sim.spec; bool kept = HarmKept; harm.Take(kept ? save.health[Car] : 1, Cars.Of(Car).price, spec.weight, spec.rough); harmBlows = harmRepairs = 0; harmRest = .5f; harmLast = 0; harmWord = Stage_(harm.whole); me.knock = me.Sim.landed = me.Sim.felled = 0;
            int k = Car % dented.Length; if (dented[k] == null || !kept) dented[k] = new Dents.Marks(); if (harm.whole > .985f) dented[k].count = 0; dents.On(me, dented[k]); dents.Old(harm.whole, k);
        }
        static int Stage_(float whole) => whole <= .02f ? 3 : whole < Harm.Smokes ? 2 : whole < Harm.Felt ? 1 : 0;

        void HarmNote() { if (harmed && harmed == me && HarmKept) save.health[Car] = harm.whole; }

        // Every step of the physics, before the cars move: what happened in the step before.
        partial void HarmPhysics(float dt)
        {
            if (!me || me != harmed) return; var sim = me.Sim; harmRest -= dt; if (moving || walks) { me.knock = sim.landed = sim.felled = 0; return; }
            if (me.knock > 0)
            {
                // One crash is many steps and often two touches: only a blow that is clearly harder than the last one counts again at once.
                if (me.knock > Harm.Free && (harmRest <= 0 || me.knock > harmLast * 1.25f)) { HarmBlow(me.knockAt, me.knockWay, me.knock); harmRest = .3f; harmLast = me.knock; } me.knock = 0;
            }
            if (sim.landed > 0) { if (sim.landed > 5 && harmRest <= 0 && harm.Land(sim.landed) > 0) harmRest = .3f; sim.landed = 0; }
            if (sim.felled > 0) { float v = sim.felled; sim.felled = 0; HarmFell(v); }
        }

        void HarmBlow(Vector3 at, Vector3 way, float power)
        {
            // Where: half by the place on the body, half by the way of the push, so that the corner of a bumper belongs to the front when the blow came from ahead.
            var t = me.transform; var spec = me.Sim.spec; var place = t.InverseTransformPoint(at); var from = t.InverseTransformDirection(-way); var mix = new System.Numerics.Vector3(.5f * place.x / spec.halfWidth + from.x, 0, .5f * place.z / spec.halfLength + from.z); if (harm.Blow(mix, power) > 0) dents.Blow(at, way, power);
        }

        // A lamp or a sign went down.
        void HarmFell(float speed)
        {
            harm.Post(speed); var t = me.transform; var spec = me.Sim.spec; var nose = t.TransformPoint(new Vector3(0, .5f, Mathf.Sign(me.Sim.forward) * spec.halfLength)); dents.Blow(nose, -t.forward * Mathf.Sign(me.Sim.forward), Mathf.Min(6.5f, 3.2f + speed * .1f)); me.hit = Mathf.Max(me.hit, 2.2f); me.hitAt = nose; sounds.Play("lamp_0", .6f + .4f * Mathf.Clamp01(speed / 30), .9f + Random.value * .2f);
        }

        partial void HarmStep(float dt)
        {
            HarmFit(); felled?.Step(me ? me.transform.position : Vector3.zero, cam.transform.position, dt); if (!harmed) return; if (harm.blows != harmBlows || harm.repairs != harmRepairs)
            {
                if (harm.repairs != harmRepairs) { if (harm.whole > .985f) dents.Away(); else dents.Flatter(.6f); } harmBlows = harm.blows; harmRepairs = harm.repairs; HarmNote(); int now = Stage_(harm.whole); if (now > harmWord && !walks) hud.Toast(now == 1 ? "CAR DAMAGED" : now == 2 ? "ENGINE SMOKES: REPAIR IT" : "HARDLY DRIVES: REPAIR IT", now == 1 ? Ui.Accent : Ui.Red, false); harmWord = now;
            }
            dents.Step(); effects.tired = harm.Smoke;
        }

        partial void HarmHands(ref Controls c) { if (me == harmed && me) harm.Hands(ref c.throttle, ref c.steer, ref c.boost, me.Sim.forward); }
    }
}
