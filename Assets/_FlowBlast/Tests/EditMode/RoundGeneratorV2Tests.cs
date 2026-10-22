using System.Collections.Generic;
using NUnit.Framework;

namespace FlowBlast.Core.Tests
{
    public class RoundGeneratorV2Tests
    {
        private readonly GameConfig _config = new GameConfig { Algorithm = AlgorithmVersion.V2 };

        /// <summary>Hak sinirinin devreye girmedigi testler icin bol hak.</summary>
        private int Plenty => _config.V2VirtualBudget;

        private static Board RandomRocks(uint seed, int count)
        {
            var rng = new SeededRandom(seed);
            var board = new Board();
            for (int i = 0; i < count; i++)
                board.Set(rng.Range(0, 5), rng.Range(0, 5), CellType.Rock);
            // Rastgele taslar bir hatti tamamen doldurmasin
            for (int y = 0; y < 6; y++)
                if (board.IsRowFull(y)) board.Set(0, y, CellType.Empty);
            for (int x = 0; x < 6; x++)
                if (board.IsColumnFull(x)) board.Set(x, 0, CellType.Empty);
            return board;
        }

        private static int SumLengths(RoundPlan plan)
        {
            int n = 0;
            foreach (IReadOnlyList<CellPos> s in plan.Strokes)
                n += s.Count;
            return n;
        }

        [Test]
        public void Plans_AreSolvable_AndNetCostMatchesStrokesMinusBlocks()
        {
            for (uint seed = 1; seed <= 40; seed++)
            {
                var gen = new RoundGeneratorV2(_config, new SeededRandom(seed));
                for (int round = 1; round <= 30; round += 3)
                {
                    Board board = RandomRocks(seed * 31 + (uint)round, round % 7);
                    int target = CostCurve.TargetCost(round, _config, new SeededRandom(seed + (uint)round));
                    RoundPlan plan = gen.Generate(board, round, target, CostCurve.StrokesFor(round, _config, new SeededRandom(seed)), Plenty);

                    Board start = plan.ClearRocks ? new Board() : board;
                    PlanStats? stats = PlanSimulator.Simulate(start, _config.V2VirtualBudget, plan, _config);
                    Assert.IsNotNull(stats, $"seed {seed} tur {round}: plan cozulemiyor");
                    Assert.AreEqual(_config.V2VirtualBudget - stats.Value.FinalBudget, plan.NetCost);
                    Assert.AreEqual(SumLengths(plan) - plan.Blocks.Count, plan.NetCost);
                }
            }
        }

        [Test]
        public void Plans_HitTargetCost()
        {
            int total = 0, exact = 0, within1 = 0;
            for (uint seed = 1; seed <= 60; seed++)
            {
                var rng = new SeededRandom(seed);
                var gen = new RoundGeneratorV2(_config, rng);
                for (int round = 1; round <= 30; round++)
                {
                    int target = CostCurve.TargetCost(round, _config, rng);
                    RoundPlan plan = gen.Generate(new Board(), round, target, CostCurve.StrokesFor(round, _config, rng), Plenty);
                    total++;
                    int miss = System.Math.Abs(plan.NetCost - target);
                    if (miss == 0) exact++;
                    if (miss <= 1) within1++;
                    Assert.AreEqual(target, plan.TargetCost);
                }
            }

            Assert.GreaterOrEqual(exact, total * 85 / 100, $"tam isabet {exact}/{total}");
            Assert.GreaterOrEqual(within1, total * 98 / 100, $"+/-1 isabet {within1}/{total}");
        }

        [Test]
        public void RequiredBudget_IsExactlyTheMinimumThatSolvesThePlan()
        {
            for (uint seed = 1; seed <= 40; seed++)
            {
                var rng = new SeededRandom(seed);
                var gen = new RoundGeneratorV2(_config, rng);
                int round = 5 + (int)(seed % 20);
                RoundPlan plan = gen.Generate(new Board(), round, CostCurve.TargetCost(round, _config, rng), 3, Plenty);

                Assert.IsNotNull(PlanSimulator.Simulate(new Board(), plan.RequiredBudget, plan, _config));
                if (plan.RequiredBudget > 1)
                    Assert.IsNull(PlanSimulator.Simulate(new Board(), plan.RequiredBudget - 1, plan, _config));
            }
        }

        [Test]
        public void RequiredBudget_HandComputed()
        {
            var a = new List<CellPos> { new CellPos(0, 0), new CellPos(1, 0), new CellPos(2, 0), new CellPos(3, 0) };
            var b = new List<CellPos> { new CellPos(0, 1), new CellPos(1, 1) };
            var strokes = new List<IReadOnlyList<CellPos>> { a, b };

            // 1. cizgi 4 hucre, net +2; 2. cizgi 2 hucre, net -2: once 4 hak gerekir, sonra 2 + 2 = 4.
            Assert.AreEqual(4, RoundGeneratorV2.RequiredBudget(strokes, new[] { 2, -2 }));
            // Net toplam 5 ise sonunda 1 hak kalmasi icin 6 gerekir.
            Assert.AreEqual(6, RoundGeneratorV2.RequiredBudget(strokes, new[] { 3, 2 }));
        }

        [Test]
        public void SameSeed_SamePlan()
        {
            RoundPlan a = new RoundGeneratorV2(_config, new SeededRandom(99)).Generate(RandomRocks(5, 4), 12, 4, 2, Plenty);
            RoundPlan b = new RoundGeneratorV2(_config, new SeededRandom(99)).Generate(RandomRocks(5, 4), 12, 4, 2, Plenty);

            CollectionAssert.AreEqual(a.Blocks, b.Blocks);
            Assert.AreEqual(a.Strokes.Count, b.Strokes.Count);
            for (int i = 0; i < a.Strokes.Count; i++)
                CollectionAssert.AreEqual(a.Strokes[i], b.Strokes[i]);
        }

        [Test]
        public void EarlyRounds_UseSingleStroke_LateRoundsSplit()
        {
            var rng = new SeededRandom(3);
            var gen = new RoundGeneratorV2(_config, rng);

            RoundPlan early = gen.Generate(new Board(), 1, CostCurve.TargetCost(1, _config, rng), 1, Plenty);
            Assert.AreEqual(1, early.Strokes.Count);

            int split = 0;
            for (int i = 0; i < 30; i++)
            {
                RoundPlan late = gen.Generate(new Board(), 20, CostCurve.TargetCost(20, _config, rng), 3, Plenty);
                if (late.Strokes.Count >= 2) split++;
            }
            Assert.GreaterOrEqual(split, 27);
        }

        [Test]
        public void WithRocksOnBoard_MostRoundsAreRescueWaves()
        {
            int rescues = 0, cleared = 0, total = 0;
            for (uint seed = 1; seed <= 100; seed++)
            {
                var gen = new RoundGeneratorV2(_config, new SeededRandom(seed));
                RoundPlan plan = gen.Generate(RandomRocks(seed + 1000, 5), 8, 2, 2, Plenty);
                total++;
                if (plan.Rescue)
                {
                    rescues++;
                    if (plan.RocksCleared > 0) cleared++;
                }
            }

            Assert.Greater(rescues, total / 2);
            Assert.GreaterOrEqual(cleared, rescues * 9 / 10);
        }

        [Test]
        public void NeverBornUnsolvable_PlanAlwaysFitsPlayersBudget()
        {
            for (uint seed = 1; seed <= 40; seed++)
            {
                for (int budget = 1; budget <= 8; budget++)
                {
                    Board board = RandomRocks(seed * 7 + (uint)budget, (int)(seed % 6));
                    var gen = new RoundGeneratorV2(_config, new SeededRandom(seed));
                    RoundPlan plan = gen.Generate(board, 30, 9, 3, budget);

                    Board start = plan.ClearRocks ? new Board() : board;
                    Assert.IsNotNull(PlanSimulator.Simulate(start, budget, plan, _config), $"seed {seed} hak {budget}");
                    Assert.LessOrEqual(plan.RequiredBudget, budget);
                    Assert.LessOrEqual(plan.NetCost, budget - 1);
                    Assert.LessOrEqual(plan.TargetCost, budget - 1);
                    Assert.AreEqual(9, plan.CurveCost);
                    Assert.IsTrue(plan.BudgetCapped);
                }
            }
        }

        [Test]
        public void CapOnlyLowersTarget_NeverRaisesIt()
        {
            var gen = new RoundGeneratorV2(_config, new SeededRandom(5));
            RoundPlan plan = gen.Generate(new Board(), 3, -2, 1, 20);

            Assert.AreEqual(-2, plan.TargetCost);
            Assert.AreEqual(-2, plan.CurveCost);
            Assert.IsFalse(plan.BudgetCapped);
        }

        [Test]
        public void PlentyOfBudget_CanAskForMoreThanStartBudget()
        {
            var gen = new RoundGeneratorV2(_config, new SeededRandom(11));
            RoundPlan plan = gen.Generate(new Board(), 40, 9, 3, Plenty);

            Assert.Greater(plan.RequiredBudget, _config.StartBudget);
        }
    }
}
