using NUnit.Framework;

namespace FlowBlast.Core.Tests
{
    public class CostCurveTests
    {
        private readonly GameConfig _config = new GameConfig { Algorithm = AlgorithmVersion.V2 };

        [Test]
        public void BreathRounds_AreEachHarderThanThePrevious()
        {
            int previous = int.MinValue;
            for (int round = 1; round <= 80; round++)
            {
                if (!CostCurve.IsBreath(round, _config))
                    continue;

                int cost = CostCurve.TargetCost(round, _config, new SeededRandom(1));
                Assert.Greater(cost, previous, $"Tur {round} nefes turu bir oncekinden pahali olmali.");
                previous = cost;
            }
        }

        [Test]
        public void CyclePeaks_KeepRising()
        {
            int period = _config.V2SawPeriod;
            double previous = double.MinValue;
            for (int cycle = 0; cycle < 20; cycle++)
            {
                double peak = CostCurve.BaseCost(cycle * period + period, _config);
                Assert.Greater(peak, previous);
                previous = peak;
            }
        }

        [Test]
        public void NoRepeatingEasyMediumHardCycle_SameCyclePositionGetsHarder()
        {
            int period = _config.V2SawPeriod;
            for (int pos = 1; pos <= period; pos++)
            {
                Assert.Greater(CostCurve.BaseCost(pos + period, _config), CostCurve.BaseCost(pos, _config));
            }
        }

        [Test]
        public void GoldenRule_LateCostAlwaysExceedsMaxBonusPerRound()
        {
            int maxBonus = ComboTracker.MaxBonusPerRound(_config, CostCurve.MaxStrokes(_config));
            for (uint seed = 1; seed <= 50; seed++)
            {
                var rng = new SeededRandom(seed);
                for (int round = _config.V2GoldenRuleFromRound; round < _config.V2GoldenRuleFromRound + 40; round++)
                    Assert.Greater(CostCurve.TargetCost(round, _config, rng), maxBonus);
            }
        }

        [Test]
        public void MaxBonusPerRound_DefaultsToPerfectPlusOneComboThreshold()
        {
            Assert.AreEqual(2, ComboTracker.MaxBonusPerRound(_config, 3));
        }

        [Test]
        public void TargetCost_IsDeterministicPerSeed()
        {
            var a = new SeededRandom(42);
            var b = new SeededRandom(42);
            for (int round = 1; round <= 50; round++)
                Assert.AreEqual(CostCurve.TargetCost(round, _config, a), CostCurve.TargetCost(round, _config, b));
        }

        [Test]
        public void Jitter_StaysWithinConfiguredRange()
        {
            for (uint seed = 1; seed <= 50; seed++)
            {
                var rng = new SeededRandom(seed);
                for (int round = 1; round < _config.V2GoldenRuleFromRound; round++)
                {
                    int cost = CostCurve.TargetCost(round, _config, rng);
                    double baseCost = CostCurve.BaseCost(round, _config);
                    Assert.LessOrEqual(System.Math.Abs(cost - baseCost), _config.V2CostJitter + 0.5 + 1e-9);
                }
            }
        }

        [Test]
        public void StrokesFor_SingleThenTwoThenTwoOrThree()
        {
            var rng = new SeededRandom(7);
            Assert.AreEqual(1, CostCurve.StrokesFor(1, _config, rng));
            Assert.AreEqual(1, CostCurve.StrokesFor(_config.V2TwoStrokesFromRound - 1, _config, rng));
            Assert.AreEqual(2, CostCurve.StrokesFor(_config.V2TwoStrokesFromRound, _config, rng));

            bool sawTwo = false, sawThree = false;
            for (int i = 0; i < 200; i++)
            {
                int n = CostCurve.StrokesFor(_config.V2ThreeStrokesFromRound + i, _config, rng);
                Assert.That(n == 2 || n == 3);
                sawTwo |= n == 2;
                sawThree |= n == 3;
            }
            Assert.IsTrue(sawTwo && sawThree);
        }
    }
}
