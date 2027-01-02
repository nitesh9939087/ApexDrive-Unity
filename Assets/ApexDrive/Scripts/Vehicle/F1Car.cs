using System.Collections.Generic;
using UnityEngine;

namespace ApexDrive
{
    using N = System.Numerics;

    /// <summary>A car on the circuit: Unity's Rigidbody moves it, CarSim works out the forces of tyres, springs, engine and air.</summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class F1Car : MonoBehaviour
    {
        public CarSim Sim { get; private set; }
        public Rigidbody Body { get; private set; }
        public Pilot pilot;                         // null: a person drives
        public OtherCar net;                        // the car of somebody else, in an online race or in the open world
        public Controls controls; public CarShow show;    // show: doors, lamps, light under the car
        public bool go = true;                      // false: the brakes hold the car
        public string driver = "You"; public int number, team, model;   // model: which car, see Cars.cs
        public float thud, hit, scrape, rub; public int hitSide; public Vector3 hitAt, rubAt;  // read and cleared by sound, camera and effects; rub: how fast it slides along another car, metres per second, and where
        // The worst blow since Race/Harm.cs asked last, only in the open world: metres per second that this car lost or gained by it, where, and the way that it was pushed.
        public float knock; public Vector3 knockAt, knockWay;
        void Knocked(float power, Vector3 at, Vector3 way) { if (power <= knock) return; knock = power; knockAt = at; knockWay = way; }
        public float KmH => Sim == null ? 0 : Mathf.Abs(Sim.forward) * 3.6f;
        /// <summary>What the speedometer shows: how fast the car moves over the ground, also when it slides across the road.</summary>
        public float Shown => Sim == null ? 0 : Mathf.Max(Mathf.Abs(Sim.forward), Sim.speed) * 3.6f;
        public CarLook Look { get; private set; }

        /// <summary>All cars that are on the circuit.</summary>
        public static readonly List<F1Car> All = new List<F1Car>(); public static readonly List<CarSim> Sims = new List<CarSim>();

        // Race: metres driven since the first crossing of the line.
        public int lap; public float lapTime, lastLap, bestLap, raceTime, progress; public bool finished, rolling; public int place;   // rolling: time attack, the clock starts at the line
        float lastS; int beat; static int count; float wait;

        public static F1Car Make(GameAssets assets, Circuit circuit, CarSpec spec, int team, string driver, bool mine, int skin = 0, int model = 0)
        {
            var o = new GameObject(mine ? "Player" : "Rival " + driver); o.SetActive(false); var c = o.AddComponent<F1Car>(); c.model = assets.racers != null && model <= assets.racers.Length ? model : 0; c.Setup(circuit, spec); c.driver = driver; c.team = team; c.number = count++;
            c.Look = c.model > 0 ? mine ? (CarLook)o.AddComponent<RacerLook>() : o.AddComponent<RacerRival>() : mine ? (CarLook)o.AddComponent<PlayerLook>() : o.AddComponent<RivalLook>(); c.Look.Build(assets, c, mine || c.model > 0 ? skin : team); o.SetActive(true); return c;
        }

        void Setup(Circuit circuit, CarSpec spec)
        {
            Sim = new CarSim(spec, circuit); var b = Body = GetComponent<Rigidbody>(); b.mass = spec.mass; b.centerOfMass = new Vector3(0, spec.massY, spec.massZ); b.inertiaTensor = new Vector3(spec.inertiaPitch, spec.inertiaYaw, spec.inertiaRoll); b.inertiaTensorRotation = Quaternion.identity;
            b.useGravity = true; b.interpolation = RigidbodyInterpolation.Interpolate; b.collisionDetectionMode = CollisionDetectionMode.Discrete; b.maxAngularVelocity = 12; b.sleepThreshold = 0; Drag(b);
            // A closed car: the body over the wheels and the cabin on it.
            if (model > 0 && !Cars.Of(model).open) { var m = Cars.Of(model); Box(new Vector3(0, .47f, 0), new Vector3(m.wide * 1.94f, .62f, m.half * 1.96f)); Box(new Vector3(0, m.high * .5f + .28f, -.1f), new Vector3(1.25f, m.high - .56f, 1.9f)); return; }
            // Three boxes: the slim body, the front with its wing and wheels, the rear.
            Box(new Vector3(0, .5f, .1f), new Vector3(1.5f, .6f, 3.4f)); Box(new Vector3(0, .32f, 1.95f), new Vector3(1.9f, .42f, 1.3f)); Box(new Vector3(0, .5f, -2.05f), new Vector3(1.86f, .7f, 1.1f));
        }
        static void Drag(Rigidbody b)
        {
#if UNITY_6000_0_OR_NEWER
            b.linearDamping = 0; b.angularDamping = .02f;
#else
            b.drag = 0; b.angularDrag = .02f;
#endif
        }
        public Vector3 Velocity
        {
#if UNITY_6000_0_OR_NEWER
            get => Body.linearVelocity; set => Body.linearVelocity = value;
#else
            get => Body.velocity; set => Body.velocity = value;
#endif
        }
        static PhysicsLike slick;
        void Box(Vector3 at, Vector3 size) { var b = gameObject.AddComponent<BoxCollider>(); b.center = at; b.size = size; slick ??= new PhysicsLike(); slick.Put(b); }

        sealed class PhysicsLike
        {
#if UNITY_6000_0_OR_NEWER
            readonly PhysicsMaterial m = new PhysicsMaterial("Slick") { dynamicFriction = 0, staticFriction = 0, bounciness = .2f, frictionCombine = PhysicsMaterialCombine.Minimum };
#else
            readonly PhysicMaterial m = new PhysicMaterial("Slick") { dynamicFriction = 0, staticFriction = 0, bounciness = .2f, frictionCombine = PhysicMaterialCombine.Minimum };
#endif
            public void Put(Collider c) => c.sharedMaterial = m;
        }

        void OnEnable() { All.Add(this); Sims.Add(Sim); }
        void OnDisable() { All.Remove(this); Sims.Remove(Sim); }

        public static Vector3 V(N.Vector3 v) => new Vector3(v.X, v.Y, v.Z);
        static N.Vector3 V(Vector3 v) => new N.Vector3(v.x, v.y, v.z);

        public void Place(float s, float x, float speed = 0)
        {
            Sim.Place(s, x, out var p, out var q, speed); var rot = new Quaternion(q.X, q.Y, q.Z, q.W); transform.SetPositionAndRotation(V(p), rot); Body.position = V(p); Body.rotation = rot; Velocity = rot * Vector3.forward * speed; Body.angularVelocity = Vector3.zero; lastS = Sim.s; hit = scrape = 0; pilot?.Free();
        }

        /// <summary>Puts the car on the ground of the open world. way: radians from north; high: about how high it is there, for bridges.</summary>
        public void PlaceOpen(Vector3 at, float way, float speed = 0)
        {
            Sim.PlaceOpen(at.x, at.z, at.y, way, out var p, out var q, speed); var rot = new Quaternion(q.X, q.Y, q.Z, q.W); transform.SetPositionAndRotation(V(p), rot); Body.position = V(p); Body.rotation = rot; Velocity = rot * Vector3.forward * speed; Body.angularVelocity = Vector3.zero; lastS = Sim.s; hit = scrape = thud = 0;
        }

        public void StartRace() { lap = 0; lapTime = lastLap = bestLap = raceTime = 0; place = 0; finished = false; lastS = Sim.s; progress = Sim.circuit.Ahead(Line, Sim.s); wait = 0; }
        /// <summary>Metres from the beginning of the circuit to the painted start line.</summary>
        public const float Line = 196.5f;

        Vector3 before;
        void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime; if (Sim == null) return; if (net != null) { if (Sim.circuit.open != null) { float heavy = Heavy(Sim.spec.weight); if (Body.mass != heavy) Body.mass = heavy; } net.Step(dt); return; } beat++; before = Velocity;
            // Who is far away from the player gets new forces only every second step.
            bool far = pilot != null && Player && Mathf.Abs(Sim.circuit.Ahead(Player.Sim.s, Sim.s)) > 220 && (beat + number & 1) == 0;
            if (!far)
            {
                if (pilot != null) controls = pilot.Drive(Sim, Sims, dt, go); var c = controls; if (!go) { c.throttle = pilot == null ? c.throttle : 0; c.brake = 1; c.back = false; }
                Sim.Step(c, V(Body.position), Q(Body.rotation), V(Velocity), V(Body.angularVelocity), dt);
                if (Sim.wallHit > hit) { hit = Sim.wallHit; hitSide = Sim.wallSide; hitAt = transform.position + transform.right * (Sim.wallSide * (Sim.spec.halfWidth - .02f)) + Vector3.up * .3f; } if (Sim.wallHit > knock && Sim.circuit.open != null) Knocked(Sim.wallHit, transform.TransformPoint(Body.centerOfMass) + V(Sim.WallArm), V(Sim.WallWay)); scrape = Mathf.Max(scrape * .9f, Sim.wallScrape);
            }
            if (Sim.thud > 0) { thud = Mathf.Max(thud, Sim.thud); Sim.thud = 0; }
            if (!go && Velocity.sqrMagnitude < .3f) { var v = Velocity; Velocity = new Vector3(0, v.y, 0); Body.angularVelocity = Vector3.zero; }
            // What a wall gives is meant for one step only.
            if (far) { Body.AddForce(V(Sim.force - Sim.wallForce)); Body.AddTorque(V(Sim.torque - Sim.wallTorque)); } else { Body.AddForce(V(Sim.force)); Body.AddTorque(V(Sim.torque)); } Laps(dt); Rescue(dt);
        }
        static N.Quaternion Q(Quaternion q) => new N.Quaternion(q.x, q.y, q.z, q.w);

        public static F1Car Player;

        void Laps(float dt)
        {
            float step = Sim.circuit.Ahead(lastS, Sim.s); lastS = Sim.s; if (Mathf.Abs(step) > 60) return; int before = Mathf.FloorToInt(progress / Sim.circuit.Length); progress += step; int now = Mathf.FloorToInt(progress / Sim.circuit.Length);
            if (go && !finished) { raceTime += dt; lapTime += dt; }
            if (now > before && now >= lap) { lap = now + 1; if (now > 0) { lastLap = lapTime; lapTime = 0; if (bestLap <= 0 || lastLap < bestLap) bestLap = lastLap; LapDone?.Invoke(this, lastLap); } else if (rolling) lapTime = 0; }
        }
        public static System.Action<F1Car, float> LapDone;

        // A computer car that got stuck is put back on the line.
        void Rescue(float dt)
        {
            if (pilot == null || !go) return; float turned = Vector3.Dot(transform.forward, V(Sim.circuit.Heading(Sim.s))); wait = pilot.Stuck || turned < .2f && KmH < 40 || transform.position.y < Sim.circuit.Height(Sim.s, 0) - 3 ? wait + dt : 0; if (wait < 1.6f) return;
            foreach (var o in All) if (o != this && Mathf.Abs(Sim.circuit.Ahead(Sim.s, o.Sim.s)) < 16) return; Place(Sim.s, Sim.circuit.Line(Sim.s), 12); wait = 0;
        }

        /// <summary>
        /// The mass for Unity of a body that weighs so many kilograms in truth. The own car always has the mass of CarSim, 800 kg, whatever it is; so that an SUV pushes a hatchback aside and bounces off a truck,
        /// all others are as much heavier or lighter than it as they are in truth. For everything that the own car can touch in the open world: traffic, police, cars of other people.
        /// </summary>
        public static float Heavy(float kg) { if (!Player || Player.Sim == null || !Player.Sim.spec.open) return kg; var s = Player.Sim.spec; return kg * s.mass / s.weight; }

        void OnCollisionEnter(Collision c)
        {
            if (c.contactCount == 0) return; if (net != null) { net.Bumped(); return; } if (Sim.circuit.open != null) { Touched(c, true); return; }
            Beside(c); float power = Vector3.Dot(c.relativeVelocity, c.GetContact(0).normal); power = Mathf.Abs(power); if (power > hit) { hit = power * .8f; hitAt = c.GetContact(0).point; hitSide = Vector3.Dot(c.GetContact(0).normal, transform.right) > 0 ? -1 : 1; } Forgive(c, true);
        }
        void OnCollisionStay(Collision c) { if (net != null) net.Bumped(); else if (c.contactCount > 0) { if (Sim.circuit.open != null) { Touched(c, false); return; } Beside(c); Forgive(c, false); } }

        // The open world: both get what their weights say, and CarSim does the rest (Struck). What is felt is how much the own car was thrown about, not how fast the other one came.
        void Touched(Collision c, bool first)
        {
            if (!c.rigidbody) return; var at = c.GetContact(0); var n = at.normal; float power = Mathf.Abs(Vector3.Dot(c.relativeVelocity, n)); Beside(c); var now = V(Velocity); var turn = V(Body.angularVelocity); Sim.Struck(V(n), power, first, V(before), ref now, ref turn);
            float own = (Velocity - before).magnitude, felt = own + .15f * power; if (first && own > knock) Knocked(own, at.point, n); if (first && felt > hit) { hit = felt; hitAt = at.point; hitSide = Vector3.Dot(n, transform.right) > 0 ? -1 : 1; } Velocity = V(now); Body.angularVelocity = V(turn);
        }

        // Cars that touch side by side part at once: each gets a short push away from the other, the computer the greater one, and he leaves more room for a moment. Every car does it for itself: online the cars of the others move aside by themselves.
        void Beside(Collision c)
        {
            if (!Player || !Player.Sim.Arcade || !c.rigidbody) return; var at = c.GetContact(0); var to = c.rigidbody.position - Body.position; rub = Mathf.Max(rub, Vector3.ProjectOnPlane(c.relativeVelocity, at.normal).magnitude + Mathf.Abs(Sim.forward) * .12f); rubAt = at.point;
            if (Mathf.Abs(Vector3.Dot(at.normal, transform.right)) < .5f || Mathf.Abs(Vector3.Dot(to, transform.forward)) > Sim.spec.halfLength * 1.8f) return; int side = Vector3.Dot(to, transform.right) > 0 ? -1 : 1;
            if (Sim.Part(side, pilot == null ? 1.3f : 2.2f)) pilot?.Shy(side);
        }

        // Cars touch in every race. With the heavy car a touch from the side costs hardly any speed, and nobody is turned round by it; who drives into the back of another still loses.
        void Forgive(Collision c, bool first)
        {
            if (!Player || !Player.Sim.Arcade || !c.rigidbody) return; var ahead = transform.forward; float had = Vector3.Dot(before, ahead), has = Vector3.Dot(Velocity, ahead); bool front = Vector3.Dot(c.GetContact(0).normal, ahead) < -.6f;
            if (has < had && had > 5 && Sim.brake < .05f) Velocity += ahead * ((had - has) * (front ? first ? .35f : 0 : .8f)); var spin = Body.angularVelocity; spin.y *= first ? .4f : .85f; Body.angularVelocity = spin;
        }
    }
}
