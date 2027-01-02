using UnityEngine;

namespace ApexDrive
{
    using N = System.Numerics;

    // What the open world itself does while one is in it: the time of day goes on, the traffic lights change, and cars that stand at the kerb get their fine shape when one comes near.
    public sealed partial class Game
    {
        SignalView lampsOfTown; ParkedView standing; bool skyShared; float skyIn, lookIn; int minuteShown = -1; string clockText = "";

        // --- Time of day --------------------------------------------------------------------------------------------------------
        /// <summary>Online the sky changes so slowly, milliseconds, at the beginning of each of its times.</summary>
        const double SkyTakes = 60000;
        // What a clock would show when each sky of the server begins, and for how many hours it stays.
        static readonly Vector2[] sharedHours = { new Vector2(12, 5), new Vector2(17, 3), new Vector2(20, 9), new Vector2(5, 3), new Vector2(8, 2.5f), new Vector2(10.5f, 1.5f) };
        static readonly float[] hourOf = { 12, 18.5f, 6.5f, 23, 13 };

        /// <summary>What a clock in the open world shows, 0 to 24. Where the sky was chosen by hand: an hour that fits it.</summary>
        public float OpenHour
        {
            get
            {
                if (skyShared && openOnline) { double at = openOnline.Now / Net.Plains.SkyLasts, part = at - System.Math.Floor(at); var h = sharedHours[(int)((long)at % sharedHours.Length)]; return (h.x + h.y * (float)part) % 24; }
                return save.openSky >= 5 ? DayClock.HourOf(save.openClock) : hourOf[Mathf.Clamp(save.openSky, 0, 4)];
            }
        }
        /// <summary>The same as words, in steps of five minutes: "18:35".</summary>
        public string OpenClock { get { int m = (int)(OpenHour * 12) * 5; if (m != minuteShown) { minuteShown = m; clockText = (m / 60 % 24).ToString("00") + ":" + (m % 60).ToString("00"); } return clockText; } }
        /// <summary>Is it dark enough that lamps are on?</summary>
        public bool OpenNight => WorldLight.Gloom > .5f;

        // The sky of this moment. Where nothing changes the light does nothing either.
        void SkyNow()
        {
            int a, b; float t; if (skyShared && openOnline) { double now = openOnline.Now; b = Net.Plains.Sky(now); a = now < Net.Plains.SkyLasts ? b : Net.Plains.Sky(now - Net.Plains.SkyLasts); t = Mathf.Clamp01((float)(now % Net.Plains.SkyLasts / SkyTakes)); }
            else if (save.openSky >= 5) DayClock.At(save.openClock, out a, out b, out t); else { a = b = Mathf.Clamp(save.openSky, 0, 4); t = 1; }
            skyIn = .1f; light_.Between(Weather.Order[a], Weather.Order[b], t); if (me && me.Sim != null) me.Sim.wet = light_.Look.Grip;
        }
        /// <summary>From now on the sky is the one that everybody online sees, or the own one again.</summary>
        void SkyShared(bool on) { skyShared = on; SkyNow(); }
        void SkyFresh() => SkyShared(false);

        // --- In, on and out -----------------------------------------------------------------------------------------------------
        partial void WorldArrive()
        {
            if (!lampsOfTown) lampsOfTown = SignalView.Make(assets, land.transform.parent, map); if (!standing) standing = ParkedView.Make(assets, land.transform.parent, map); lampsOfTown.gameObject.SetActive(true); standing.gameObject.SetActive(true); lookIn = 0;
        }
        partial void WorldStep(float dt)
        {
            if (!skyShared) { save.openClock += dt; if (save.openClock >= DayClock.Day * 3) save.openClock -= (float)(DayClock.Day * 3); } if ((skyIn -= dt) <= 0) SkyNow();
            // The lights of all phones and of the server go by one clock: that of the server.
            if (skyShared) town.streets.clock = openOnline.Now / 1000; if ((lookIn -= dt) > 0) return; lookIn = .1f; var eye = cam.transform.position; lampsOfTown.Show(town.streets.clock, eye); standing.Look(eye, cam.fieldOfView, quality.Now <= 0 ? 3 : quality.Now == 1 ? 5 : 8);
        }
        partial void WorldLeave() { skyShared = false; if (lampsOfTown) lampsOfTown.gameObject.SetActive(false); if (standing) standing.Close(); }

        // --- For the other parts ------------------------------------------------------------------------------------------------
        /// <summary>The clock of the traffic lights, seconds. For map.Signals: what they show now.</summary>
        public double SignalTime => town ? town.streets.clock : 0;
        /// <summary>Does the player drive towards a red light?</summary>
        public bool RedAhead { get { if (!OnOpen || !me) return false; var f = me.transform.forward; return map.Signals.RedFor(F1Car.V(me.transform.position), new N.Vector3(f.x, 0, f.z), SignalTime); } }
    }
}
