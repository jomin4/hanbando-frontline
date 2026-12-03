using System;
using System.Collections.Generic;
using Frontline.Core;
using Frontline.Tests.EditMode;
using NUnit.Framework;

namespace Frontline.Tests.EditModeUnity
{
    /// <summary>실제 28지역 지도에서의 AI 대 AI 시뮬레이션. Core 테스트와 같은 불변식 검사(Fixtures/Invariants)를 쓴다.</summary>
    public class DefaultScenarioSimulationTests
    {
        [Test]
        public void AiVsAi_TwentySeeds_FinishWithInvariants()
        {
            var sc = DefaultScenarioTests.LoadDefault();
            var failures = new List<string>();
            var finished = new List<string>();
            int checkedTurns = 0;
            for (ulong seed = 1; seed <= 20; seed++)
            {
                var pairs = new (string name, IStrategyAi blue, IStrategyAi red)[]
                {
                    ("RB(" + seed + ") vs RB(" + (seed + 100) + ")", new RuleBasedAi(seed), new RuleBasedAi(seed + 100)),
                    ("RB(" + seed + ") vs Passive", new RuleBasedAi(seed), new PassiveAi()),
                    ("Passive vs RB(" + seed + ")", new PassiveAi(), new RuleBasedAi(seed)),
                };
                foreach (var (name, blue, red) in pairs)
                {
                    // afterTurn의 s.Turn은 이미 다음 턴으로 넘어가 있으므로, 해석한 턴 수를 따로 센다(턴은 1부터 차례로).
                    int resolved = 0;
                    bool inCheck = false;
                    string label = "seed " + seed + " " + name;
                    try
                    {
                        var result = Simulation.Run(sc, blue, red, seed, s =>
                        {
                            resolved++;
                            checkedTurns++;
                            inCheck = true;
                            Invariants.Check(sc, s, label + " after turn " + resolved + ": ");
                            inCheck = false;
                        });
                        Assert.IsNotNull(result, label);
                        Assert.LessOrEqual(resolved, sc.Rules.MaxTurns, label);
                        finished.Add(label + ": " + (result.Winner?.ToString() ?? "draw") + " " + result.Reason + " " +
                                     result.BlueScore + "-" + result.RedScore + " (" + resolved + " turns)");
                    }
                    catch (Exception ex)
                    {
                        // 첫 실패에서 멈추지 않고 모든 시드의 실패를 모은다(시드·턴 보고용).
                        string where = inCheck
                            ? "invariant broken after turn " + resolved
                            : "threw during turn " + (resolved + 1);
                        failures.Add(label + ", " + where + ": " + ex.GetType().Name + ": " + ex.Message.Trim());
                    }
                }
            }
            TestContext.WriteLine(string.Join("\n", finished));
            Assert.Greater(checkedTurns, 0);
            Assert.IsEmpty(failures, failures.Count + " of 60 runs failed:\n" + string.Join("\n", failures));
        }

        [Test]
        public void RuleBasedBeatsPassive_OnKorea28()
        {
            var sc = DefaultScenarioTests.LoadDefault();
            int wins = 0;
            var table = new List<string>();
            for (ulong seed = 0; seed < 10; seed++)
            {
                var side = seed % 2 == 0 ? Faction.Blue : Faction.Red; // 진영 번갈아
                var ai = new RuleBasedAi(seed + 1);
                var result = side == Faction.Blue
                    ? Simulation.Run(sc, ai, new PassiveAi(), seed)
                    : Simulation.Run(sc, new PassiveAi(), ai, seed);
                if (result.Winner == side) wins++;
                table.Add("seed " + seed + " RB as " + side + ": " + (result.Winner?.ToString() ?? "draw") + " " +
                          result.Reason + " " + result.BlueScore + "-" + result.RedScore);
            }
            TestContext.WriteLine("wins " + wins + "/10\n" + string.Join("\n", table));
            Assert.GreaterOrEqual(wins, 8, string.Join("\n", table));
        }
    }
}
