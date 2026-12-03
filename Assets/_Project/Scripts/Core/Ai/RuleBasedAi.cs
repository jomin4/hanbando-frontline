using System;
using System.Collections.Generic;

namespace Frontline.Core
{
    /// <summary>
    /// 규칙 기반 전략 AI(기획서 7장): 거점 가치, 전력 비교, 보급 위험을 점수로 매겨 명령을 고른다.
    /// 입력은 AiContext뿐이고 적 정보는 FogView(보이는 적 + 최근 기억)로만 추정한다.
    /// 한 턴의 결정 순서: ① 약한 부대 보충 ② 사령부 수비대 확보 ③ 이길 만한 공격(점수 높은 목표부터)
    /// ④ 남은 부대의 이동(점령·전진·위험 회피, 이득이 가장 큰 것부터) ⑤ 남는 부대는 방어·보충·포격 지원.
    /// 난수는 점수가 같은 후보 사이의 선택에만 쓴다. 내는 명령은 모두 OrderValidator를 통과한다.
    /// </summary>
    public sealed class RuleBasedAi : IStrategyAi
    {
        // ---- AI 튜닝 값(게임 규칙 수치가 아니다. 규칙 수치는 모두 RulesConfig에서 읽는다)
        /// <summary>추정 공격 전투력 ÷ 추정 방어 전투력이 이 이상이면 공격한다(무작위 계수 폭을 넘도록).</summary>
        private const double AttackRatio = 1.25;
        /// <summary>막판에 점수로 지고 있다고 추정되면 이 비율만 넘어도 공격한다.</summary>
        private const double LateBehindAttackRatio = 1.0;
        /// <summary>마지막 몇 턴을 막판으로 보는가.</summary>
        private const int LateGameTurns = 3;
        /// <summary>공격 점수에 반영하는 전투력 비의 상한.</summary>
        private const double RatioCap = 3.0;
        private const double RatioWeight = 0.5;
        /// <summary>이 퍼센트 이하인 보급 부대는 다른 일보다 보충을 먼저 한다.</summary>
        private const int ReinforceBelowPercent = 40;
        /// <summary>할 일이 없는 부대는 이 퍼센트 이하일 때 보충한다.</summary>
        private const int TopUpBelowPercent = 90;
        /// <summary>보충 명령을 내는 최소 보유 포인트.</summary>
        private const int MinReinforcePoints = 10;
        private const double HqCaptureValue = 1000;
        private const double HqGuardValue = 4;
        private const double HqGuardThreatenedValue = 30;
        /// <summary>적 전력 1점(점수 단위)당 공격 가치.</summary>
        private const double KillWeight = 1.5;
        /// <summary>공격에 투입하는 이동 부대 1개당 비용.</summary>
        private const double CommitCost = 0.25;
        /// <summary>보이지 않는 지역을 점령하러 갈 때 가치 할인.</summary>
        private const double UnknownCaptureFactor = 0.6;
        private const double FrontAdvanceWeight = 0.4;
        private const double HqAdvanceWeight = 0.15;
        private const double DangerWeight = 3.0;
        private const double UnsuppliedPenalty = 0.6;
        private const double AbandonWeight = 1.0;
        /// <summary>이 턴 수 이내의 기억만 위협으로 본다.</summary>
        private const int RememberTurns = 2;
        private const double MinGain = 1e-6;
        /// <summary>지역을 빼앗으면 내 점수가 오르고 상대 점수가 내려가므로 점수 차는 2배로 움직인다.</summary>
        private const double ScoreSwingFactor = 2.0;

        // 배치 점수
        private const double DeployFrontWeight = 3;
        private const double DeployRearPenaltyPerStep = 0.5;
        private const double DeployCityWeight = 1;
        private const double DeployArmorFrontPlainsWeight = 1.5;
        private const double DeployInfantryRoughWeight = 1;
        private const double DeployArtilleryWithCombatWeight = 2;
        private const double DeployArtilleryAloneAtFrontPenalty = 3;
        private const double DeploySpreadPenalty = 1.5;

        private readonly SeededRandom _rng;

        public RuleBasedAi(ulong seed)
        {
            _rng = new SeededRandom(seed);
        }

        // ================================================================ 배치

        public IReadOnlyDictionary<int, int> Deploy(AiContext ctx)
        {
            if (ctx == null) throw new ArgumentNullException(nameof(ctx));
            var map = ctx.Scenario.Map;
            var f = ctx.Faction;
            int limit = ctx.Scenario.Rules.StackLimit;
            int hq = map.HqOf(f);

            var count = new int[map.RegionCount];
            var hasCombat = new bool[map.RegionCount];
            var pending = new List<UnitState>();
            foreach (var u in ctx.OwnUnits)
            {
                if (u.IsActive)
                {
                    count[u.Region]++;
                    if (u.Type != UnitType.Artillery) hasCombat[u.Region] = true;
                }
                else if (u.IsAlive) pending.Add(u);
            }

            var frontDist = FrontDistances(map, ctx.Owners, f);
            var placement = new Dictionary<int, int>();
            void Put(UnitState u, int r)
            {
                placement[u.Id] = r;
                count[r]++;
                if (u.Type != UnitType.Artillery) hasCombat[r] = true;
            }

            // 사령부 수비대: 첫 보병(없으면 첫 부대)
            if (count[hq] == 0 && pending.Count > 0 && ctx.Owners[hq] == f)
            {
                var guard = pending.Find(u => u.Type == UnitType.Infantry) ?? pending[0];
                Put(guard, hq);
                pending.Remove(guard);
            }

            foreach (var u in pending)
            {
                var regions = new List<int>();
                var scores = new List<double>();
                for (int r = 0; r < map.RegionCount; r++)
                {
                    if (ctx.Owners[r] != f || count[r] >= limit) continue;
                    var terrain = map.Regions[r].Terrain;
                    bool front = frontDist[r] == 1;
                    bool rough = terrain != Terrain.Plains;
                    double sc = front ? DeployFrontWeight : -DeployRearPenaltyPerStep * frontDist[r];
                    if (terrain == Terrain.City) sc += DeployCityWeight;
                    if (u.Type == UnitType.Armor && terrain == Terrain.Plains && front) sc += DeployArmorFrontPlainsWeight;
                    if (u.Type == UnitType.Infantry && rough) sc += DeployInfantryRoughWeight;
                    if (u.Type == UnitType.Artillery)
                        sc += hasCombat[r] ? DeployArtilleryWithCombatWeight
                            : front ? -DeployArtilleryAloneAtFrontPenalty : 0;
                    sc -= DeploySpreadPenalty * count[r];
                    regions.Add(r);
                    scores.Add(sc);
                }
                if (regions.Count == 0) continue; // 자동 배치에 맡긴다
                Put(u, regions[PickBest(scores)]);
            }

            // 최종 점검: 문제가 있는 부대는 빼고 자동 배치에 맡긴다.
            IReadOnlyList<DeploymentIssue> issues;
            while ((issues = Deployment.Validate(ctx.ValidationState, f, placement)).Count > 0)
                foreach (var issue in issues) placement.Remove(issue.UnitId);
            return placement;
        }

        // ================================================================ 명령

        public OrderSet Orders(AiContext ctx)
        {
            if (ctx == null) throw new ArgumentNullException(nameof(ctx));
            var orders = new Planner(ctx, this).Run();

            // 스스로 검사: 무효한 명령을 빼고(부대는 대기), 빠진 명령 때문에 다른 명령이 무효해질 수 있으니 반복한다.
            var state = ctx.ValidationState;
            var set = new OrderSet(ctx.Faction, orders);
            for (int i = 0; i <= orders.Count; i++)
            {
                var results = OrderValidator.Validate(state, set);
                var kept = new List<Order>();
                for (int k = 0; k < results.Count; k++)
                    if (results[k].IsValid) kept.Add(set.Orders[k]);
                if (kept.Count == set.Orders.Count) break;
                set = new OrderSet(ctx.Faction, kept);
            }
            return OrderValidator.Sanitize(state, set); // 마지막 안전망
        }

        /// <summary>최고 점수 후보의 인덱스. 같은 점수가 여럿이면 난수로 고른다.</summary>
        private int PickBest(List<double> scores)
        {
            double best = double.NegativeInfinity;
            foreach (double s in scores) if (s > best) best = s;
            var ties = new List<int>();
            for (int i = 0; i < scores.Count; i++) if (scores[i] == best) ties.Add(i);
            if (ties.Count == 1) return ties[0];
            int pick = (int)(_rng.NextDouble() * ties.Count);
            return ties[Math.Min(pick, ties.Count - 1)];
        }

        /// <summary>각 지역에서 자기 소유가 아닌 가장 가까운 지역까지의 칸 수(아니면 0, 없으면 큰 값).</summary>
        private static int[] FrontDistances(MapDef map, IReadOnlyList<Faction> owners, Faction f)
        {
            var dist = new int[map.RegionCount];
            var queue = new Queue<int>();
            for (int r = 0; r < dist.Length; r++)
            {
                dist[r] = owners[r] == f ? int.MaxValue : 0;
                if (dist[r] == 0) queue.Enqueue(r);
            }
            BfsFill(map, dist, queue);
            for (int r = 0; r < dist.Length; r++) if (dist[r] == int.MaxValue) dist[r] = map.RegionCount;
            return dist;
        }

        private static int[] DistancesFrom(MapDef map, int source)
        {
            var dist = new int[map.RegionCount];
            for (int r = 0; r < dist.Length; r++) dist[r] = int.MaxValue;
            dist[source] = 0;
            var queue = new Queue<int>();
            queue.Enqueue(source);
            BfsFill(map, dist, queue);
            for (int r = 0; r < dist.Length; r++) if (dist[r] == int.MaxValue) dist[r] = map.RegionCount;
            return dist;
        }

        private static void BfsFill(MapDef map, int[] dist, Queue<int> queue)
        {
            while (queue.Count > 0)
            {
                int cur = queue.Dequeue();
                foreach (int n in map.Neighbors(cur))
                {
                    if (dist[n] != int.MaxValue) continue;
                    dist[n] = dist[cur] + 1;
                    queue.Enqueue(n);
                }
            }
        }

        // ================================================================ 한 턴 계획

        /// <summary>추정한 적 부대 1개.</summary>
        private readonly struct Foe
        {
            public Foe(int region, UnitType type, double strength)
            {
                Region = region; Type = type; Strength = strength;
            }

            public int Region { get; }
            public UnitType Type { get; }
            public double Strength { get; }
        }

        /// <summary>전투력 계산에 넣는 부대 1개(종류, 전력, 보정 배율).</summary>
        private readonly struct Fighter
        {
            public Fighter(UnitType type, double strength, double factor)
            {
                Type = type; Strength = strength; Factor = factor;
            }

            public UnitType Type { get; }
            public double Strength { get; }
            public double Factor { get; }
        }

        private sealed class AttackOption
        {
            public UnitState Unit;
            public bool Support;
            public int[] Path;
            public int Entry;
        }

        private sealed class Planner
        {
            private readonly AiContext _ctx;
            private readonly RuleBasedAi _ai;
            private readonly MapDef _map;
            private readonly RulesConfig _rules;
            private readonly Faction _f;
            private readonly int _hq;
            private readonly int _enemyHq;
            private readonly List<UnitState> _units = new List<UnitState>();
            private readonly List<Foe> _foes = new List<Foe>();
            private readonly bool[] _knownFoe;
            private readonly bool[] _visible;
            private readonly bool[] _connected;
            private readonly int[] _frontDist;
            private readonly int[] _enemyHqDist;
            private readonly int[] _occ;           // 이번 턴이 끝날 때 지역별 아군 수(결정된 이동 반영)
            private readonly bool[] _claimed;      // 이미 점령·공격 대상으로 잡은 지역
            private readonly bool[] _engaged;      // 이번 턴 공격하는 지역(그곳 적은 위협에서 뺀다)
            private readonly Dictionary<int, int> _dest = new Dictionary<int, int>(); // 부대 id → 턴 끝 위치
            private readonly Dictionary<int, Order> _orders = new Dictionary<int, Order>();
            private readonly HashSet<int> _decided = new HashSet<int>();
            private int _points;
            private double _attackRatio;

            public Planner(AiContext ctx, RuleBasedAi ai)
            {
                _ctx = ctx;
                _ai = ai;
                _map = ctx.Scenario.Map;
                _rules = ctx.Scenario.Rules;
                _f = ctx.Faction;
                _hq = _map.HqOf(_f);
                _enemyHq = _map.HqOf(_f.Opponent());
                _points = ctx.Points;
                int n = _map.RegionCount;
                _knownFoe = new bool[n];
                _visible = new bool[n];
                _occ = new int[n];
                _claimed = new bool[n];
                _engaged = new bool[n];

                foreach (var u in ctx.OwnUnits)
                {
                    if (!u.IsActive) continue;
                    _units.Add(u);
                    _dest[u.Id] = u.Region;
                    _occ[u.Region]++;
                }
                foreach (int r in ctx.View.VisibleRegions) _visible[r] = true;
                foreach (var e in ctx.View.VisibleEnemies) AddFoe(e);
                foreach (var e in ctx.View.RememberedEnemies)
                    if (ctx.View.Turn - e.TurnSeen <= RememberTurns) AddFoe(e);

                _connected = Connected();
                _frontDist = FrontDistances(_map, ctx.Owners, _f);
                _enemyHqDist = DistancesFrom(_map, _enemyHq);

                bool late = ctx.Turn > _rules.MaxTurns - LateGameTurns;
                _attackRatio = late && OwnScore() <= EnemyScoreEstimate() ? LateBehindAttackRatio : AttackRatio;
            }

            /// <summary>점수 공식(기획서 5.12)으로 계산한 자기 점수(전력 단위 = 점수 × ScoreStrengthDivisor).</summary>
            private double OwnScore()
            {
                double strength = 0;
                foreach (var u in _ctx.OwnUnits) if (u.IsAlive) strength += u.Strength;
                return RegionScore(_f) + strength;
            }

            /// <summary>
            /// 상대 점수 추정: 지역은 공개 정보, 전력은 시나리오의 시작 병력(공개)에서
            /// 목격한 부대의 추정 손실만 뺀다(못 본 부대는 온전하다고 본다).
            /// </summary>
            private double EnemyScoreEstimate()
            {
                double strength = 0;
                foreach (var kv in _ctx.Scenario.StartingForce)
                    strength += (double)kv.Value * _ctx.Scenario.UnitTypeOf(kv.Key).MaxStrength;
                var seen = new HashSet<int>();
                foreach (var list in new[] { _ctx.View.VisibleEnemies, _ctx.View.RememberedEnemies })
                    foreach (var e in list)
                        if (seen.Add(e.UnitId))
                            strength -= _ctx.Scenario.UnitTypeOf(e.Type).MaxStrength - EstimateStrength(e);
                return RegionScore(_f.Opponent()) + strength;
            }

            private double RegionScore(Faction owner)
            {
                double sum = 0;
                for (int r = 0; r < _map.RegionCount; r++)
                    if (_ctx.Owners[r] == owner)
                        sum += _map.Regions[r].Terrain == Terrain.City ? _rules.ScoreCity : _rules.ScoreRegion;
                return sum * _rules.ScoreStrengthDivisor;
            }

            private void AddFoe(EnemySighting e)
            {
                _foes.Add(new Foe(e.Region, e.Type, EstimateStrength(e)));
                _knownFoe[e.Region] = true;
            }

            /// <summary>구간의 가운데 값으로 전력을 추정한다(구간 경계는 RulesConfig).</summary>
            private double EstimateStrength(EnemySighting e)
            {
                double max = _ctx.Scenario.UnitTypeOf(e.Type).MaxStrength;
                double lo, hi;
                switch (e.Band)
                {
                    case StrengthBand.Strong: lo = _rules.StrongBandMinPercent; hi = 100; break;
                    case StrengthBand.Medium: lo = _rules.MediumBandMinPercent; hi = _rules.StrongBandMinPercent; break;
                    default: lo = 0; hi = _rules.MediumBandMinPercent; break;
                }
                return max * (lo + hi) / 200.0;
            }

            /// <summary>사령부에서 자기 소유이고 알려진 적이 없는 지역을 따라 닿는 곳.</summary>
            private bool[] Connected()
            {
                var c = new bool[_map.RegionCount];
                if (_ctx.Owners[_hq] != _f || _knownFoe[_hq]) return c;
                var queue = new Queue<int>();
                c[_hq] = true;
                queue.Enqueue(_hq);
                while (queue.Count > 0)
                {
                    int cur = queue.Dequeue();
                    foreach (int n in _map.Neighbors(cur))
                    {
                        if (c[n] || _ctx.Owners[n] != _f || _knownFoe[n]) continue;
                        c[n] = true;
                        queue.Enqueue(n);
                    }
                }
                return c;
            }

            public List<Order> Run()
            {
                ReinforceWeakUnits();
                ReserveHqGuards();
                PlanAttacks();
                PlanMoves();
                PlanStayers();

                var list = new List<Order>();
                foreach (var u in _units)
                    if (_orders.TryGetValue(u.Id, out var o)) list.Add(o);
                return list;
            }

            // ---------------------------------------------------------- ① 보충

            private void ReinforceWeakUnits()
            {
                foreach (var u in ByStrengthRatio(_units))
                {
                    if (!u.Supplied || u.Strength >= u.MaxStrength) continue;
                    if ((long)u.Strength * 100 > (long)u.MaxStrength * ReinforceBelowPercent) continue;
                    if (_points < MinReinforcePoints) break;
                    Reinforce(u);
                }
            }

            private void Reinforce(UnitState u)
            {
                int amount = Math.Min(Math.Min(_rules.ReinforceMaxPerOrder, u.MaxStrength - u.Strength), _points);
                if (amount <= 0) return;
                _orders[u.Id] = new ReinforceOrder(u.Id, amount);
                _points -= amount;
                _decided.Add(u.Id);
            }

            // ---------------------------------------------------------- ② 사령부 수비

            /// <summary>사령부에 있는 부대 중 최소 1개, 보이는 위협을 막을 만큼은 남긴다.</summary>
            private void ReserveHqGuards()
            {
                var atHq = new List<UnitState>();
                var kept = new List<UnitState>();
                foreach (var u in _units)
                {
                    if (u.Region != _hq) continue;
                    if (_decided.Contains(u.Id)) kept.Add(u); else atHq.Add(u);
                }
                atHq.Sort((a, b) => a.Strength != b.Strength ? b.Strength.CompareTo(a.Strength) : a.Id.CompareTo(b.Id));
                foreach (var u in atHq)
                {
                    if (kept.Count > 0)
                    {
                        Assess(_hq, kept, out double threat, out double defense);
                        if (defense >= threat) break;
                    }
                    kept.Add(u);
                    _decided.Add(u.Id); // 남는다. 명령(방어)은 ⑤에서
                }
            }

            // ---------------------------------------------------------- ③ 공격

            private void PlanAttacks()
            {
                while (true)
                {
                    var targets = new List<int>();
                    var plans = new List<List<AttackOption>>();
                    var scores = new List<double>();
                    for (int t = 0; t < _map.RegionCount; t++)
                    {
                        if (_claimed[t] || !_visible[t] || !HasFoeAt(t)) continue;
                        var plan = BestAttack(t, out double score);
                        if (plan == null) continue;
                        targets.Add(t);
                        plans.Add(plan);
                        scores.Add(score);
                    }
                    if (targets.Count == 0) return;
                    int i = _ai.PickBest(scores);
                    CommitAttack(targets[i], plans[i]);
                }
            }

            private bool HasFoeAt(int r)
            {
                foreach (var e in _foes) if (e.Region == r) return true;
                return false;
            }

            private List<AttackOption> BestAttack(int t, out double bestScore)
            {
                bestScore = double.NegativeInfinity;
                var options = AttackOptions(t);
                if (options.Count == 0) return null;

                var defenders = new List<Foe>();
                foreach (var e in _foes) if (e.Region == t) defenders.Add(e);
                var terrain = _map.Regions[t].Terrain;
                bool rough = terrain != Terrain.Plains;
                double defenderStrength = 0;
                foreach (var d in defenders) defenderStrength += d.Strength;

                List<AttackOption> best = null;
                int limit = _rules.StackLimit;
                int subsets = 1 << Math.Min(options.Count, 16);
                for (int mask = 1; mask < subsets; mask++)
                {
                    var chosen = new List<AttackOption>();
                    int movers = 0;
                    for (int k = 0; k < options.Count; k++)
                    {
                        if ((mask & (1 << k)) == 0) continue;
                        chosen.Add(options[k]);
                        if (!options[k].Support) movers++;
                    }
                    if (movers == 0 || chosen.Count > limit) continue;

                    var attackers = new List<Fighter>();
                    foreach (var o in chosen)
                    {
                        double factor = 1.0;
                        if (!o.Support && _map.IsRiver(o.Entry, t)) factor *= 1.0 - _rules.RiverAttackPenalty;
                        if (!o.Unit.Supplied) factor *= 1.0 - _rules.UnsuppliedPowerPenalty;
                        attackers.Add(new Fighter(o.Unit.Type, o.Unit.Strength, factor));
                    }
                    var defense = new List<Fighter>();
                    double defFactor = (rough ? 1.0 + _rules.TerrainDefenseBonus : 1.0) * (1.0 + _rules.FortifyBonus);
                    foreach (var d in defenders) defense.Add(new Fighter(d.Type, d.Strength, defFactor));

                    double att = Power(attackers, defense, terrain);
                    double def = Power(defense, attackers, terrain);
                    double ratio = def <= 0 ? RatioCap : att / def;
                    if (ratio < _attackRatio) continue;

                    double score = CaptureValue(t) + KillWeight * defenderStrength / _rules.ScoreStrengthDivisor
                                   + RatioWeight * Math.Min(ratio, RatioCap) - CommitCost * movers;
                    foreach (var o in chosen)
                        if (!o.Support) score -= AbandonCost(o.Unit, chosen);
                    if (score > bestScore)
                    {
                        bestScore = score;
                        best = chosen;
                    }
                }
                return best;
            }

            /// <summary>t를 칠 수 있는 아직 결정되지 않은 부대: 이동(1칸, 기갑은 평지 2칸) 또는 인접 포병의 지원.</summary>
            private List<AttackOption> AttackOptions(int t)
            {
                var list = new List<AttackOption>();
                foreach (var u in _units)
                {
                    if (_decided.Contains(u.Id)) continue;
                    if (u.Type == UnitType.Artillery)
                    {
                        if (_map.AreAdjacent(u.Region, t))
                            list.Add(new AttackOption { Unit = u, Support = true, Path = null, Entry = u.Region });
                        continue;
                    }
                    var path = PathTo(u, t, allowEnemyAtEnd: true);
                    if (path == null) continue;
                    int entry = path.Length >= 2 ? path[path.Length - 2] : u.Region;
                    list.Add(new AttackOption { Unit = u, Support = false, Path = path, Entry = entry });
                }
                return list;
            }

            private void CommitAttack(int t, List<AttackOption> plan)
            {
                _claimed[t] = true;
                _engaged[t] = true;
                foreach (var o in plan)
                {
                    if (o.Support) _orders[o.Unit.Id] = new ArtillerySupportOrder(o.Unit.Id, t);
                    else MoveTo(o.Unit, o.Path);
                    _decided.Add(o.Unit.Id);
                }
            }

            // ---------------------------------------------------------- ④ 이동

            private void PlanMoves()
            {
                while (true)
                {
                    var units = new List<UnitState>();
                    var paths = new List<int[]>();
                    var gains = new List<double>();
                    foreach (var u in _units)
                    {
                        if (_decided.Contains(u.Id)) continue;
                        double stay = PositionScore(u, u.Region, moving: false);
                        foreach (var path in Destinations(u))
                        {
                            double gain = PositionScore(u, path[path.Length - 1], moving: true) - stay;
                            if (gain <= MinGain) continue;
                            units.Add(u);
                            paths.Add(path);
                            gains.Add(gain);
                        }
                    }
                    if (units.Count == 0) return;
                    int i = _ai.PickBest(gains);
                    var dest = paths[i][paths[i].Length - 1];
                    if (_ctx.Owners[dest] != _f) _claimed[dest] = true;
                    MoveTo(units[i], paths[i]);
                    _decided.Add(units[i].Id);
                }
            }

            /// <summary>부대가 갈 수 있는, 알려진 적이 없고 자리가 남는 목적지(경로).</summary>
            private IEnumerable<int[]> Destinations(UnitState u)
            {
                for (int d = 0; d < _map.RegionCount; d++)
                {
                    if (d == u.Region || _knownFoe[d] || _occ[d] >= _rules.StackLimit) continue;
                    var path = PathTo(u, d, allowEnemyAtEnd: false);
                    if (path != null) yield return path;
                }
            }

            /// <summary>
            /// 부대 u가 턴 끝에 d에 있을 때의 점수: 점령 가치, 사령부 수비, 전선·적 사령부로의 전진,
            /// 위협 대비 방어력 부족(위험), 보급 끊김, 지키던 지역을 비우는 손해.
            /// </summary>
            private double PositionScore(UnitState u, int d, bool moving)
            {
                double score = 0;
                if (moving && _ctx.Owners[d] != _f && !_claimed[d])
                    score += CaptureValue(d) * (_visible[d] ? 1.0 : UnknownCaptureFactor);

                var defenders = UnitsEndingAt(d, u, moving);
                Assess(d, defenders, out double threat, out double defense, WouldBeSupplied(d));

                if (d == _hq && (moving ? _occ[d] == 0 : CountEndingAt(_hq) == 1))
                    score += threat > 0 ? HqGuardThreatenedValue : HqGuardValue;

                score -= FrontAdvanceWeight * _frontDist[d] + HqAdvanceWeight * _enemyHqDist[d];

                if (threat > defense)
                    score -= DangerWeight * (1.0 - defense / threat) * u.Strength / _rules.ScoreStrengthDivisor;
                if (!WouldBeSupplied(d)) score -= UnsuppliedPenalty;
                if (moving) score -= AbandonCost(u, null);
                return score;
            }

            /// <summary>u가 떠나면 위협받는 자기 지역이 비게 될 때의 손해.</summary>
            private double AbandonCost(UnitState u, List<AttackOption> alsoLeaving)
            {
                int a = u.Region;
                if (_ctx.Owners[a] != _f) return 0;
                int remaining = _occ[a] - 1;
                if (alsoLeaving != null)
                    foreach (var o in alsoLeaving)
                        if (!o.Support && o.Unit.Id != u.Id && o.Unit.Region == a) remaining--;
                if (remaining > 0) return 0;
                Assess(a, new List<UnitState> { u }, out double threat, out _);
                return threat > 0 ? AbandonWeight * CaptureValue(a) : 0;
            }

            // ---------------------------------------------------------- ⑤ 남는 부대

            private void PlanStayers()
            {
                var stayers = new List<UnitState>();
                foreach (var u in _units)
                    if (!_orders.ContainsKey(u.Id)) stayers.Add(u);

                foreach (var u in ByStrengthRatio(stayers))
                {
                    var here = UnitsEndingAt(u.Region, null, false);
                    Assess(u.Region, here, out double threat, out double defense);
                    bool canReinforce = u.Supplied && u.Strength < u.MaxStrength && _points >= MinReinforcePoints
                                        && (long)u.Strength * 100 <= (long)u.MaxStrength * TopUpBelowPercent;
                    if (threat > 0)
                    {
                        // 방어 명령 보정 없이도 버틸 만하면 포인트를 전력으로 바꾼다.
                        if (canReinforce && defense / (1.0 + _rules.FortifyBonus) >= threat) Reinforce(u);
                        else _orders[u.Id] = new DefendOrder(u.Id);
                        continue;
                    }
                    if (u.Type == UnitType.Artillery && SupportThreatenedNeighbor(u)) continue;
                    if (canReinforce) Reinforce(u);
                }
            }

            /// <summary>위협받는 인접 아군 지역이 있으면 그곳을 포격 지원한다(방어 측 지원).</summary>
            private bool SupportThreatenedNeighbor(UnitState art)
            {
                int bestRegion = -1;
                double bestThreat = 0;
                foreach (int r in _map.Neighbors(art.Region))
                {
                    var there = UnitsEndingAt(r, null, false);
                    if (there.Count == 0 || there.Count >= _rules.StackLimit) continue;
                    Assess(r, there, out double threat, out _);
                    if (threat > bestThreat) { bestThreat = threat; bestRegion = r; }
                }
                if (bestRegion < 0) return false;
                _orders[art.Id] = new ArtillerySupportOrder(art.Id, bestRegion);
                return true;
            }

            // ---------------------------------------------------------- 공통

            private void MoveTo(UnitState u, int[] path)
            {
                int d = path[path.Length - 1];
                _orders[u.Id] = new MoveOrder(u.Id, path);
                _occ[u.Region]--;
                _occ[d]++;
                _dest[u.Id] = d;
            }

            /// <summary>
            /// u가 d로 가는 경로(출발지 제외). 인접하면 [d]. 기갑은 평지 2칸까지(강을 건너 시작하지 않고,
            /// 중간 칸에 알려진 적이 없을 때: 적이 있으면 그 칸에서 멈춘다). 없으면 null.
            /// </summary>
            private int[] PathTo(UnitState u, int d, bool allowEnemyAtEnd)
            {
                if (!allowEnemyAtEnd && _knownFoe[d]) return null;
                if (_map.AreAdjacent(u.Region, d)) return new[] { d };
                if (u.Type != UnitType.Armor || _rules.ArmorPlainsMoveRange < 2) return null;
                if (_map.Regions[d].Terrain != Terrain.Plains) return null;
                foreach (int m in _map.Neighbors(u.Region))
                {
                    if (m == d || !_map.AreAdjacent(m, d)) continue;
                    if (_map.Regions[m].Terrain != Terrain.Plains || _map.IsRiver(u.Region, m)) continue;
                    if (_knownFoe[m]) continue;
                    return new[] { m, d };
                }
                return null;
            }

            private bool HasOwnStartingAt(int r)
            {
                foreach (var u in _units) if (u.Region == r) return true;
                return false;
            }

            /// <summary>턴 끝에 d에 있을 아군(결정된 이동 반영, 미결정 부대는 제자리). moving이면 u를 더한다.</summary>
            private List<UnitState> UnitsEndingAt(int d, UnitState u, bool moving)
            {
                var list = new List<UnitState>();
                foreach (var w in _units)
                {
                    if (u != null && w.Id == u.Id) continue;
                    if (_dest[w.Id] == d) list.Add(w);
                }
                if (u != null && (moving || u.Region == d)) list.Add(u);
                return list;
            }

            private int CountEndingAt(int d)
            {
                int n = 0;
                foreach (var w in _units) if (_dest[w.Id] == d) n++;
                return n;
            }

            private bool WouldBeSupplied(int d)
            {
                if (_connected[d]) return true;
                if (_knownFoe[d]) return false;
                foreach (int n in _map.Neighbors(d)) if (_connected[n]) return true;
                return false;
            }

            /// <summary>점령(또는 지키기) 가치: 점수 변동은 양쪽에 생기므로 2배. 적 사령부는 승리.</summary>
            private double CaptureValue(int r)
            {
                if (r == _enemyHq) return HqCaptureValue;
                int v = _map.Regions[r].Terrain == Terrain.City ? _rules.ScoreCity : _rules.ScoreRegion;
                return ScoreSwingFactor * v;
            }

            private void Assess(int r, List<UnitState> defenders, out double threat, out double defense)
                => Assess(r, defenders, out threat, out defense, null);

            /// <summary>
            /// 다음 해석에서 r을 칠 수 있는 알려진 적(인접, 또는 기갑 평지 2칸)의 추정 공격력과
            /// r에 남는 아군의 추정 방어력(지형·방어 명령 보정 포함).
            /// </summary>
            private void Assess(int r, List<UnitState> defenders, out double threat, out double defense,
                bool? suppliedOverride)
            {
                var terrain = _map.Regions[r].Terrain;
                var foes = new List<Fighter>();
                foreach (var e in _foes)
                {
                    if (e.Region == r || _engaged[e.Region]) continue;
                    double factor;
                    if (_map.AreAdjacent(e.Region, r))
                        factor = _map.IsRiver(e.Region, r) ? 1.0 - _rules.RiverAttackPenalty : 1.0;
                    else if (!ArmorCanReach(e, r, out factor)) continue;
                    foes.Add(new Fighter(e.Type, e.Strength, factor));
                }

                var mine = new List<Fighter>();
                double defFactor = (terrain != Terrain.Plains ? 1.0 + _rules.TerrainDefenseBonus : 1.0)
                                   * (1.0 + _rules.FortifyBonus);
                foreach (var u in defenders)
                {
                    bool supplied = suppliedOverride ?? u.Supplied;
                    double f = supplied ? defFactor : defFactor * (1.0 - _rules.UnsuppliedPowerPenalty);
                    mine.Add(new Fighter(u.Type, u.Strength, f));
                }
                threat = foes.Count == 0 ? 0 : Power(foes, mine, terrain);
                defense = Power(mine, foes, terrain);
            }

            private bool ArmorCanReach(Foe e, int r, out double factor)
            {
                factor = 1.0;
                if (e.Type != UnitType.Armor || _rules.ArmorPlainsMoveRange < 2) return false;
                if (_map.Regions[r].Terrain != Terrain.Plains) return false;
                foreach (int m in _map.Neighbors(e.Region))
                {
                    if (m == r || !_map.AreAdjacent(m, r)) continue;
                    if (_map.Regions[m].Terrain != Terrain.Plains || _map.IsRiver(e.Region, m)) continue;
                    if (HasOwnStartingAt(m)) continue; // 아군이 있으면 그 칸에서 멈춘다
                    factor = _map.IsRiver(m, r) ? 1.0 - _rules.RiverAttackPenalty : 1.0;
                    return true;
                }
                return false;
            }

            /// <summary>AutoBattleResolver.SidePower와 같은 꼴: Σ(전력 × 상대 전력 가중 평균 상성 × 보정), 무작위 계수 없이.</summary>
            private double Power(List<Fighter> side, List<Fighter> foes, Terrain terrain)
            {
                double foeStrength = 0;
                foreach (var q in foes) foeStrength += q.Strength;
                double sum = 0;
                foreach (var p in side)
                {
                    double avg = 1.0;
                    if (foes.Count > 0 && foeStrength > 0)
                    {
                        avg = 0;
                        foreach (var q in foes) avg += q.Strength * _rules.Coefficient(p.Type, q.Type, terrain);
                        avg /= foeStrength;
                    }
                    sum += p.Strength * avg * p.Factor;
                }
                return sum;
            }

            private static List<UnitState> ByStrengthRatio(List<UnitState> units)
            {
                var list = new List<UnitState>(units);
                list.Sort((a, b) =>
                {
                    long l = (long)a.Strength * b.MaxStrength, r = (long)b.Strength * a.MaxStrength;
                    return l != r ? l.CompareTo(r) : a.Id.CompareTo(b.Id);
                });
                return list;
            }
        }
    }
}
