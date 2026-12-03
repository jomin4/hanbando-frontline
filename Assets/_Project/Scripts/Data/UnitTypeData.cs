using Frontline.Core;
using UnityEngine;

namespace Frontline.Data
{
    /// <summary>부대 종류 하나(기획서 5.3). Core의 UnitTypeDef로 변환된다.</summary>
    [CreateAssetMenu(menuName = "Frontline/Unit Type", fileName = "UnitType")]
    public sealed class UnitTypeData : ScriptableObject
    {
        public UnitType type;
        public string displayName;
        public int maxStrength;
        public int battalionCount;

        public UnitTypeDef ToCore() => new UnitTypeDef(type, displayName, maxStrength, battalionCount);
    }
}
