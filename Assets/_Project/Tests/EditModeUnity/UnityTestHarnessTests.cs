using NUnit.Framework;

namespace Frontline.Tests.EditModeUnity
{
    /// <summary>Unity 엔진이 필요한 EditMode 테스트 어셈블리가 실제로 Unity API를 쓸 수 있는지 확인한다.</summary>
    public class UnityTestHarnessTests
    {
        [Test]
        public void EditModeUnity_CanUseUnityEngine()
        {
            Assert.That(UnityEngine.Application.unityVersion, Does.StartWith("6000.6"));
        }
    }
}
