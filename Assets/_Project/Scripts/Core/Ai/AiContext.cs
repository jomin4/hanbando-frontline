using System;
using System.Collections.Generic;

namespace Frontline.Core
{
    /// <summary>
    /// AI가 한 번의 결정에 받는 정보 스냅샷. 자기 부대(복사본), 지역 소유(공개 정보), 자기 포인트, 그리고 안개 시야.
    /// 적 부대 정보는 View로만 들어온다(Review Focus 4).
    /// </summary>
    public sealed class AiContext
    {
        private AiContext(Scenario scenario, Faction faction, int turn, UnitState[] ownUnits, Faction[] owners,
            int points, FogView view, GameState validationState)
        {
            Scenario = scenario;
            Faction = faction;
            Turn = turn;
            OwnUnits = ownUnits;
            Owners = owners;
            Points = points;
            View = view;
            ValidationState = validationState;
        }

        public Scenario Scenario { get; }
        public Faction Faction { get; }
        /// <summary>배치 중 0.</summary>
        public int Turn { get; }
        /// <summary>자기 진영 부대 전부(미배치·소멸 포함)의 복사본, id 오름차순.</summary>
        public IReadOnlyList<UnitState> OwnUnits { get; }
        /// <summary>지역 id → 소유 진영.</summary>
        public IReadOnlyList<Faction> Owners { get; }
        public int Points { get; }
        public FogView View { get; }

        /// <summary>
        /// 명령·배치 검사용 상태. 원래 상태의 복사본에서 적 부대를 모두 지우고(전력 0, 위치 -1) 적 포인트를 0으로 했다.
        /// OrderValidator와 Deployment.Validate는 적 부대를 보지 않으므로 결과가 원래 상태와 같다.
        /// </summary>
        internal GameState ValidationState { get; }

        /// <param name="view">진영 f의 안개 시야. 배치 단계(Turn 0)에는 null이면 빈 시야를 쓴다.</param>
        public static AiContext From(GameState s, Faction f, FogView view)
        {
            if (s == null) throw new ArgumentNullException(nameof(s));
            if (view == null)
            {
                if (s.Turn != 0) throw new ArgumentNullException(nameof(view), "a fog view is required after deployment");
                view = new FogView(f, s.Turn, new int[0], new EnemySighting[0], new EnemySighting[0]);
            }
            else if (view.Viewer != f)
            {
                throw new ArgumentException("fog view belongs to " + view.Viewer + ", not " + f, nameof(view));
            }

            var hidden = s.Clone();
            var enemy = f.Opponent();
            var own = new List<UnitState>();
            foreach (var u in hidden.Units)
            {
                if (u.Faction == f) { own.Add(u); continue; }
                u.Strength = 0;
                u.Region = -1;
                u.Supplied = false;
            }
            hidden.AddPoints(enemy, -hidden.Points(enemy));

            var owners = new Faction[s.Scenario.Map.RegionCount];
            for (int r = 0; r < owners.Length; r++) owners[r] = s.Owner(r);

            return new AiContext(s.Scenario, f, s.Turn, own.ToArray(), owners, s.Points(f), view, hidden);
        }
    }
}
