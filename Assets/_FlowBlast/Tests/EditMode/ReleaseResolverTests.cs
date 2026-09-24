using System;
using NUnit.Framework;

namespace FlowBlast.Core.Tests
{
    public class ReleaseResolverTests
    {
        private static CellPos P(int x, int y) => new CellPos(x, y);

        [Test]
        public void CompletingRow_ClearsIt_AndRefundsBlocks()
        {
            var state = new GameState();
            for (int x = 0; x < 3; x++)
                state.Board.Set(x, 0, CellType.Block);

            ReleaseResult r = ReleaseResolver.Resolve(state, new[] { P(3, 0), P(4, 0), P(5, 0) });

            CollectionAssert.AreEqual(new[] { 0 }, r.ClearedRows);
            CollectionAssert.IsEmpty(r.ClearedColumns);
            Assert.AreEqual(6, r.ClearedCells.Count);
            Assert.AreEqual(3, r.BlocksCleared);
            Assert.AreEqual(15, r.Gained);          // 3 blok x 5 puan
            Assert.IsFalse(r.IsCombo);
            CollectionAssert.IsEmpty(r.NewRocks);   // yolun tamami patladi
            Assert.IsTrue(r.RoundComplete);
            Assert.IsFalse(r.GameOver);

            Assert.AreEqual(6, state.Budget);       // 6 - 3 + 3
            Assert.AreEqual(15, state.Score);
            Assert.AreEqual(1, state.Strokes);
            Assert.AreEqual(36, state.Board.Count(CellType.Empty));
        }

        [Test]
        public void PathWithoutClear_TurnsIntoRocks_AndCostsBudget()
        {
            var state = new GameState();
            state.Board.Set(0, 0, CellType.Block);
            state.Board.Set(1, 0, CellType.Block);

            ReleaseResult r = ReleaseResolver.Resolve(state, new[] { P(0, 1), P(1, 1) });

            CollectionAssert.IsEmpty(r.ClearedRows);
            CollectionAssert.IsEmpty(r.ClearedColumns);
            Assert.AreEqual(0, r.BlocksCleared);
            Assert.AreEqual(0, r.Gained);
            CollectionAssert.AreEqual(new[] { P(0, 1), P(1, 1) }, r.NewRocks);
            Assert.IsFalse(r.RoundComplete);
            Assert.IsFalse(r.GameOver);

            Assert.AreEqual(4, state.Budget);       // 6 - 2
            Assert.AreEqual(0, state.Score);
            Assert.AreEqual(CellType.Rock, state.Board.Get(0, 1));
            Assert.AreEqual(CellType.Rock, state.Board.Get(1, 1));
        }

        [Test]
        public void RowAndColumnTogether_IsCombo_AndDoublesPoints()
        {
            var state = new GameState();
            for (int i = 1; i < 6; i++)
            {
                state.Board.Set(i, 0, CellType.Block); // satir 0
                state.Board.Set(0, i, CellType.Block); // sutun 0
            }

            // Kosedeki tek hucre hem satiri hem sutunu tamamliyor
            ReleaseResult r = ReleaseResolver.Resolve(state, new[] { P(0, 0) });

            CollectionAssert.AreEqual(new[] { 0 }, r.ClearedRows);
            CollectionAssert.AreEqual(new[] { 0 }, r.ClearedColumns);
            Assert.AreEqual(11, r.ClearedCells.Count); // kose iki kez sayilmaz
            Assert.AreEqual(10, r.BlocksCleared);
            Assert.IsTrue(r.IsCombo);
            Assert.AreEqual(100, r.Gained);           // 10 blok x 5 puan x 2 kombo
            Assert.AreEqual(15, state.Budget);        // 6 - 1 + 10
            Assert.IsTrue(r.RoundComplete);
        }

        [Test]
        public void RocksInClearedLine_AreRemoved_ButGiveNoBudget()
        {
            var state = new GameState();
            for (int x = 0; x < 3; x++)
                state.Board.Set(x, 0, CellType.Rock);
            state.Board.Set(3, 0, CellType.Block);

            ReleaseResult r = ReleaseResolver.Resolve(state, new[] { P(4, 0), P(5, 0) });

            Assert.AreEqual(1, r.BlocksCleared);
            Assert.AreEqual(5, r.Gained);
            Assert.AreEqual(5, state.Budget);         // 6 - 2 + 1
            Assert.AreEqual(CellType.Empty, state.Board.Get(0, 0));
            Assert.AreEqual(0, state.Board.Count(CellType.Rock));
        }

        [Test]
        public void BudgetReachingZero_IsGameOver()
        {
            var state = new GameState { Budget = 2 };
            state.Board.Set(5, 5, CellType.Block);

            ReleaseResult r = ReleaseResolver.Resolve(state, new[] { P(0, 0), P(1, 0) });

            Assert.AreEqual(0, state.Budget);
            Assert.IsTrue(r.GameOver);
            Assert.IsFalse(r.RoundComplete);
        }

        [Test]
        public void EmptyPath_ChangesNothing()
        {
            var state = new GameState();
            state.Board.Set(2, 2, CellType.Block);

            ReleaseResult r = ReleaseResolver.Resolve(state, Array.Empty<CellPos>());

            Assert.AreEqual(0, r.Gained);
            Assert.IsFalse(r.RoundComplete);
            Assert.IsFalse(r.GameOver);
            Assert.AreEqual(6, state.Budget);
            Assert.AreEqual(0, state.Strokes);
            Assert.AreEqual(CellType.Block, state.Board.Get(2, 2));
        }

        [Test]
        public void PathOnOccupiedCell_Throws()
        {
            var state = new GameState();
            state.Board.Set(0, 0, CellType.Block);

            Assert.Throws<ArgumentException>(() => ReleaseResolver.Resolve(state, new[] { P(0, 0) }));
        }

        [Test]
        public void DrawPath_And_Resolver_WorkTogether()
        {
            var state = new GameState();
            for (int x = 0; x < 4; x++)
                state.Board.Set(x, 5, CellType.Block);

            var path = new DrawPath();
            path.MoveTo(state, P(4, 5));
            path.MoveTo(state, P(5, 5));

            ReleaseResult r = ReleaseResolver.Resolve(state, path.Cells);

            CollectionAssert.AreEqual(new[] { 5 }, r.ClearedRows);
            Assert.AreEqual(4, r.BlocksCleared);
            Assert.AreEqual(8, state.Budget);         // 6 - 2 + 4
            Assert.AreEqual(20, state.Score);
        }
    }
}
