using System;
using System.Numerics;

namespace ApexDrive
{
    /// <summary>A box that stands or drives in the way of who walks: a car. way: radians from north; half sizes.</summary>
    public struct Block { public float x, y, z, way, wide, half, high, speedX, speedZ; }

    /// <summary>
    /// Somebody on his feet in the open world: walks, runs, jumps, climbs a kerb or a low wall, slides along houses and cars, swims in deep water.
    /// Plain numbers without Unity, for the person who plays and for everybody in the town. Steps of any length.
    /// </summary>
    public sealed class Walker
    {
        public const float Radius = .32f, Tall = 1.78f, Slow = 1.55f, Fast = 4.6f, Race = 6.6f, Leap = 4.3f, Step_ = .45f;
        public readonly OpenMap map; public Vector3 place, speed; public float way, wind = 1; public bool ground = true, swims; public float landed = -1, air; readonly OpenMap.Solid[] near = new OpenMap.Solid[32];
        public Walker(OpenMap map) => this.map = map;
        public float Pace => MathF.Sqrt(speed.X * speed.X + speed.Z * speed.Z);
        public void Put(Vector3 at, float to) { place = at; place.Y = map.Height(at.X, at.Z, at.Y + 1); speed = Vector3.Zero; way = to; ground = true; swims = false; landed = -1; air = 0; }

        /// <summary>x, z: where he wants to go, its length how much of his pace, 0 to 1. run: 0 walks, 1 jogs, 2 runs as fast as his breath lets him.</summary>
        public void Go(float x, float z, int run, bool jump, ReadOnlySpan<Block> blocks, float dt)
        {
            landed = -1; float much = MathF.Sqrt(x * x + z * z); if (much > 1) { x /= much; z /= much; much = 1; } dt = Math.Min(dt, .1f); int n = Math.Max(1, (int)MathF.Ceiling(dt / .02f)); float h = dt / n;
            // Running takes breath: eight seconds of it, and it comes back twice as slowly while one stands or walks.
            bool race = run > 1 && wind > 0 && much > .5f; wind = Math.Clamp(wind + (race && Pace > Fast ? -dt / 9 : dt / 7), 0, 1); float most = swims ? 1.7f : race ? Race : run > 0 ? Fast : Slow; if (wind < .02f) wind = -.25f; if (wind < 0) most = Math.Min(most, Fast);
            if (jump && ground && !swims) { speed.Y = Leap; ground = false; air = 0; }
            for (int i = 0; i < n; i++)
            {
                float quick = swims ? 2.5f : ground ? 11 : 1.6f, k = 1 - MathF.Exp(-quick * h); speed.X += (x * most - speed.X) * k; speed.Z += (z * most - speed.Z) * k; var was = place; place.X += speed.X * h; place.Z += speed.Z * h; Out(blocks, h);
                float y = map.Height(place.X, place.Z, place.Y + .9f), deep = map.Deep(place.X, place.Z, y); swims = deep > 1.25f && place.Y < y + deep + .1f;
                // Too steep or too high: he stays below and slides along it.
                if (!swims && ground && (y > was.Y + Step_ || Steep(was, y))) { place = was; speed.X *= .2f; speed.Z *= .2f; y = map.Height(was.X, was.Z, was.Y + .9f); }
                if (swims) { float top = y + deep - 1.30f; place.Y += (top - place.Y) * (1 - MathF.Exp(-5 * h)); speed.Y = 0; ground = true; }
                else if (ground) { if (y < place.Y - .55f) { ground = false; air = 0; speed.Y = 0; } else place.Y = Math.Max(place.Y + (y - place.Y) * (1 - MathF.Exp(-26 * h)), y - .3f); }
                else { air += h; speed.Y -= 11.5f * h; place.Y += speed.Y * h; if (place.Y <= y && speed.Y <= 0) { landed = Math.Max(landed, -speed.Y); place.Y = y; speed.Y = 0; ground = true; } }
            }
            if (much > .05f) { float to = MathF.Atan2(x, z), d = Turn(to - way); way = Turn(way + d * (1 - MathF.Exp(-(ground ? 11 : 4) * dt))); }
            const float End = OpenMap.Half - 17; place.X = Math.Clamp(place.X, -End, End); place.Z = Math.Clamp(place.Z, -End, End);
        }
        // A slope that nobody walks up: more than half a metre higher within half a metre, and it goes on behind that. A kerb or a step is not one.
        bool Steep(Vector3 was, float y)
        {
            float dx = place.X - was.X, dz = place.Z - was.Z, l = MathF.Sqrt(dx * dx + dz * dz); if (l < 1e-4f || y <= was.Y) return false; dx /= l; dz /= l; float a = map.Height(was.X + dx * .5f, was.Z + dz * .5f, was.Y + 1.2f) - was.Y; if (a < .55f) return false; return map.Height(was.X + dx, was.Z + dz, was.Y + 2) - was.Y > 1.1f;
        }
        public static float Turn(float a) { a %= 6.2831853f; return a > 3.1415927f ? a - 6.2831853f : a < -3.1415927f ? a + 6.2831853f : a; }

        // Out of all that stands in the way: walls, posts, trees, cars.
        void Out(ReadOnlySpan<Block> blocks, float h)
        {
            for (int again = 0; again < 2; again++)
            {
                int n = map.Around(place.X, place.Z, Radius + .6f, near); bool hit = false; for (int i = 0; i < n; i++) { ref var o = ref near[i]; if (place.Y + .35f > o.high || place.Y + Tall < o.low || !o.Away(place.X, place.Z, place.X, place.Z, out float d, out float nx, out float nz) || d >= Radius) continue; Push(nx, nz, Radius - d, 0, 0); hit = true; }
                foreach (var b in blocks)
                {
                    float dx = place.X - b.x, dz = place.Z - b.z; if (dx * dx + dz * dz > 36 + b.half * b.half || place.Y > b.y + b.high - .1f || place.Y + Tall < b.y) continue; var o = new OpenMap.Solid { box = true, ax = b.x, az = b.z, bx = MathF.Sin(b.way), bz = MathF.Cos(b.way), r = b.wide, long_ = b.half }; if (!o.Away(place.X, place.Z, place.X, place.Z, out float d, out float nx, out float nz) || d >= Radius) continue; Push(nx, nz, Math.Min(Radius - d, 3 * h + .05f + (MathF.Abs(b.speedX) + MathF.Abs(b.speedZ)) * h), b.speedX, b.speedZ); hit = true;
                }
                if (!hit) break;
            }
        }
        void Push(float nx, float nz, float by, float vx, float vz) { place.X += nx * by; place.Z += nz * by; float into = (speed.X - vx) * nx + (speed.Z - vz) * nz; if (into < 0) { speed.X -= nx * into; speed.Z -= nz * into; } }
        /// <summary>What his body does for that.</summary>
        public Act Doing(float pace) => swims ? pace > .4f ? Act.Swim : Act.Float : !ground && air > .05f ? speed.Y > 0 || air < .5f ? Act.Jump : Act.Fall : pace < .25f ? Act.Idle : pace < 2.3f ? Act.Walk : pace < 5.4f ? Act.Jog : Act.Sprint;
    }
}
