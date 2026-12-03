using System.Collections.Generic;

namespace Frontline.Core
{
    /// <summary>
    /// 전략 AI. 입력은 AiContext 하나뿐이다: GameState를 받지 않으므로 적 정보는 FogView로만 본다(Review Focus 4).
    /// </summary>
    public interface IStrategyAi
    {
        /// <summary>배치안(부대 id → 지역). 빠진 부대는 자동 배치에 맡긴다.</summary>
        IReadOnlyDictionary<int, int> Deploy(AiContext ctx);

        /// <summary>이번 턴 명령 묶음. 진영은 ctx.Faction.</summary>
        OrderSet Orders(AiContext ctx);
    }
}
