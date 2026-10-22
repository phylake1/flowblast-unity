using System;
using System.Collections.Generic;

namespace FlowBlast.Core
{
    /// <summary>
    /// V2 tur ureteci (algoritma-v2, kural 2, 4 ve 6). V1 gibi once cozumu tasarlar, sonra bloklari koyar;
    /// farki zorlugu hak hedefiyle degil, turun NET MALIYETIYLE ayarlamasi:
    ///   net maliyet = cizgi uzunluklari toplami - patlayan blok sayisi.
    /// Bir hatta L uzunlukta cizgi ve r tas varsa: net = 2L - hat_boyu + r. Uzun/kivrimli cizgi ve
    /// tasli hat pahali, kisa cizgi ucuzdur. Uretici her cizginin uzunlugunu hedef maliyete gore secer.
    ///
    /// Tur hicbir zaman cozumsuz dogmaz: plan oyuncunun o anki hakiyla dogrulanir ve hedef maliyet
    /// en fazla (hak - 1) olur, yani niyet edilen cozumu oynayan oyuncu turu en az 1 hakla bitirir.
    /// Zorluk egrisi yine yukselir; hakki eriten ve oyunu bitiren, oyuncunun hatalaridir.
    /// Tahtada tas varsa cogu tur taslari da temizletecek sekilde kurulur (kurtarma dalgasi).
    /// </summary>
    public sealed class RoundGeneratorV2
    {
        private enum Region { Line, Cross, Band }

        private const int TriesPerStroke = 12;

        private readonly GameConfig _config;
        private readonly SeededRandom _rng;
        private readonly int _size;

        public RoundGeneratorV2(GameConfig config, SeededRandom rng)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _rng = rng ?? throw new ArgumentNullException(nameof(rng));
            _size = config.BoardSize;
        }

        /// <summary>
        /// Tahta ve tur icin plan uretir. Hedef maliyet ve cizgi sayisi CostCurve'den gelir.
        /// Plan verilen hakla cozulebilir olur; hedef maliyet en fazla (hak - 1) alinir.
        /// Mevcut taslarla plan kurulamazsa taslari silen (ClearRocks) bir plan dondurur.
        /// </summary>
        public RoundPlan Generate(Board grid, int round, int targetCost, int strokeCount, int budget)
        {
            if (grid == null) throw new ArgumentNullException(nameof(grid));
            strokeCount = Math.Max(1, strokeCount);
            budget = Math.Max(1, budget);
            int target = Math.Min(targetCost, budget - 1);

            bool rescue = grid.Count(CellType.Rock) > 0 && _rng.NextDouble() < _config.V2RescueChance;

            RoundPlan plan = Attempt(grid, round, target, strokeCount, budget, rescue, clearRocks: false)
                             ?? Attempt(new Board(_size, _size), round, target, strokeCount, budget, false, clearRocks: true);

            if (plan == null)
                throw new InvalidOperationException($"V2 tur plani uretilemedi (tur {round}, hedef {target}, hak {budget}).");

            plan.CurveCost = targetCost;
            plan.BudgetCapped = target < targetCost;
            return plan;
        }

        // ------------------------------------------------------------------
        // Plan arama
        // ------------------------------------------------------------------

        private sealed class Built
        {
            public RoundPlan Plan;
            public int NetCost;
            public int RequiredBudget;
            public int RocksCleared;
        }

        private RoundPlan Attempt(Board baseBoard, int round, int target, int strokeCount, int budget, bool rescue, bool clearRocks)
        {
            int maxAttempts = _config.MaxGenerationAttempts;
            int strictUntil = (int)(maxAttempts * 0.6);
            int looseUntil = (int)(maxAttempts * 0.85);

            Built best = null;
            int bestScore = int.MaxValue;

            for (int i = 0; i < maxAttempts; i++)
            {
                Built b = TryBuild(baseBoard, round, target, strokeCount, budget);
                if (b == null)
                    continue;

                int miss = Math.Abs(b.NetCost - target);
                bool rescued = !rescue || b.RocksCleared > 0;
                int score = miss * 2 + (rescued ? 0 : 1);

                if (score < bestScore)
                {
                    bestScore = score;
                    best = b;
                }

                if (i < strictUntil)
                {
                    if (miss == 0 && rescued)
                        return Finish(b, target, rescue, clearRocks, relaxed: false);
                }
                else if (i < looseUntil)
                {
                    if (miss <= 1)
                        return Finish(b, target, rescue, clearRocks, relaxed: miss != 0 || !rescued);
                }
                else
                {
                    break;
                }
            }

            if (best != null)
                return Finish(best, target, rescue, clearRocks, relaxed: true);

            Built mercy = Mercy(baseBoard, budget);
            return mercy == null ? null : Finish(mercy, target, rescue, clearRocks, relaxed: true);
        }

        private static RoundPlan Finish(Built b, int target, bool rescue, bool clearRocks, bool relaxed)
        {
            RoundPlan p = b.Plan;
            p.ClearRocks = clearRocks;
            p.Relaxed = relaxed;
            p.TargetCost = target;
            p.NetCost = b.NetCost;
            p.RequiredBudget = b.RequiredBudget;
            p.Rescue = rescue && !clearRocks;
            p.RocksCleared = b.RocksCleared;
            return p;
        }

        private sealed class Context
        {
            /// <summary>Calisma tahtasi: sadece tas/bos icerir; onceki cizgilerin sonucunu yansitir.</summary>
            public Board Work;

            /// <summary>Onceki cizgilerle patlayip bosalan hucreler: bunlara blok konamaz.</summary>
            public bool[] Cleared;

            public int Budget;
            public readonly List<CellPos> Blocks = new List<CellPos>();
            public readonly List<IReadOnlyList<CellPos>> Strokes = new List<IReadOnlyList<CellPos>>();
            public readonly List<int> Nets = new List<int>();
        }

        private sealed class Design
        {
            public List<CellPos> Path;
            public List<CellPos> Fill;
        }

        private Built TryBuild(Board grid, int round, int target, int strokeCount, int budget)
        {
            var ctx = new Context
            {
                Work = grid.Clone(),
                Cleared = new bool[grid.CellCount],
                Budget = budget
            };

            int remaining = target;
            for (int s = 0; s < strokeCount; s++)
            {
                int left = strokeCount - s;
                double share = (double)remaining / left;
                int desire = (int)Math.Floor(share + _rng.NextDouble());
                Region region = PickRegion(round);

                for (int t = 0; t < TriesPerStroke; t++)
                {
                    Design d = region == Region.Line ? DesignLine(ctx, desire)
                             : region == Region.Cross ? DesignCross(ctx, desire)
                             : DesignBand(ctx, desire);

                    if (d != null && Commit(ctx, d))
                    {
                        remaining -= ctx.Nets[ctx.Nets.Count - 1];
                        break;
                    }
                }
            }

            if (ctx.Strokes.Count == 0)
                return null;
            if (ctx.Blocks.Count < _config.V2MinBlocks || ctx.Blocks.Count > _config.V2MaxBlocks)
                return null;

            int net = 0;
            foreach (int n in ctx.Nets)
                net += n;

            var plan = new RoundPlan(CostCurve.KindFor(net), ctx.Blocks, ctx.Strokes);

            // Gercek kurallarla, oyuncunun hakiyla son kontrol: baslangicta dolu hat yok, cizgiler cizilebilir,
            // her cizgiye hak yetiyor, tum bloklar patliyor ve tur en az 1 hakla bitiyor.
            PlanStats? stats = PlanSimulator.Simulate(grid, budget, plan, _config);
            if (stats == null || budget - stats.Value.FinalBudget != net)
                return null;

            return new Built
            {
                Plan = plan,
                NetCost = net,
                RequiredBudget = RequiredBudget(ctx.Strokes, ctx.Nets),
                RocksCleared = grid.Count(CellType.Rock) - ctx.Work.Count(CellType.Rock)
            };
        }

        /// <summary>
        /// Cizgileri sirayla cekip sonunda en az 1 hakla kalmak icin gereken en az baslangic hakki:
        /// her cizgiden once hak >= cizgi uzunlugu, her cizgiden sonra hak >= 1.
        /// </summary>
        internal static int RequiredBudget(IReadOnlyList<IReadOnlyList<CellPos>> strokes, IReadOnlyList<int> nets)
        {
            int need = 1;
            int spent = 0;
            for (int k = 0; k < strokes.Count; k++)
            {
                need = Math.Max(need, spent + strokes[k].Count);
                spent += nets[k];
                need = Math.Max(need, spent + 1);
            }
            return need;
        }

        /// <summary>Ilk turlarda duz cizgiler, ilerledikce L ve kivrimli (bant) cizgiler artar.</summary>
        private Region PickRegion(int round)
        {
            double pLine = Math.Max(0.35, 1.0 - 0.06 * (Math.Max(1, round) - 1));
            double roll = _rng.NextDouble();
            if (roll < pLine)
                return Region.Line;
            return roll < pLine + (1.0 - pLine) * 0.5 ? Region.Cross : Region.Band;
        }

        // ------------------------------------------------------------------
        // Cizgi tasarimlari: uzunluk, istenen net maliyetten hesaplanir
        // ------------------------------------------------------------------

        /// <summary>net = 2L - hucre + tas  =>  L = (net + hucre - tas) / 2</summary>
        private static int LengthFor(int desire, int cells, int rocks)
        {
            return (int)Math.Round((desire + cells - rocks) / 2.0, MidpointRounding.AwayFromZero);
        }

        private Design DesignLine(Context ctx, int desire)
        {
            bool vertical = _rng.NextDouble() < 0.5;
            int idx = _rng.Range(0, _size - 1);
            List<CellPos> cells = LineCells(vertical, idx);

            int rocks = CountRocks(ctx.Work, cells);
            int len = Clamp(LengthFor(desire, _size, rocks), 1, _size - 1);

            var starts = new List<int>();
            for (int s = 0; s + len <= _size; s++)
            {
                if (AllEmpty(ctx.Work, cells, s, len))
                    starts.Add(s);
            }
            if (starts.Count == 0)
                return null;

            List<CellPos> path = cells.GetRange(_rng.Pick(starts), len);
            if (_rng.NextDouble() < 0.5)
                path.Reverse();

            List<CellPos> fill = FillFor(ctx, cells, KeysOf(path));
            return fill == null ? null : new Design { Path = path, Fill = fill };
        }

        /// <summary>L seklinde cizgi: bir satir ve bir sutunu ayni anda patlatir.</summary>
        private Design DesignCross(Context ctx, int desire)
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

            List<CellPos> cells = LineCells(false, r);
            cells.AddRange(LineCells(true, c));
            int union = _size * 2 - 1;
            int rocks = CountRocksUnique(ctx.Work, cells);

            int total = Clamp(LengthFor(desire, union, rocks), 3, maxH + maxV - 1);
            int lo = Math.Max(2, total + 1 - maxV);
            int hi = Math.Min(maxH, total - 1);
            if (lo > hi)
                return null;

            int hl = _rng.Range(lo, hi);
            int vl = total - hl + 1;

            var path = new List<CellPos>(total);
            for (int t = hl - 1; t >= 1; t--)
                path.Add(new CellPos(c + dh * t, r));
            path.Add(new CellPos(c, r));
            for (int t = 1; t < vl; t++)
                path.Add(new CellPos(c, r + dv * t));

            if (!AllEmpty(ctx.Work, path))
                return null;
            if (_rng.NextDouble() < 0.5)
                path.Reverse();

            List<CellPos> fill = FillFor(ctx, cells, KeysOf(path));
            return fill == null ? null : new Design { Path = path, Fill = fill };
        }

        /// <summary>Iki komsu satir (veya sutun) icinde kivrilan cizgi; ikisini birden patlatir.</summary>
        private Design DesignBand(Context ctx, int desire)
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

            int rocks = CountRocks(ctx.Work, bandCells);
            int target = Clamp(LengthFor(desire, _size * 2, rocks), 4, _size * 2 - 1);

            var path = new List<CellPos> { _rng.Pick(starts) };
            var visited = new HashSet<int> { Key(path[0]) };
            var options = new List<CellPos>(4);

            while (path.Count < target)
            {
                CellPos last = path[path.Count - 1];
                options.Clear();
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

        /// <summary>Cizginin patlatacagi hatlarin geri kalanini bloklarla doldurur (taslar oldugu gibi kalir).</summary>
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
            ctx.Nets.Add(d.Path.Count - res.BlocksCleared);
            return true;
        }

        /// <summary>Son care: en az 2 bos hucreli bir hatta 1 cizgi hucresi, kalan boslar blok.</summary>
        private Built Mercy(Board grid, int budget)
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

                int net = 1 - blocks.Count;
                var strokes = new List<IReadOnlyList<CellPos>> { path };
                var plan = new RoundPlan(CostCurve.KindFor(net), blocks, strokes);
                if (PlanSimulator.Simulate(grid, budget, plan, _config) == null)
                    continue;

                return new Built
                {
                    Plan = plan,
                    NetCost = net,
                    RequiredBudget = RequiredBudget(strokes, new[] { net }),
                    RocksCleared = CountRocks(grid, cells)
                };
            }

            return null;
        }

        // ------------------------------------------------------------------
        // Yardimcilar
        // ------------------------------------------------------------------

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

        private static int CountRocks(Board board, List<CellPos> cells)
        {
            int n = 0;
            foreach (CellPos p in cells)
            {
                if (board.Get(p) == CellType.Rock)
                    n++;
            }
            return n;
        }

        private int CountRocksUnique(Board board, List<CellPos> cells)
        {
            var seen = new HashSet<int>();
            int n = 0;
            foreach (CellPos p in cells)
            {
                if (seen.Add(Key(p)) && board.Get(p) == CellType.Rock)
                    n++;
            }
            return n;
        }

        private static bool AllEmpty(Board board, List<CellPos> cells, int start, int len)
        {
            for (int k = start; k < start + len; k++)
            {
                if (!board.IsEmpty(cells[k]))
                    return false;
            }
            return true;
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

        private static int Clamp(int v, int lo, int hi)
        {
            return v < lo ? lo : v > hi ? hi : v;
        }
    }
}
