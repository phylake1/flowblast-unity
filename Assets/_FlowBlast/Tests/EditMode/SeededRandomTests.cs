using System.Collections.Generic;
using NUnit.Framework;

namespace FlowBlast.Core.Tests
{
    public class SeededRandomTests
    {
        // Referans degerler web prototipindeki mulberry32 (src/game/rng.ts) calistirilarak uretildi.
        // Bu test gecerse Unity ve web ayni seed ile birebir ayni sayilari uretiyor demektir.
        private static readonly object[] PrototypeParityCases =
        {
            new object[] { 1u, new uint[] { 2693262067u, 11749833u, 2265367787u, 4213581821u, 4159151403u } },
            new object[] { 42u, new uint[] { 2581720956u, 1925393290u, 3661312704u, 2876485805u, 750819978u } },
            new object[] { 123456789u, new uint[] { 1107202814u, 4169434471u, 3372958138u, 885470128u, 1301683845u } },
            new object[] { 4294967295u, new uint[] { 3850105811u, 813802916u, 3073704848u, 4054706436u, 3630262831u } },
        };

        [TestCaseSource(nameof(PrototypeParityCases))]
        public void MatchesPrototypeMulberry32(uint seed, uint[] expected)
        {
            var rng = new SeededRandom(seed);

            for (int i = 0; i < expected.Length; i++)
                Assert.AreEqual(expected[i], rng.NextUInt(), $"seed {seed}, deger #{i}");
        }

        [Test]
        public void NextDouble_MatchesPrototype()
        {
            var rng = new SeededRandom(1);

            Assert.AreEqual(2693262067u / 4294967296.0, rng.NextDouble());
        }

        [Test]
        public void SameSeed_ProducesSameSequence()
        {
            var a = new SeededRandom(777);
            var b = new SeededRandom(777);

            for (int i = 0; i < 100; i++)
                Assert.AreEqual(a.NextUInt(), b.NextUInt());
        }

        [Test]
        public void NextDouble_IsInUnitRange()
        {
            var rng = new SeededRandom(9);

            for (int i = 0; i < 10000; i++)
            {
                double v = rng.NextDouble();
                Assert.GreaterOrEqual(v, 0.0);
                Assert.Less(v, 1.0);
            }
        }

        [Test]
        public void Range_StaysInBounds_AndHitsBothEnds()
        {
            var rng = new SeededRandom(3);
            bool sawMin = false, sawMax = false;

            for (int i = 0; i < 1000; i++)
            {
                int v = rng.Range(3, 7);
                Assert.That(v, Is.InRange(3, 7));
                sawMin |= v == 3;
                sawMax |= v == 7;
            }

            Assert.IsTrue(sawMin, "Alt sinir hic uretilmedi");
            Assert.IsTrue(sawMax, "Ust sinir hic uretilmedi");
        }

        [Test]
        public void Shuffle_KeepsAllItems_AndDoesNotModifyInput()
        {
            var input = new List<int> { 1, 2, 3, 4, 5, 6 };
            var rng = new SeededRandom(5);

            List<int> shuffled = rng.Shuffle(input);

            CollectionAssert.AreEquivalent(input, shuffled);
            CollectionAssert.AreEqual(new[] { 1, 2, 3, 4, 5, 6 }, input);
        }
    }
}
