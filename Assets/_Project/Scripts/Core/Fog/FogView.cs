using System.Collections.Generic;

namespace Frontline.Core
{
    /// <summary>한 진영이 한 시점에 알 수 있는 정보의 불변 스냅샷. AI와 화면은 적 정보를 이것으로만 받는다.</summary>
    public sealed class FogView
    {
        private readonly HashSet<int> _visible;

        internal FogView(Faction viewer, int turn, int[] visibleRegions,
            EnemySighting[] visibleEnemies, EnemySighting[] rememberedEnemies)
        {
            Viewer = viewer;
            Turn = turn;
            VisibleRegions = visibleRegions;
            _visible = new HashSet<int>(visibleRegions);
            VisibleEnemies = visibleEnemies;
            RememberedEnemies = rememberedEnemies;
        }

        public Faction Viewer { get; }
        public int Turn { get; }
        /// <summary>오름차순.</summary>
        public IReadOnlyCollection<int> VisibleRegions { get; }
        /// <summary>부대 id 오름차순.</summary>
        public IReadOnlyList<EnemySighting> VisibleEnemies { get; }
        /// <summary>지금 안 보이는 지역의 마지막 목격 정보. 부대 id 오름차순.</summary>
        public IReadOnlyList<EnemySighting> RememberedEnemies { get; }

        public bool IsVisible(int region) => _visible.Contains(region);
    }
}
