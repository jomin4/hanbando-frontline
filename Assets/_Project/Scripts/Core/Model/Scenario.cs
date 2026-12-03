using System;
using System.Collections.Generic;

namespace Frontline.Core
{
    public sealed class Scenario
    {
        public Scenario(MapDef map, IReadOnlyList<UnitTypeDef> unitTypes,
            IReadOnlyDictionary<UnitType, int> startingForce, RulesConfig rules)
        {
            Map = map ?? throw new ArgumentNullException(nameof(map));
            UnitTypes = unitTypes ?? throw new ArgumentNullException(nameof(unitTypes));
            StartingForce = startingForce ?? throw new ArgumentNullException(nameof(startingForce));
            Rules = rules ?? throw new ArgumentNullException(nameof(rules));
        }

        public MapDef Map { get; }
        public IReadOnlyList<UnitTypeDef> UnitTypes { get; }
        public IReadOnlyDictionary<UnitType, int> StartingForce { get; }
        public RulesConfig Rules { get; }

        public UnitTypeDef UnitTypeOf(UnitType t)
        {
            foreach (var d in UnitTypes)
                if (d.Type == t) return d;
            throw new ArgumentException("unknown unit type: " + t, nameof(t));
        }
    }
}
