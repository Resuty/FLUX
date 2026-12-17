using System.Numerics;
using NUnit.Framework;

namespace FluxSwarm
{
    public sealed class RunRulesTests
    {
        [TestCase(0, 100, 0)]
        [TestCase(9, 100, 0)]
        [TestCase(10, 100, 0)]
        [TestCase(11, 100, 5)]
        [TestCase(24, 100, 5)]
        [TestCase(25, 100, 10)]
        [TestCase(26, 100, 10)]
        [TestCase(49, 100, 10)]
        [TestCase(50, 100, 15)]
        [TestCase(51, 100, 15)]
        [TestCase(74, 100, 15)]
        [TestCase(75, 100, 20)]
        [TestCase(76, 100, 20)]
        [TestCase(100, 100, 20)]
        [TestCase(214748364, 2147483647, 0)]
        [TestCase(214748365, 2147483647, 5)]
        public void ExactBreakpointsAndNeighbors(int affected, int total, int expected)
        {
            Assert.AreEqual(expected, RunHealth.DamageFor(affected, total));
        }

        [Test]
        public void EveryThirtySwordTier()
        {
            for (int n = 0; n <= 30; n++)
            {
                int expected = n <= 3 ? 0 : n <= 7 ? 5 : n <= 14 ? 10 : n <= 22 ? 15 : 20;
                Assert.AreEqual(expected, RunHealth.DamageFor(n, 30), "覆盖剑数 " + n);
            }
        }

        [Test]
        public void StationarySlowAndInteriorMovementDoNotHurt()
        {
            Assert.IsFalse(RunImpact.TryEnter(Vector2.Zero, Vector2.Zero, 0, out _, out _));
            Assert.IsFalse(RunImpact.TryEnter(new Vector2(-31, 0), new Vector2(-29, 0),
                244.99f, out _, out _));
            Assert.IsFalse(RunImpact.TryEnter(new Vector2(-29, 0), new Vector2(-9, 0),
                2400f, out _, out _));
            Assert.IsFalse(RunImpact.TryEnter(new Vector2(20, 0), new Vector2(35, 0),
                1800f, out _, out _));
            Assert.IsFalse(RunImpact.TryEnter(new Vector2(-10, 30), new Vector2(10, 30),
                2400f, out _, out _));
        }

        [Test]
        public void MinimumSpeedAndSweptChordUseActualPath()
        {
            Assert.IsTrue(RunImpact.TryEnter(new Vector2(-31, 0), new Vector2(-29, 0),
                245f, out float at, out float amount));
            Assert.AreEqual(.5f, at, .00001f);
            Assert.AreEqual(245f * 245f / (650f * 650f), amount, .000001f);
            Vector2 a = new Vector2(-10, 29.5f);
            Vector2 b = new Vector2(10, 29.5f);
            Assert.Greater(a.Length(), RunImpact.ContactRadius);
            Assert.Greater(b.Length(), RunImpact.ContactRadius);
            Assert.IsTrue(RunImpact.TryEnter(a, b, 2400f, out at, out amount));
            Assert.Greater(at, 0f);
            Assert.Less(at, .5f);
            Assert.AreEqual(2400f * 2400f / (650f * 650f), amount, .00001f);
        }

        [Test]
        public void OneEntryPerTraversalAndReentryAfterLeaving()
        {
            int[] path = { -34, -29, -19, -9, 1, 11, 21, 31, 21, 11, 1 };
            int hits = 0;
            for (int i = 1; i < path.Length; i++)
            {
                if (RunImpact.TryEnter(new Vector2(path[i - 1], 0), new Vector2(path[i], 0),
                    650f, out _, out float damage))
                {
                    Assert.AreEqual(1f, damage);
                    hits++;
                }
            }
            Assert.AreEqual(2, hits);
        }
    }
}
