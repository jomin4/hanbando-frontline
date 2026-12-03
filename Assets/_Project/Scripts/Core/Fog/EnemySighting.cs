namespace Frontline.Core
{
    /// <summary>적 부대 목격 정보. 값만 복사해 GameState/UnitState를 참조하지 않는다.</summary>
    public readonly struct EnemySighting
    {
        public EnemySighting(int unitId, UnitType type, StrengthBand band, int region, int turnSeen)
        {
            UnitId = unitId; Type = type; Band = band; Region = region; TurnSeen = turnSeen;
        }

        public int UnitId { get; }
        public UnitType Type { get; }
        public StrengthBand Band { get; }
        public int Region { get; }
        public int TurnSeen { get; }
    }
}
