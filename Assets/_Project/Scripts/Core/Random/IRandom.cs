namespace Frontline.Core
{
    /// <summary>Core의 유일한 난수 원천. 테스트는 고정값 구현을 주입한다.</summary>
    public interface IRandom
    {
        /// <summary>[0, 1) 범위의 값.</summary>
        double NextDouble();
    }
}
