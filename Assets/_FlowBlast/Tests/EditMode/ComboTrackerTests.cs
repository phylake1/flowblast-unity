using System.Collections.Generic;
using NUnit.Framework;

namespace FlowBlast.Core.Tests
{
    public class ComboTrackerTests
    {
        private GameConfig _config;

        [SetUp]
        public void SetUp()
        {
            _config = new GameConfig { Algorithm = AlgorithmVersion.V2 };
        }

        /// <summary>Satir y'yi blok + tasla doldurur, (0,y) bos kalir; o hucreye 1 hucrelik cizgi satiri patlatir.</summary>
        private static void PrepareRow(Board board, int y, int blocks)
        {
            for (int x = 1; x < board.Width; x++)
                board.Set(x, y, x <= blocks ? CellType.Block : CellType.Rock);
        }

        private static List<CellPos> Cell(int x, int y)
        {
            return new List<CellPos> { new CellPos(x, y) };
        }

        private ReleaseResult Play(GameState state, ComboTracker combo, List<CellPos> path)
        {
            ReleaseResult r = ReleaseResolver.Resolve(state, path);
            combo.Apply(state, r);
            return r;
        }

        [Test]
        public void Streak_GrowsOnClear_ResetsOnMiss()
        {
            var state = new GameState(_config) { Budget = 20 };
            var combo = new ComboTracker(_config);
            state.Board.Set(5, 5, CellType.Block); // tur bitmesin

            PrepareRow(state.Board, 0, 2);
            Assert.AreEqual(1, Play(state, combo, Cell(0, 0)).ComboStreak);

            PrepareRow(state.Board, 1, 2);
            Assert.AreEqual(2, Play(state, combo, Cell(0, 1)).ComboStreak);

            ReleaseResult miss = Play(state, combo, Cell(0, 3));
            Assert.AreEqual(0, miss.ComboStreak);
            Assert.AreEqual(0, combo.Streak);
            Assert.AreEqual(0, miss.Gained);
        }

        [TestCase(0, 1.0)]
        [TestCase(1, 1.0)]
        [TestCase(2, 1.5)]
        [TestCase(3, 2.0)]
        [TestCase(7, 4.0)]
        [TestCase(30, 4.0)] // ust sinir
        public void StreakMultiplier_StepsByHalf_AndCaps(int streak, double expected)
        {
            Assert.AreEqual(expected, new ComboTracker(_config).StreakMultiplier(streak), 1e-9);
        }

        [Test]
        public void Score_UsesStreakAndMultiLineMultipliers()
        {
            var state = new GameState(_config) { Budget = 20 };
            var combo = new ComboTracker(_config, streak: 2); // bu cizgi 3. -> x2
            state.Board.Set(5, 5, CellType.Block);

            // Satir 0 ve sutun 0, (0,0) haric dolu: tek hucre ikisini birden patlatir.
            for (int i = 1; i < 6; i++)
            {
                state.Board.Set(i, 0, CellType.Block);
                state.Board.Set(0, i, i == 5 ? CellType.Rock : CellType.Block);
            }
            ReleaseResult r = Play(state, combo, Cell(0, 0));

            // 9 blok x 5 puan x 2 (seri 3) x 2 (2 hat)
            Assert.AreEqual(9, r.BlocksCleared);
            Assert.AreEqual(4.0, r.ScoreMultiplier, 1e-9);
            Assert.AreEqual(180, r.Gained);
            Assert.AreEqual(180, state.Score);
        }

        [Test]
        public void ComboThresholds_GiveOneBudgetEach_ThenRaiseTheBar()
        {
            var state = new GameState(_config) { Budget = 50 };
            var combo = new ComboTracker(_config);
            state.Board.Set(5, 5, CellType.Block);

            var bonusAt = new List<int>();
            for (int i = 1; i <= 20; i++)
            {
                PrepareRow(state.Board, 0, 1);
                ReleaseResult r = Play(state, combo, Cell(0, 0));
                if (r.ComboBonusBudget > 0)
                    bonusAt.Add(i);
            }

            CollectionAssert.AreEqual(new[] { 5, 10, 20 }, bonusAt);
            Assert.AreEqual(40, combo.NextThreshold);
        }

        [Test]
        public void BrokenStreak_RestartsThresholds()
        {
            var combo = new ComboTracker(_config, streak: 12, bonusStep: 2);
            var state = new GameState(_config) { Budget = 20 };
            state.Board.Set(5, 5, CellType.Block);

            Play(state, combo, Cell(0, 3)); // patlatmayan cizgi
            Assert.AreEqual(0, combo.BonusStep);
            Assert.AreEqual(5, combo.NextThreshold);
        }

        [Test]
        public void Perfect_GivesBudgetAndBigBonus()
        {
            // Satir 0: 4 blok + onceden kalan 1 tas; tek hucrelik cizgi hepsini patlatir -> All Clear (kurtaris)
            var state = new GameState(_config) { Budget = 5 };
            var combo = new ComboTracker(_config);
            for (int x = 1; x < 5; x++)
                state.Board.Set(x, 0, CellType.Block);
            state.Board.Set(5, 0, CellType.Rock);

            ReleaseResult r = Play(state, combo, Cell(0, 0));

            Assert.IsTrue(r.RoundComplete);
            Assert.IsTrue(r.IsPerfect);
            Assert.AreEqual(1, r.BonusBudget);
            Assert.AreEqual(5 - 1 + 4 + 1, state.Budget);
            Assert.AreEqual(20 + _config.PerfectBonusScore, r.Gained);
            Assert.AreEqual(_config.PerfectBonusScore, r.RoundBonusScore);
        }

        [Test]
        public void EmptyBoardWithoutOldRocks_IsNotPerfect()
        {
            // Siradan tur sonu: tahta bosaldi ama temizlenecek eski tas yoktu -> All Clear degil
            var state = new GameState(_config) { Budget = 5 };
            var combo = new ComboTracker(_config);
            for (int x = 1; x < 6; x++)
                state.Board.Set(x, 0, CellType.Block);

            ReleaseResult r = Play(state, combo, Cell(0, 0));

            Assert.IsTrue(r.RoundComplete);
            Assert.IsFalse(r.IsPerfect);
            Assert.AreEqual(0, r.BonusBudget);
            Assert.AreEqual(_config.ClearBonusScore, r.RoundBonusScore);
        }

        [Test]
        public void StrokeLeavingRocks_BreaksStreak()
        {
            // Satiri patlatan ama baska satirda tas birakan cizgi temiz degildir
            var state = new GameState(_config) { Budget = 20 };
            var combo = new ComboTracker(_config, streak: 3);
            state.Board.Set(5, 5, CellType.Block); // tur bitmesin
            PrepareRow(state.Board, 0, 2);

            var path = new List<CellPos> { new CellPos(0, 0), new CellPos(0, 1) };
            ReleaseResult r = Play(state, combo, path);

            Assert.Greater(r.ClearedCells.Count, 0);
            Assert.AreEqual(1, r.NewRocks.Count);
            Assert.AreEqual(0, r.ComboStreak);
        }

        [Test]
        public void ClearWithRocksLeft_GivesScoreBonusButNoBudget()
        {
            var state = new GameState(_config) { Budget = 5 };
            var combo = new ComboTracker(_config);
            for (int x = 1; x < 6; x++)
                state.Board.Set(x, 0, CellType.Block);
            state.Board.Set(3, 3, CellType.Rock);

            ReleaseResult r = Play(state, combo, Cell(0, 0));

            Assert.IsTrue(r.RoundComplete);
            Assert.IsFalse(r.IsPerfect);
            Assert.AreEqual(0, r.BonusBudget);
            Assert.AreEqual(_config.ClearBonusScore, r.RoundBonusScore);
        }

        [Test]
        public void PerfectBonus_SavesFromZeroBudget()
        {
            // Satir 0: 4 tas, 2 bos. 2 hucrelik cizgi hakki 2'den 0'a indirir, tahta tamamen bosalir.
            var state = new GameState(_config) { Budget = 2 };
            var combo = new ComboTracker(_config);
            for (int x = 2; x < 6; x++)
                state.Board.Set(x, 0, CellType.Rock);

            ReleaseResult r = Play(state, combo, new List<CellPos> { new CellPos(0, 0), new CellPos(1, 0) });

            Assert.IsTrue(r.IsPerfect);
            Assert.AreEqual(1, state.Budget);
            Assert.IsFalse(r.GameOver);
        }

        [Test]
        public void Preview_IncludesBonus_WithoutTouchingRealStreak()
        {
            var state = new GameState(_config) { Budget = 5 };
            var combo = new ComboTracker(_config, streak: 4);
            PrepareRow(state.Board, 0, 3);
            state.Board.Set(5, 5, CellType.Block);

            ReleaseResult preview = ReleasePreview.Compute(state, Cell(0, 0), combo);

            Assert.AreEqual(1, preview.ComboBonusBudget);
            Assert.AreEqual(5, preview.ComboStreak);
            Assert.AreEqual(4, combo.Streak);
            Assert.AreEqual(5, state.Budget);
            Assert.AreEqual(CellType.Empty, state.Board.Get(0, 0));
        }
    }
}
