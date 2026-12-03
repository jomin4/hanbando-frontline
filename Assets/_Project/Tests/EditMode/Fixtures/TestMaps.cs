using Frontline.Core;

namespace Frontline.Tests.EditMode
{
    public static class TestMaps
    {
        /// <summary>시뮬레이션용 10지역 거울 지도. 청군 0~4, 홍군 5~9.</summary>
        public static MapDef MiniFront()
        {
            return new MapBuilder()
                .Region("b_hq", Terrain.City, Faction.Blue, hq: true)
                .Region("b1", Terrain.Plains, Faction.Blue)
                .Region("b2", Terrain.Mountain, Faction.Blue)
                .Region("b3", Terrain.City, Faction.Blue)
                .Region("b4", Terrain.Plains, Faction.Blue)
                .Region("r_hq", Terrain.City, Faction.Red, hq: true)
                .Region("r1", Terrain.Plains, Faction.Red)
                .Region("r2", Terrain.Mountain, Faction.Red)
                .Region("r3", Terrain.City, Faction.Red)
                .Region("r4", Terrain.Plains, Faction.Red)
                .Edge("b_hq", "b1").Edge("b_hq", "b2")
                .Edge("b1", "b3").Edge("b2", "b3").Edge("b1", "b4")
                .Edge("r_hq", "r1").Edge("r_hq", "r2")
                .Edge("r1", "r3").Edge("r2", "r3").Edge("r1", "r4")
                .Edge("b4", "r4").Edge("b3", "r3", river: true).Edge("b2", "r2")
                .Build();
        }
    }
}
