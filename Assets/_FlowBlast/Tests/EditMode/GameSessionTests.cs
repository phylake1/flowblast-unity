using System.Collections.Generic;
using NUnit.Framework;

namespace FlowBlast.Core.Tests
{
    public class GameSessionTests
    {
        [Test]
        public void StartNewGame_StartsFirstRoundAsEasy()
        {
            var session = new GameSession(seed: 1);
            int roundStarted = 0, updated = 0;
            session.RoundStarted += () => roundStarted++;
            session.Updated += () => updated++;

            session.StartNewGame();

            Assert.AreEqual(1, session.State.Round);
            Assert.AreEqual(RoundKind.Easy, session.Kind);
            Assert.AreEqual(6, session.State.Budget);
            Assert.Greater(session.State.Board.Count(CellType.Block), 0);
            Assert.AreEqual(1u, session.CurrentSeed);
            Assert.AreEqual(1, roundStarted);
            Assert.GreaterOrEqual(updated, 1);
        }

        [Test]
        public void SeededSession_PlayedPerfectly_MatchesPrototype()
        {
            // Beklenen degerler RoundGeneratorTests.Seed1 ile ayni (web prototipinden)
            int[] expectedBudget = { 10, 10, 7, 3, 4 };
            int[] expectedScore = { 55, 175, 235, 325, 425 };
            int[] expectedExcess = { 0, 2, 3, 0, 0 };

            var session = new GameSession(seed: 1);
            session.StartNewGame();

            for (int round = 0; round < expectedBudget.Length; round++)
            {
                if (round > 0)
                    session.StartNextRound();

                Assert.AreEqual(expectedExcess[round], session.LastExcess, $"tur {round + 1} kirpilan hak");

                ReleaseResult last = PlaySolution(session);

                Assert.IsTrue(last.RoundComplete, $"tur {round + 1} tamamlanmadi");
                Assert.AreEqual(expectedBudget[round], session.State.Budget, $"tur {round + 1} hak");
                Assert.AreEqual(expectedScore[round], session.State.Score, $"tur {round + 1} puan");
            }
        }

        [Test]
        public void SameSeed_GivesSameFirstRound()
        {
            var a = new GameSession();
            var b = new GameSession();

            a.StartNewGame(seed: 12345);
            b.StartNewGame(seed: 12345);

            CollectionAssert.AreEqual(a.Plan.Blocks, b.Plan.Blocks);
        }

        [Test]
        public void MoveTo_BuildsPath_AndFiresUpdatedOnlyOnChange()
        {
            var session = new GameSession(seed: 1);
            session.StartNewGame();
            CellPos start = FindEmptyCell(session.State.Board);
            int updated = 0;
            session.Updated += () => updated++;

            session.MoveTo(start);
            session.MoveTo(start); // ayni hucre: degisiklik yok

            Assert.AreEqual(1, session.CurrentPath.Count);
            Assert.AreEqual(1, updated);
        }

        [Test]
        public void ClearPath_CancelsDrawing()
        {
            var session = new GameSession(seed: 1);
            session.StartNewGame();
            session.MoveTo(FindEmptyCell(session.State.Board));

            session.ClearPath();

            Assert.AreEqual(0, session.CurrentPath.Count);
            Assert.IsNull(session.Release());
            Assert.AreEqual(6, session.State.Budget);
        }

        [Test]
        public void RunningOutOfBudget_EndsGame_AndSavesScores()
        {
            var storage = new InMemoryScoreStorage { Best = 0 };
            var session = new GameSession(storage: storage, seed: 1);
            session.StartNewGame();
            session.State.Score = 99;
            session.AddBudget(1 - session.State.Budget); // hak = 1
            int ended = 0;
            session.GameEnded += () => ended++;

            session.MoveTo(FindHarmlessCell(session.State.Board));
            ReleaseResult r = session.Release();

            Assert.IsTrue(r.GameOver);
            Assert.IsTrue(session.IsOver);
            Assert.AreEqual(1, ended);
            Assert.IsTrue(session.NewBest);
            Assert.AreEqual(99, storage.Best);
            Assert.AreEqual(99, storage.Last);
        }

        [Test]
        public void LowerScore_DoesNotReplaceBest()
        {
            var storage = new InMemoryScoreStorage { Best = 500 };
            var session = new GameSession(storage: storage, seed: 1);
            session.StartNewGame();
            session.AddBudget(1 - session.State.Budget);

            session.MoveTo(FindHarmlessCell(session.State.Board));
            session.Release();

            Assert.IsFalse(session.NewBest);
            Assert.AreEqual(500, session.Best);
            Assert.AreEqual(500, storage.Best);
            Assert.AreEqual(0, storage.Last);
        }

        [Test]
        public void AfterGameOver_DrawingIsIgnored()
        {
            var session = new GameSession(seed: 1);
            session.StartNewGame();
            session.AddBudget(1 - session.State.Budget);
            session.MoveTo(FindHarmlessCell(session.State.Board));
            session.Release();

            session.MoveTo(FindEmptyCell(session.State.Board));

            Assert.AreEqual(0, session.CurrentPath.Count);
            Assert.IsNull(session.Release());
        }

        [Test]
        public void Tutorial_IsSolvedByItsThreeStrokes()
        {
            var session = new GameSession(seed: 1);
            session.StartNewGame(tutorial: true);

            Assert.IsTrue(session.TutorialActive);
            Assert.AreEqual(8, session.State.Board.Count(CellType.Block));
            CollectionAssert.AreEqual(session.Plan.Strokes[0], Tutorial.GhostPath());

            ReleaseResult last = PlaySolution(session);

            Assert.IsFalse(session.TutorialActive);
            Assert.IsTrue(last.RoundComplete);
            Assert.AreEqual(4, session.State.Budget);
            Assert.AreEqual(40, session.State.Score);

            session.StartNextRound();
            Assert.AreEqual(2, session.State.Round);
            Assert.AreEqual(RoundKind.Medium, session.Kind);
        }

        [Test]
        public void Released_Event_CarriesResult()
        {
            var session = new GameSession(seed: 1);
            session.StartNewGame(tutorial: true);
            ReleaseResult received = null;
            session.Released += r => received = r;

            foreach (CellPos p in session.Plan.Strokes[0])
                session.MoveTo(p);
            ReleaseResult returned = session.Release();

            Assert.AreSame(returned, received);
            CollectionAssert.AreEqual(new[] { 4 }, received.ClearedRows);
        }

        [Test]
        public void UsingSessionBeforeStart_Throws()
        {
            var session = new GameSession();

            Assert.Throws<System.InvalidOperationException>(() => session.MoveTo(new CellPos(0, 0)));
        }

        // ------------------------------------------------------------------

        /// <summary>Planin cozum cizgilerini parmak hareketiyle oynar.</summary>
        private static ReleaseResult PlaySolution(GameSession session)
        {
            ReleaseResult last = null;
            foreach (IReadOnlyList<CellPos> stroke in session.Plan.Strokes)
            {
                if (session.State.Board.Count(CellType.Block) == 0)
                    break;

                foreach (CellPos p in stroke)
                    session.MoveTo(p);

                Assert.AreEqual(stroke.Count, session.CurrentPath.Count, "cizgi tam cizilemedi");
                last = session.Release();
            }
            return last;
        }

        private static CellPos FindEmptyCell(Board board)
        {
            for (int y = 0; y < board.Height; y++)
                for (int x = 0; x < board.Width; x++)
                    if (board.IsEmpty(x, y))
                        return new CellPos(x, y);

            Assert.Fail("Bos hucre yok");
            return default;
        }

        /// <summary>Doldurulunca hicbir satir/sutunu tamamlamayan bos hucre.</summary>
        private static CellPos FindHarmlessCell(Board board)
        {
            for (int y = 0; y < board.Height; y++)
            {
                for (int x = 0; x < board.Width; x++)
                {
                    if (!board.IsEmpty(x, y))
                        continue;

                    board.Set(x, y, CellType.Rock);
                    bool completes = board.IsRowFull(y) || board.IsColumnFull(x);
                    board.Set(x, y, CellType.Empty);

                    if (!completes)
                        return new CellPos(x, y);
                }
            }

            Assert.Fail("Uygun hucre yok");
            return default;
        }
    }
}
