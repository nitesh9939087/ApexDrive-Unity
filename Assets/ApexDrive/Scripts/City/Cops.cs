using UnityEngine;

namespace ApexDrive
{
    using N = System.Numerics;

    /// <summary>The police of FREE DRIVE, what the player sees and hears of it.</summary>
    public sealed partial class Game
    {
        float heatSaid, hunted; public bool Hunted => roaming && traffic.stars > 0;

        void Cops(int what)
        {
            switch (what)
            {
                case 1: hunted = 0; hud.Say("POLICE!", "Lose them, or stop", 2.6f, false, Ui.Red); sounds.Play("siren_0", .7f); Buzz(80); break;
                case 2: hud.Say("MORE POLICE", null, 1.6f, false, Ui.Red); sounds.Play("siren_0", .6f, 1.12f); Buzz(60); break;
                case 3: { int won = Mathf.RoundToInt((150 + hunted * 8) / 10) * 10; save.credits += won; drift += won; save.Keep(); hud.Say("ESCAPED", "+" + won + " credits", 3, false, Ui.Green); sounds.Play("win_0", .7f); break; }
                case 4: { int fine = Mathf.Min(save.credits, 200); save.credits -= fine; save.Keep(); rush.Stop(); hud.Say("BUSTED", fine > 0 ? "-" + fine + " credits" : null, 3, false, Ui.Red); sounds.Play("over_0", .8f); BackToStreet(); break; }
            }
        }
        void Cops(float dt)
        {
            traffic.police = save.police == 0 && !Testing; if (!traffic.police && traffic.stars > 0) traffic.Peace(); if (traffic.stars > 0) hunted += dt;
            // The siren of the nearest one.
            float near = 1e9f, side = 0; foreach (var c in traffic.chase) { var o = F1Car.V(c.at) - cam.transform.position; float d = o.magnitude; if (d < near) { near = d; side = Vector3.Dot(o, cam.transform.right) / Mathf.Max(d, 12); } } sounds.Siren(traffic.stars > 0 && traffic.chase.Count > 0 ? .55f * Mathf.Clamp01(1.15f - near / 170) : 0, side, dt);
        }
        /// <summary>Test drives want their peace, unless they ask for the police.</summary>
        public bool Testing;
    }
}
