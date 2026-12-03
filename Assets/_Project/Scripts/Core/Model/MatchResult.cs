namespace Frontline.Core
{
    public sealed class MatchResult
    {
        public MatchResult(Faction? winner, VictoryReason reason, float blueScore, float redScore)
        {
            Winner = winner; Reason = reason; BlueScore = blueScore; RedScore = redScore;
        }

        /// <summary>null이면 무승부.</summary>
        public Faction? Winner { get; }
        public VictoryReason Reason { get; }
        public float BlueScore { get; }
        public float RedScore { get; }
    }
}
