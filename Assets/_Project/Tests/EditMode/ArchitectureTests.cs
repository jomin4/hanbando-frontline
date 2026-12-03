using System.Linq;
using NUnit.Framework;

namespace Frontline.Tests.EditMode
{
    /// <summary>
    /// 기획서 8.1 "규칙 분리" 원칙을 강제하는 테스트.
    /// Frontline.Core가 Unity 엔진을 참조하면 실패한다.
    /// </summary>
    public class ArchitectureTests
    {
        [Test]
        public void CoreAssembly_DoesNotReferenceUnityEngine()
        {
            var refs = typeof(Frontline.Core.GameInfo).Assembly.GetReferencedAssemblies();
            Assert.That(refs.Select(r => r.Name),
                Has.None.StartsWith("UnityEngine").And.None.StartsWith("UnityEditor"));
        }

        [Test]
        public void GameInfo_Title_IsKoreanWorkingTitle()
        {
            Assert.That(Frontline.Core.GameInfo.Title, Is.EqualTo("한반도 전선"));
        }
    }
}
