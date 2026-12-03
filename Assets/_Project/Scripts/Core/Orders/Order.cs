using System;
using System.Collections.Generic;

namespace Frontline.Core
{
    /// <summary>한 부대에 내리는 명령. 구체 명령 5종의 공통 부모.</summary>
    public abstract class Order
    {
        protected Order(int unitId) { UnitId = unitId; }
        public int UnitId { get; }
    }

    public sealed class MoveOrder : Order
    {
        public MoveOrder(int unitId, IReadOnlyList<int> path) : base(unitId)
        {
            Path = path ?? throw new ArgumentNullException(nameof(path));
        }
        /// <summary>출발지를 제외한 이동 경로.</summary>
        public IReadOnlyList<int> Path { get; }
    }

    public sealed class DefendOrder : Order
    {
        public DefendOrder(int unitId) : base(unitId) { }
    }

    public sealed class HoldOrder : Order
    {
        public HoldOrder(int unitId) : base(unitId) { }
    }

    public sealed class ReinforceOrder : Order
    {
        public ReinforceOrder(int unitId, int amount) : base(unitId) { Amount = amount; }
        public int Amount { get; }
    }

    public sealed class ArtillerySupportOrder : Order
    {
        public ArtillerySupportOrder(int unitId, int targetRegion) : base(unitId) { TargetRegion = targetRegion; }
        public int TargetRegion { get; }
    }
}
