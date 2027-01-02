using UnityEngine;

namespace ApexDrive
{
    /// <summary>
    /// The rear end of each car: where the exhaust pipes and the brake lamps are, for the fire and the light of Effects.cs.
    /// In the order of Cars.All. A car that is not in the table gets places that suit most.
    /// </summary>
    public static class Tail
    {
        // Pipe on the right, pipe on the left, height, place along the car; lamp to the side (0: one in the middle), height, place along the car. Metres.
        static readonly float[][] Places =
        {
            new[] { .09f, -.09f, .56f, -2.52f, 0, .50f, -2.60f },       // formula
            new[] { .24f, -.24f, .34f, -2.34f, .56f, .94f, -2.34f },    // coupe
            new[] { .55f, -.55f, .39f, -2.34f, .61f, .80f, -2.42f },    // vanguard
            new[] { .47f, -.47f, .33f, -2.16f, .70f, .67f, -2.05f },    // cheetah
            new[] { .69f, -.69f, .30f, -2.02f, .50f, .72f, -2.14f },    // concept
            new[] { .23f, -.23f, .72f, -2.14f, .60f, .78f, -2.16f },    // goblin
            new[] { .09f, -.09f, .73f, -2.30f, .75f, .84f, -2.42f },    // abyss
            new[] { .21f, -.21f, .33f, -2.24f, .70f, .19f, -2.40f },    // proto
            new[] { -.38f, -.48f, .31f, -2.20f, .55f, .84f, -2.16f },   // azura: one pipe, on the left
            new[] { .37f, -.37f, .28f, -2.17f, .58f, .67f, -2.13f },    // kiri
            new[] { .48f, -.48f, .35f, -2.42f, .50f, .85f, -2.43f },    // muscle
            new[] { .50f, -.50f, .36f, -2.28f, .62f, .87f, -2.32f },    // volta
            new[] { .47f, -.47f, .35f, -2.38f, .62f, .83f, -2.34f },    // regent
            new[] { .11f, -.11f, .36f, -2.17f, .60f, .76f, -2.15f },    // kestrel
            new[] { .47f, -.47f, .28f, -2.22f, .62f, .67f, -2.20f },    // comet
            new[] { .10f, -.10f, .53f, -2.23f, .60f, .73f, -2.21f },    // talon
            new[] { .60f, -.60f, .46f, -2.00f, .55f, .95f, -2.08f },    // zero
            new[] { .09f, -.09f, .34f, -2.37f, .68f, .76f, -2.32f },    // aventador
            new[] { .06f, -.06f, .60f, -2.46f, 0, .44f, -2.72f },       // w17
            new[] { .60f, -.60f, .42f, -2.44f, .72f, 1.02f, -2.36f },    // urus
            new[] { .86f, -.86f, .42f, -.35f, .72f, .74f, -2.14f },     // g65: its pipes end under the doors
            new[] { .50f, -.50f, .36f, -2.28f, .62f, .87f, -2.32f },    // cab, patrol: as volta and muscle
            new[] { .48f, -.48f, .35f, -2.42f, .50f, .85f, -2.43f },
            new[] { .50f, .42f, .28f, -2.44f, .82f, .69f, -2.52f },     // medic
            new[] { -.92f, -1.0f, .40f, -5.34f, 1.10f, 1.24f, -5.43f }, // citybus
            new[] { -.86f, -.94f, .44f, -1.10f, .88f, .70f, -3.28f },   // hauler
        };
        static readonly float[] Most = { .45f, -.45f, .35f, -2.25f, .60f, .80f, -2.25f };
        static float[] Of(int car) => car >= 0 && car < Places.Length ? Places[car] : Most;

        /// <summary>The mouth of a pipe, in the space of the car. i: 0 right, 1 left.</summary>
        public static Vector3 Pipe(int car, int i) { var p = Of(car); return new Vector3(p[i], p[2], p[3]); }
        public static int Lamps(int car) => Of(car)[4] > 0 ? 2 : 1;
        public static Vector3 Lamp(int car, int i) { var p = Of(car); return new Vector3(i == 0 ? p[4] : -p[4], p[5], p[6]); }
    }
}
