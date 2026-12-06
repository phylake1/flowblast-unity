using System.Collections.Generic;
using NUnit.Framework;

namespace FlowBlast.Core.Tests
{
    public class GameSessionV2Tests
    {
        private static GameConfig V2()
        {
            return new GameConfig { Algorithm = AlgorithmVersion.V2 };
        }

        private static void Draw(GameSession s, IReadOnlyList<CellPos> stroke)
        {
            foreach (CellPos c in stroke)
                s.MoveTo(c);
        }

        /// <summary>Turu niyet edilen cozumle oynar.</summary>
        private static List<ReleaseResult> PlayPlan(GameSession s)
        {
            var results = new List<ReleaseResult>();
            foreach (IReadOnlyList<CellPos> stroke in s.Plan.Strokes)
            {
                Draw(s, stroke);
                results.Add(s.Release());
            }
            return results;
        }

        [Test]
        public void DefaultConfig_IsV1()
        {
            Assert.AreEqual(AlgorithmVersion.V1, new GameConfig().Algorithm);
            Assert.IsFalse(new GameSession().IsV2);
        }

        [Test]
        public void IntendedSolution_CompletesEveryRound()
        {
            var s = new GameSession(V2(), seed: 123);
            s.StartNewGame();
            s.AddBudget(200);

            for (int round = 1; round <= 25; round++)
            {
                Assert.AreEqual(round, s.State.Round);
                List<ReleaseResult> results = PlayPlan(s);
                Assert.IsTrue(results[results.Count - 1].RoundComplete, $"tur {round} bitmedi");
                s.StartNextRound();
            }
        }

        [Test]
        public void NoBudgetCeiling_EarnedBudgetIsKept()
        {
            var s = new GameSession(V2(), seed: 5);
            s.StartNewGame();
            s.AddBudget(30);
            PlayPlan(s);
            int before = s.State.Budget;

            s.StartNextRound();

            Assert.AreEqual(before, s.State.Budget);
            Assert.AreEqual(0, s.LastExcess);
        }

        [Test]
        public void FlawlessPlayer_IsNeverStuck_EveryRoundSolvableWithCurrentBudget()
        {
            for (uint seed = 1; seed <= 20; seed++)
            {
                var s = new GameSession(V2(), seed: seed);
                s.StartNewGame();

                for (int round = 1; round <= 60; round++)
                {
                    Assert.LessOrEqual(s.Plan.RequiredBudget, s.State.Budget, $"seed {seed} tur {round}");
                    List<ReleaseResult> results = PlayPlan(s);
                    Assert.IsFalse(s.IsOver, $"seed {seed} tur {round}: hatasiz oyuncu elendi");
                    Assert.IsTrue(results[results.Count - 1].RoundComplete, $"seed {seed} tur {round} bitmedi");
                    Assert.GreaterOrEqual(s.State.Budget, 1);
                    s.StartNextRound();
                }
            }
        }

        [Test]
        public void LateRounds_DrainBudget()
        {
            var s = new GameSession(V2(), seed: 4);
            s.StartNewGame();
            s.AddBudget(30);

            int startBudget = s.State.Budget;
            for (int round = 1; round <= 40; round++)
            {
                PlayPlan(s);
                s.StartNextRound();
            }

            Assert.Less(s.State.Budget, startBudget, "zorluk egrisi hakki eritmeli");
        }

        [Test]
        public void ComboStreak_GrowsAtMostOnePerRound_AndNeverNegative()
        {
            var s = new GameSession(V2(), seed: 9);
            s.StartNewGame();
            s.AddBudget(100);

            for (int round = 0; round < 8; round++)
            {
                int before = s.ComboStreak;
                PlayPlan(s);
                Assert.GreaterOrEqual(s.ComboStreak, 0);
                Assert.LessOrEqual(s.ComboStreak, before + 1);
                s.StartNextRound();
            }
        }

        [Test]
        public void EliminatedWhenBudgetRunsOut()
        {
            var s = new GameSession(V2(), seed: 1);
            s.StartNewGame();
            s.AddBudget(-(s.State.Budget - 1));

            // Bos bir hucreye 1 hucrelik, hat patlatmayan cizgi: hak 0
            for (int y = 0; y < 6 && !s.IsOver; y++)
                for (int x = 0; x < 6 && !s.IsOver; x++)
                {
                    if (!s.State.Board.IsEmpty(x, y))
                        continue;
                    s.MoveTo(new CellPos(x, y));
                    ReleaseResult r = s.Release();
                    if (r != null && r.ClearedRows.Count + r.ClearedColumns.Count == 0)
                        Assert.IsTrue(r.GameOver);
                }

            Assert.IsTrue(s.IsOver);
        }

        [Test]
        public void SaveAndContinue_KeepsStreakAndAlgorithm()
        {
            var saves = new InMemorySaveStorage();
            var s = new GameSession(V2(), seed: 42, saves: saves);
            s.StartNewGame();
            s.AddBudget(50);
            PlayPlan(s);
            s.StartNextRound();
            Draw(s, s.Plan.Strokes[0]);
            s.Release();
            int streak = s.ComboStreak;
            int score = s.State.Score;

            var resumed = new GameSession(V2(), saves: saves);
            Assert.IsTrue(resumed.HasSavedGame);
            Assert.IsTrue(resumed.ContinueSavedGame());
            Assert.AreEqual(streak, resumed.ComboStreak);
            Assert.AreEqual(score, resumed.State.Score);
            Assert.IsTrue(resumed.IsV2);
        }

        [Test]
        public void SaveFromOtherAlgorithm_IsNotContinued()
        {
            var saves = new InMemorySaveStorage();
            var s = new GameSession(V2(), seed: 42, saves: saves);
            s.StartNewGame();

            var v1 = new GameSession(new GameConfig(), saves: saves);
            Assert.IsFalse(v1.HasSavedGame);
            Assert.IsFalse(v1.ContinueSavedGame());
        }

        [Test]
        public void V1Snapshot_StillParses_AsV1()
        {
            var snap = new GameSnapshot
            {
                Seed = 1, RngState = 2, Round = 3, Budget = 4, Score = 5, Strokes = 0,
                Kind = RoundKind.Medium, BoardSize = 6, Cells = new CellType[36]
            };
            string data = snap.Serialize();

            Assert.IsFalse(data.Contains("algo="), "V1 kaydi eski bicimde kalmali");
            Assert.IsTrue(GameSnapshot.TryParse(data, out GameSnapshot parsed));
            Assert.AreEqual(AlgorithmVersion.V1, parsed.Algorithm);
            Assert.AreEqual(0, parsed.ComboStreak);
        }

        [Test]
        public void V2Snapshot_RoundTrips()
        {
            var snap = new GameSnapshot
            {
                Seed = 1, RngState = 2, Round = 3, Budget = 4, Score = 5, Strokes = 0,
                Kind = RoundKind.Hard, BoardSize = 6, Cells = new CellType[36],
                Algorithm = AlgorithmVersion.V2, ComboStreak = 7, ComboStep = 1
            };

            Assert.IsTrue(GameSnapshot.TryParse(snap.Serialize(), out GameSnapshot parsed));
            Assert.AreEqual(AlgorithmVersion.V2, parsed.Algorithm);
            Assert.AreEqual(7, parsed.ComboStreak);
            Assert.AreEqual(1, parsed.ComboStep);
        }

        [Test]
        public void ComboMultiplier_FollowsStreak()
        {
            var s = new GameSession(V2(), seed: 8);
            s.StartNewGame();
            s.AddBudget(50);
            Assert.AreEqual(1.0, s.ComboMultiplier, 1e-9);

            PlayPlan(s);
            s.StartNextRound();
            PlayPlan(s);

            Assert.AreEqual(s.ComboActive ? 1.0 + 0.5 * (s.ComboStreak - 1) : 1.0, s.ComboMultiplier, 1e-9);
        }

        [Test]
        public void Preview_ShowsComboBonus()
        {
            var s = new GameSession(V2(), seed: 3);
            s.StartNewGame();
            s.AddBudget(50);
            Draw(s, s.Plan.Strokes[0]);

            ReleaseResult preview = s.Preview;
            Assert.IsNotNull(preview);
            Assert.AreEqual(1, preview.ComboStreak);
            Assert.AreEqual(0, s.ComboStreak);
        }
    }
}
