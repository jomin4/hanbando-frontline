namespace Frontline.Core
{
    public sealed class UnitTypeDef
    {
        public UnitTypeDef(UnitType type, string name, int maxStrength, int battalionCount)
        {
            Type = type; Name = name; MaxStrength = maxStrength; BattalionCount = battalionCount;
        }

        public UnitType Type { get; }
        public string Name { get; }
        public int MaxStrength { get; }
        public int BattalionCount { get; }
    }
}
