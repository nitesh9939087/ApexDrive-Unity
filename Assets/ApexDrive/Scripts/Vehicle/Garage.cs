using System;
using UnityEngine;

namespace ApexDrive
{
    /// <summary>Upgrades of the player's car and what they change.</summary>
    public static class Garage
    {
        public static readonly string[] Names = { "ENGINE", "AERO", "TYRES", "BRAKES", "BOOST" };
        public static readonly string[] Notes = { "More power on the straights", "More downforce in fast corners", "More grip in every corner", "Later braking", "Boost lasts longer" };
        public const int Most = 5;
        public static int Price(int part, int level) => 400 + 350 * level + 60 * part;
        public static readonly string[] Liveries = { "TIDE", "PAPAYA", "SCARLET", "EMERALD", "BLACK GOLD" };
        public static readonly int[] LiveryPrice = { 0, 0, 0, 1500, 3000 };

        public static CarSpec Spec(Save s)
        {
            var c = new CarSpec(); int e = s.upgrades[0], a = s.upgrades[1], t = s.upgrades[2], b = s.upgrades[3], r = s.upgrades[4];
            c.power = 1 + .016f * e; c.aero = 1 + .02f * a; c.gripFront *= 1 + .009f * t; c.gripRear *= 1 + .009f * t; c.gripAlong *= 1 + .006f * t + .009f * b; c.brakeTorque *= 1 + .03f * b; c.easyMore = 1 + .010f * t + .008f * a; c.easyBrake += .7f * b; c.boostStore *= 1 + .08f * r; c.boostHarvest *= 1 + .1f * r; c.boostPower *= 1 + .03f * r; c.arcBoostTime *= 1 + .08f * r; return c;
        }
    }

    /// <summary>What the game remembers.</summary>
    [Serializable]
    public sealed class Save
    {
        public int version = Now, credits = 1000, livery, weather, laps = 3, level = 0, cars = 12, quality = -1, view;
        public int[] upgrades = new int[5]; public bool[] owned = { true, true, true, false, false }; public float[] best = new float[5]; public float bestRace; public int wins, races;
        public bool autoGas = false, autoBrake = false, boosted = false, pro = false, leftHanded = false, vibration = true, racingLine = true, blur = true, km = true; public bool meter = false; public int frames = 60; public int steering = 0, steerHelp = 2, handling = 0, brakeHelp = 1; public float feel = Usual, music = .7f, engine = 1, world = 1;
        // Sensitivity, 1 is 100 %: feel for how far a hand steers, quick for how fast the front wheels follow it, then gas, brake and turning the camera.
        public const float Usual = 1.2f; public float quick = Usual, gasFeel = 1, brakeFeel = 1, lookFeel = 1;
        public void Plain() { feel = quick = Usual; gasFeel = brakeFeel = lookFeel = 1; }

        const string Key = "apex-drive-save"; const int Now = 8;
        // Since version 2 gas and brake belong to the driver.
        void Renew() { if (version < 2) { autoGas = autoBrake = false; steerHelp = 2; } if (version < 3) handling = pro ? 2 : 0; if (version < 4) handling = 0;
            // Since version 5 the car of ARCADE is heavy: the laps of the light one cannot be compared with it.
            if (version < 5) { handling = 0; best = new float[5]; }
            // Since version 6 it holds the road better and has a real boost.
            if (version < 6) { if (handling == 0) best = new float[5]; brakeHelp = autoBrake ? 2 : 1; steerHelp = 2; }
            // Since version 7 there is music.
            if (version < 7) music = .7f;
            // Since version 8 the steering is a fifth more sensitive, and each thing has a sensitivity of its own.
            if (version < 8) { float own = Mathf.Clamp(feel * Usual, Slide.Low, Slide.High); Plain(); feel = Mathf.Round(own * 20) / 20; } version = Now; }
        public static Save Load() { try { var j = PlayerPrefs.GetString(Key, ""); if (j != "") { var s = JsonUtility.FromJson<Save>(j); if (s != null && s.upgrades != null && s.upgrades.Length == 5 && s.owned != null && s.owned.Length == 5 && s.best != null && s.best.Length == 5) { s.Renew(); return s; } } } catch (Exception e) { Debug.LogWarning("Save: " + e.Message); } return new Save(); }
        public void Keep() { PlayerPrefs.SetString(Key, JsonUtility.ToJson(this)); PlayerPrefs.Save(); }
    }
}
