namespace Frontline.Core
{
    public sealed class EdgeDef
    {
        public EdgeDef(int a, int b, bool river)
        {
            A = a; B = b; River = river;
        }

        public int A { get; }
        public int B { get; }
        public bool River { get; }
    }
}
