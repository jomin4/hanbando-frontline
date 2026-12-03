using System.Collections.Generic;

namespace Frontline.Core
{
    /// <summary>아무것도 하지 않는 AI: 배치는 자동 배치에 맡기고, 명령은 내지 않는다(전부 대기).</summary>
    public sealed class PassiveAi : IStrategyAi
    {
        public IReadOnlyDictionary<int, int> Deploy(AiContext ctx) => new Dictionary<int, int>();

        public OrderSet Orders(AiContext ctx) => OrderSet.Empty(ctx.Faction);
    }
}
