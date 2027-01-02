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

        public static CarSpec Spec(Save s, int car)
        {
            var c = Cars.Spec(car); int e = s.Level(car, 0), a = s.Level(car, 1), t = s.Level(car, 2), b = s.Level(car, 3), r = s.Level(car, 4);
            c.power = 1 + .016f * e; c.aero = 1 + .02f * a; c.gripFront *= 1 + .009f * t; c.gripRear *= 1 + .009f * t; c.gripAlong *= 1 + .006f * t + .009f * b; c.brakeTorque *= 1 + .03f * b; c.easyMore = 1 + .010f * t + .008f * a; c.easyBrake += .7f * b; c.boostStore *= 1 + .08f * r; c.boostHarvest *= 1 + .1f * r; c.boostPower *= 1 + .03f * r; c.arcBoostTime *= 1 + .08f * r; return c;
        }
    }

    /// <summary>What the game remembers.</summary>
    [Serializable]
    public sealed class Save
    {
        public int version = Now, credits = 1000, livery, weather, laps = 3, level = 0, cars = 12, quality = -1, view;
        public int[] upgrades = new int[5]; public bool[] owned = { true, true, true, false, false }; public float[] best = new float[5]; public float bestRace; public int wins, races; public float hand = Field.Fresh; public int seen;   // hand: how fast the person drives the heavy car, for the others (Field.cs); seen: from so many laps
        public bool brakeSlide = true; public bool autoGas = false, autoBrake = false, boosted = false, pro = false, leftHanded = false, racingLine = true, blur = true, km = true; public bool meter = false; public int frames = 60; public int steering = 1, steerHelp = 2, handling = 0; public float feel = Usual, music = .7f, engine = 1, world = 1;
        // Sensitivity, 1 is 100 %: feel for how far a hand steers, quick for how fast the front wheels follow it, then gas, brake and turning the camera.
        public const float Usual = 1.2f; public float quick = Usual, gasFeel = 1, brakeFeel = 1, lookFeel = 1;
        public void Plain() { feel = quick = Usual; gasFeel = brakeFeel = lookFeel = 1; }

        // The closed cars (Cars.cs). The Formula car, number 0, keeps its upgrades, paint and laps in the fields above. coats: paint + 1, 0 is the one that it came with.
        const int Room = 32; public int car; public bool[] bought = new bool[Room]; public int[] tuned = new int[Room * 5], coats = new int[Room]; public float[] times = new float[Room * 5];
        public bool Has(int c) => Cars.Of(c).price <= 0 || bought[c];
        public ref int Level(int c, int part) => ref (c <= 0 ? ref upgrades[part] : ref tuned[c * 5 + part]);
        public ref float Best(int c, int sky) => ref (c <= 0 ? ref best[sky] : ref times[c * 5 + sky]);
        public int Coat(int c) => c <= 0 ? livery : coats[c] > 0 ? coats[c] - 1 : Coats.New[c % Coats.New.Length];
        // The circuits (Tracks.cs). The laps of the first one lie in the fields above, those of the others here, one after the other.
        // The endless road: farthest ride and most points, on the road with two ways and on the one with one. rideSky 5: another sky in each country; rideFrom 0: begins anywhere, else the country + 1.
        public float[] far = new float[2], points = new float[2]; public int rides, dense = 1, rideSky = 5, rideFrom; public bool oneWay;
        // The open world: where the car was left (x, height, z, way), the fastest at each speed trap, the farthest over each ramp, the most points in each drift zone, its sky, how often one was there.
        public float[] openAt = new float[4], openFast = new float[16], openFar = new float[16], openSlide = new float[8]; public int openSky, openVisits; public bool openWith; public LifeSave life = new LifeSave();   // life: who one is there, work, licence, houses (Core/Life.cs)
        // How whole each car is, 0 to 1 (Core/Harm.cs); a save from before knows nothing of it, and then all are whole.
        public float[] health = Whole_(); static float[] Whole_() { var h = new float[Room]; for (int i = 0; i < Room; i++) h[i] = 1; return h; }
        public int track; public float[] elsewhere = new float[(Tracks.All.Length - 1) * Room * 5];
        public ref float Best(int on, int c, int sky) => ref (on <= 0 ? ref Best(c, sky) : ref elsewhere[((on - 1) * Room + Mathf.Max(0, c)) * 5 + sky]);
        /// <summary>Has nobody finished a lap there yet?</summary>
        public bool Untouched(int on) { for (int c = 0; c < Cars.All.Length; c++) for (int sky = 0; sky < 5; sky++) if (Best(on, c, sky) > 0) return false; return true; }
        bool Whole => bought != null && bought.Length == Room && tuned != null && tuned.Length == Room * 5 && coats != null && coats.Length == Room && times != null && times.Length == Room * 5;
        void Mend() { if (!Whole) { bought = new bool[Room]; tuned = new int[Room * 5]; coats = new int[Room]; times = new float[Room * 5]; } if (far == null || far.Length != 2) far = new float[2]; if (points == null || points.Length != 2) points = new float[2]; dense = Mathf.Clamp(dense, 0, 2); rideSky = Mathf.Clamp(rideSky, 0, 5); rideFrom = Mathf.Clamp(rideFrom, 0, 5); if (openAt == null || openAt.Length != 4) openAt = new float[4]; if (openFast == null || openFast.Length != 16) openFast = new float[16]; if (openFar == null || openFar.Length != 16) openFar = new float[16]; if (openSlide == null || openSlide.Length != 8) openSlide = new float[8]; if (health == null || health.Length != Room) health = Whole_(); for (int i = 0; i < Room; i++) health[i] = float.IsNaN(health[i]) ? 1 : Mathf.Clamp01(health[i]); openSky = Mathf.Clamp(openSky, 0, 4); life ??= new LifeSave(); life.Mend(); if (car < 0 || car >= Cars.All.Length || !Has(car)) car = 0; if (track < 0 || track >= Tracks.All.Length) track = 0; int laps = (Tracks.All.Length - 1) * Room * 5; if (elsewhere == null) elsewhere = new float[laps]; else if (elsewhere.Length != laps) Array.Resize(ref elsewhere, laps); }

        const string Key = "apex-drive-save"; const int Now = 11;
        // Since version 2 gas and brake belong to the driver.
        void Renew() { if (version < 2) { autoGas = autoBrake = false; steerHelp = 2; } if (version < 3) handling = pro ? 2 : 0; if (version < 4) handling = 0;
            // Since version 5 the car of ARCADE is heavy: the laps of the light one cannot be compared with it.
            if (version < 5) { handling = 0; best = new float[5]; }
            // Since version 6 it holds the road better and has a real boost.
            if (version < 6) { if (handling == 0) best = new float[5]; steerHelp = 2; }
            // Since version 7 there is music.
            if (version < 7) music = .7f;
            // Since version 8 the steering is a fifth more sensitive, and each thing has a sensitivity of its own.
            if (version < 8) { float own = Mathf.Clamp(feel * Usual, Slide.Low, Slide.High); Plain(); feel = Mathf.Round(own * 20) / 20; }
            // Version 9 opens once on the newest circuit, so that nobody has to look for it. Each closed car has a pace of its own since then: its laps of before cannot be compared with it.
            if (version < 9) { track = Tracks.All.Length - 1; times = new float[Room * 5]; if (elsewhere != null) for (int i = 0; i < elsewhere.Length; i++) if (i / 5 % Room > 0) elsewhere[i] = 0; }
            // Since version 10 two arrows steer. The round wheel was there because it was the first one, not because somebody chose it; SETTINGS still has it.
            if (version < 10 && steering == 0) steering = 1;
            // Since version 11 the car brakes by itself only for those who switch it on.
            if (version < 11) autoBrake = false; version = Now; }
        public static Save Load() => Read(PlayerPrefs.GetString(Key, ""), out _) ?? new Save();
        /// <summary>A save from its text, made right for this game; null when it is none. newer: a later game has written it, and this one would lose a part of it.</summary>
        public static Save Read(string text, out bool newer)
        {
            newer = false; if (string.IsNullOrEmpty(text)) return null; try { var s = JsonUtility.FromJson<Save>(text); if (s != null && s.upgrades != null && s.upgrades.Length == 5 && s.owned != null && s.owned.Length == 5 && s.best != null && s.best.Length == 5) { newer = s.version > Now; s.Renew(); s.Mend(); return s; } } catch (Exception e) { Debug.LogWarning("Save: " + e.Message); } return null;
        }
        public string Text => JsonUtility.ToJson(this);
        /// <summary>Goes up whenever something was kept, so that the account of the login hears of it (Cloud.cs).</summary>
        public static int Touched;

        // --- Two saves of one driver ---------------------------------------------------------------------------------
        /// <summary>Nothing has been reached with this one yet, as after the game was installed.</summary>
        public bool Untouched_ { get { if (credits != 1000 || races > 0 || wins > 0 || rides > 0 || life != null && life.xp > 0 || Array.IndexOf(bought, true) >= 0 || Array.Exists(upgrades, u => u > 0) || Array.Exists(tuned, u => u > 0)) return false; for (int i = 0; i < Tracks.All.Length; i++) if (!Untouched(i)) return false; return true; } }
        /// <summary>What was reached becomes that of the other one.</summary>
        public void Take(Save o)
        {
            credits = o.credits; livery = o.livery; car = o.car; bestRace = o.bestRace; wins = o.wins; races = o.races; rides = o.rides; hand = o.hand; seen = o.seen;
            void Same<T>(T[] to, T[] from) => Array.Copy(from, to, Math.Min(to.Length, from.Length)); Same(upgrades, o.upgrades); Same(owned, o.owned); Same(bought, o.bought); Same(tuned, o.tuned); Same(coats, o.coats); Same(best, o.best); Same(times, o.times); Same(elsewhere, o.elsewhere); Same(far, o.far); Same(points, o.points); Same(openFast, o.openFast); Same(openFar, o.openFar); Same(openSlide, o.openSlide); Same(health, o.health); if (o.life != null) life = o.life.Copy(); Mend();
        }
        /// <summary>What was chosen: handling, buttons, sounds, the last circuit. Not the quality of the picture, which belongs to the phone.</summary>
        public void Habits(Save o)
        {
            weather = o.weather; laps = o.laps; level = o.level; cars = o.cars; view = o.view; track = o.track; autoGas = o.autoGas; autoBrake = o.autoBrake; leftHanded = o.leftHanded; racingLine = o.racingLine; blur = o.blur; km = o.km; steering = o.steering; steerHelp = o.steerHelp; handling = o.handling; music = o.music; engine = o.engine; world = o.world;
            feel = o.feel; quick = o.quick; gasFeel = o.gasFeel; brakeFeel = o.brakeFeel; lookFeel = o.lookFeel; dense = o.dense; rideSky = o.rideSky; rideFrom = o.rideFrom; oneWay = o.oneWay; openSky = o.openSky; Mend();
        }
        /// <summary>Both have gone on: of each thing the better one. before: the coins that both had when they were last the same, below zero when they never were; what was earned and spent here since then counts on top of the other one.</summary>
        public void Join(Save o, int before)
        {
            credits = before >= 0 ? Math.Max(0, o.credits + credits - before) : Math.Max(credits, o.credits); wins = Math.Max(wins, o.wins); races = Math.Max(races, o.races); rides = Math.Max(rides, o.rides); if (o.seen > seen) { seen = o.seen; hand = o.hand; } bestRace = Quicker(bestRace, o.bestRace);
            for (int i = 0; i < 5; i++) { upgrades[i] = Math.Max(upgrades[i], o.upgrades[i]); owned[i] |= o.owned[i]; } for (int i = 0; i < Room; i++) { bought[i] |= o.bought[i]; if (coats[i] == 0) coats[i] = o.coats[i]; } for (int i = 0; i < tuned.Length; i++) tuned[i] = Math.Max(tuned[i], o.tuned[i]);
            void Laps(float[] a, float[] b) { for (int i = 0; i < a.Length && i < b.Length; i++) a[i] = Quicker(a[i], b[i]); } Laps(best, o.best); Laps(times, o.times); Laps(elsewhere, o.elsewhere); for (int i = 0; i < 2; i++) { far[i] = Math.Max(far[i], o.far[i]); points[i] = Math.Max(points[i], o.points[i]); } void Most(float[] a, float[] b) { for (int i = 0; i < a.Length && i < b.Length; i++) a[i] = Math.Max(a[i], b[i]); } Most(openFast, o.openFast); Most(openFar, o.openFar); Most(openSlide, o.openSlide); Most(health, o.health); openVisits = Math.Max(openVisits, o.openVisits); life.Join(o.life); Mend();
        }
        static float Quicker(float a, float b) => a <= 0 ? b : b <= 0 ? a : Math.Min(a, b);

        public void Keep() { Touched++; PlayerPrefs.SetString(Key, JsonUtility.ToJson(this)); PlayerPrefs.Save(); }
    }
}
