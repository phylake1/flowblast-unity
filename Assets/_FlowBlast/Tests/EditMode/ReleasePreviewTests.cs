using NUnit.Framework;

namespace FlowBlast.Core.Tests
{
    public class ReleasePreviewTests
    {
        [Test]
        public void Preview_PredictsResult_WithoutChangingState()
        {
            var session = new GameSession(seed: 1);
            session.StartNewGame(tutorial: true);
            int budgetBefore = session.State.Budget;
            int blocksBefore = session.State.Board.Count(CellType.Block);

            foreach (CellPos p in session.Plan.Strokes[0])
                session.MoveTo(p);
            ReleaseResult preview = session.Preview;

            Assert.IsNotNull(preview);
            CollectionAssert.AreEqual(new[] { 4 }, preview.ClearedRows);
            Assert.AreEqual(2, preview.BlocksCleared);
            Assert.AreEqual(budgetBefore, session.State.Budget, "onizleme hakki degistirmemeli");
            Assert.AreEqual(blocksBefore, session.State.Board.Count(CellType.Block), "onizleme tahtayi degistirmemeli");

            ReleaseResult real = session.Release();
            Assert.AreEqual(preview.BlocksCleared, real.BlocksCleared);
            Assert.AreEqual(preview.Gained, real.Gained);
        }

        [Test]
        public void Preview_IsNull_WhenNotDrawing()
        {
            var session = new GameSession(seed: 1);
            session.StartNewGame();

            Assert.IsNull(session.Preview);
        }

        [Test]
        public void Preview_Updates_AsPathChanges()
        {
            var session = new GameSession(seed: 1);
            session.StartNewGame(tutorial: true);

            session.MoveTo(new CellPos(2, 4));
            Assert.AreEqual(0, session.Preview.BlocksCleared);

            session.MoveTo(new CellPos(3, 4));
            session.MoveTo(new CellPos(4, 4));
            session.MoveTo(new CellPos(5, 4));
            Assert.AreEqual(2, session.Preview.BlocksCleared);

            session.ClearPath();
            Assert.IsNull(session.Preview);
        }
    }
}
