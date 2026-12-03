namespace Frontline.Core
{
    public enum Faction { Blue = 0, Red = 1 }

    public static class FactionExtensions
    {
        public static Faction Opponent(this Faction f) => f == Faction.Blue ? Faction.Red : Faction.Blue;
    }

    public enum Terrain { Plains, Mountain, City }

    public enum UnitType { Infantry, Armor, Artillery }

    public enum VictoryReason { HqCaptured, Annihilation, Score, Surrender }
}
