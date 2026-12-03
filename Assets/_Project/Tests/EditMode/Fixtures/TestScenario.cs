using System.Collections.Generic;
using Frontline.Core;

namespace Frontline.Tests.EditMode
{
    public static class TestScenario
    {
        /// <summary>표준 부대 종류(보병 100/3, 기갑 100/3, 포병 60/2)로 시나리오를 만든다.</summary>
        public static Scenario Create(MapDef map, RulesConfig rules = null,
            int infantry = 2, int armor = 1, int artillery = 1)
        {
            var types = new List<UnitTypeDef>
            {
                new UnitTypeDef(UnitType.Infantry, "보병사단", 100, 3),
                new UnitTypeDef(UnitType.Armor, "기갑사단", 100, 3),
                new UnitTypeDef(UnitType.Artillery, "포병여단", 60, 2),
            };
            var force = new Dictionary<UnitType, int>
            {
                { UnitType.Infantry, infantry },
                { UnitType.Armor, armor },
                { UnitType.Artillery, artillery },
            };
            return new Scenario(map, types, force, rules ?? RulesConfig.Default());
        }
    }
}
