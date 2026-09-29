using NUnit.Framework;

namespace FlowBlast.Core.Tests
{
    public class TutorialTests
    {
        private static CellPos P(int x, int y) => new CellPos(x, y);

        private static GameSession StartTutorial()
        {
            var session = new GameSession(seed: 1);
            session.StartNewGame(tutorial: true);
            return session;
        }

        [Test]
        public void Tutorial_StartsAtFirstStep_WithTarget()
        {
            GameSession session = StartTutorial();

            Assert.IsTrue(session.TutorialActive);
            Assert.AreEqual(0, session.TutorialStep);
            CollectionAssert.AreEqual(Tutorial.GhostPath(), session.TutorialTarget);
        }

        [Test]
        public void CellsOutsideTarget_CannotBeDrawn()
        {
            GameSession session = StartTutorial();

            session.MoveTo(P(0, 0)); // hedef satir 4'te; (0,0) hedef degil
            Assert.AreEqual(0, session.CurrentPath.Count);

            session.MoveTo(P(2, 4)); // hedefin ilk hucresi
            session.MoveTo(P(2, 3)); // komsu ama hedef disi
            Assert.AreEqual(1, session.CurrentPath.Count);
        }

        [Test]
        public void TargetCanBeDrawnInReverse()
        {
            GameSession session = StartTutorial();

            session.MoveTo(P(5, 4));
            session.MoveTo(P(4, 4));
            session.MoveTo(P(3, 4));
            session.MoveTo(P(2, 4));
            ReleaseResult r = session.Release();

            Assert.IsNotNull(r);
            CollectionAssert.AreEqual(new[] { 4 }, r.ClearedRows);
            Assert.AreEqual(1, session.TutorialStep);
        }

        [Test]
        public void IncompleteStroke_IsRejected_WithoutCost()
        {
            GameSession session = StartTutorial();
            int rejected = 0;
            session.TutorialRejected += () => rejected++;

            session.MoveTo(P(2, 4));
            session.MoveTo(P(3, 4));
            ReleaseResult r = session.Release();

            Assert.IsNull(r);
            Assert.AreEqual(1, rejected);
            Assert.AreEqual(6, session.State.Budget, "eksik cizgi hak harcamamali");
            Assert.AreEqual(0, session.State.Strokes);
            Assert.AreEqual(0, session.TutorialStep);
            Assert.AreEqual(CellType.Empty, session.State.Board.Get(2, 4), "eksik cizgi tasa donmemeli");
        }

        [Test]
        public void CompletingAllSteps_FinishesTutorial()
        {
            GameSession session = StartTutorial();
            int completed = 0;
            session.TutorialCompleted += () => completed++;

            for (int step = 0; step < 3; step++)
            {
                Assert.AreEqual(step, session.TutorialStep);
                foreach (CellPos p in session.TutorialTarget)
                    session.MoveTo(p);
                Assert.IsNotNull(session.Release(), $"adim {step} kabul edilmedi");
            }

            Assert.IsFalse(session.TutorialActive);
            Assert.IsNull(session.TutorialTarget);
            Assert.AreEqual(1, completed);
            Assert.AreEqual(4, session.State.Budget);
            Assert.AreEqual(0, session.State.Board.Count(CellType.Block));
        }

        [Test]
        public void AfterTutorial_DrawingIsFree()
        {
            GameSession session = StartTutorial();
            for (int step = 0; step < 3; step++)
            {
                foreach (CellPos p in session.TutorialTarget)
                    session.MoveTo(p);
                session.Release();
            }

            session.StartNextRound();
            Assert.IsFalse(session.TutorialActive);

            // Herhangi bir bos hucreden cizim baslayabilmeli
            for (int y = 0; y < 6; y++)
                for (int x = 0; x < 6; x++)
                    if (session.State.Board.IsEmpty(x, y))
                    {
                        session.MoveTo(P(x, y));
                        Assert.AreEqual(1, session.CurrentPath.Count);
                        return;
                    }
        }

        [Test]
        public void NormalGame_HasNoTutorial()
        {
            var session = new GameSession(seed: 1);
            session.StartNewGame();

            Assert.IsFalse(session.TutorialActive);
            Assert.IsNull(session.TutorialTarget);
        }
    }
}
