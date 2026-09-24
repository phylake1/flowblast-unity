using NUnit.Framework;

namespace FlowBlast.Core.Tests
{
    public class DifficultyTests
    {
        private readonly GameConfig _config = new GameConfig();

        [TestCase(1, RoundKind.Easy)]
        [TestCase(2, RoundKind.Medium)]
        [TestCase(3, RoundKind.Medium)]
        [TestCase(4, RoundKind.Hard)]
        [TestCase(5, RoundKind.Medium)]
        [TestCase(6, RoundKind.Hard)]
        [TestCase(7, RoundKind.Hard)]
        [TestCase(8, RoundKind.Hard)]   // gec oyun dongusu: hard, hard, medium
        [TestCase(9, RoundKind.Hard)]
        [TestCase(10, RoundKind.Medium)]
        [TestCase(11, RoundKind.Hard)]
        [TestCase(0, RoundKind.Easy)]   // gecersiz tur 1 gibi davranir
        public void KindForRound_FollowsLadderThenLateCycle(int round, RoundKind expected)
        {
            Assert.AreEqual(expected, Difficulty.KindForRound(round, _config));
        }

        [TestCase(1, 8)]
        [TestCase(2, 8)]
        [TestCase(3, 7)]
        [TestCase(4, 7)]
        [TestCase(5, 6)]
        [TestCase(9, 4)]
        [TestCase(11, 3)]
        [TestCase(50, 3)]  // alt sinir
        public void BudgetCeiling_DropsEveryTwoRounds(int round, int expected)
        {
            Assert.AreEqual(expected, Difficulty.BudgetCeiling(round, _config));
        }

        [Test]
        public void ApplyCeiling_ClipsBudget_AndConvertsExcessToScore()
        {
            var state = new GameState { Budget = 11 };

            int excess = Difficulty.ApplyCeiling(state, 3); // tavan 7

            Assert.AreEqual(4, excess);
            Assert.AreEqual(7, state.Budget);
            Assert.AreEqual(40, state.Score);
        }

        [Test]
        public void ApplyCeiling_BelowCeiling_DoesNothing()
        {
            var state = new GameState { Budget = 5 };

            Assert.AreEqual(0, Difficulty.ApplyCeiling(state, 1));
            Assert.AreEqual(5, state.Budget);
            Assert.AreEqual(0, state.Score);
        }

        [Test]
        public void MinFinal_EasyRoundsLeaveBreathingRoom()
        {
            Assert.AreEqual(5, Difficulty.MinFinal(RoundKind.Easy, 8, 1, _config)); // min(6, 8) - 1
            Assert.AreEqual(3, Difficulty.MinFinal(RoundKind.Easy, 3, 1, _config)); // hakki gecemez
            Assert.AreEqual(1, Difficulty.MinFinal(RoundKind.Hard, 8, 1, _config));
            Assert.AreEqual(1, Difficulty.MinFinal(RoundKind.Medium, 8, 1, _config));
        }
    }
}
