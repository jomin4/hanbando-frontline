using NUnit.Framework;
using Frontline.Core;

namespace Frontline.Tests.EditMode
{
    public class SeededRandomTests
    {
        [Test]
        public void SameSeed_SameSequence()
        {
            var a = new SeededRandom(42);
            var b = new SeededRandom(42);
            for (int i = 0; i < 1000; i++) Assert.That(a.NextDouble(), Is.EqualTo(b.NextDouble()));
        }

        [Test]
        public void DifferentSeeds_Differ()
        {
            var a = new SeededRandom(1);
            var b = new SeededRandom(2);
            bool differ = false;
            for (int i = 0; i < 10; i++) if (a.NextDouble() != b.NextDouble()) differ = true;
            Assert.That(differ, Is.True);
        }

        [Test]
        public void Range_IsZeroToOne()
        {
            var r = new SeededRandom(7);
            for (int i = 0; i < 10000; i++)
            {
                var v = r.NextDouble();
                Assert.That(v >= 0.0 && v < 1.0, Is.True);
            }
        }

        [Test]
        public void Mean_IsAboutHalf()
        {
            var r = new SeededRandom(123);
            double sum = 0;
            for (int i = 0; i < 10000; i++) sum += r.NextDouble();
            Assert.That(sum / 10000, Is.InRange(0.48, 0.52));
        }
    }
}
