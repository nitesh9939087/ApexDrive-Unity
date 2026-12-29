using System;
using UnityEngine;

namespace ApexDrive
{
    /// <summary>The championship: five races under five skies on all circuits against the same drivers, points for each, and a prize at the end. It waits on the phone until the next race is driven.</summary>
    public sealed class Season
    {
        public const int Races = 5, Cars = 12;
        static readonly int[] Skies = { 0, 1, 4, 2, 3 }, Tracks_ = { 1, 0, 1, 0, 1 }, Laps_ = { 2, 2, 2, 2, 3 }, Points = { 25, 18, 15, 12, 10, 8, 6, 4, 2, 1 }, Prizes = { 4000, 2500, 1500, 1000, 800 };

        /// <summary>What stays on the phone. Number 0 in the lists is the person, then the drivers of Game.Drivers. away: the choices for a single race lie here meanwhile.</summary>
        [Serializable] sealed class Data { public bool running, away; public int level, race, titles, prize, ownSky, ownLaps, ownCars, ownLevel, ownTrack; public int[] points = new int[Cars], got = new int[Cars], wins = new int[Cars], team = new int[Cars], places = new int[Races]; }
        const string Key = "apex-season"; Data d = new Data();

        public bool on { get; private set; }   // a race of it is being driven, or was just finished
        public bool Running => d.running; public bool Over => !d.running && d.race >= Races; public int Race => d.race; public int Level => d.level; public int Titles => d.titles; public int Prize => d.prize;
        public string Name => "RACE " + Mathf.Min(d.race + 1, Races) + " OF " + Races;
        public static int Sky(int race) => Skies[race]; public static int Laps(int race) => Laps_[race]; public static Track Where(int race) => Tracks.Of(Tracks_[race]); public int Placed(int race) => race < d.race ? d.places[race] : 0; public static int PointsFor(int place) => place >= 1 && place <= Points.Length ? Points[place - 1] : 0;
        /// <summary>The first race starts from the ninth place, the next ones from where the last one ended, but never from the first three.</summary>
        public int Start => d.race == 0 ? 9 : Mathf.Clamp(d.places[Mathf.Min(d.race, Races) - 1], 4, Cars);
        public int Of(int who) => d.points[who]; public int Got(int who) => d.race > 0 ? d.got[who] : 0; public int Team(int who) => d.team[who]; public static string Who(int who) => who == 0 ? "YOU" : Game.Drivers[who - 1];

        /// <summary>Everybody, the leader first.</summary>
        public int[] Table() { var all = new int[Cars]; for (int i = 0; i < Cars; i++) all[i] = i; Array.Sort(all, (a, b) => d.points[a] != d.points[b] ? d.points[b].CompareTo(d.points[a]) : d.wins[a] != d.wins[b] ? d.wins[b].CompareTo(d.wins[a]) : a.CompareTo(b)); return all; }
        public int Rank => Array.IndexOf(Table(), 0) + 1;

        /// <summary>The whole championship as a text, for the account of the login (Cloud.cs). Load has to follow when it was changed.</summary>
        public static string Kept { get => PlayerPrefs.GetString(Key, ""); set { PlayerPrefs.SetString(Key, value ?? ""); PlayerPrefs.Save(); } }
        /// <summary>Of two phones: the one that is running goes on, that of the first before that of the second. All titles stay.</summary>
        public static string Join(string a, string b) { Data x = Read(a), y = Read(b); if (x == null || y == null) return x == null ? b : a; var d = x.running || !y.running && x.titles >= y.titles ? x : y; d.titles = Math.Max(x.titles, y.titles); return JsonUtility.ToJson(d); }
        static Data Read(string text) { try { var s = string.IsNullOrEmpty(text) ? null : JsonUtility.FromJson<Data>(text); if (s != null && s.points?.Length == Cars && s.got?.Length == Cars && s.wins?.Length == Cars && s.team?.Length == Cars && s.places?.Length == Races) return s; } catch (Exception e) { Debug.LogWarning("Season: " + e.Message); } return null; }

        public void Load(Save own)
        {
            d = Read(Kept) ?? new Data();
            if (d.race == 0) Teams(); Back(own);   // the app was closed in the middle of a race
        }
        void Keep() { Save.Touched++; PlayerPrefs.SetString(Key, JsonUtility.ToJson(d)); PlayerPrefs.Save(); }
        bool Back(Save own) { if (!d.away) return false; own.weather = d.ownSky; own.laps = d.ownLaps; own.cars = d.ownCars; own.level = d.ownLevel; own.track = d.ownTrack; d.away = false; Keep(); own.Keep(); return true; }

        /// <summary>Forgets the points. The titles stay.</summary>
        public void Clear() { d.running = false; d.race = d.prize = 0; Array.Clear(d.points, 0, Cars); Array.Clear(d.got, 0, Cars); Array.Clear(d.wins, 0, Cars); Array.Clear(d.places, 0, Races); Teams(); Keep(); }
        void Teams() { for (int i = 1; i < Cars; i++) d.team[i] = (i - 1) % 10; }
        public void New(int level) { Clear(); d.level = Mathf.Clamp(level, 0, 3); d.running = true; Keep(); }

        /// <summary>Drives the next race.</summary>
        public void Begin(Game g)
        {
            if (!d.running) return; var s = g.save; if (!d.away) { d.ownSky = s.weather; d.ownLaps = s.laps; d.ownCars = s.cars; d.ownLevel = s.level; d.ownTrack = s.track; d.away = true; Keep(); }
            s.weather = Skies[d.race]; s.laps = Laps_[d.race]; s.cars = Cars; s.level = d.level; s.track = Tracks_[d.race]; on = true; g.Begin(Mode.Race);
        }

        /// <summary>After the flag: points for everybody.</summary>
        public void Count(Game g)
        {
            if (!d.running) return; Array.Clear(d.got, 0, Cars);
            for (int i = 0; i < g.order.Count; i++) { var c = g.order[i]; int who = c == g.me ? 0 : Array.IndexOf(Game.Drivers, c.driver) + 1; if (c != g.me && who == 0 || who >= Cars) continue; d.got[who] = PointsFor(i + 1); d.points[who] += d.got[who]; if (i == 0) d.wins[who]++; d.team[who] = c.team; }
            d.places[d.race] = g.me.place; d.race++; if (d.race >= Races) { d.running = false; int rank = Rank; d.prize = Mathf.RoundToInt((rank <= Prizes.Length ? Prizes[rank - 1] : 500) * (1 + .25f * d.level) / 10) * 10; g.save.credits += d.prize; if (rank == 1) d.titles++; }
            Keep();
        }

        /// <summary>Back in the menu: the choices for a single race are the old ones again.</summary>
        public void Leave(Game g) { on = false; if (Back(g.save)) g.Sky(g.save.weather); }
    }
}
