using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Frontline.Core;

namespace Frontline.Tests.EditMode
{
    public class OutcomeApplierTests
    {
        // 부대(보병 4, 기갑 1, 포병 1): 청 0~3 보병 / 4 기갑 / 5 포병, 홍 6~9 보병 / 10 기갑 / 11 포병
        private const int B0 = 0, B1 = 1, B2 = 2, B3 = 3, BArt = 5;
        private const int R0 = 6, R1 = 7, R2 = 8, R3 = 9, RArm = 10, RArt = 11;

        // ---------------------------------------------------------------- 지도

        // 기본 지도: bhq0(청 사령부) ba1 bb2 (청), fr3 rx4 rhq5(홍 사령부) (홍)
        // 간선: bhq-ba, bhq-bb, ba-bb, ba-fr, bb-fr, ba-rx, fr-rx, fr-rhq, rx-rhq
        private const int BHq = 0, Ba = 1, Bb = 2, Fr = 3, Rx = 4, RHq = 5;

        private static MapDef BasicMap()
        {
            return new MapBuilder()
                .Region("bhq", Terrain.Plains, Faction.Blue, hq: true)
                .Region("ba", Terrain.Plains, Faction.Blue)
                .Region("bb", Terrain.Plains, Faction.Blue)
                .Region("fr", Terrain.Plains, Faction.Red)
                .Region("rx", Terrain.Plains, Faction.Red)
                .Region("rhq", Terrain.Plains, Faction.Red, hq: true)
                .Edge("bhq", "ba").Edge("bhq", "bb").Edge("ba", "bb")
                .Edge("ba", "fr").Edge("bb", "fr").Edge("ba", "rx")
                .Edge("fr", "rx").Edge("fr", "rhq").Edge("rx", "rhq")
                .Build();
        }

        // 막다른 지도: bhq0 - ba1 - fr2 - rhq3
        private const int DBa = 1, DFr = 2, DRHq = 3;

        private static MapDef DeadEndMap()
        {
            return new MapBuilder()
                .Region("bhq", Terrain.Plains, Faction.Blue, hq: true)
                .Region("ba", Terrain.Plains, Faction.Blue)
                .Region("fr", Terrain.Plains, Faction.Red)
                .Region("rhq", Terrain.Plains, Faction.Red, hq: true)
                .Edge("bhq", "ba").Edge("ba", "fr").Edge("fr", "rhq")
                .Build();
        }

        // 보급 지도: fr의 홍 후퇴 후보 = far3(보급, 거리 4), cut4(보급 끊김, 거리 2), near5·near6(보급, 거리 3)
        // cut은 청 소유 x를 거쳐서만 사령부에 닿는다. cutSouth면 y도 청 소유라 near·far도 보급이 끊긴다.
        private const int PBa = 1, PFr = 2, PFar = 3, PCut = 4, PNear = 5, PNear2 = 6;

        private static MapDef SupplyMap(bool cutSouth)
        {
            return new MapBuilder()
                .Region("bhq", Terrain.Plains, Faction.Blue, hq: true) // 0
                .Region("ba", Terrain.Plains, Faction.Blue)            // 1
                .Region("fr", Terrain.Plains, Faction.Red)             // 2
                .Region("far", Terrain.Plains, Faction.Red)            // 3
                .Region("cut", Terrain.Plains, Faction.Red)            // 4
                .Region("near", Terrain.Plains, Faction.Red)           // 5
                .Region("near2", Terrain.Plains, Faction.Red)          // 6
                .Region("x", Terrain.Plains, Faction.Blue)             // 7
                .Region("y", Terrain.Plains, cutSouth ? Faction.Blue : Faction.Red) // 8
                .Region("z", Terrain.Plains, Faction.Red)              // 9
                .Region("rhq", Terrain.Plains, Faction.Red, hq: true)  // 10
                .Edge("bhq", "ba").Edge("ba", "fr")
                .Edge("fr", "far").Edge("fr", "cut").Edge("fr", "near").Edge("fr", "near2")
                .Edge("cut", "x").Edge("x", "rhq")
                .Edge("near", "y").Edge("near2", "y").Edge("y", "z").Edge("z", "rhq")
                .Edge("far", "near")
                .Build();
        }

        // 후퇴 제외 지도: fr3(공격, 청 승), g4(공격, 홍 승), h5(홍 3개로 가득), k6(동시 진입, 홍 승), m7(정상, 거리 2)
        // g·h·k는 홍 사령부와 인접(거리 1)해서, 제외 규칙이 없으면 m보다 먼저 골라진다.
        private const int SBa = 1, SBb = 2, SFr = 3, SG = 4, SH = 5, SK = 6, SM = 7, SRHq = 8;

        private static MapDef SkipMap()
        {
            return new MapBuilder()
                .Region("bhq", Terrain.Plains, Faction.Blue, hq: true) // 0
                .Region("ba", Terrain.Plains, Faction.Blue)            // 1
                .Region("bb", Terrain.Plains, Faction.Blue)            // 2
                .Region("fr", Terrain.Plains, Faction.Red)             // 3
                .Region("g", Terrain.Plains, Faction.Red)              // 4
                .Region("h", Terrain.Plains, Faction.Red)              // 5
                .Region("k", Terrain.Plains, Faction.Red)              // 6
                .Region("m", Terrain.Plains, Faction.Red)              // 7
                .Region("rhq", Terrain.Plains, Faction.Red, hq: true)  // 8
                .Edge("bhq", "ba").Edge("bhq", "bb")
                .Edge("ba", "fr").Edge("bb", "g").Edge("bb", "k")
                .Edge("fr", "g").Edge("fr", "h").Edge("fr", "k").Edge("fr", "m")
                .Edge("g", "rhq").Edge("h", "rhq").Edge("k", "rhq").Edge("m", "h")
                .Build();
        }

        // ---------------------------------------------------------------- 상황 구성 도구

        private sealed class Case
        {
            private readonly HashSet<int> _support = new HashSet<int>();

            public Case(MapDef map)
            {
                S = GameState.CreateInitial(TestScenario.Create(map, infantry: 4));
            }

            public GameState S { get; }
            public Dictionary<int, PlannedMove> Moves { get; } = new Dictionary<int, PlannedMove>();
            public List<Engagement> Engagements { get; } = new List<Engagement>();
            public List<BattleOutcome> Outcomes { get; } = new List<BattleOutcome>();

            public Case At(int region, params int[] units)
            {
                foreach (var u in units) TestState.Place(S, u, region);
                return this;
            }

            public Case Strength(int unit, int value)
            {
                TestState.SetStrength(S, unit, value);
                return this;
            }

            /// <summary>1칸 이동(정지 없음).</summary>
            public Case Move(int unit, int to)
            {
                int origin = S.Unit(unit).Region;
                Moves[unit] = new PlannedMove(unit, origin, new[] { to }, to, origin, false);
                return this;
            }

            public Case Supporting(params int[] units)
            {
                foreach (var u in units) _support.Add(u);
                return this;
            }

            public Case Attack(int region, Faction defender, Faction winner, int[] blue, int[] red, params int[] losses)
                => Add(EngagementKind.Attack, region, -1, -1, defender, winner, blue, red, losses);

            public Case Meeting(Faction winner, int[] blue, int[] red, params int[] losses)
                => Add(EngagementKind.BorderMeeting, -1, S.Unit(blue[0]).Region, S.Unit(red[0]).Region,
                    null, winner, blue, red, losses);

            public Case Simultaneous(int region, Faction winner, int[] blue, int[] red, params int[] losses)
                => Add(EngagementKind.SimultaneousEntry, region, -1, -1, null, winner, blue, red, losses);

            public ApplyReport Apply() => OutcomeApplier.Apply(S, Moves, Engagements, Outcomes);

            private Case Add(EngagementKind kind, int region, int borderBlue, int borderRed, Faction? defender,
                Faction winner, int[] blue, int[] red, int[] losses)
            {
                var e = new Engagement(Engagements.Count, kind, region, borderBlue, borderRed, Terrain.Plains,
                    new EngagementSide(Faction.Blue, defender == Faction.Blue, Parts(blue)),
                    new EngagementSide(Faction.Red, defender == Faction.Red, Parts(red)));
                var lossMap = new Dictionary<int, int>();
                foreach (var id in blue.Concat(red)) lossMap[id] = 0;
                for (int i = 0; i + 1 < losses.Length; i += 2) lossMap[losses[i]] = losses[i + 1];
                Engagements.Add(e);
                Outcomes.Add(new BattleOutcome(winner, lossMap, 2f));
                return this;
            }

            private Participant[] Parts(int[] ids)
                => ids.OrderBy(id => id)
                    .Select(id => new Participant(id, S.Unit(id).Region, _support.Contains(id), false, false))
                    .ToArray();
        }

        private static int Region(Case c, int unit) => c.S.Unit(unit).Region;

        private static string Moves(ApplyReport r)
            => string.Join(" ", r.Moves.Select(m => m.UnitId + ":" + m.From + ">" + m.To));

        private static void AssertNoSharedRegion(GameState s)
        {
            for (int r = 0; r < s.Scenario.Map.RegionCount; r++)
            {
                int factions = s.UnitsAt(r).Select(u => u.Faction).Distinct().Count();
                Assert.That(factions, Is.LessThanOrEqualTo(1), "both factions in region " + r);
            }
            foreach (var u in s.Units)
                if (!u.IsAlive) Assert.That(u.Region, Is.EqualTo(-1), "dead unit still on map: " + u.Id);
            AssertStackLimit(s);
        }

        private static void AssertStackLimit(GameState s)
        {
            int limit = s.Scenario.Rules.StackLimit;
            for (int r = 0; r < s.Scenario.Map.RegionCount; r++)
                foreach (var f in new[] { Faction.Blue, Faction.Red })
                    Assert.That(s.UnitsAt(r).Count(u => u.Faction == f), Is.LessThanOrEqualTo(limit),
                        f + " over stack limit in region " + r);
        }

        // ---------------------------------------------------------------- 상황들

        // 청 0(ba)·1(bb)이 fr의 홍 6을 공격해 이김
        private static Case AttackerWinsCase()
            => new Case(BasicMap()).At(Ba, B0).At(Bb, B1).At(Fr, R0)
                .Move(B0, Fr).Move(B1, Fr)
                .Attack(Fr, Faction.Red, Faction.Blue, new[] { B0, B1 }, new[] { R0 }, B0, 10, B1, 5, R0, 30);

        // 청 0이 fr 공격, 홍 6은 남고 홍 7이 rx에서 합류, 홍이 이김
        private static Case DefenderWinsCase()
            => new Case(BasicMap()).At(Ba, B0).At(Fr, R0).At(Rx, R1)
                .Move(B0, Fr).Move(R1, Fr)
                .Attack(Fr, Faction.Red, Faction.Red, new[] { B0 }, new[] { R0, R1 }, B0, 30, R0, 5, R1, 5);

        // 국경 조우전 ba-rx: 청 0 ba→rx, 홍 6 rx→ba, 청이 이김
        private static Case MeetingCase()
            => new Case(BasicMap()).At(Ba, B0).At(Rx, R0)
                .Move(B0, Rx).Move(R0, Ba)
                .Meeting(Faction.Blue, new[] { B0 }, new[] { R0 }, B0, 10, R0, 30);

        // 빈 fr에 청 0(ba)·홍 6(rx)이 동시 진입, 홍이 이김
        private static Case SimultaneousCase()
            => new Case(BasicMap()).At(Ba, B0).At(Rx, R0)
                .Move(B0, Fr).Move(R0, Fr)
                .Simultaneous(Fr, Faction.Red, new[] { B0 }, new[] { R0 }, B0, 30, R0, 10);

        // 청 0이 fr 공격에 지고, 그사이 홍 기갑 10이 비어 있던 ba(청 0의 출발지)로 들어옴
        private static Case ReturnBlockedCase()
            => new Case(BasicMap()).At(Ba, B0).At(Fr, R0).At(Rx, RArm)
                .Move(B0, Fr).Move(RArm, Ba)
                .Attack(Fr, Faction.Red, Faction.Red, new[] { B0 }, new[] { R0 }, B0, 30, R0, 10);

        // 국경 조우전 ba-rx에서 청이 이기지만 rx에 조우전에 끼지 않은 홍 7이 머묾
        private static Case MeetingBlockedCase()
            => new Case(BasicMap()).At(Ba, B0).At(Rx, R0, R1)
                .Move(B0, Rx).Move(R0, Ba)
                .Meeting(Faction.Blue, new[] { B0 }, new[] { R0 }, B0, 10, R0, 30);

        // 위 상황에 더해 홍 기갑 10이 fr에서 비어 있던 ba로 들어옴 → 청 0은 집에도 머물 수 없음
        private static Case MeetingBlockedOriginTakenCase()
            => new Case(BasicMap()).At(Ba, B0).At(Rx, R0, R1).At(Fr, RArm)
                .Move(B0, Rx).Move(R0, Ba).Move(RArm, Ba)
                .Meeting(Faction.Blue, new[] { B0 }, new[] { R0 }, B0, 10, R0, 30);

        private static Case SupplyCase(bool cutSouth)
            => new Case(SupplyMap(cutSouth)).At(PBa, B0).At(PFr, R0)
                .Move(B0, PFr)
                .Attack(PFr, Faction.Red, Faction.Blue, new[] { B0 }, new[] { R0 });

        private static Case SkipCase()
            => new Case(SkipMap())
                .At(SBa, B0).At(SFr, R0)
                .At(SBb, B1, B2).At(SG, R1)
                .At(SH, R2, R3, RArt)
                .At(SRHq, RArm)
                .Move(B0, SFr).Move(B1, SG).Move(B2, SK).Move(RArm, SK)
                .Attack(SFr, Faction.Red, Faction.Blue, new[] { B0 }, new[] { R0 })
                .Attack(SG, Faction.Red, Faction.Red, new[] { B1 }, new[] { R1 })
                .Simultaneous(SK, Faction.Red, new[] { B2 }, new[] { RArm });

        // fr의 홍 6이 지는데 인접 지역은 청 소유 ba와 홍 3개로 가득 찬 rhq뿐
        private static Case NoCandidateCase()
            => new Case(DeadEndMap()).At(DBa, B0).At(DFr, R0).At(DRHq, R1, R2, R3)
                .Move(B0, DFr)
                .Attack(DFr, Faction.Red, Faction.Blue, new[] { B0 }, new[] { R0 });

        // fr의 홍 6(전력 40)·7(전력 90)이 지는데 rhq에는 자리가 1개뿐
        private static Case CapacityCase()
            => new Case(DeadEndMap()).At(DBa, B0).At(DFr, R0, R1).At(DRHq, R2, R3)
                .Strength(R0, 40).Strength(R1, 90)
                .Move(B0, DFr)
                .Attack(DFr, Faction.Red, Faction.Blue, new[] { B0 }, new[] { R0, R1 });

        // 청이 fr을 이기고, 홍 6은 전력을 모두 잃음
        private static Case ZeroStrengthCase()
            => new Case(BasicMap()).At(Ba, B0).At(Fr, R0, R1)
                .Move(B0, Fr)
                .Attack(Fr, Faction.Red, Faction.Blue, new[] { B0 }, new[] { R0, R1 }, R0, 100, R1, 30);

        // ba에 청 0·1·2. 청 0이 fr 공격에 지는 사이 청 3이 bb→ba로 들어옴(청 0이 떠나므로 명령 검증 통과)
        private static Case ReturnToFullOriginCase()
            => new Case(BasicMap()).At(Ba, B0, B1, B2).At(Bb, B3).At(Fr, R0)
                .Move(B0, Fr).Move(B3, Ba)
                .Attack(Fr, Faction.Red, Faction.Red, new[] { B0 }, new[] { R0 }, B0, 30, R0, 10);

        // ba에 청 0(전력 40)·1(전력 90)·2. 0·1이 함께 fr 공격에 지고 청 3이 bb→ba로 들어옴 → 남는 자리 1개
        private static Case TwoReturnersOneSlotCase()
            => new Case(BasicMap()).At(Ba, B0, B1, B2).At(Bb, B3).At(Fr, R0)
                .Strength(B0, 40).Strength(B1, 90)
                .Move(B0, Fr).Move(B1, Fr).Move(B3, Ba)
                .Attack(Fr, Faction.Red, Faction.Red, new[] { B0, B1 }, new[] { R0 });

        // 청 0이 fr 공격, 청 포병 5(bb)와 홍 포병 11(rhq)이 각각 지원
        private static Case SupportCase(Faction winner)
            => new Case(BasicMap()).At(Ba, B0).At(Bb, BArt).At(Fr, R0).At(RHq, RArt)
                .Move(B0, Fr)
                .Supporting(BArt, RArt)
                .Attack(Fr, Faction.Red, winner, new[] { B0, BArt }, new[] { R0, RArt }, BArt, 5, RArt, 5);

        private static IEnumerable<Func<Case>> AllCases()
        {
            yield return AttackerWinsCase;
            yield return DefenderWinsCase;
            yield return MeetingCase;
            yield return SimultaneousCase;
            yield return ReturnBlockedCase;
            yield return MeetingBlockedCase;
            yield return MeetingBlockedOriginTakenCase;
            yield return () => SupplyCase(false);
            yield return () => SupplyCase(true);
            yield return SkipCase;
            yield return NoCandidateCase;
            yield return CapacityCase;
            yield return ZeroStrengthCase;
            yield return () => SupportCase(Faction.Blue);
            yield return () => SupportCase(Faction.Red);
            yield return ReturnToFullOriginCase;
            yield return TwoReturnersOneSlotCase;
        }

        // ---------------------------------------------------------------- 테스트

        [Test]
        public void AttackerWins_DefenderRetreats_AttackerEnters()
        {
            var c = AttackerWinsCase();
            var r = c.Apply();

            Assert.That(Region(c, B0), Is.EqualTo(Fr));
            Assert.That(Region(c, B1), Is.EqualTo(Fr));
            Assert.That(Region(c, R0), Is.EqualTo(RHq)); // 후보 rx(거리 1)·rhq(거리 0) 중 사령부에 가까운 쪽
            Assert.That(c.S.Unit(B0).Strength, Is.EqualTo(90));
            Assert.That(c.S.Unit(B1).Strength, Is.EqualTo(95));
            Assert.That(c.S.Unit(R0).Strength, Is.EqualTo(70));
            Assert.That(Moves(r), Is.EqualTo("0:1>3 1:2>3 6:3>5"));
            Assert.That(r.Engagements.Count, Is.EqualTo(1));
            Assert.That(r.Engagements[0].Engagement, Is.SameAs(c.Engagements[0]));
            Assert.That(r.Engagements[0].Outcome, Is.SameAs(c.Outcomes[0]));
            Assert.That(r.Engagements[0].Retreated, Is.EqualTo(new[] { R0 }));
            Assert.That(r.Engagements[0].Destroyed, Is.Empty);
            AssertNoSharedRegion(c.S);
        }

        [Test]
        public void DefenderWins_AttackerReturns()
        {
            var c = DefenderWinsCase();
            var r = c.Apply();

            Assert.That(Region(c, B0), Is.EqualTo(Ba));
            Assert.That(c.S.Unit(B0).Strength, Is.EqualTo(70));
            Assert.That(Region(c, R0), Is.EqualTo(Fr));
            Assert.That(Region(c, R1), Is.EqualTo(Fr)); // 방어 측 합류 부대는 R로 들어간다
            Assert.That(Moves(r), Is.EqualTo("7:4>3"));
            Assert.That(r.Engagements[0].Retreated, Is.Empty);
            Assert.That(r.Engagements[0].Destroyed, Is.Empty);
            AssertNoSharedRegion(c.S);
        }

        [Test]
        public void Meeting_WinnerEnters_LoserReturns()
        {
            // 국경 조우전에서 진 쪽의 출발지는 언제나 이긴 쪽의 목적지다. 이긴 쪽이 들어가면
            // 진 쪽은 출발지로 돌아가지 못하고(기획서 5.7-6) 출발지 rx 기준으로 자기 쪽으로 후퇴한다.
            var c = MeetingCase();
            var r = c.Apply();

            Assert.That(Region(c, B0), Is.EqualTo(Rx));
            Assert.That(Region(c, R0), Is.EqualTo(RHq)); // rx의 인접 중 홍 소유: fr(거리 1), rhq(거리 0)
            Assert.That(c.S.Unit(B0).Strength, Is.EqualTo(90));
            Assert.That(c.S.Unit(R0).Strength, Is.EqualTo(70));
            Assert.That(Moves(r), Is.EqualTo("0:1>4 6:4>5"));
            Assert.That(r.Engagements[0].Retreated, Is.EqualTo(new[] { R0 }));
            AssertNoSharedRegion(c.S);
        }

        [Test]
        public void Simultaneous_WinnerEntersLoserReturns()
        {
            var c = SimultaneousCase();
            var r = c.Apply();

            Assert.That(Region(c, R0), Is.EqualTo(Fr));
            Assert.That(Region(c, B0), Is.EqualTo(Ba));
            Assert.That(c.S.Unit(B0).Strength, Is.EqualTo(70));
            Assert.That(Moves(r), Is.EqualTo("6:4>3"));
            Assert.That(r.Engagements[0].Retreated, Is.Empty);
            AssertNoSharedRegion(c.S);
        }

        [Test]
        public void ReturnBlocked_RetreatsInstead()
        {
            var c = ReturnBlockedCase();
            var r = c.Apply();

            Assert.That(Region(c, RArm), Is.EqualTo(Ba));
            Assert.That(Region(c, R0), Is.EqualTo(Fr));
            Assert.That(Region(c, B0), Is.EqualTo(BHq)); // ba 기준 후퇴: bhq(거리 0), bb(거리 1)
            Assert.That(Moves(r), Is.EqualTo("0:1>0 10:4>1"));
            Assert.That(r.Engagements[0].Retreated, Is.EqualTo(new[] { B0 }));
            Assert.That(r.Engagements[0].Destroyed, Is.Empty);
            AssertNoSharedRegion(c.S);
        }

        [Test]
        public void ReturnToFullOrigin_RetreatsInstead()
        {
            var c = ReturnToFullOriginCase();
            var r = c.Apply();

            // 남아 있던 1·2와 들어온 3이 자리를 지키고, 돌아온 0은 ba 기준으로 후퇴: bhq(거리 0)
            Assert.That(c.S.UnitsAt(Ba).Select(u => u.Id).ToArray(), Is.EqualTo(new[] { B1, B2, B3 }));
            Assert.That(Region(c, B0), Is.EqualTo(BHq));
            Assert.That(Region(c, R0), Is.EqualTo(Fr));
            Assert.That(Moves(r), Is.EqualTo("0:1>0 3:2>1"));
            Assert.That(r.Engagements[0].Retreated, Is.EqualTo(new[] { B0 }));
            Assert.That(r.Engagements[0].Destroyed, Is.Empty);
            AssertNoSharedRegion(c.S);
        }

        [Test]
        public void ReturnToFullOrigin_StrongerReturnerKeepsSlot()
        {
            var c = TwoReturnersOneSlotCase();
            var r = c.Apply();

            Assert.That(c.S.UnitsAt(Ba).Select(u => u.Id).ToArray(), Is.EqualTo(new[] { B1, B2, B3 }));
            Assert.That(Region(c, B0), Is.EqualTo(BHq));
            Assert.That(r.Engagements[0].Retreated, Is.EqualTo(new[] { B0 }));
            AssertNoSharedRegion(c.S);
        }

        [Test]
        public void StoppedArmor_IntoFullOwnRegion_RetreatsInstead()
        {
            // 엇갈리는 기갑(거울 배치): 청 기갑 3·4 xb→[m,k], 홍 기갑 8·9 xr→[k,m]. 서로의 최종 목적지가
            // 상대의 첫 칸이라 반복 규칙으로 모두 첫 칸에서 정지한다. m에는 청 0·1이 남고 청 2가 mb→m,
            // k에는 홍 5·6이 남고 홍 7이 mr→k. 명령 검증은 기갑을 최종 목적지에서만 세므로 모두 통과한다.
            // 지역: bhq0 xb1 mb2 m3 (청) / k4 xr5 mr6 rhq7 (홍)
            var map = new MapBuilder()
                .Region("bhq", Terrain.Plains, Faction.Blue, hq: true)
                .Region("xb", Terrain.Plains, Faction.Blue)
                .Region("mb", Terrain.Plains, Faction.Blue)
                .Region("m", Terrain.Plains, Faction.Blue)
                .Region("k", Terrain.Plains, Faction.Red)
                .Region("xr", Terrain.Plains, Faction.Red)
                .Region("mr", Terrain.Plains, Faction.Red)
                .Region("rhq", Terrain.Plains, Faction.Red, hq: true)
                .Edge("bhq", "xb").Edge("bhq", "mb").Edge("xb", "m").Edge("mb", "m")
                .Edge("m", "k")
                .Edge("k", "xr").Edge("k", "mr").Edge("xr", "rhq").Edge("mr", "rhq")
                .Build();
            const int xb = 1, mb = 2, m = 3, k = 4, xr = 5, mr = 6;
            // 보병 3, 기갑 2, 포병 0: 청 0~2 보병 / 3·4 기갑, 홍 5~7 보병 / 8·9 기갑
            var s = GameState.CreateInitial(TestScenario.Create(map, infantry: 3, armor: 2, artillery: 0));
            foreach (var (unit, region) in new[] { (0, m), (1, m), (2, mb), (3, xb), (4, xb),
                                                   (5, k), (6, k), (7, mr), (8, xr), (9, xr) })
                TestState.Place(s, unit, region);

            var blue = new OrderSet(Faction.Blue, new Order[]
                { new MoveOrder(2, new[] { m }), new MoveOrder(3, new[] { m, k }), new MoveOrder(4, new[] { m, k }) });
            var red = new OrderSet(Faction.Red, new Order[]
                { new MoveOrder(7, new[] { k }), new MoveOrder(8, new[] { k, m }), new MoveOrder(9, new[] { k, m }) });
            Assert.That(OrderValidator.Sanitize(s, blue).Orders.Count, Is.EqualTo(3));
            Assert.That(OrderValidator.Sanitize(s, red).Orders.Count, Is.EqualTo(3));

            var moves = MovementPlanner.Plan(s, blue, red);
            foreach (int armor in new[] { 3, 4, 8, 9 }) Assert.That(moves[armor].Stopped, Is.True);
            var engagements = EngagementFinder.Find(s, blue, red, moves);
            Assert.That(engagements, Is.Empty);

            var r = OutcomeApplier.Apply(s, moves, engagements, new BattleOutcome[0]);

            // 정지한 기갑이 아닌 부대가 자리를 지키고, 정지한 기갑은 정지 지역 기준으로 후퇴해 비워 둔 출발지로 간다
            Assert.That(s.UnitsAt(m).Select(u => u.Id).ToArray(), Is.EqualTo(new[] { 0, 1, 2 }));
            Assert.That(s.UnitsAt(k).Select(u => u.Id).ToArray(), Is.EqualTo(new[] { 5, 6, 7 }));
            Assert.That(s.UnitsAt(xb).Select(u => u.Id).ToArray(), Is.EqualTo(new[] { 3, 4 }));
            Assert.That(s.UnitsAt(xr).Select(u => u.Id).ToArray(), Is.EqualTo(new[] { 8, 9 }));
            Assert.That(Moves(r), Is.EqualTo("2:2>3 7:6>4"));
            Assert.That(s.UnitsAt(mb), Is.Empty);
            Assert.That(s.UnitsAt(mr), Is.Empty);
            AssertNoSharedRegion(s);
        }

        [Test]
        public void MeetingWinner_BlockedByEnemyStayer_StaysHome()
        {
            var c = MeetingBlockedCase();
            var r = c.Apply();

            Assert.That(Region(c, B0), Is.EqualTo(Ba));
            Assert.That(Region(c, R1), Is.EqualTo(Rx));
            // 이긴 쪽이 실제로 들어오지 않았으므로 진 쪽은 출발지로 돌아간다
            Assert.That(Region(c, R0), Is.EqualTo(Rx));
            Assert.That(c.S.Unit(B0).Strength, Is.EqualTo(90));
            Assert.That(c.S.Unit(R0).Strength, Is.EqualTo(70));
            Assert.That(r.Moves, Is.Empty);
            Assert.That(r.Engagements[0].Retreated, Is.Empty);
            AssertNoSharedRegion(c.S);
        }

        [Test]
        public void MeetingWinner_BlockedAndHomeTaken_Retreats()
        {
            var c = MeetingBlockedOriginTakenCase();
            var r = c.Apply();

            Assert.That(Region(c, RArm), Is.EqualTo(Ba));
            Assert.That(Region(c, R0), Is.EqualTo(Rx));
            Assert.That(Region(c, B0), Is.EqualTo(BHq));
            Assert.That(Moves(r), Is.EqualTo("0:1>0 10:3>1"));
            Assert.That(r.Engagements[0].Retreated, Is.EqualTo(new[] { B0 }));
            AssertNoSharedRegion(c.S);
        }

        [Test]
        public void Retreat_PrefersSuppliedClosestToHq()
        {
            // 보급이 이어진 후보(far 4, near 3, near2 3) 중 가장 가깝고 id가 작은 near.
            // 더 가까운 cut(거리 2)은 보급이 끊겨 뒤로 밀린다.
            var c = SupplyCase(cutSouth: false);
            c.Apply();
            Assert.That(Region(c, R0), Is.EqualTo(PNear));
            AssertNoSharedRegion(c.S);

            // 보급이 이어진 후보가 없으면 나머지 중 가장 가까운 cut
            var cut = SupplyCase(cutSouth: true);
            cut.Apply();
            Assert.That(Region(cut, R0), Is.EqualTo(PCut));
            AssertNoSharedRegion(cut.S);
        }

        [Test]
        public void Retreat_SkipsBattleRegionsAndFullRegions()
        {
            var c = SkipCase();
            var r = c.Apply();

            Assert.That(Region(c, R0), Is.EqualTo(SM));
            Assert.That(Region(c, B0), Is.EqualTo(SFr));
            Assert.That(Region(c, B1), Is.EqualTo(SBb));
            Assert.That(Region(c, B2), Is.EqualTo(SBb));
            Assert.That(Region(c, R1), Is.EqualTo(SG));
            Assert.That(Region(c, RArm), Is.EqualTo(SK));
            Assert.That(r.Engagements[0].Retreated, Is.EqualTo(new[] { R0 }));
            Assert.That(r.Engagements[1].Retreated, Is.Empty);
            Assert.That(r.Engagements[2].Retreated, Is.Empty);
            AssertNoSharedRegion(c.S);
        }

        [Test]
        public void Retreat_NoCandidate_Destroyed()
        {
            var c = NoCandidateCase();
            var r = c.Apply();

            Assert.That(Region(c, R0), Is.EqualTo(-1));
            Assert.That(c.S.Unit(R0).Strength, Is.EqualTo(0));
            Assert.That(c.S.Unit(R0).IsAlive, Is.False);
            Assert.That(Region(c, B0), Is.EqualTo(DFr));
            Assert.That(r.Engagements[0].Destroyed, Is.EqualTo(new[] { R0 }));
            Assert.That(r.Engagements[0].Retreated, Is.Empty);
            Assert.That(Moves(r), Is.EqualTo("0:1>2"));
            AssertNoSharedRegion(c.S);
        }

        [Test]
        public void Retreat_CapacityShortage_WeakerDestroyed()
        {
            var c = CapacityCase();
            var r = c.Apply();

            Assert.That(Region(c, R1), Is.EqualTo(DRHq));
            Assert.That(Region(c, R0), Is.EqualTo(-1));
            Assert.That(c.S.Unit(R0).Strength, Is.EqualTo(0));
            Assert.That(r.Engagements[0].Retreated, Is.EqualTo(new[] { R1 }));
            Assert.That(r.Engagements[0].Destroyed, Is.EqualTo(new[] { R0 }));
            Assert.That(c.S.UnitsAt(DRHq).Count, Is.EqualTo(c.S.Scenario.Rules.StackLimit));
            AssertNoSharedRegion(c.S);
        }

        [Test]
        public void ZeroStrength_Destroyed_NotRetreated()
        {
            var c = ZeroStrengthCase();
            var r = c.Apply();

            Assert.That(c.S.Unit(R0).Strength, Is.EqualTo(0));
            Assert.That(Region(c, R0), Is.EqualTo(-1));
            Assert.That(c.S.Unit(R1).Strength, Is.EqualTo(70));
            Assert.That(Region(c, R1), Is.EqualTo(RHq));
            Assert.That(r.Engagements[0].Destroyed, Is.EqualTo(new[] { R0 }));
            Assert.That(r.Engagements[0].Retreated, Is.EqualTo(new[] { R1 }));
            Assert.That(Moves(r), Is.EqualTo("0:1>3 7:3>5"));
            AssertNoSharedRegion(c.S);
        }

        [Test]
        public void Support_StaysInPlace()
        {
            var blueWins = SupportCase(Faction.Blue);
            var r = blueWins.Apply();
            Assert.That(Region(blueWins, B0), Is.EqualTo(Fr));
            Assert.That(Region(blueWins, BArt), Is.EqualTo(Bb));
            Assert.That(Region(blueWins, RArt), Is.EqualTo(RHq));
            Assert.That(Region(blueWins, R0), Is.EqualTo(RHq));
            Assert.That(blueWins.S.Unit(BArt).Strength, Is.EqualTo(55)); // 손실은 지원 포병에도 적용
            Assert.That(r.Engagements[0].Retreated, Is.EqualTo(new[] { R0 }));
            Assert.That(Moves(r), Is.EqualTo("0:1>3 6:3>5"));
            AssertNoSharedRegion(blueWins.S);

            var redWins = SupportCase(Faction.Red);
            var r2 = redWins.Apply();
            Assert.That(Region(redWins, B0), Is.EqualTo(Ba));
            Assert.That(Region(redWins, BArt), Is.EqualTo(Bb));
            Assert.That(Region(redWins, RArt), Is.EqualTo(RHq));
            Assert.That(Region(redWins, R0), Is.EqualTo(Fr));
            Assert.That(r2.Moves, Is.Empty);
            Assert.That(r2.Engagements[0].Retreated, Is.Empty);
            AssertNoSharedRegion(redWins.S);
        }

        [Test]
        public void NoUnitShares_RegionWithEnemy()
        {
            // 위 모든 상황을, 교전마다 승자를 바꾼 모든 조합으로 적용해도 적과 같은 지역에 남는 부대가 없다.
            foreach (var build in AllCases())
            {
                int count = build().Engagements.Count;
                for (int mask = 0; mask < (1 << count); mask++)
                {
                    var c = build();
                    for (int i = 0; i < count; i++)
                    {
                        var o = c.Outcomes[i];
                        var winner = (mask & (1 << i)) != 0 ? Faction.Red : Faction.Blue;
                        c.Outcomes[i] = new BattleOutcome(winner, o.Losses, o.Ratio);
                    }
                    c.Apply();
                    AssertNoSharedRegion(c.S);
                }
            }
        }

        [Test]
        public void Apply_IsDeterministic()
        {
            foreach (var build in AllCases())
            {
                var a = build();
                var b = build();
                Assert.That(Moves(a.Apply()), Is.EqualTo(Moves(b.Apply())));
                for (int id = 0; id < a.S.Units.Count; id++)
                {
                    Assert.That(a.S.Unit(id).Region, Is.EqualTo(b.S.Unit(id).Region));
                    Assert.That(a.S.Unit(id).Strength, Is.EqualTo(b.S.Unit(id).Strength));
                }
            }
        }

        [Test]
        public void Apply_OutcomeCountMismatch_Throws()
        {
            var c = AttackerWinsCase();
            c.Outcomes.Clear();
            Assert.Throws<ArgumentException>(() => c.Apply());
        }
    }
}
