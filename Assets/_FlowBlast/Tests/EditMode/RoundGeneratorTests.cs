using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace FlowBlast.Core.Tests
{
    public class RoundGeneratorTests
    {
        // ------------------------------------------------------------------
        // Prototiple birebir esitlik
        // Asagidaki satirlar web prototipinin (generator.ts) kendisi calistirilarak uretildi:
        // her seed icin 15 tur, her turda planin cozum cizgileri kusursuz oynanarak.
        // Format: R{tur} {zorluk} b{tur basi hak} x{tavandan kirpilan} c{taslar silindi} r{gevsetildi}
        //         B[bloklar x,y] S[cizgiler] -> b{tur sonu hak} s{puan}
        // ------------------------------------------------------------------

        private static readonly string[] Seed1 =
        {
            "R1 easy b6 x0 c0 r0 B[0,5;1,5;2,5;4,5;5,5;3,3;4,3;5,3;1,0;1,1;1,2] S[3,5|0,3 1,3 2,3|1,3 1,4 1,5] -> b10 s55",
            "R2 medium b8 x2 c0 r0 B[0,0;1,0;2,0;3,0;4,0;0,3;0,4;4,4;5,4;0,5;3,5;4,5;5,5] S[5,0|5,3 4,3 3,3 2,3 1,3|1,4 1,5 2,5 2,4 3,4] -> b10 s175",
            "R3 medium b7 x3 c0 r0 B[0,0;1,2;2,2;3,2;4,2;5,2] S[5,0 4,0 3,0 2,0 1,0|0,2] -> b7 s235",
            "R4 hard b7 x0 c0 r0 B[3,0;3,1;3,2;3,5;4,0;4,1;4,4;4,5;1,0;2,0] S[3,4 3,3 4,3 4,2|1,5 1,4 1,3 1,2 1,1|2,5 2,4 2,3 2,2 2,1] -> b3 s325",
            "R5 medium b3 x0 c0 r0 B[0,5;1,5;4,5;5,5;3,0;3,1;3,2;3,3;4,0;5,0;4,2;5,2] S[2,5 3,5 3,4|0,0 1,0 2,0 3,0|3,2 2,2 1,2 0,2] -> b4 s425",
            "R6 hard b4 x0 c0 r0 B[0,0;0,3;0,4;0,5;1,0;1,3;1,4;1,5;5,5] S[1,1 1,2 0,2 0,1|5,0 5,1 5,2 5,3 5,4] -> b4 s510",
            "R7 hard b4 x0 c0 r0 B[0,3;1,3;4,3;5,3;2,0;2,1;2,2;3,0;3,5;1,4;1,5] S[3,3 2,3 2,4 2,5|3,4 3,3 3,2 3,1|1,0 1,1 1,2 1,3] -> b3 s600",
            "R8 hard b3 x0 c0 r0 B[4,3;4,4;4,5;0,0;0,1;0,4;0,5] S[4,2 4,1 4,0|0,2 0,3] -> b5 s635",
            "R9 hard b4 x1 c0 r0 B[4,4;5,4;0,3;2,3;3,3;4,3;5,3] S[0,4 1,4 2,4 3,4|1,3] -> b6 s680",
            "R10 medium b4 x2 c0 r0 B[4,0;5,0;3,1;3,2;3,3;3,4;3,5] S[0,0 1,0 2,0 3,0|3,0] -> b7 s770",
            "R11 hard b3 x4 c0 r0 B[1,0;1,4;1,5;0,0;4,0;5,0] S[1,3 1,2 1,1|3,0 2,0 1,0] -> b3 s840",
            "R12 hard b3 x0 c0 r0 B[0,4;1,4;4,4;5,4;3,0;3,1;3,2;3,5;0,3;1,0;1,5] S[2,4 3,4 3,3|5,3 4,3 3,3 2,3 1,3|1,4 1,3 1,2 1,1] -> b2 s935",
            "R13 medium b2 x0 c0 r0 B[0,5;3,5;4,5;5,5;4,2;5,2] S[2,5 1,5|0,2 1,2 2,2 3,2] -> b2 s965",
            "R14 hard b2 x0 c0 r0 B[0,0;1,0;2,0;4,0;5,0;0,4] S[3,0|5,4 4,4 3,4 2,4 1,4] -> b2 s995",
            "R15 hard b2 x0 c0 r0 B[4,0;4,3;4,4;4,5;2,0;2,1;2,4;2,5;3,0;3,1;3,4;3,5] S[4,1 4,2|2,2 3,2 3,3 2,3] -> b8 s1095",
        };

        private static readonly string[] Seed42 =
        {
            "R1 easy b6 x0 c0 r0 B[0,1;3,1;4,1;5,1;0,2;1,2;2,2;3,2;4,2;2,3;2,4;2,5] S[1,1 2,1|5,2|2,0 2,1 2,2] -> b12 s60",
            "R2 medium b8 x4 c0 r0 B[4,3;4,4;4,5;0,3;5,3;1,0;1,1;1,4;1,5;5,4] S[4,2 4,1 4,0|4,3 3,3 2,3 1,3 1,2|0,4 1,4 2,4 3,4 4,4] -> b5 s180",
            "R3 medium b5 x0 c0 r0 B[0,0;0,1;0,4;0,5;5,3] S[0,2 0,3|0,3 1,3 2,3 3,3 4,3] -> b3 s205",
            "R4 hard b3 x0 c0 r0 B[0,1;3,1;4,1;5,1;5,0] S[2,1 1,1|5,5 5,4 5,3 5,2 5,1] -> b1 s230",
            "R5 medium b1 x0 c0 r0 B[0,5;1,5;2,5;3,5;5,5;0,4;1,4] S[4,5|5,4 4,4 3,4 2,4] -> b3 s265",
            "R6 hard b3 x0 c0 r0 B[2,0;2,3;2,4;2,5;4,4;5,4;3,0;3,1;3,2;3,5;5,5] S[2,2 2,1|0,4 1,4 2,4 3,4 3,3|5,0 5,1 5,2 5,3 5,4] -> b2 s350",
            "R7 hard b2 x0 c0 r0 B[0,1;1,1;2,1;4,1;5,1;0,3;1,3;2,3;5,3;3,4;3,5;0,2;5,2] S[3,1|4,3 3,3 3,2 3,1 3,0|1,2 2,2 3,2 4,2] -> b5 s445",
            "R8 hard b5 x0 c0 r0 B[0,5;5,0;5,2;5,3;5,4;5,5] S[0,4 0,3 0,2 0,1 0,0|5,1] -> b5 s475",
            "R9 hard b4 x1 c0 r0 B[1,0;1,5;4,2;4,3;4,4;4,5] S[1,1 1,2 1,3 1,4|4,0 4,1] -> b4 s515",
            "R10 medium b4 x0 c0 r0 B[3,0;3,1;3,4;3,5;4,4;4,5;0,1;1,1;2,1;5,1;0,2;1,2;2,2;5,2] S[3,3 3,2|4,0 4,1 4,2 4,3|4,2 3,2 3,1 4,1] -> b8 s625",
            "R11 hard b3 x5 c0 r0 B[3,0;3,1;3,5;0,3;4,3;5,3] S[3,2 3,3 3,4|1,3 2,3 3,3] -> b3 s705",
            "R12 hard b3 x0 c0 r0 B[0,3;1,3;4,3;5,3;2,0;2,1;2,2;2,5;0,0;0,5;1,5] S[3,3 2,3 2,4|0,4 0,3 0,2 0,1|1,4 1,3 1,2 1,1 1,0] -> b2 s800",
            "R13 medium b2 x0 c0 r0 B[5,0;5,1;5,2;5,3;5,4;0,2;0,3;0,4;0,5] S[5,5|0,1 0,0] -> b8 s845",
            "R14 hard b3 x5 c0 r0 B[2,4;3,4;4,4;5,4;3,5;4,5;5,5;2,0;2,1;2,2;2,3;5,3] S[1,4 0,4|0,5 1,5 2,5 2,4|0,3 1,3 2,3 3,3 4,3] -> b4 s990",
            "R15 hard b3 x1 c0 r0 B[2,1;3,1;4,1;5,1;1,3;1,4;1,5;2,2;2,3;2,4;2,5] S[0,1 1,1|2,1 2,0 1,0 1,1 1,2] -> b7 s1090",
        };

        private static readonly string[] Seed2026 =
        {
            "R1 easy b6 x0 c0 r0 B[0,0;1,0;2,0;3,0;5,0;0,5;4,5;5,5;0,2;1,2;5,2] S[4,0|3,5 2,5 1,5|2,2 3,2 4,2] -> b10 s55",
            "R2 medium b8 x2 c0 r0 B[4,5;5,5;2,0;2,1;2,2;2,3;3,0;3,1;3,2;0,3;1,3;4,3;5,3] S[0,5 1,5 2,5 3,5|3,5 2,5 2,4 3,4 3,3|3,3 2,3] -> b12 s195",
            "R3 medium b7 x5 c0 r0 B[0,0;1,0;2,2;2,3;2,4;2,5;0,2;5,2;3,5] S[5,0 4,0 3,0 2,0 2,1|1,2 2,2 3,2 4,2|3,4 3,3 3,2 3,1 3,0] -> b2 s320",
            "R4 hard b2 x0 c0 r0 B[2,0;2,1;2,2;2,3;2,5;4,0;4,1;4,3;4,4;4,5;5,3;5,4;5,5] S[2,4|5,0 5,1 5,2 4,2] -> b10 s425",
            "R5 medium b6 x4 c0 r0 B[0,2;1,2;2,2;3,2;5,5;2,0;2,1;2,4;2,5;3,0;3,1;3,4;3,5] S[4,2 5,2|5,0 5,1 5,2 5,3 5,4|2,2 3,2 3,3 2,3] -> b8 s570",
            "R6 hard b6 x2 c0 r0 B[2,5;0,5;3,5;4,5;5,5;0,0;1,0;4,0;5,0;0,1;1,1;4,1;5,1] S[2,0 2,1 2,2 2,3 2,4|2,5 1,5|2,0 3,0 3,1 2,1] -> b8 s695",
            "R7 hard b5 x3 c0 r0 B[0,1;0,4;1,4;2,4;3,4;4,4] S[1,1 2,1 3,1 4,1 5,1|5,4] -> b5 s755",
            "R8 hard b5 x0 c0 r0 B[4,0;5,1;5,2;5,3;5,4;5,5] S[4,5 4,4 4,3 4,2 4,1|5,0] -> b5 s785",
            "R9 hard b4 x1 c0 r0 B[1,0;1,1;1,5;3,3;3,4;3,5;4,0;4,1;4,3;4,4;4,5;0,2] S[1,2 1,3 1,4|4,2 3,2 3,1 3,0|1,2 2,2 3,2 4,2 5,2] -> b4 s895",
            "R10 medium b4 x0 c0 r0 B[0,5;4,5;5,5;0,4;3,4;4,4;5,4;1,0;1,1;1,2;1,3;0,1] S[3,5 2,5 1,5|2,4 1,4 1,5|5,1 4,1 3,1 2,1 1,1] -> b5 s995",
            "R11 hard b3 x2 c0 r0 B[0,5;1,5;2,5;5,5;0,1;2,1;3,1;4,1;5,1;0,2;4,2;5,2;4,3;5,3] S[3,5 4,5|1,1 1,2 2,2 3,2|3,3 2,3 1,3 0,3] -> b7 s1125",
            "R12 hard b3 x4 c0 r0 B[2,2;2,3;2,4;2,5;0,2;1,2] S[2,0 2,1|2,2 3,2 4,2 5,2] -> b3 s1195",
            "R13 medium b3 x0 c0 r0 B[0,4;1,4;2,4;3,4;4,4;0,0;1,0;4,0;5,0;0,1;3,1;4,1;5,1;5,5] S[5,4|1,1 2,1 2,0 3,0|5,4 5,3 5,2 5,1 5,0] -> b7 s1305",
            "R14 hard b3 x4 c0 r0 B[2,0;2,1;2,4;2,5;0,1;3,1;4,1;5,1;0,2;1,2;5,2] S[2,3 2,2|4,2 3,2 2,2 2,1 1,1] -> b7 s1435",
            "R15 hard b3 x4 c0 r0 B[2,5;3,5;4,5;5,5;5,4] S[1,5 0,5|4,4 3,4 2,4 1,4 0,4] -> b1 s1500",
        };

        private static readonly object[] ParityCases =
        {
            new object[] { 1u, Seed1 },
            new object[] { 42u, Seed42 },
            new object[] { 2026u, Seed2026 },
        };

        [TestCaseSource(nameof(ParityCases))]
        public void SameSeed_ProducesSameRoundsAsPrototype(uint seed, string[] expected)
        {
            string[] actual = PlayPerfectGame(seed, expected.Length);

            for (int i = 0; i < expected.Length; i++)
                Assert.AreEqual(expected[i], actual[i], $"seed {seed}, tur {i + 1} farkli");
        }

        // ------------------------------------------------------------------
        // Genel garantiler: her seed icin gecerli olmasi gereken kurallar
        // ------------------------------------------------------------------

        [Test]
        public void EveryGeneratedRound_IsSolvable_AndPerfectPlayNeverLoses()
        {
            var config = new GameConfig();

            for (uint seed = 100; seed < 130; seed++)
            {
                var rng = new SeededRandom(seed);
                var generator = new RoundGenerator(config, rng);
                var state = new GameState(config);

                for (int n = 0; n < 25; n++)
                {
                    int next = state.Round + 1;
                    Difficulty.ApplyCeiling(state, next);
                    RoundKind kind = Difficulty.KindForRound(next, config);

                    RoundPlan plan = generator.Generate(state.Board, state.Budget, kind, next);

                    Assert.IsNotNull(PlanSimulator.Simulate(state.Board, state.Budget, plan, config),
                        $"seed {seed}, tur {next}: plan cozulemiyor");

                    RoundGenerator.ApplyPlan(state, plan);
                    AssertNoFullLines(state.Board, seed, next);

                    foreach (IReadOnlyList<CellPos> stroke in plan.Strokes)
                    {
                        if (state.Board.Count(CellType.Block) == 0)
                            break;
                        ReleaseResolver.Resolve(state, stroke);
                    }

                    Assert.AreEqual(0, state.Board.Count(CellType.Block), $"seed {seed}, tur {next}: blok kaldi");
                    Assert.GreaterOrEqual(state.Budget, 1, $"seed {seed}, tur {next}: kusursuz oyunda hak bitti");
                }
            }
        }

        [Test]
        public void NormalRounds_RespectBlockLimits()
        {
            var config = new GameConfig();
            var generator = new RoundGenerator(config, new SeededRandom(7));

            for (int i = 0; i < 50; i++)
            {
                RoundPlan plan = generator.Generate(new Board(), 6, RoundKind.Medium, 2);
                if (plan.Relaxed)
                    continue; // son care planlari sinirin disinda olabilir

                Assert.That(plan.Blocks.Count, Is.InRange(config.MinBlocks, config.MaxBlocks));
                Assert.That(plan.Strokes.Count, Is.InRange(1, 3));
            }
        }

        [Test]
        public void ApplyPlan_PlacesBlocks_AndAdvancesRound()
        {
            var state = new GameState();
            state.Board.Set(0, 0, CellType.Rock);
            var generator = new RoundGenerator(state.Config, new SeededRandom(1));

            RoundPlan plan = generator.Generate(state.Board, state.Budget, RoundKind.Easy, 1);
            RoundGenerator.ApplyPlan(state, plan);

            Assert.AreEqual(1, state.Round);
            Assert.AreEqual(plan.Blocks.Count, state.Board.Count(CellType.Block));
            foreach (CellPos b in plan.Blocks)
                Assert.AreEqual(CellType.Block, state.Board.Get(b));
        }

        // ------------------------------------------------------------------
        // Yardimcilar
        // ------------------------------------------------------------------

        /// <summary>Prototipteki fixture uretimiyle ayni oyun dongusu.</summary>
        private static string[] PlayPerfectGame(uint seed, int rounds)
        {
            var config = new GameConfig();
            var rng = new SeededRandom(seed);
            var generator = new RoundGenerator(config, rng);
            var state = new GameState(config);
            var lines = new string[rounds];

            for (int n = 0; n < rounds; n++)
            {
                int next = state.Round + 1;
                int excess = Difficulty.ApplyCeiling(state, next);
                RoundKind kind = Difficulty.KindForRound(next, config);
                int start = state.Budget;

                RoundPlan plan = generator.Generate(state.Board, state.Budget, kind, next);
                RoundGenerator.ApplyPlan(state, plan);

                foreach (IReadOnlyList<CellPos> stroke in plan.Strokes)
                {
                    if (state.Board.Count(CellType.Block) == 0)
                        break;
                    ReleaseResolver.Resolve(state, stroke);
                }

                string blocks = string.Join(";", plan.Blocks.Select(Fmt));
                string strokes = string.Join("|", plan.Strokes.Select(s => string.Join(" ", s.Select(Fmt))));
                lines[n] = $"R{state.Round} {kind.ToString().ToLowerInvariant()} b{start} x{excess} " +
                           $"c{(plan.ClearRocks ? 1 : 0)} r{(plan.Relaxed ? 1 : 0)} " +
                           $"B[{blocks}] S[{strokes}] -> b{state.Budget} s{state.Score}";
            }

            return lines;
        }

        private static string Fmt(CellPos p) => $"{p.X},{p.Y}";

        private static void AssertNoFullLines(Board board, uint seed, int round)
        {
            for (int i = 0; i < board.Width; i++)
            {
                Assert.IsFalse(board.IsRowFull(i), $"seed {seed}, tur {round}: satir {i} tur basinda dolu");
                Assert.IsFalse(board.IsColumnFull(i), $"seed {seed}, tur {round}: sutun {i} tur basinda dolu");
            }
        }
    }
}
