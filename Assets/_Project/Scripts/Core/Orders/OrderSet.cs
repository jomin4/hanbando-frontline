using System;
using System.Collections.Generic;

namespace Frontline.Core
{
    /// <summary>한 진영이 한 턴에 제출하는 명령 묶음.</summary>
    public sealed class OrderSet
    {
        private readonly List<Order> _orders;

        public OrderSet(Faction faction, IEnumerable<Order> orders)
        {
            if (orders == null) throw new ArgumentNullException(nameof(orders));
            Faction = faction;
            _orders = new List<Order>(orders);
        }

        public Faction Faction { get; }
        public IReadOnlyList<Order> Orders => _orders;

        /// <summary>해당 부대의 첫 명령. 없으면 null.</summary>
        public Order For(int unitId)
        {
            foreach (var o in _orders)
                if (o.UnitId == unitId) return o;
            return null;
        }

        public static OrderSet Empty(Faction f) => new OrderSet(f, new Order[0]);
    }
}
