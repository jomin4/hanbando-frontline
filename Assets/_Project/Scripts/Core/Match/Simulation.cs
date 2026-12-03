using System;

namespace Frontline.Core
{
    /// <summary>화면 없는 AI 대 AI 매치. 테스트·밸런스 확인용.</summary>
    public static class Simulation
    {
        /// <summary>
        /// 배치(청 → 홍) → FinishDeployment → 턴마다 양측 Orders(각자 자기 시야의 AiContext) → ResolveTurn → afterTurn,
        /// 끝날 때까지. 잘못된 배치·명령은 Match가 하듯 버려진다(배치는 자동 배치, 명령은 대기).
        /// AI가 null이나 상대 진영의 명령을 돌려주면 InvalidOperationException.
        /// </summary>
        /// <param name="seed">매치 난수 시드. AI의 시드는 각 AI가 따로 가진다.</param>
        /// <param name="afterTurn">매 턴 해석 직후의 상태. 상태를 바꾸면 안 된다.</param>
        public static MatchResult Run(Scenario s, IStrategyAi blue, IStrategyAi red, ulong seed,
            Action<GameState> afterTurn = null)
        {
            if (s == null) throw new ArgumentNullException(nameof(s));
            if (blue == null) throw new ArgumentNullException(nameof(blue));
            if (red == null) throw new ArgumentNullException(nameof(red));

            var match = new Match(s, seed);
            var ais = new[] { blue, red };
            var factions = new[] { Faction.Blue, Faction.Red };

            foreach (var f in factions)
            {
                var placement = ais[(int)f].Deploy(AiContext.From(match.State, f, null))
                                ?? throw new InvalidOperationException(f + " AI returned no deployment");
                if (placement.Count > 0) match.SubmitDeployment(f, placement);
            }
            match.FinishDeployment();

            // Match는 MaxTurns 턴째 해석에서 반드시 끝난다. 그보다 길어지면 규칙 버그이므로 멈춘다.
            int maxTurns = s.Rules.MaxTurns;
            for (int i = 0; i < maxTurns && match.Phase == MatchPhase.Orders; i++)
            {
                foreach (var f in factions)
                {
                    var orders = ais[(int)f].Orders(AiContext.From(match.State, f, match.ViewFor(f)));
                    if (orders == null || orders.Faction != f)
                        throw new InvalidOperationException(f + " AI returned no orders or orders for the other faction");
                    match.SubmitOrders(orders);
                }
                match.ResolveTurn();
                afterTurn?.Invoke(match.State);
            }
            if (match.Phase != MatchPhase.Finished)
                throw new InvalidOperationException("match did not finish within " + maxTurns + " turns");
            return match.State.Result;
        }
    }
}
