namespace Frontline.Core
{
    public sealed class RegionDef
    {
        public RegionDef(int id, string key, string name, Terrain terrain, Faction startOwner, bool isHq, float x, float y)
        {
            Id = id; Key = key; Name = name; Terrain = terrain; StartOwner = startOwner; IsHq = isHq; X = x; Y = y;
        }

        public int Id { get; }
        public string Key { get; }
        public string Name { get; }
        public Terrain Terrain { get; }
        public Faction StartOwner { get; }
        public bool IsHq { get; }
        public float X { get; }
        public float Y { get; }
    }
}
