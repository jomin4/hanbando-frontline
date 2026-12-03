using System;
using System.Collections.Generic;
using Frontline.Core;
using UnityEngine;
using Terrain = Frontline.Core.Terrain;

namespace Frontline.Data
{
    /// <summary>지역 하나. 지역 id는 MapData.regions 안의 순서다.</summary>
    [Serializable]
    public sealed class RegionEntry
    {
        /// <summary>간선과 코드가 지역을 가리키는 고유 키(영문 소문자).</summary>
        public string key;
        /// <summary>화면에 보이는 이름(한국어).</summary>
        public string displayName;
        public Terrain terrain;
        public Faction startOwner;
        public bool isHq;
        public float latitude;
        public float longitude;
    }

    /// <summary>두 지역(key) 사이의 간선. 강을 건너면 river.</summary>
    [Serializable]
    public sealed class EdgeEntry
    {
        public string a;
        public string b;
        public bool river;
        /// <summary>강 이름(river일 때만).</summary>
        public string riverName;
    }

    [CreateAssetMenu(menuName = "Frontline/Map", fileName = "Map")]
    public sealed class MapData : ScriptableObject
    {
        public List<RegionEntry> regions = new List<RegionEntry>();
        public List<EdgeEntry> edges = new List<EdgeEntry>();
    }
}
