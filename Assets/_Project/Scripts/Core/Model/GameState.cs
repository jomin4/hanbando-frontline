using System;
using System.Collections.Generic;

namespace Frontline.Core
{
    /// <summary>한 판의 가변 상태. 규칙 로직은 internal 세터로만 바꾼다.</summary>
    public sealed class GameState
    {
        private readonly UnitState[] _units;
        private readonly Faction[] _owners;
        private readonly int[] _points = new int[2];

        private GameState(Scenario scenario, UnitState[] units, Faction[] owners)
        {
            Scenario = scenario;
            _units = units;
            _owners = owners;
        }

        public Scenario Scenario { get; }
        /// <summary>배치 중 0.</summary>
        public int Turn { get; internal set; }
        public IReadOnlyList<UnitState> Units => _units;
        public MatchResult Result { get; internal set; }

        public UnitState Unit(int id) => _units[id];

        public Faction Owner(int region) => _owners[region];

        internal void SetOwner(int region, Faction f) => _owners[region] = f;

        public int Points(Faction f) => _points[(int)f];

        internal void AddPoints(Faction f, int delta) => _points[(int)f] += delta;

        /// <summary>해당 지역의 살아 있는 부대 (id 오름차순).</summary>
        public IReadOnlyList<UnitState> UnitsAt(int region)
        {
            var list = new List<UnitState>();
            foreach (var u in _units)
                if (u.IsAlive && u.Region == region) list.Add(u);
            return list;
        }

        /// <summary>배치되어 살아 있는 해당 진영 부대 (id 오름차순).</summary>
        public IReadOnlyList<UnitState> ActiveUnits(Faction f)
        {
            var list = new List<UnitState>();
            foreach (var u in _units)
                if (u.Faction == f && u.IsActive) list.Add(u);
            return list;
        }

        public GameState Clone()
        {
            var units = new UnitState[_units.Length];
            for (int i = 0; i < units.Length; i++) units[i] = _units[i].Clone();
            var c = new GameState(Scenario, units, (Faction[])_owners.Clone())
            {
                Turn = Turn,
                Result = Result,
            };
            c._points[0] = _points[0];
            c._points[1] = _points[1];
            return c;
        }

        public static GameState CreateInitial(Scenario s)
        {
            if (s == null) throw new ArgumentNullException(nameof(s));
            var units = new List<UnitState>();
            foreach (Faction f in new[] { Faction.Blue, Faction.Red })
            {
                foreach (UnitType t in new[] { UnitType.Infantry, UnitType.Armor, UnitType.Artillery })
                {
                    s.StartingForce.TryGetValue(t, out int count);
                    int max = s.UnitTypeOf(t).MaxStrength;
                    for (int i = 0; i < count; i++)
                        units.Add(new UnitState(units.Count, f, t, max));
                }
            }
            var owners = new Faction[s.Map.RegionCount];
            for (int i = 0; i < owners.Length; i++) owners[i] = s.Map.Regions[i].StartOwner;
            return new GameState(s, units.ToArray(), owners);
        }
    }
}
