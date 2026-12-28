namespace ApexDrive
{
    /// <summary>One circuit of the game. Its numbers are in World/&lt;file&gt;, its shapes and pictures in GameAssets.tracks at the same place of the list.</summary>
    public sealed class Track
    {
        public string id, name, short_, words, facts, file, by;
        /// <summary>Metres from the beginning of the circuit to the painted start line.</summary>
        public float line = 196.5f;
        /// <summary>Where the first car of the grid stands. The next ones follow every 8 metres behind it, first 2 metres right of the middle, then 2 metres left.</summary>
        public float grid = 185.25f;
        /// <summary>Where the own car stands behind the menu: a place that shows at once which circuit it is.</summary>
        public float stage = 185.3f;
        /// <summary>A time attack begins rolling: metres before the end of the lap, and metres each second. No bend may come at once.</summary>
        public float roll = 420, rollSpeed = 55;
        /// <summary>From these places on the flap may be opened.</summary>
        public float[] drs;
        /// <summary>Seconds of a lap that wins a star, for ROOKIE, RACER, EXPERT and CHAMPION.</summary>
        public float[] goals;
        /// <summary>More seconds for it when the road is wet.</summary>
        public float rain;
        /// <summary>Share of the haze: less where hills far away are to be seen.</summary>
        public float haze = 1;
    }

    /// <summary>All circuits. The place in this list is the number of the track in saved games and online: new ones only go to the end.</summary>
    public static class Tracks
    {
        public static readonly Track[] All =
        {
            new Track { id = "harbour", name = "HARBOUR CIRCUIT", short_ = "HARBOUR", words = "Harbour circuit, 4.8 km, 21 corners", facts = "4.8 KM   21 CORNERS", file = "circuit.bytes", drs = new[] { 232f, 2010f }, goals = new[] { 96f, 92, 88, 85 }, rain = 14 },
            // The line of the road: "Race Track - C .001 - 3.3km" by Kristo.V, CC BY-NC 4.0, see README.
            new Track { id = "valley", name = "VALLEY CIRCUIT", short_ = "VALLEY", words = "Valley circuit, 3.4 km, 11 corners", facts = "3.4 KM   11 CORNERS", file = "Valley/circuit.bytes", by = "Kristo.V", stage = 960, roll = 195, rollSpeed = 34, drs = new[] { 232f, 1610f }, goals = new[] { 70f, 67, 64, 61 }, rain = 10, haze = .55f },
        };
        public static Track Of(int i) => All[i >= 0 && i < All.Length ? i : 0];
    }
}
