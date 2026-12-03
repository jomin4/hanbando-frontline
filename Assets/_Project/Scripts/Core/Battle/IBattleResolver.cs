namespace Frontline.Core
{
    public interface IBattleResolver
    {
        /// <summary>교전 1개를 판정한다. 상태를 바꾸지 않는다.</summary>
        BattleOutcome Resolve(GameState s, Engagement e, IRandom rng);
    }
}
