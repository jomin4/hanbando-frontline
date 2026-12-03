using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Frontline.Core;
using NUnit.Framework;

namespace Frontline.Tests.EditMode
{
    public class RuleBasedAiTests
    {
        // ---------------------------------------------------------------- 도구

        /// <summary>배치를 마친 1턴 상태를 만든다(보급 갱신 포함). place: 부대 id → 지역.</summary>
        private static GameState Started(Scenario sc, IDictionary<int, int> place)
        {
            var s = GameState.CreateInitial(sc);
            foreach (var kv in place) TestState.Place(s, kv.Key, kv.Value);
            s.Turn = 1;
            Supply.Update(s);
            return s;
        }

        private static AiContext ContextFor(GameState s, Faction f)
            => AiContext.From(s, f, new FogMemory(f).Observe(s));

        private static IEnumerable<MoveOrder> MovesInto(OrderSet set, int region)
            => set.Orders.OfType<MoveOrder>().Where(m => m.Path[m.Path.Count - 1] == region);

        private static void AssertAllValid(GameState s, OrderSet set, string because)
        {
            foreach (var v in OrderValidator.Validate(s, set))
                Assert.AreEqual(OrderError.None, v.Error, because + ": unit " + v.UnitId);
        }

        // ---------------------------------------------------------------- 유효성

        [Test]
        public void Orders_AreAlwaysValid()
        {
            var sc = TestScenario.Create(TestMaps.MiniFront());
            for (ulong seed = 1; seed <= 20; seed++)
            {
                var ais = new IStrategyAi[] { new RuleBasedAi(seed * 7 + 1), new RuleBasedAi(seed * 7 + 2) };
                var m = new Match(sc, seed);
                foreach (var f in new[] { Faction.Blue, Faction.Red })
                {
                    var placement = ais[(int)f].Deploy(AiContext.From(m.State, f, null));
                    Assert.AreEqual(0, m.SubmitDeployment(f, placement).Count, "seed " + seed + " deploy " + f);
                }
                m.FinishDeployment();

                while (m.Phase == MatchPhase.Orders)
                {
                    foreach (var f in new[] { Faction.Blue, Faction.Red })
                    {
                        var set = ais[(int)f].Orders(AiContext.From(m.State, f, m.ViewFor(f)));
                        Assert.AreEqual(f, set.Faction);
                        AssertAllValid(m.State, set, "seed " + seed + " turn " + m.Turn + " " + f);
                        m.SubmitOrders(set);
                    }
                    m.ResolveTurn();
                }
            }
        }

        [Test]
        public void Deploy_IsValid()
        {
            var sc = TestScenario.Create(TestMaps.MiniFront());
            for (ulong seed = 1; seed <= 10; seed++)
            {
                var s = GameState.CreateInitial(sc);
                foreach (var f in new[] { Faction.Blue, Faction.Red })
                {
                    var placement = new RuleBasedAi(seed).Deploy(AiContext.From(s, f, null));
                    Assert.AreEqual(0, Deployment.Validate(s, f, placement).Count, "seed " + seed + " " + f);
                    var own = s.Units.Where(u => u.Faction == f).Select(u => u.Id).OrderBy(i => i);
                    CollectionAssert.AreEqual(own, placement.Keys.OrderBy(i => i), "every unit gets a region");
                    Deployment.Apply(s, f, placement);
                }
            }
        }

        // ---------------------------------------------------------------- 행동

        // b_hq(0) - a(1) - t(2) - r_hq(3)
        private static MapDef Corridor()
        {
            return new MapBuilder()
                .Region("b_hq", Terrain.City, Faction.Blue, hq: true)
                .Region("a", Terrain.Plains, Faction.Blue)
                .Region("t", Terrain.Plains, Faction.Red)
                .Region("r_hq", Terrain.City, Faction.Red, hq: true)
                .Edge("b_hq", "a").Edge("a", "t").Edge("t", "r_hq")
                .Build();
        }

        [Test]
        public void Attacks_WeakAdjacentEnemy()
        {
            // 부대: 청 0,1 보병 / 2 기갑, 홍 3,4 보병 / 5 기갑
            var sc = TestScenario.Create(Corridor(), infantry: 2, armor: 1, artillery: 0);
            var s = Started(sc, new Dictionary<int, int> { { 0, 0 }, { 1, 1 }, { 2, 1 }, { 3, 2 }, { 4, 3 }, { 5, 3 } });
            TestState.SetStrength(s, 3, 10);
            var ctx = ContextFor(s, Faction.Blue);
            Assert.AreEqual(StrengthBand.Weak, ctx.View.VisibleEnemies.Single().Band);

            var set = new RuleBasedAi(1).Orders(ctx);

            Assert.IsTrue(MovesInto(set, 2).Any(), "attacks the weak enemy in t");
            AssertAllValid(s, set, "attack");
        }

        [Test]
        public void Captures_AdjacentEmptyEnemyCity()
        {
            // b_hq(0) - a(1); a - c(2, 적 도시), a - e(3, 적 평지); c - r_hq(4)
            var map = new MapBuilder()
                .Region("b_hq", Terrain.City, Faction.Blue, hq: true)
                .Region("a", Terrain.Plains, Faction.Blue)
                .Region("c", Terrain.City, Faction.Red)
                .Region("e", Terrain.Plains, Faction.Red)
                .Region("r_hq", Terrain.City, Faction.Red, hq: true)
                .Edge("b_hq", "a").Edge("a", "c").Edge("a", "e").Edge("c", "r_hq").Edge("e", "r_hq")
                .Build();
            // 부대: 청 0,1 보병, 홍 2,3 보병
            var sc = TestScenario.Create(map, infantry: 2, armor: 0, artillery: 0);
            var s = Started(sc, new Dictionary<int, int> { { 0, 0 }, { 1, 1 }, { 2, 4 }, { 3, 4 } });
            var ctx = ContextFor(s, Faction.Blue);
            Assert.AreEqual(0, ctx.View.VisibleEnemies.Count, "no threat in sight");

            var set = new RuleBasedAi(1).Orders(ctx);

            var move = set.Orders.OfType<MoveOrder>().SingleOrDefault(o => o.UnitId == 1);
            Assert.IsNotNull(move, "the free unit moves");
            CollectionAssert.AreEqual(new[] { 2 }, move.Path.ToArray(), "into the empty enemy city");
            Assert.IsNull(set.For(0) as MoveOrder, "the HQ guard stays");
            AssertAllValid(s, set, "capture");
        }

        [Test]
        public void KeepsHqGuarded()
        {
            // b_hq(0) 옆에 적이 있는 x(1)와 빈 적 도시 c(2). x - r_hq(3), c - r_hq
            var map = new MapBuilder()
                .Region("b_hq", Terrain.City, Faction.Blue, hq: true)
                .Region("x", Terrain.Plains, Faction.Red)
                .Region("c", Terrain.City, Faction.Red)
                .Region("r_hq", Terrain.City, Faction.Red, hq: true)
                .Edge("b_hq", "x").Edge("b_hq", "c").Edge("x", "r_hq").Edge("c", "r_hq")
                .Build();
            // 부대: 청 0,1 보병, 홍 2,3 보병. 청 1은 미배치(=없음)
            var sc = TestScenario.Create(map, infantry: 2, armor: 0, artillery: 0);
            foreach (int weak in new[] { 100, 10 })
            {
                var s = Started(sc, new Dictionary<int, int> { { 0, 0 }, { 2, 1 }, { 3, 3 } });
                TestState.SetStrength(s, 2, weak);
                var ctx = ContextFor(s, Faction.Blue);
                Assert.AreEqual(1, ctx.View.VisibleEnemies.Count);

                var set = new RuleBasedAi(1).Orders(ctx);

                Assert.IsNull(set.For(0) as MoveOrder, "the last unit in the HQ stays (enemy strength " + weak + ")");
                AssertAllValid(s, set, "guard");
            }
        }

        [Test]
        public void Reinforces_WhenWeakAndSupplied()
        {
            var sc = TestScenario.Create(Corridor(), infantry: 2, armor: 1, artillery: 0);
            var s = Started(sc, new Dictionary<int, int> { { 0, 0 }, { 1, 1 }, { 3, 3 }, { 4, 3 }, { 5, 3 } });
            TestState.SetStrength(s, 1, 40);
            s.AddPoints(Faction.Blue, 10);
            Assert.IsTrue(s.Unit(1).Supplied);

            var set = new RuleBasedAi(1).Orders(ContextFor(s, Faction.Blue));

            var r = set.For(1) as ReinforceOrder;
            Assert.IsNotNull(r, "the weak supplied unit reinforces");
            Assert.AreEqual(10, r.Amount, "limited by the available points");
            AssertAllValid(s, set, "reinforce");
        }

        [Test]
        public void SameSeedAndContext_SameOrders()
        {
            var sc = TestScenario.Create(TestMaps.MiniFront());
            var m = new Match(sc, 3);
            m.FinishDeployment();
            var ctx = AiContext.From(m.State, Faction.Blue, m.ViewFor(Faction.Blue));

            var a = new RuleBasedAi(42).Orders(ctx);
            var b = new RuleBasedAi(42).Orders(ctx);

            Assert.AreEqual(Describe(a), Describe(b));
        }

        private static string Describe(OrderSet set)
        {
            return string.Join(";", set.Orders.Select(o =>
            {
                switch (o)
                {
                    case MoveOrder m: return o.UnitId + ">" + string.Join(",", m.Path);
                    case ReinforceOrder r: return o.UnitId + "+" + r.Amount;
                    case ArtillerySupportOrder a: return o.UnitId + "@" + a.TargetRegion;
                    default: return o.UnitId + ":" + o.GetType().Name;
                }
            }));
        }

        // ---------------------------------------------------------------- 안개 (Review Focus 4)

        [Test]
        public void Ai_ReceivesOnlyAiContext()
        {
            foreach (var method in typeof(IStrategyAi).GetMethods())
            {
                var ps = method.GetParameters();
                Assert.AreEqual(1, ps.Length, method.Name);
                Assert.AreEqual(typeof(AiContext), ps[0].ParameterType, method.Name);
            }

            var forbidden = new[] { typeof(GameState), typeof(Match), typeof(FogMemory) };
            const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance |
                                     BindingFlags.Static | BindingFlags.DeclaredOnly;
            foreach (var type in new[] { typeof(RuleBasedAi), typeof(PassiveAi) })
            {
                foreach (var field in type.GetFields(all))
                    CollectionAssert.DoesNotContain(forbidden, field.FieldType, type.Name + "." + field.Name);
                foreach (var prop in type.GetProperties(all))
                    CollectionAssert.DoesNotContain(forbidden, prop.PropertyType, type.Name + "." + prop.Name);
                foreach (MethodBase method in type.GetMethods(all).Cast<MethodBase>().Concat(type.GetConstructors(all)))
                    foreach (var p in method.GetParameters())
                        CollectionAssert.DoesNotContain(forbidden, p.ParameterType, type.Name + "." + method.Name);
            }

            // 공개 표면으로는 GameState를 꺼낼 수 없다.
            foreach (var prop in typeof(AiContext).GetProperties(BindingFlags.Public | BindingFlags.Instance))
                Assert.AreNotEqual(typeof(GameState), prop.PropertyType, "AiContext." + prop.Name);
        }

        [Test]
        public void Context_HasNoEnemyInfoOutsideView()
        {
            var sc = TestScenario.Create(Corridor(), infantry: 2, armor: 1, artillery: 0);
            // 홍 3은 a 옆 t(보임), 홍 4·5는 r_hq(안 보임)
            var s = Started(sc, new Dictionary<int, int> { { 0, 0 }, { 1, 1 }, { 2, 1 }, { 3, 2 }, { 4, 3 }, { 5, 3 } });
            s.AddPoints(Faction.Red, 50);

            var ctx = ContextFor(s, Faction.Blue);

            Assert.AreEqual(Faction.Blue, ctx.Faction);
            Assert.AreEqual(1, ctx.Turn);
            Assert.IsTrue(ctx.OwnUnits.All(u => u.Faction == Faction.Blue));
            CollectionAssert.AreEqual(new[] { 0, 1, 2 }, ctx.OwnUnits.Select(u => u.Id).ToArray());
            Assert.IsFalse(ctx.OwnUnits.Any(u => ReferenceEquals(u, s.Unit(u.Id))), "own units are copies");
            CollectionAssert.AreEqual(Enumerable.Range(0, 4).Select(s.Owner).ToArray(), ctx.Owners.ToArray());
            CollectionAssert.AreEqual(new[] { 3 }, ctx.View.VisibleEnemies.Select(e => e.UnitId).ToArray());

            // AI가 명령 검사에 쓰는 내부 상태에도 적 부대·포인트는 없다.
            var hidden = ctx.ValidationState;
            Assert.AreEqual(0, hidden.ActiveUnits(Faction.Red).Count);
            Assert.IsTrue(hidden.Units.Where(u => u.Faction == Faction.Red).All(u => u.Strength == 0 && u.Region == -1));
            Assert.AreEqual(0, hidden.Points(Faction.Red));
            Assert.AreEqual(3, hidden.ActiveUnits(Faction.Blue).Count);

            Assert.Throws<ArgumentNullException>(() => AiContext.From(s, Faction.Blue, null), "view required after deployment");
            Assert.Throws<ArgumentException>(() => AiContext.From(s, Faction.Blue, new FogMemory(Faction.Red).Observe(s)));
        }

        [Test]
        public void PassiveAi_DoesNothing()
        {
            var sc = TestScenario.Create(TestMaps.MiniFront());
            var m = new Match(sc, 1);
            var ai = new PassiveAi();
            Assert.AreEqual(0, ai.Deploy(AiContext.From(m.State, Faction.Red, null)).Count);
            m.FinishDeployment();
            var set = ai.Orders(AiContext.From(m.State, Faction.Red, m.ViewFor(Faction.Red)));
            Assert.AreEqual(Faction.Red, set.Faction);
            Assert.AreEqual(0, set.Orders.Count);
        }
    }
}
