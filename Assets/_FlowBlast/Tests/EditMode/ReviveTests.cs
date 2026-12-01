using NUnit.Framework;

namespace FlowBlast.Core.Tests
{
    public class ReviveTests
    {
        private static GameSession Over(InMemorySaveStorage saves = null)
        {
            var s = new GameSession(new GameConfig { Algorithm = AlgorithmVersion.V2 }, seed: 7, saves: saves);
            s.StartNewGame();
            s.State.IsOver = true;
            return s;
        }

        [Test]
        public void Revive_AddsBudget_AndResumesGame()
        {
            GameSession s = Over();
            int budget = s.State.Budget;

            Assert.IsTrue(s.CanRevive);
            Assert.IsTrue(s.Revive(4));
            Assert.IsFalse(s.IsOver);
            Assert.AreEqual(budget + 4, s.State.Budget);
            Assert.IsTrue(s.Revived);
        }

        [Test]
        public void Revive_OnlyOncePerGame()
        {
            GameSession s = Over();
            Assert.IsTrue(s.Revive(3));

            s.State.IsOver = true;
            Assert.IsFalse(s.CanRevive);
            Assert.IsFalse(s.Revive(3));
            Assert.IsTrue(s.IsOver);
        }

        [Test]
        public void Revive_NotAllowedWhileGameRunning()
        {
            var s = new GameSession(new GameConfig { Algorithm = AlgorithmVersion.V2 }, seed: 7);
            s.StartNewGame();
            Assert.IsFalse(s.CanRevive);
            Assert.IsFalse(s.Revive(3));
        }

        [Test]
        public void NewGame_ResetsRevive()
        {
            GameSession s = Over();
            s.Revive(3);
            s.StartNewGame();
            Assert.IsFalse(s.Revived);
        }

        [Test]
        public void ReviveBonus_StaysWithinLimits()
        {
            GameSession s = Over();
            Board board = s.State.Board;

            // Bos tahta: her satir 6 bos -> 7 gerekir, ust sinir 5
            board.Clear();
            Assert.AreEqual(s.Config.ReviveMaxBonus, s.ReviveBonus());

            // Bir satirda tek bos hucre -> 2 gerekir, alt sinir 3
            for (int x = 0; x < board.Width - 1; x++)
                board.Set(x, 0, CellType.Rock);
            Assert.AreEqual(s.Config.ReviveMinBonus, s.ReviveBonus());

            // Bir satirda 3 bos hucre (digerleri daha cok) -> 4
            board.Clear();
            for (int x = 0; x < board.Width - 3; x++)
                board.Set(x, 0, CellType.Rock);
            Assert.AreEqual(4, s.ReviveBonus());
        }

        [Test]
        public void Revived_IsSavedAndRestored()
        {
            var saves = new InMemorySaveStorage();
            GameSession s = Over(saves);
            s.Revive(3);

            var resumed = new GameSession(new GameConfig { Algorithm = AlgorithmVersion.V2 }, saves: saves);
            Assert.IsTrue(resumed.ContinueSavedGame());
            Assert.IsTrue(resumed.Revived);
        }
    }
}
