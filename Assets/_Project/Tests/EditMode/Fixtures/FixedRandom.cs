using Frontline.Core;

namespace Frontline.Tests.EditMode
{
    /// <summary>값을 차례로 돌려주고, 끝나면 마지막 값을 반복한다. 0.5면 무작위 계수 1.0.</summary>
    public sealed class FixedRandom : IRandom
    {
        private readonly double[] _values;
        private int _index;

        public FixedRandom(params double[] values)
        {
            _values = values != null && values.Length > 0 ? values : new[] { 0.5 };
        }

        public double NextDouble()
        {
            var v = _values[_index];
            if (_index < _values.Length - 1) _index++;
            return v;
        }
    }
}
