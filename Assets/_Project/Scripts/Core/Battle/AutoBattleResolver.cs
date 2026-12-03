using System;
using System.Collections.Generic;

namespace Frontline.Core
{
    /// <summary>자동 전투 판정(기획서 5.9).</summary>
    public sealed class AutoBattleResolver : IBattleResolver
    {
        public BattleOutcome Resolve(GameState s, Engagement e, IRandom rng)
        {
            var rules = s.Scenario.Rules;
            // 청군 측을 먼저, 홍군 측을 다음에 뽑는다.
            double blueFactor = RandomFactor(rules, rng.NextDouble());
            double redFactor = RandomFactor(rules, rng.NextDouble());
            float bluePower = SidePower(s, e, Faction.Blue, blueFactor);
            float redPower = SidePower(s, e, Faction.Red, redFactor);

            Faction winner;
            if (bluePower > redPower) winner = Faction.Blue;
            else if (redPower > bluePower) winner = Faction.Red;
            else if (e.Kind == EngagementKind.Attack) winner = e.Blue.IsDefender ? Faction.Blue : Faction.Red;
            else winner = rng.NextDouble() < 0.5 ? Faction.Blue : Faction.Red;

            float winPower = winner == Faction.Blue ? bluePower : redPower;
            float losePower = winner == Faction.Blue ? redPower : bluePower;

            double winnerPct, loserPct, ratio;
            if (losePower <= 0f)
            {
                // 진 쪽 전투력 0: 이긴 쪽 손실 0%, 진 쪽은 상한, ratio는 무한대.
                ratio = double.PositiveInfinity;
                winnerPct = 0;
                loserPct = rules.LoserLossPercentMax;
            }
            else
            {
                ratio = Math.Max(1.0, (double)winPower / losePower);
                winnerPct = rules.WinnerLossPercentBase / ratio;
                loserPct = Math.Min(rules.LoserLossPercentBase * ratio, rules.LoserLossPercentMax);
            }

            var losses = new Dictionary<int, int>();
            foreach (var f in new[] { Faction.Blue, Faction.Red })
            {
                double pct = f == winner ? winnerPct : loserPct;
                foreach (var p in e.Side(f).Participants)
                {
                    double pp = p.IsSupport ? pct * rules.SupportLossFactor : pct;
                    int loss = (int)Math.Round(s.Unit(p.UnitId).Strength * pp / 100.0, MidpointRounding.AwayFromZero);
                    losses[p.UnitId] = loss;
                }
            }
            return new BattleOutcome(winner, losses, (float)ratio);
        }

        private static double RandomFactor(RulesConfig r, double draw)
            => r.RandomMin + (r.RandomMax - r.RandomMin) * draw;

        /// <summary>측 전투력 = Σ(전력 × 평균 상성 × 보정) × 무작위 계수.</summary>
        public static float SidePower(GameState s, Engagement e, Faction side, double randomFactor)
        {
            var rules = s.Scenario.Rules;
            var mine = e.Side(side);
            var foes = e.Side(side.Opponent());

            double foeStrength = 0;
            foreach (var q in foes.Participants) foeStrength += s.Unit(q.UnitId).Strength;

            double sum = 0;
            foreach (var p in mine.Participants)
            {
                var u = s.Unit(p.UnitId);
                double avg = 0;
                if (foes.Participants.Count > 0)
                {
                    if (foeStrength > 0)
                    {
                        foreach (var q in foes.Participants)
                        {
                            var t = s.Unit(q.UnitId);
                            avg += t.Strength * rules.Coefficient(u.Type, t.Type, e.BattleTerrain);
                        }
                        avg /= foeStrength;
                    }
                    else
                    {
                        // 상대 전력 합이 0이면 가중치가 없으므로 단순 평균.
                        foreach (var q in foes.Participants)
                            avg += rules.Coefficient(u.Type, s.Unit(q.UnitId).Type, e.BattleTerrain);
                        avg /= foes.Participants.Count;
                    }
                }
                else avg = 1.0; // 상대가 없는 교전은 정의되지 않음; 상성 보정 없음으로 취급.

                double c = u.Strength * avg;
                bool rough = e.BattleTerrain == Terrain.Mountain || e.BattleTerrain == Terrain.City;
                if (mine.IsDefender && rough) c *= 1.0 + rules.TerrainDefenseBonus;
                if (p.Fortified) c *= 1.0 + rules.FortifyBonus;
                if (p.CrossesRiver) c *= 1.0 - rules.RiverAttackPenalty;
                if (!u.Supplied) c *= 1.0 - rules.UnsuppliedPowerPenalty;
                sum += c;
            }
            return (float)(sum * randomFactor);
        }
    }
}
