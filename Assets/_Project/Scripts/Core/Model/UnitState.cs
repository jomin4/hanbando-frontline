namespace Frontline.Core
{
    public sealed class UnitState
    {
        internal UnitState(int id, Faction faction, UnitType type, int maxStrength)
        {
            Id = id; Faction = faction; Type = type; MaxStrength = maxStrength;
            Strength = maxStrength;
            Region = -1;
            Supplied = true;
        }

        public int Id { get; }
        public Faction Faction { get; }
        public UnitType Type { get; }
        public int MaxStrength { get; }
        public int Strength { get; internal set; }
        /// <summary>-1 = 미배치 또는 소멸.</summary>
        public int Region { get; internal set; }
        public bool Supplied { get; internal set; }

        public bool IsAlive => Strength > 0;
        public bool IsActive => IsAlive && Region >= 0;

        internal UnitState Clone()
        {
            return new UnitState(Id, Faction, Type, MaxStrength)
            {
                Strength = Strength, Region = Region, Supplied = Supplied,
            };
        }
    }
}
