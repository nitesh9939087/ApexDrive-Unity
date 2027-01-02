using System;

namespace ApexDrive
{
    /// <summary>What somebody shows of his car besides driving it: open doors, lamps, light under the car, horn. 16 bits, as they go over the net.</summary>
    [Serializable]
    public struct CarShow : IEquatable<CarShow>
    {
        public ushort bits; public CarShow(int b) { bits = (ushort)b; }
        bool Get(int i) => (bits >> i & 1) != 0; void Set(int i, bool on) { if (on) bits |= (ushort)(1 << i); else bits &= (ushort)~(1 << i); }
        public bool Doors { get => Get(0); set => Set(0, value); }
        public bool Bonnet { get => Get(1); set => Set(1, value); }
        public bool Tail { get => Get(2); set => Set(2, value); }
        public bool Hazards { get => Get(3); set => Set(3, value); }
        /// <summary>0 the car decides, 1 off, 2 low, 3 high.</summary>
        public int Lights { get => bits >> 4 & 3; set => bits = (ushort)(bits & ~(3 << 4) | (value & 3) << 4); }
        /// <summary>Light under the car: 0 none, else a colour, 1 to 7.</summary>
        public int Glow { get => bits >> 6 & 7; set => bits = (ushort)(bits & ~(7 << 6) | (value & 7) << 6); }
        public bool EngineOff { get => Get(9); set => Set(9, value); }
        public bool Horn { get => Get(10); set => Set(10, value); }
        public bool Reverse { get => Get(11); set => Set(11, value); }
        /// <summary>The blue and red lights of police and ambulance, with the siren.</summary>
        public bool Siren { get => Get(12); set => Set(12, value); }
        /// <summary>The sign on the roof of a taxi shines: nobody sits in it.</summary>
        public bool Free { get => Get(13); set => Set(13, value); }
        public bool Open => (bits & 7) != 0;
        public bool Equals(CarShow o) => o.bits == bits; public override bool Equals(object o) => o is CarShow s && s.bits == bits; public override int GetHashCode() => bits;
    }
}
