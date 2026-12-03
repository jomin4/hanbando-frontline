using System;
using System.Collections.Generic;

namespace Frontline.Core
{
    /// <summary>교전 종류. 정렬 시 같은 위치면 이 순서를 따른다.</summary>
    public enum EngagementKind { Attack, BorderMeeting, SimultaneousEntry }

    /// <summary>교전에 참가하는 부대 1개.</summary>
    public sealed class Participant
    {
        public Participant(int unitId, int origin, bool isSupport, bool fortified, bool crossesRiver)
        {
            UnitId = unitId; Origin = origin; IsSupport = isSupport; Fortified = fortified; CrossesRiver = crossesRiver;
        }

        public int UnitId { get; }
        /// <summary>턴 시작 위치.</summary>
        public int Origin { get; }
        /// <summary>포격 지원으로 들어온 포병.</summary>
        public bool IsSupport { get; }
        /// <summary>방어자이고 이번 턴 방어 명령.</summary>
        public bool Fortified { get; }
        /// <summary>방어하지 않는 측(공격 측, 동시 진입 양측)으로 강을 건너 들어옴. 방어 측 합류·지원·국경 조우전은 false.</summary>
        public bool CrossesRiver { get; }
    }

    /// <summary>교전의 한 진영 측.</summary>
    public sealed class EngagementSide
    {
        public EngagementSide(Faction faction, bool isDefender, IReadOnlyList<Participant> participants)
        {
            Faction = faction;
            IsDefender = isDefender;
            Participants = participants ?? throw new ArgumentNullException(nameof(participants));
        }

        public Faction Faction { get; }
        public bool IsDefender { get; }
        /// <summary>부대 id 오름차순.</summary>
        public IReadOnlyList<Participant> Participants { get; }
    }

    /// <summary>
    /// 한 턴에 생기는 교전 1개(기획서 5.6, 5.7). 국경 조우전은 Region = -1, BorderBlue/BorderRed = 각 진영 이동 부대의 출발지,
    /// 지형은 평지. 지역 교전은 BorderBlue = BorderRed = -1, 지형은 그 지역 지형.
    /// </summary>
    public sealed class Engagement
    {
        public Engagement(int id, EngagementKind kind, int region, int borderBlue, int borderRed,
            Terrain battleTerrain, EngagementSide blue, EngagementSide red)
        {
            if (blue == null) throw new ArgumentNullException(nameof(blue));
            if (red == null) throw new ArgumentNullException(nameof(red));
            if (blue.Faction != Faction.Blue || red.Faction != Faction.Red)
                throw new ArgumentException("sides must be (Blue, Red)");
            Id = id; Kind = kind; Region = region; BorderBlue = borderBlue; BorderRed = borderRed;
            BattleTerrain = battleTerrain; Blue = blue; Red = red;
        }

        public int Id { get; }
        public EngagementKind Kind { get; }
        public int Region { get; }
        public int BorderBlue { get; }
        public int BorderRed { get; }
        public Terrain BattleTerrain { get; }
        public EngagementSide Blue { get; }
        public EngagementSide Red { get; }

        public EngagementSide Side(Faction f) => f == Faction.Blue ? Blue : Red;
    }
}
