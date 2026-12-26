using UnityEngine;

namespace ApexDrive
{
    public struct CarSpec
    {
        public string name;
        public string desc;
        public int rallyIndex; // -1 for RB16B Formula
        public int price;
        public float top;
        public float acc;
        public float handling;
        public float drift;
        public float shock;
        public float length;
        public Color color;
    }

    public static class CarCatalog
    {
        public static readonly CarSpec[] Cars =
        {
            new CarSpec { name="APEX GT",       desc="Balanced sports coupe - stable at speed",     rallyIndex=19, price=0,     top=285, acc=78, handling=1.00f, drift=1.00f, shock=380, length=4.42f, color=new Color(1.00f,0.29f,0.14f) },
            new CarSpec { name="KURO DRIFT",    desc="Turbo sedan - agile - 60% drift bonus",       rallyIndex=17, price=8000,  top=295, acc=82, handling=1.18f, drift=1.60f, shock=380, length=4.42f, color=new Color(0.13f,0.73f,1.00f) },
            new CarSpec { name="VALKYRIE V12",  desc="Low wedge - aggressive acceleration",         rallyIndex=8,  price=22000, top=325, acc=96, handling=1.08f, drift=1.18f, shock=390, length=4.34f, color=new Color(0.96f,0.74f,0.13f) },
            new CarSpec { name="PHANTOM X",     desc="Winged hill-climb monster - max overdrive",   rallyIndex=18, price=50000, top=350, acc=98, handling=1.13f, drift=1.35f, shock=405, length=4.45f, color=new Color(0.58f,0.31f,1.00f) },
            new CarSpec { name="RB16B FORMULA", desc="Open wheels - huge grip - F1 aerodynamics",   rallyIndex=-1, price=0,     top=345, acc=105,handling=1.24f, drift=0.55f, shock=405, length=5.20f, color=new Color(0.11f,0.16f,0.34f) },
            new CarSpec { name="POCKET ROCKET", desc="Tiny and nimble - slips through gaps",        rallyIndex=11, price=3500,  top=268, acc=80, handling=1.27f, drift=1.05f, shock=370, length=3.70f, color=new Color(0.79f,0.19f,0.19f) },
            new CarSpec { name="NORDIC 400",    desc="Seventies saloon - easy tail-out slides",     rallyIndex=12, price=5000,  top=276, acc=76, handling=1.05f, drift=1.30f, shock=374, length=4.15f, color=new Color(0.91f,0.70f,0.23f) },
            new CarSpec { name="FOREST RS",     desc="Classic tarmac rally icon",                   rallyIndex=4,  price=6500,  top=282, acc=80, handling=1.10f, drift=1.22f, shock=376, length=4.20f, color=new Color(0.18f,0.68f,0.38f) },
            new CarSpec { name="TORINO 131",    desc="Boxy group-4 legend - sharp cornering",       rallyIndex=3,  price=7500,  top=286, acc=81, handling=1.12f, drift=1.25f, shock=378, length=4.22f, color=new Color(0.95f,0.38f,0.12f) },
            new CarSpec { name="LEON T16",      desc="Mid-engine hot hatch rocket",               rallyIndex=13, price=9500,  top=298, acc=86, handling=1.16f, drift=1.20f, shock=382, length=4.10f, color=new Color(0.92f,0.92f,0.95f) },
            new CarSpec { name="METRO FURY",    desc="Widebody V6 sprint beast",                    rallyIndex=9,  price=11000, top=302, acc=88, handling=1.18f, drift=1.15f, shock=384, length=3.95f, color=new Color(0.20f,0.52f,0.95f) },
            new CarSpec { name="AZURE 110",     desc="Featherweight French alpine coupe",           rallyIndex=16, price=12500, top=305, acc=86, handling=1.22f, drift=1.28f, shock=385, length=4.12f, color=new Color(0.12f,0.48f,0.96f) },
            new CarSpec { name="ICEBREAKER",    desc="AWD snow-stage dominator",                    rallyIndex=5,  price=14000, top=308, acc=89, handling=1.14f, drift=1.24f, shock=386, length=4.35f, color=new Color(0.65f,0.88f,1.00f) },
            new CarSpec { name="CHEVRON WR",    desc="World-rally championship spec",               rallyIndex=1,  price=16000, top=314, acc=91, handling=1.18f, drift=1.20f, shock=388, length=4.30f, color=new Color(0.90f,0.14f,0.18f) },
            new CarSpec { name="CHEVRON X",     desc="Aero-kit tarmac edition",                     rallyIndex=2,  price=18500, top=318, acc=92, handling=1.20f, drift=1.22f, shock=390, length=4.32f, color=new Color(0.96f,0.82f,0.16f) },
            new CarSpec { name="EVO STORM",     desc="Turbo AWD street weapon",                     rallyIndex=10, price=21000, top=324, acc=94, handling=1.20f, drift=1.32f, shock=392, length=4.40f, color=new Color(0.95f,0.18f,0.22f) },
            new CarSpec { name="HAMMER S1",     desc="Group-B 5-cylinder turbo monster",            rallyIndex=0,  price=26000, top=332, acc=96, handling=1.15f, drift=1.35f, shock=396, length=4.42f, color=new Color(0.96f,0.96f,0.92f) },
            new CarSpec { name="MIDSHIP 200",   desc="Lightweight Group-B prototype",               rallyIndex=6,  price=30000, top=336, acc=97, handling=1.22f, drift=1.26f, shock=398, length=4.28f, color=new Color(0.18f,0.40f,0.92f) },
            new CarSpec { name="STRADA 037",    desc="Supercharged RWD Italian classic",            rallyIndex=7,  price=34000, top=340, acc=96, handling=1.18f, drift=1.42f, shock=400, length=4.38f, color=new Color(0.92f,0.20f,0.16f) },
            new CarSpec { name="DUNE RUNNER",   desc="Dakar rally raid prototype",                  rallyIndex=14, price=38000, top=334, acc=94, handling=1.12f, drift=1.30f, shock=396, length=4.46f, color=new Color(0.95f,0.58f,0.14f) },
            new CarSpec { name="SAHARA 959",    desc="Twin-turbo desert hyper-coupe",               rallyIndex=15, price=44000, top=346, acc=99, handling=1.20f, drift=1.28f, shock=402, length=4.36f, color=new Color(0.16f,0.28f,0.68f) }
        };
    }
}
