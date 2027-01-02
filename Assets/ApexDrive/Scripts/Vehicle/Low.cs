using UnityEngine;

namespace ApexDrive
{
    /// <summary>
    /// How low the bodies of the cars hang. A body on soft springs leans and dives, and the floor of a racing car is only a few centimetres over the road:
    /// where a corner of it would dip into the road, the body is drawn that much higher, as if it rested on it. The wheels stay where they are.
    /// </summary>
    public static class Low
    {
        const float Gap = .008f, Round = .01f, Most = .09f;   // metres: left between body and road, how gently the lifting begins, never more than this

        /// <summary>How much higher the body is drawn, metres. rise: how much nearer the road is to the body than when the car stands; lean, nod: radians.</summary>
        public static float Lift(int car, float rise, float lean, float nod)
        {
            if (car < 0 || car >= Points.Length) return 0; var p = Points[car]; float deep = -9; lean = Mathf.Abs(lean);
            for (int i = 0; i < p.Length; i += 3) deep = Mathf.Max(deep, (p[i] * lean + p[i + 2] * nod - p[i + 1]) * .001f);
            deep += rise + Gap; return Mathf.Min(Most, .5f * (deep + Mathf.Sqrt(deep * deep + Round * Round)));
        }

        /// <summary>The same for a car whose wheels show how the body stands over the road. up: how much higher each wheel stands in the car than at rest, metres; the right ones are 1 and 3.</summary>
        public static float Lift(int car, CarSpec c, float[] up)
        {
            float front = (up[0] + up[1]) * .5f, rear = (up[2] + up[3]) * .5f, nod = (front - rear) / (c.frontAxle - c.rearAxle), lean = (up[1] - up[0] + up[3] - up[2]) / (2 * (c.frontTrack + c.rearTrack));
            return Lift(car, rear - c.rearAxle * nod, lean, nod);
        }

        // Millimetres to the side, up and ahead, a few points for each car in the order of Cars.All: made by Tools/low.py.
        static readonly short[][] Points =
        {
            new short[] { 904, 63, 2411, 517, 167, -2079, 128, 47, 995, 241, 57, 2509, 699, 185, -2123, 953, 71, 2202 },   // formula
            new short[] { 938, 210, 1954, 0, 193, -1896, 943, 199, -1076, 945, 238, -1941, 0, 215, 2342, 953, 183, 1001, 368, 193, -1896, 685, 214, 2211, 975, 208, 1855, 871, 193, -1021, 955, 195, -792 },   // coupe
            new short[] { 939, 265, 2042, 494, 314, -2317, 928, 303, -1842, 0, 262, 2115, 612, 314, -2317 },   // vanguard
            new short[] { 739, 143, 2077, 899, 115, -885 },   // cheetah
            new short[] { 992, 124, 1643, 263, 117, -1563, 1049, 108, -1098, 0, 86, 1244, 349, 133, 2077, 537, 86, -1194, 729, 86, 536, 988, 159, -1935, 794, 122, 1913, 1026, 106, 736, 730, 86, -1040, 1052, 105, -742, 262, 86, 1182 },   // concept
            new short[] { 834, 100, 1958, 1064, 171, -1787, 1078, 108, -1033, 96, 179, -2262, 290, 102, 2256, 962, 93, 923, 947, 100, 1692, 495, 100, 2210, 556, 186, -2237 },   // goblin
            new short[] { 773, 141, 2229, 740, 162, -2019, 642, 103, 1049, 0, 141, 2483, 934, 151, -961, 912, 136, 1703, 630, 141, 2400, 913, 129, 1015, 716, 150, -1719 },   // abyss
            new short[] { 954, 69, -2360, 568, 75, 2367, 947, 75, 2367, 2, 42, 859, 2, 43, -2360, 600, 50, -1759, 542, 50, -2361 },   // proto
            new short[] { 763, 153, 1648, 404, 187, -1899, 767, 158, -920, 170, 191, 2184 },   // azura
            new short[] { 759, 141, 1864, 338, 158, -1806, 846, 139, -883, 0, 141, 2136, 843, 141, 1624, 544, 141, 2059, 785, 190, -1655, 421, 131, -855, 408, 158, -1805, 651, 141, 1999 },   // kiri
            new short[] { 814, 145, 1977, 63, 117, -1986, 833, 136, -1672, 100, 100, 1275, 80, 100, -1624, 815, 135, 1816, 819, 142, -1841, 0, 145, 2065, 676, 145, 2065, 829, 130, -956, 762, 144, 2043 },   // muscle
            new short[] { 772, 145, 1866, 224, 145, -1874, 813, 146, -1730, 0, 154, 2151, 671, 145, -1874, 837, 145, -1041, 804, 153, -1863, 335, 151, 2084 },   // volta
            new short[] { 759, 136, 1985, 80, 107, -1977, 822, 134, -1651, 100, 95, 1294, 131, 146, 2251, 809, 126, 1152, 80, 95, -1614, 796, 133, 1836 },   // regent
            new short[] { 768, 130, -1672, 109, 141, 2030, 756, 127, 1613, 80, 102, -1820, 100, 90, 1061, 799, 121, -858, 656, 134, 1864, 80, 90, -1462, 787, 126, -1555 },   // kestrel
            new short[] { 912, 150, -1873, 0, 144, 2250, 914, 99, 777, 741, 144, 1943, 887, 99, -1101, 0, 150, -2175, 473, 150, -2109, 232, 144, 2226, 948, 144, 1529 },   // comet
            new short[] { 789, 110, 1734, 80, 77, -1834, 892, 105, -1003, 866, 129, -1779, 100, 65, 1107, 97, 122, 2087, 80, 65, -1476, 877, 113, 1425, 590, 115, 1919, 877, 121, -1663, 837, 109, 1619 },   // talon
            new short[] { 1005, 168, 1802, 389, 167, -1977, 1053, 169, -1006, 895, 171, -1878, 0, 168, 2070, 662, 162, 1937, 950, 159, 1653, 1041, 169, 1695, 644, 167, -1943 },   // zero
            new short[] { 816, 105, 1934, 12, 123, -1843, 956, 103, -1101, 0, 114, 2336, 936, 103, 1585, 432, 111, 2270, 903, 153, -1810, 618, 102, -1340, 744, 107, 2060, 622, 98, -899, 5, 114, -1726, 437, 104, 2094 },   // aventador
            new short[] { 520, 100, -2283, 896, 183, 2322, 0, 96, 1006, 0, 171, 2655, 655, 107, 1114, 533, 110, 1535 },   // w17
            new short[] { 928, 204, 2177, 123, 239, -2187, 909, 276, -1918, 489, 239, -2136, 284, 209, 2434, 951, 204, 1848, 323, 195, 1929 },   // urus
            new short[] { 529, 164, 1574, 586, 169, -1286, 819, 191, -462, 28, 167, -1301 },   // g65
            new short[] { 772, 145, 1866, 224, 145, -1874, 813, 146, -1730, 168, 155, 2151, 671, 145, -1874, 837, 145, -1041, 804, 153, -1863 },   // cab
            new short[] { 814, 145, 1977, 63, 117, -1986, 833, 136, -1672, 100, 100, 1275, 80, 100, -1624, 815, 135, 1816, 819, 142, -1841, 451, 145, 2065, 829, 130, -956, 762, 144, 2043 },   // patrol
            new short[] { 966, 180, 2100, 966, 186, -2159, 966, 180, -2046 },   // medic
            new short[] { 1060, 320, 5240, 1100, 320, -5100, 1100, 320, 5000 },   // citybus
            new short[] { 1120, 300, -2807, 1120, 300, 2807 },   // hauler
        };
    }
}
