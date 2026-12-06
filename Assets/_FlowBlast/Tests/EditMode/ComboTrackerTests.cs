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

        /// <summary>Tahta temiz biter: satir 0'in 4 blogu + onceden kalan 1 tas patlar, cizgi tas birakmaz.</summary>
        private ReleaseResult PlayAllClear(GameState state, ComboTracker combo)
        {
            state.Board.Clear();
            for (int x = 1; x < 5; x++)
                state.Board.Set(x, 0, CellType.Block);
            state.Board.Set(5, 0, CellType.Rock);
            return Play(state, combo, Cell(0, 0));
        }

        /// <summary>Tahta temizlenir ama cizgi tas birakir (0,1): ALL CLEAR olur, kombo sifirlanir.</summary>
        private ReleaseResult PlayDirtyClear(GameState state, ComboTracker combo)
        {
            state.Board.Clear();
            for (int x = 1; x < 6; x++)
                state.Board.Set(x, 0, CellType.Block);
            return Play(state, combo, new List<CellPos> { new CellPos(0, 0), new CellPos(0, 1) });
        }

        [Test]
        public void Combo_GrowsByOne_OnEveryCleanBoardClear_AndGivesOneBudgetEveryThree()
        {
            var state = new GameState(_config) { Budget = 50 };
            var combo = new ComboTracker(_config);

            int[] bonus = { 0, 0, 1, 0, 0, 1 };
            for (int i = 0; i < 6; i++)
            {
                ReleaseResult r = PlayAllClear(state, combo);
                Assert.IsTrue(r.IsPerfect, "temizleme " + (i + 1));
                Assert.AreEqual(i + 1, r.ComboStreak, "kombo " + (i + 1));
                Assert.AreEqual(bonus[i], r.BonusBudget, "hak " + (i + 1));
            }
        }

        [Test]
        public void RoundLeavingRocks_ResetsCombo_ButStillGivesRoundBonus()
        {
            var state = new GameState(_config) { Budget = 20 };
            var combo = new ComboTracker(_config, streak: 4);

            ReleaseResult r = PlayDirtyClear(state, combo);

            Assert.IsTrue(r.IsPerfect);
            Assert.AreEqual(0, r.ComboStreak);
            Assert.AreEqual(0, combo.Streak);
            Assert.AreEqual(0, r.BonusBudget);
            Assert.AreEqual(_config.PerfectBonusScore, r.RoundBonusScore);
        }

        [Test]
        public void RocksMidRound_DoNotResetCombo_UntilTheRoundEnds()
        {
            var state = new GameState(_config) { Budget = 20 };
            var combo = new ComboTracker(_config, streak: 3);
            state.Board.Set(5, 5, CellType.Block); // tur bitmesin
            PrepareRow(state.Board, 0, 2);

            // Satiri patlatir ama (0,1)'i tas birakir; tur bitmedi
            ReleaseResult first = Play(state, combo, new List<CellPos> { new CellPos(0, 0), new CellPos(0, 1) });
            Assert.AreEqual(1, first.NewRocks.Count);
            Assert.IsFalse(first.RoundComplete);
            Assert.AreEqual(3, combo.Streak);

            // Turu temiz cizgiyle bitirse bile tur kirli: kombo sifirlanir
            for (int x = 1; x < 5; x++)
                state.Board.Set(x, 5, CellType.Rock);
            ReleaseResult last = Play(state, combo, Cell(0, 5));
            Assert.IsTrue(last.RoundComplete);
            Assert.AreEqual(0, combo.Streak);
        }

        [TestCase(0, 1.0)]
        [TestCase(1, 1.0)]
        [TestCase(2, 1.5)]
        [TestCase(3, 2.0)]
        [TestCase(5, 3.0)]
        [TestCase(9, 5.0)]
        [TestCase(30, 5.0)] // ust sinir
        public void ComboMultiplier_StepsByHalf_AndCapsAtFive(int streak, double expected)
        {
            Assert.AreEqual(expected, new ComboTracker(_config).StreakMultiplier(streak), 1e-9);
        }

        [Test]
        public void Score_UsesComboAndMultiLineMultipliers()
        {
            var state = new GameState(_config) { Budget = 20 };
            var combo = new ComboTracker(_config, streak: 2); // kombo 2 -> x1.5
            state.Board.Set(5, 5, CellType.Block);

            // Satir 0 ve sutun 0, (0,0) haric dolu: tek hucre ikisini birden patlatir.
            for (int i = 1; i < 6; i++)
            {
                state.Board.Set(i, 0, CellType.Block);
                state.Board.Set(0, i, i == 5 ? CellType.Rock : CellType.Block);
            }
            ReleaseResult r = Play(state, combo, Cell(0, 0));

            // 9 blok x 5 puan x 1.5 (kombo 2) x 2 (2 hat)
            Assert.AreEqual(9, r.BlocksCleared);
            Assert.AreEqual(3.0, r.ScoreMultiplier, 1e-9);
            Assert.AreEqual(135, r.Gained);
            Assert.AreEqual(135, state.Score);
        }

        [Test]
        public void StrokeThatPopsNothing_DoesNotTouchCombo()
        {
            var state = new GameState(_config) { Budget = 20 };
            var combo = new ComboTracker(_config, streak: 3);
            state.Board.Set(5, 5, CellType.Block);

            ReleaseResult r = Play(state, combo, Cell(0, 3));

            Assert.AreEqual(3, r.ComboStreak);
            Assert.AreEqual(0, r.Gained);
        }

        [Test]
        public void BudgetCap_ClampsRefund_AndTurnsExcessIntoScore()
        {
            var state = new GameState(_config) { Budget = 16 }; // 12 - 1 + 5
            ReleaseResolver.ApplyBudgetCap(state, 12, 1);
            Assert.AreEqual(12, state.Budget);
            Assert.AreEqual(4 * _config.ExcessBonus, state.Score);
        }

        [Test]
        public void BudgetCap_KeepsComboBudgetAboveCap()
        {
            var state = new GameState(_config) { Budget = 16 }; // 14 - 1 + 3
            ReleaseResolver.ApplyBudgetCap(state, 14, 1);
            Assert.AreEqual(13, state.Budget); // 14 - 1: tavan, kombo hakkini silmez ama iadeyle de buyumez
            Assert.AreEqual(3 * _config.ExcessBonus, state.Score);
        }

        [Test]
        public void AllClearAlone_GivesNoBudget()
        {
            var state = new GameState(_config) { Budget = 5 };
            ReleaseResult r = PlayAllClear(state, new ComboTracker(_config));
            Assert.IsTrue(r.IsPerfect);
            Assert.AreEqual(0, r.BonusBudget);
            Assert.AreEqual(5 - 1 + 4, state.Budget);
            Assert.AreEqual(_config.PerfectBonusScore, r.RoundBonusScore);
        }

        [Test]
        public void ClearWithOldRocksLeft_IsStillCleanAllClear()
        {
            var state = new GameState(_config) { Budget = 5 };
            var combo = new ComboTracker(_config);
            for (int x = 1; x < 6; x++)
                state.Board.Set(x, 0, CellType.Block);
            state.Board.Set(3, 3, CellType.Rock); // onceden kalan tas: kombo bozmaz

            ReleaseResult r = Play(state, combo, Cell(0, 0));

            Assert.IsTrue(r.RoundComplete);
            Assert.IsTrue(r.IsPerfect);
            Assert.AreEqual(0, r.BonusBudget);
            Assert.AreEqual(1, combo.Streak);
        }

        [Test]
        public void ComboBudget_SavesFromZeroBudget()
        {
            // Satir 0: 4 tas, 2 bos. 2 hucrelik cizgi hakki 2'den 0'a indirir, tahta temiz biter.
            // 3. kombo: +1 hak hakki 0'dan kurtarir.
            var state = new GameState(_config) { Budget = 2 };
            var combo = new ComboTracker(_config, streak: 2);
            for (int x = 2; x < 6; x++)
                state.Board.Set(x, 0, CellType.Rock);

            ReleaseResult r = Play(state, combo, new List<CellPos> { new CellPos(0, 0), new CellPos(1, 0) });

            Assert.IsTrue(r.IsPerfect);
            Assert.AreEqual(1, r.BonusBudget);
            Assert.AreEqual(1, state.Budget);
            Assert.IsFalse(r.GameOver);
        }

        [Test]
        public void Preview_IncludesCombo_WithoutTouchingRealStreak()
        {
            var state = new GameState(_config) { Budget = 5 };
            var combo = new ComboTracker(_config, streak: 4);
            PrepareRow(state.Board, 0, 3); // tek hucreyle tahta temiz biter

            ReleaseResult preview = ReleasePreview.Compute(state, Cell(0, 0), combo);

            Assert.AreEqual(5, preview.ComboStreak);
            Assert.AreEqual(4, combo.Streak);
            Assert.AreEqual(5, state.Budget);
            Assert.AreEqual(CellType.Empty, state.Board.Get(0, 0));
        }
    }
}
