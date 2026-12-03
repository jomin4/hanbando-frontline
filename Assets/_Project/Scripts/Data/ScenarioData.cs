using System;
using System.Collections.Generic;
using Frontline.Core;
using UnityEngine;

namespace Frontline.Data
{
    /// <summary>진영마다 시작할 때 받는 부대 종류별 수.</summary>
    [Serializable]
    public sealed class ForceEntry
    {
        public UnitType type;
        public int count;
    }

    /// <summary>한 판의 설정: 지도, 규칙, 부대 종류, 시작 병력. ScenarioConverter로 Core의 Scenario가 된다.</summary>
    [CreateAssetMenu(menuName = "Frontline/Scenario", fileName = "Scenario")]
    public sealed class ScenarioData : ScriptableObject
    {
        public MapData map;
        public RulesData rules;
        public List<UnitTypeData> unitTypes = new List<UnitTypeData>();
        public List<ForceEntry> startingForce = new List<ForceEntry>();
    }
}
