using System;
using Frontline.Core;

namespace Frontline.Presentation.Strategy
{
    /// <summary>전략 세션 설정. 메인 메뉴가 만들어 StrategyScreen.NextOptions로 넘긴다.</summary>
    public sealed class SessionOptions
    {
        /// <summary>플레이어 진영. null이면 Seed로 무작위 선택.</summary>
        public Faction? PlayerFaction { get; set; }
        /// <summary>양쪽 모두 AI(관전·시험용). Tick 한 번에 단계 하나씩 바로 진행한다.</summary>
        public bool BothAi { get; set; }
        /// <summary>매치·AI·진영 선택 난수의 시드.</summary>
        public ulong Seed { get; set; }

        /// <summary>시간 기반 새 시드(메인 메뉴, 다시 하기, 설정 없이 연 Strategy 씬).</summary>
        public static ulong NewSeed() => (ulong)DateTime.UtcNow.Ticks;
    }
}
