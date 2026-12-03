using System.Collections.Generic;
using System.Linq;
using Frontline.Core;
using NUnit.Framework;

namespace Frontline.Tests.EditMode
{
    public class SimulationTests
    {
        private static Scenario MiniFront() => TestScenario.Create(TestMaps.MiniFront());

        [Test]
        public void AiVsAi_AlwaysFinishes()
        {
            var sc = MiniFront();
            for (ulong seed = 1; seed <= 50; seed++)
            {
                int lastTurn = 0, calls = 0;
                var result = Simulation.Run(sc, new RuleBasedAi(seed * 2), new RuleBasedAi(seed * 2 + 1), seed,
                    s => { lastTurn = s.Turn; calls++; });

                Assert.IsNotNull(result, "seed " + seed);
                Assert.LessOrEqual(lastTurn, sc.Rules.MaxTurns, "seed " + seed);
                Assert.AreEqual(lastTurn, calls, "afterTurn runs once per resolved turn (seed " + seed + ")");
            }
        }

        [Test]
        public void Invariants_HoldEveryTurn()
        {
            var sc = MiniFront();
            int checkedTurns = 0;
            for (ulong seed = 1; seed <= 20; seed++)
            {
                var pairs = new[]
                {
                    new IStrategyAi[] { new RuleBasedAi(seed), new RuleBasedAi(seed + 100) },
                    new IStrategyAi[] { new RuleBasedAi(seed), new PassiveAi() },
                    new IStrategyAi[] { new PassiveAi(), new RuleBasedAi(seed) },
                };
                foreach (var pair in pairs)
                {
                    Simulation.Run(sc, pair[0], pair[1], seed, s =>
                    {
                        string at = "seed " + seed + " turn " + s.Turn + ": ";
                        checkedTurns++;
                        Invariants.Check(sc, s, at);
                    });
                }
            }
            Assert.Greater(checkedTurns, 0);
        }

        [Test]
        public void RuleBasedBeatsPassive()
        {
            var sc = MiniFront();
            int wins = 0;
            var table = new List<string>();
            for (ulong seed = 0; seed < 10; seed++)
            {
                var side = seed % 2 == 0 ? Faction.Blue : Faction.Red;
                var ai = new RuleBasedAi(seed + 1);
                var result = side == Faction.Blue
                    ? Simulation.Run(sc, ai, new PassiveAi(), seed)
                    : Simulation.Run(sc, new PassiveAi(), ai, seed);
                bool win = result.Winner == side;
                if (win) wins++;
                table.Add("seed " + seed + " " + side + ": " + (result.Winner?.ToString() ?? "draw") + " " +
                          result.Reason + " " + result.BlueScore + "-" + result.RedScore);
            }
            TestContext.WriteLine(string.Join("\n", table));
            Assert.GreaterOrEqual(wins, 8, string.Join("\n", table));
        }

        [Test]
        public void SameSeed_SameResult()
        {
            var sc = MiniFront();
            foreach (ulong seed in new ulong[] { 3, 17 })
            {
                var a = RunAndCapture(sc, seed, out var ra);
                var b = RunAndCapture(sc, seed, out var rb);

                Assert.AreEqual(ra.Winner, rb.Winner);
                Assert.AreEqual(ra.Reason, rb.Reason);
                Assert.AreEqual(ra.BlueScore, rb.BlueScore);
                Assert.AreEqual(ra.RedScore, rb.RedScore);
                CollectionAssert.AreEqual(a, b, "final state");
            }
        }

        private static List<string> RunAndCapture(Scenario sc, ulong seed, out MatchResult result)
        {
            var turns = new List<string>();
            result = Simulation.Run(sc, new RuleBasedAi(seed), new RuleBasedAi(seed + 1), seed, s =>
            {
                var parts = new List<string> { "t" + s.Turn, "p" + s.Points(Faction.Blue) + "/" + s.Points(Faction.Red) };
                parts.AddRange(s.Units.Select(u => u.Id + ":" + u.Region + ":" + u.Strength + ":" + u.Supplied));
                parts.AddRange(Enumerable.Range(0, sc.Map.RegionCount).Select(r => "o" + r + "=" + s.Owner(r)));
                turns.Add(string.Join(" ", parts));
            });
            return turns;
        }
    }
}
