using System.Collections.Generic;
using NUnit.Framework;

namespace FlowBlast.Core.Tests
{
    public class SaveTests
    {
        /// <summary>Planin cozum cizgilerini oynar (tur tamamlanir).</summary>
        private static void PlayRound(GameSession session)
        {
            foreach (IReadOnlyList<CellPos> stroke in session.Plan.Strokes)
            {
                if (session.State.Board.Count(CellType.Block) == 0)
                    break;
                foreach (CellPos p in stroke)
                    session.MoveTo(p);
                session.Release();
            }
        }

        private static string BoardString(Board board)
        {
            var chars = new char[board.CellCount];
            for (int i = 0; i < chars.Length; i++)
                chars[i] = (char)('0' + (int)board.Get(i % board.Width, i / board.Width));
            return new string(chars);
        }

        [Test]
        public void Snapshot_RoundTrips()
        {
            var session = new GameSession(seed: 5);
            session.StartNewGame();
            PlayRound(session);
            session.StartNextRound();

            string data = session.CreateSnapshot().Serialize();
            Assert.IsTrue(GameSnapshot.TryParse(data, out GameSnapshot parsed));
            Assert.AreEqual(data, parsed.Serialize());
            Assert.AreEqual(session.State.Round, parsed.Round);
            Assert.AreEqual(session.State.Budget, parsed.Budget);
            Assert.AreEqual(session.State.Score, parsed.Score);
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("v=99;seed=1")]
        [TestCase("v=1;seed=1;rng=2;round=1;budget=6;score=0;strokes=0;kind=0;size=6;cells=000")]
        [TestCase("v=1;seed=1;rng=2;round=1;budget=6;score=0;strokes=0;kind=0;size=6;cells=000000000000000000000000000000000009")]
        public void CorruptData_IsRejected(string data)
        {
            Assert.IsFalse(GameSnapshot.TryParse(data, out _));
        }

        [Test]
        public void ContinuedGame_ProducesSameRounds_AsUninterruptedGame()
        {
            // Kesintisiz oyun
            var reference = new GameSession(seed: 2026);
            reference.StartNewGame();
            PlayRound(reference);
            reference.StartNextRound();
            PlayRound(reference);
            reference.StartNextRound();
            string expectedBoard = BoardString(reference.State.Board);
            int expectedBudget = reference.State.Budget;
            int expectedScore = reference.State.Score;

            // Ayni oyun, ikinci turun sonunda "uygulama kapanir"
            var saves = new InMemorySaveStorage();
            var first = new GameSession(seed: 2026, saves: saves);
            first.StartNewGame();
            PlayRound(first);
            first.StartNextRound();
            PlayRound(first);

            var resumed = new GameSession(saves: saves);
            Assert.IsTrue(resumed.HasSavedGame);
            Assert.IsTrue(resumed.ContinueSavedGame());

            // Tur bitmisti: devam edince yeni tur hemen baslar ve kesintisiz oyunla ayni olmali
            Assert.AreEqual(3, resumed.State.Round);
            Assert.AreEqual(expectedBoard, BoardString(resumed.State.Board));
            Assert.AreEqual(expectedBudget, resumed.State.Budget);
            Assert.AreEqual(expectedScore, resumed.State.Score);
            Assert.AreEqual(2026u, resumed.CurrentSeed);
        }

        [Test]
        public void MidRoundSave_RestoresExactBoard()
        {
            var saves = new InMemorySaveStorage();
            var session = new GameSession(seed: 9, saves: saves);
            session.StartNewGame();

            // Tek bir cizgi cek (tur yarida kalsin)
            IReadOnlyList<CellPos> stroke = session.Plan.Strokes[0];
            foreach (CellPos p in stroke)
                session.MoveTo(p);
            session.Release();
            Assert.Greater(session.State.Board.Count(CellType.Block), 0, "test icin tur yarim kalmali");

            var resumed = new GameSession(saves: saves);
            Assert.IsTrue(resumed.ContinueSavedGame());

            Assert.AreEqual(BoardString(session.State.Board), BoardString(resumed.State.Board));
            Assert.AreEqual(session.State.Budget, resumed.State.Budget);
            Assert.AreEqual(session.State.Score, resumed.State.Score);
            Assert.AreEqual(session.State.Round, resumed.State.Round);
        }

        [Test]
        public void GameOver_ClearsSave()
        {
            var saves = new InMemorySaveStorage();
            var session = new GameSession(seed: 1, saves: saves);
            session.StartNewGame();
            Assert.IsTrue(session.HasSavedGame);

            session.AddBudget(1 - session.State.Budget);
            for (int y = 0; y < 6; y++)
            {
                for (int x = 0; x < 6; x++)
                {
                    if (!session.State.Board.IsEmpty(x, y))
                        continue;
                    session.State.Board.Set(x, y, CellType.Rock);
                    bool completes = session.State.Board.IsRowFull(y) || session.State.Board.IsColumnFull(x);
                    session.State.Board.Set(x, y, CellType.Empty);
                    if (completes)
                        continue;

                    session.MoveTo(new CellPos(x, y));
                    session.Release();
                    Assert.IsTrue(session.IsOver);
                    Assert.IsFalse(session.HasSavedGame);
                    Assert.IsNull(saves.Data);
                    return;
                }
            }
            Assert.Fail("Uygun hucre bulunamadi");
        }

        [Test]
        public void Tutorial_IsNotSaved()
        {
            var saves = new InMemorySaveStorage();
            var session = new GameSession(seed: 1, saves: saves);
            session.StartNewGame(tutorial: true);

            foreach (CellPos p in session.TutorialTarget)
                session.MoveTo(p);
            session.Release();

            Assert.IsNull(saves.Data);
        }

        [Test]
        public void NoSave_ContinueReturnsFalse()
        {
            var session = new GameSession(saves: new InMemorySaveStorage());

            Assert.IsFalse(session.HasSavedGame);
            Assert.IsFalse(session.ContinueSavedGame());
        }
    }
}
