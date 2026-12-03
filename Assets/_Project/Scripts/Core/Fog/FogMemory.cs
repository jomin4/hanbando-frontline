using System.Collections.Generic;
using System.Linq;

namespace Frontline.Core
{
    /// <summary>한 진영의 시야·기억 추적기. 한 판에 진영당 하나를 두고 매 턴 Observe를 부른다.</summary>
    public sealed class FogMemory
    {
        // 부대 id → 마지막 목격 정보
        private readonly Dictionary<int, EnemySighting> _memory = new Dictionary<int, EnemySighting>();

        public FogMemory(Faction viewer) { Viewer = viewer; }

        public Faction Viewer { get; }

        public FogView Observe(GameState s)
        {
            var map = s.Scenario.Map;
            var rules = s.Scenario.Rules;

            var visible = new SortedSet<int>();
            foreach (var u in s.ActiveUnits(Viewer))
            {
                visible.Add(u.Region);
                foreach (int n in map.Neighbors(u.Region)) visible.Add(n);
            }

            var seen = new List<EnemySighting>();
            foreach (var u in s.ActiveUnits(Viewer.Opponent()))
                if (visible.Contains(u.Region))
                    seen.Add(new EnemySighting(u.Id, u.Type, StrengthBands.Of(u, rules), u.Region, s.Turn));

            var seenIds = new HashSet<int>(seen.Select(e => e.UnitId));
            // 보이는 지역에서 지금 안 보이는 부대의 기억(빈 지역 포함)은 낡은 정보이므로 지운다.
            foreach (int id in _memory.Where(kv => visible.Contains(kv.Value.Region) && !seenIds.Contains(kv.Key))
                                      .Select(kv => kv.Key).ToList())
                _memory.Remove(id);
            foreach (var e in seen) _memory[e.UnitId] = e; // 옛 기억은 덮어쓴다

            var remembered = _memory.Values.Where(e => !visible.Contains(e.Region))
                                    .OrderBy(e => e.UnitId).ToArray();
            return new FogView(Viewer, s.Turn, visible.ToArray(), seen.ToArray(), remembered);
        }
    }
}
