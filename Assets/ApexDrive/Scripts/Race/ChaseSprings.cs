using UnityEngine;

namespace ApexDrive
{
    /// <summary>
    /// The camera hangs behind the car on a spring with a damper, level with the road: the spring pulls it to its place, the damper takes the swing out, and its height follows the car at once.
    /// After JrsFollowCamera by Jermesa Studio (MIT licence, see Licences/Jermesa-cameras.txt). Changed here: it moves with the car, so that only what the car gains or loses in speed stretches the spring and the camera is
    /// not left behind on a straight; it is worked out in small steps, so it is the same at every frame rate; and it never stretches further than Longest.
    /// </summary>
    public struct SpringFollow
    {
        public const float Longest = 1.15f; Vector3 away, speed, was; bool runs;
        public void Fresh() { away = speed = Vector3.zero; runs = false; }
        /// <summary>How far the camera is from its place now, in the world, level. velocity: of the car; quick: how stiff the spring is, 1/s; damp: 1 without swinging over; much: share of what the car gains and loses that pulls.</summary>
        public Vector3 Step(Vector3 velocity, float quick, float damp, float much, float dt)
        {
            velocity.y = 0; if (!runs || dt <= 0) { was = velocity; runs = true; return away; } var pull = Vector3.ClampMagnitude((velocity - was) / dt, 42) * much; was = velocity;
            int n = Mathf.CeilToInt(dt / .006f); float h = dt / n; for (int i = 0; i < n; i++) { speed += (-pull - away * (quick * quick) - speed * (2 * damp * quick)) * h; away += speed * h; }
            if (away.sqrMagnitude > Longest * Longest) { away = away.normalized * Longest; speed *= .5f; } return away;
        }
    }

    /// <summary>
    /// A finger turns the camera round the car: all the way round, and up and down between two limits, each angle on its own soft damper.
    /// After JrsOrbitCamera by Jermesa Studio (MIT licence, see Licences/Jermesa-cameras.txt). Changed here: the limits, and it comes back behind the car by itself.
    /// </summary>
    public struct OrbitLook
    {
        /// <summary>Degrees below and above the usual place behind the car. Never steep from above: the road ahead always stays in the picture.</summary>
        public const float Low = -13, High = 24;
        float yaw, pitch, yawSpeed, pitchSpeed; public Vector2 Now => new Vector2(yaw, pitch);
        public void Fresh() { yaw = pitch = yawSpeed = pitchSpeed = 0; }
        public void Step(Vector2 to, bool held, float dt)
        {
            float soft = held ? .075f : .34f; yaw = Mathf.DeltaAngle(0, Mathf.SmoothDampAngle(yaw, to.x, ref yawSpeed, soft, 900, dt)); pitch = Mathf.Clamp(Mathf.SmoothDamp(pitch, Mathf.Clamp(to.y, Low, High), ref pitchSpeed, soft, 200, dt), Low, High);
        }
    }
}
