using System;
using System.Collections.Generic;

namespace Frontline.Core
{
    /// <summary>한 부대의 이번 턴 실제 이동 계획(기획서 5.7).</summary>
    public sealed class PlannedMove
    {
        public PlannedMove(int unitId, int origin, IReadOnlyList<int> path, int destination, int entryFrom, bool stopped)
        {
            UnitId = unitId;
            Origin = origin;
            Path = path ?? throw new ArgumentNullException(nameof(path));
            Destination = destination;
            EntryFrom = entryFrom;
            Stopped = stopped;
        }

        public int UnitId { get; }
        /// <summary>턴 시작 위치.</summary>
        public int Origin { get; }
        /// <summary>실제로 지나가는 경로(출발지 제외). 정지한 기갑은 정지한 칸까지만. 마지막 칸이 Destination.</summary>
        public IReadOnlyList<int> Path { get; }
        public int Destination { get; }
        /// <summary>목적지 직전 칸. 1칸 이동이거나 첫 칸에서 정지하면 Origin.</summary>
        public int EntryFrom { get; }
        /// <summary>기갑이 2칸 이동 중 첫 칸에서 멈췄는지.</summary>
        public bool Stopped { get; }
    }
}
