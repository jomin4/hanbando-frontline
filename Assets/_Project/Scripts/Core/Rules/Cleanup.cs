using System;
using System.Collections.Generic;

namespace Frontline.Core
{
    /// <summary>턴 끝 정리: 점령, 보급, 소모, 보충, 포인트, 승리 판정 (기획서 5.5 ⑤).</summary>
    public static class Cleanup
    {
        public static CleanupReport Run(GameState s, OrderSet blue, OrderSet red, bool turnLimitReached)
        {
            if (s == null) throw new ArgumentNullException(nameof(s));
            var rules = s.Scenario.Rules;
            var map = s.Scenario.Map;

            // 1. 점령
            var captures = new List<Capture>();
            for (int r = 0; r < map.RegionCount; r++)
            {
                bool hasBlue = false, hasRed = false;
                foreach (var u in s.UnitsAt(r))
                {
                    if (u.Faction == Faction.Blue) hasBlue = true; else hasRed = true;
                }
                if (hasBlue == hasRed) continue;
                var sole = hasBlue ? Faction.Blue : Faction.Red;
                if (s.Owner(r) == sole) continue;
                s.SetOwner(r, sole);
                captures.Add(new Capture(r, sole));
            }

            // 2. 보급 갱신
            Supply.Update(s);

            // 3. 소모
            var attrition = new List<int>();
            var destroyed = new List<int>();
            foreach (var u in s.Units)
            {
                if (!u.IsActive || u.Supplied) continue;
                attrition.Add(u.Id);
                u.Strength -= rules.UnsuppliedAttrition;
                if (u.Strength <= 0)
                {
                    u.Strength = 0;
                    u.Region = -1;
                    destroyed.Add(u.Id);
                }
            }

            // 4. 보충
            var reinforcements = new List<Reinforcement>();
            foreach (var u in s.Units)
            {
                if (!u.IsActive || !u.Supplied) continue;
                var set = u.Faction == Faction.Blue ? blue : red;
                var order = set?.For(u.Id) as ReinforceOrder;
                if (order == null) continue;
                int amount = Math.Min(Math.Min(order.Amount, rules.ReinforceMaxPerOrder),
                    Math.Min(u.MaxStrength - u.Strength, s.Points(u.Faction)));
                if (amount <= 0) continue;
                u.Strength += amount;
                s.AddPoints(u.Faction, -amount);
                reinforcements.Add(new Reinforcement(u.Id, amount));
            }

            // 5. 포인트 지급
            int blueGain = 0, redGain = 0;
            for (int r = 0; r < map.RegionCount; r++)
            {
                if (map.Regions[r].Terrain != Terrain.City) continue;
                if (s.Owner(r) == Faction.Blue) blueGain += rules.CityPointsPerTurn;
                else redGain += rules.CityPointsPerTurn;
            }
            s.AddPoints(Faction.Blue, blueGain);
            s.AddPoints(Faction.Red, redGain);

            // 6. 승리 판정
            var result = Victory.Check(s, turnLimitReached);
            if (result != null) s.Result = result;

            return new CleanupReport(captures, attrition, destroyed, reinforcements, blueGain, redGain, result);
        }
    }
}
