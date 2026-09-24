using System;
using System.Collections.Generic;

namespace FlowBlast.Core
{
    /// <summary>
    /// Tur ureteci. Prototipteki generator.ts ile birebir ayni; rastgele sayilar bile ayni sirayla
    /// cekilir, boylece ayni seed web ve Unity'de ayni turlari uretir.
    ///
    /// Nasil calisir (ters muhendislik):
    ///  1. Once COZUMU tasarlar: 3'e kadar cizgi (duz cizgi, L seklinde "cross" veya iki satirlik "band").
    ///  2. Her cizginin patlatacagi satir/sutunun geri kalanini bloklarla doldurur.
    ///  3. Plani gercek kurallarla oynatir (PlanSimulator); cozulemeyen plan asla oyuncuya gelmez.
    ///  4. Zorluga uygun (hak ve sikisiklik hedefi tutan) plani bulana kadar tekrar dener.
    /// </summary>
    public sealed class RoundGenerator
    {
        private enum Region { Line, Cross, Band }

        private static readonly Region[][] EasySets =
        {
            new[] { Region.Line, Region.Line, Region.Line }
        };

        private static readonly Region[][] MediumSets =
        {
            new[] { Region.Line, Region.Line, Region.Cross },
            new[] { Region.Line, Region.Line, Region.Band }
        };

        private static readonly Region[][] HardSets =
        {
            new[] { Region.Band, Region.Line, Region.Line },
            new[] { Region.Cross, Region.Line, Region.Line },
            new[] { Region.Band, Region.Cross, Region.Line }
        };

        private const int TriesPerRegion = 10;

        private readonly GameConfig _config;
        private readonly SeededRandom _rng;
        private readonly int _size;

        public RoundGenerator(GameConfig config, SeededRandom rng)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _rng = rng ?? throw new ArgumentNullException(nameof(rng));
            _size = config.BoardSize;
        }

        /// <summary>
        /// Verilen tahta ve hak icin cozulebilir bir tur plani uretir. budget >= 1 olmali.
        /// Mevcut taslarla plan kurulamazsa taslari silen (ClearRocks) bir plan dondurur.
        /// </summary>
        public RoundPlan Generate(Board grid, int budget, RoundKind kind, int round)
        {
            if (grid == null) throw new ArgumentNullException(nameof(grid));

            RoundPlan plan = Attempt(grid, budget, kind, round, clearRocks: false)
                             ?? Attempt(new Board(_size, _size), budget, kind, round, clearRocks: true);

            if (plan == null)
                throw new InvalidOperationException($"Tur plani uretilemedi (hak {budget}).");

            return plan;
        }

        /// <summary>Plani oyuna uygular: gerekirse taslari siler, bloklari koyar, turu baslatir.</summary>
        public static void ApplyPlan(GameState state, RoundPlan plan)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            if (plan == null) throw new ArgumentNullException(nameof(plan));

            if (plan.ClearRocks)
                state.Board.Clear();

            foreach (CellPos b in plan.Blocks)
                state.Board.Set(b, CellType.Block);

            state.Round += 1;
            state.Strokes = 0;
        }

        // ------------------------------------------------------------------
        // Plan arama
        // ------------------------------------------------------------------

        private RoundPlan Attempt(Board baseBoard, int budget, RoundKind kind, int round, bool clearRocks)
        {
            int wantFinal = Difficulty.MinFinal(kind, budget, round, _config);
            int maxAttempts = _config.MaxGenerationAttempts;

            for (int i = 0; i < maxAttempts; i++)
            {
                RoundPlan plan = TryBuild(baseBoard, budget, kind);
                if (plan == null || plan.Blocks.Count < _config.MinBlocks || plan.Blocks.Count > _config.MaxBlocks)
                    continue;

                PlanStats? stats = PlanSimulator.Simulate(baseBoard, budget, plan, _config);
                if (stats == null)
                    continue;

                // Ilk denemelerde hak ve sikisiklik hedefine uyan plani ara; bulunamazsa gevset.
                bool strict = i < maxAttempts * 0.75;
                bool fits = stats.Value.FinalBudget >= wantFinal
                            && Difficulty.TightnessOk(kind, stats.Value.MinAfterPay, budget);
                if (strict && !fits)
                    continue;

                plan.ClearRocks = clearRocks;
                plan.Relaxed = !fits;
                return plan;
            }

            RoundPlan mercy = Mercy(baseBoard, kind);
            if (mercy != null && PlanSimulator.Simulate(baseBoard, budget, mercy, _config) != null)
            {
                mercy.ClearRocks = clearRocks;
                mercy.Relaxed = true;
                return mercy;
            }

            return null;
        }

        private sealed class Context
        {
            public RoundKind Kind;

            /// <summary>Calisma tahtasi: sadece tas/bos icerir; onceki cizgilerin sonucunu yansitir.</summary>
            public Board Work;

            /// <summary>Onceki cizgilerle patlayip bosalan hucreler: bunlara blok konamaz.</summary>
            public bool[] Cleared;

            public int Budget;
            public readonly List<CellPos> Blocks = new List<CellPos>();
            public readonly List<IReadOnlyList<CellPos>> Strokes = new List<IReadOnlyList<CellPos>>();
        }

        private sealed class Design
        {
            public List<CellPos> Path;
            public List<CellPos> Fill;
        }

        private RoundPlan TryBuild(Board grid, int budget, RoundKind kind)
        {
            var ctx = new Context
            {
                Kind = kind,
                Work = grid.Clone(),
                Cleared = new bool[grid.CellCount],
                Budget = budget
            };

            Region[] set = _rng.Pick(SetsFor(kind));
            List<Region> order = _rng.Shuffle(set);

            foreach (Region region in order)
            {
                // Bolge birkac kez denenir; yine kurulamazsa atlanir ve kalanlarla devam edilir.
                for (int t = 0; t < TriesPerRegion; t++)
                {
                    Design d = region == Region.Line ? DesignLine(ctx)
                             : region == Region.Cross ? DesignCross(ctx)
                             : DesignBand(ctx);

                    if (d != null && Commit(ctx, d))
                        break;
                }
            }

            if (ctx.Strokes.Count == 0)
                return null;

            return new RoundPlan(kind, ctx.Blocks, ctx.Strokes);
        }

        private static Region[][] SetsFor(RoundKind kind)
        {
            switch (kind)
            {
                case RoundKind.Easy: return EasySets;
                case RoundKind.Medium: return MediumSets;
                default: return HardSets;
            }
        }

        // ------------------------------------------------------------------
        // Cizgi tasarimlari
        // ------------------------------------------------------------------

        /// <summary>
        /// Bir cizginin hedef uzunluk araligi. Zor turda cizgi hakkin neredeyse tamamini yer;
        /// kolay turda kisa cizgiler yeter.
        /// </summary>
        private void LenTarget(Context ctx, out int lo, out int hi)
        {
            int cap = Math.Max(1, Math.Min(ctx.Budget, _size - 1));
            switch (ctx.Kind)
            {
                case RoundKind.Hard:
                    lo = Math.Max(1, cap - 1);
                    hi = cap;
                    break;
                case RoundKind.Easy:
                    lo = 1;
                    hi = Math.Max(1, Math.Min(3, cap));
                    break;
                default:
                    lo = 1;
                    hi = cap;
                    break;
            }
        }

        /// <summary>Tek satir veya sutun boyunca duz cizgi.</summary>
        private Design DesignLine(Context ctx)
        {
            bool vertical = _rng.NextDouble() < 0.5;
            int idx = _rng.Range(0, _size - 1);
            List<CellPos> cells = LineCells(vertical, idx);
            LenTarget(ctx, out int lo, out int hi);
            int len = _rng.Range(lo, hi);
            int start = _rng.Range(0, _size - len);

            List<CellPos> path = cells.GetRange(start, len);
            if (!AllEmpty(ctx.Work, path))
                return null;
            if (_rng.NextDouble() < 0.5)
                path.Reverse();

            List<CellPos> fill = FillFor(ctx, cells, KeysOf(path));
            return fill == null ? null : new Design { Path = path, Fill = fill };
        }

        /// <summary>L seklinde cizgi: bir satir ve bir sutunu ayni anda patlatir (kombo).</summary>
        private Design DesignCross(Context ctx)
        {
            int r = _rng.Range(0, _size - 1);
            int c = _rng.Range(0, _size - 1);
            if (!ctx.Work.IsEmpty(c, r))
                return null;

            int dh = _rng.NextDouble() < 0.5 ? 1 : -1;
            int dv = _rng.NextDouble() < 0.5 ? 1 : -1;
            int maxH = dh == 1 ? _size - c : c + 1;
            int maxV = dv == 1 ? _size - r : r + 1;
            if (maxH < 2 || maxV < 2)
                return null;

            // Toplam uzunluk = hl + vl - 1, hedef aralikta kalmali (en az 3).
            LenTarget(ctx, out _, out int hi);
            int total = Math.Max(3, hi);
            int hl = _rng.Range(2, Math.Min(maxH, total - 1));
            int vl = _rng.Range(2, Math.Max(2, Math.Min(maxV, total - hl + 1)));

            var path = new List<CellPos>(hl + vl - 1);
            for (int t = hl - 1; t >= 1; t--)
                path.Add(new CellPos(c + dh * t, r));
            path.Add(new CellPos(c, r));
            for (int t = 1; t < vl; t++)
                path.Add(new CellPos(c, r + dv * t));

            if (!AllEmpty(ctx.Work, path))
                return null;

            List<CellPos> cells = LineCells(false, r);
            cells.AddRange(LineCells(true, c));
            List<CellPos> fill = FillFor(ctx, cells, KeysOf(path));
            return fill == null ? null : new Design { Path = path, Fill = fill };
        }

        /// <summary>Iki komsu satir (veya sutun) icinde kivrilan cizgi; ikisini birden patlatir.</summary>
        private Design DesignBand(Context ctx)
        {
            bool vertical = _rng.NextDouble() < 0.5;
            int i = _rng.Range(0, _size - 2);

            List<CellPos> bandCells = LineCells(vertical, i);
            bandCells.AddRange(LineCells(vertical, i + 1));

            var starts = new List<CellPos>();
            foreach (CellPos p in bandCells)
            {
                if (ctx.Work.IsEmpty(p))
                    starts.Add(p);
            }
            if (starts.Count < 4)
                return null;

            LenTarget(ctx, out _, out int hi);
            if (hi < 4)
                return null; // bandin kivrimli yolu icin en az 4 hucre gerekir

            var path = new List<CellPos> { _rng.Pick(starts) };
            var visited = new HashSet<int> { Key(path[0]) };
            int target = _rng.Range(4, Math.Min(9, hi));

            var options = new List<CellPos>(4);
            while (path.Count < target)
            {
                CellPos last = path[path.Count - 1];
                options.Clear();
                // Prototipteki sira: asagi, yukari, sag, sol
                TryAddBandOption(ctx, vertical, i, visited, options, new CellPos(last.X, last.Y + 1));
                TryAddBandOption(ctx, vertical, i, visited, options, new CellPos(last.X, last.Y - 1));
                TryAddBandOption(ctx, vertical, i, visited, options, new CellPos(last.X + 1, last.Y));
                TryAddBandOption(ctx, vertical, i, visited, options, new CellPos(last.X - 1, last.Y));

                if (options.Count == 0)
                    break;

                CellPos next = _rng.Pick(options);
                path.Add(next);
                visited.Add(Key(next));
            }

            if (path.Count < 4)
                return null;

            // Yol iki satirin (sutunun) ikisine de ugramali
            bool touchesFirst = false, touchesSecond = false;
            foreach (CellPos p in path)
            {
                int line = vertical ? p.X : p.Y;
                touchesFirst |= line == i;
                touchesSecond |= line == i + 1;
            }
            if (!touchesFirst || !touchesSecond)
                return null;

            List<CellPos> fill = FillFor(ctx, bandCells, visited);
            return fill == null ? null : new Design { Path = path, Fill = fill };
        }

        private void TryAddBandOption(Context ctx, bool vertical, int i, HashSet<int> visited, List<CellPos> options, CellPos q)
        {
            if (!ctx.Work.IsInside(q))
                return;
            int line = vertical ? q.X : q.Y;
            if (line != i && line != i + 1)
                return;
            if (!ctx.Work.IsEmpty(q) || visited.Contains(Key(q)))
                return;
            options.Add(q);
        }

        /// <summary>
        /// Cizginin patlatacagi hatlarin geri kalanini bloklarla doldurur.
        /// Onceki cizgiyle bosalmis bir hucreye denk gelirse null (o hucreyi sadece cizgi doldurabilir).
        /// </summary>
        private List<CellPos> FillFor(Context ctx, List<CellPos> cells, HashSet<int> pathKeys)
        {
            var fill = new List<CellPos>();
            var seen = new HashSet<int>();

            foreach (CellPos p in cells)
            {
                int k = Key(p);
                if (pathKeys.Contains(k) || seen.Contains(k))
                    continue;
                seen.Add(k);

                if (ctx.Work.Get(p) == CellType.Rock)
                    continue;
                if (ctx.Cleared[k])
                    return null;

                fill.Add(p);
            }

            return fill.Count >= 1 ? fill : null;
        }

        /// <summary>Tasarimi gercek kurallarla dener; beklenen tum bloklar patliyorsa plana ekler.</summary>
        private bool Commit(Context ctx, Design d)
        {
            if (d.Path.Count > ctx.Budget)
                return false;

            Board temp = ctx.Work.Clone();
            foreach (CellPos p in d.Fill)
                temp.Set(p, CellType.Block);

            var st = new GameState(_config, temp, ctx.Budget);
            ReleaseResult res = ReleaseResolver.Resolve(st, d.Path);
            if (res.BlocksCleared != d.Fill.Count)
                return false;

            ctx.Work = temp;
            foreach (CellPos p in res.ClearedCells)
                ctx.Cleared[Key(p)] = true;
            ctx.Budget = st.Budget;
            ctx.Blocks.AddRange(d.Fill);
            ctx.Strokes.Add(d.Path);
            return true;
        }

        /// <summary>Son care: en az 2 bos hucreli bir hatta 1 cizgi hucresi, kalan boslar blok.</summary>
        private RoundPlan Mercy(Board grid, RoundKind kind)
        {
            var lines = new List<List<CellPos>>(_size * 2);
            for (int i = 0; i < _size; i++)
            {
                lines.Add(LineCells(false, i));
                lines.Add(LineCells(true, i));
            }

            foreach (List<CellPos> cells in _rng.Shuffle(lines))
            {
                var empties = new List<CellPos>();
                foreach (CellPos p in cells)
                {
                    if (grid.IsEmpty(p))
                        empties.Add(p);
                }
                if (empties.Count < 2)
                    continue;

                int drawIdx = _rng.Range(0, empties.Count - 1);
                var path = new List<CellPos> { empties[drawIdx] };
                var blocks = new List<CellPos>(empties.Count - 1);
                for (int k = 0; k < empties.Count; k++)
                {
                    if (k != drawIdx)
                        blocks.Add(empties[k]);
                }

                return new RoundPlan(kind, blocks, new List<IReadOnlyList<CellPos>> { path });
            }

            return null;
        }

        // ------------------------------------------------------------------
        // Yardimcilar
        // ------------------------------------------------------------------

        /// <summary>Bir satirin (vertical=false) veya sutunun (vertical=true) hucreleri, bastan sona.</summary>
        private List<CellPos> LineCells(bool vertical, int idx)
        {
            var cells = new List<CellPos>(_size);
            for (int i = 0; i < _size; i++)
                cells.Add(vertical ? new CellPos(idx, i) : new CellPos(i, idx));
            return cells;
        }

        private int Key(CellPos p)
        {
            return p.Y * _size + p.X;
        }

        private HashSet<int> KeysOf(List<CellPos> cells)
        {
            var keys = new HashSet<int>();
            foreach (CellPos p in cells)
                keys.Add(Key(p));
            return keys;
        }

        private static bool AllEmpty(Board board, List<CellPos> cells)
        {
            foreach (CellPos p in cells)
            {
                if (!board.IsEmpty(p))
                    return false;
            }
            return true;
        }
    }
}
