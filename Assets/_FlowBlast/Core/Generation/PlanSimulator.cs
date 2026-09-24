using System;
using System.Collections.Generic;

namespace FlowBlast.Core
{
    /// <summary>Bir planin gercek kurallarla oynanmasinin sonucu.</summary>
    public readonly struct PlanStats
    {
        /// <summary>Cozumun sonunda kalan hak.</summary>
        public readonly int FinalBudget;

        /// <summary>Herhangi bir cizgi cekildikten sonra (geri kazanimdan once) kalan en dusuk hak.</summary>
        public readonly int MinAfterPay;

        public PlanStats(int finalBudget, int minAfterPay)
        {
            FinalBudget = finalBudget;
            MinAfterPay = minAfterPay;
        }
    }

    /// <summary>
    /// Plani gercek kurallarla bastan sona oynatir. Prototipteki simulateStats ile ayni.
    /// Tur ureteci her plani buradan gecirir: cozulemeyen plan oyuncuya asla gelmez.
    /// </summary>
    public static class PlanSimulator
    {
        /// <summary>
        /// Plan cozulebiliyorsa ve sonunda en az 1 hak kaliyorsa istatistikleri dondurur, degilse null.
        /// Verilen tahta degismez.
        /// </summary>
        public static PlanStats? Simulate(Board grid, int budget, RoundPlan plan, GameConfig config)
        {
            if (grid == null) throw new ArgumentNullException(nameof(grid));
            if (plan == null) throw new ArgumentNullException(nameof(plan));
            if (config == null) throw new ArgumentNullException(nameof(config));

            Board board = grid.Clone();

            foreach (CellPos b in plan.Blocks)
            {
                if (!board.IsInside(b) || !board.IsEmpty(b))
                    return null;
                board.Set(b, CellType.Block);
            }

            // Tur baslarken dolu satir/sutun olmamali (aksi halde oyuncu hic cizmeden patlardi)
            for (int y = 0; y < board.Height; y++)
            {
                if (board.IsRowFull(y))
                    return null;
            }
            for (int x = 0; x < board.Width; x++)
            {
                if (board.IsColumnFull(x))
                    return null;
            }

            var state = new GameState(config, board, budget);
            bool paid = false;
            int minAfterPay = int.MaxValue;

            foreach (IReadOnlyList<CellPos> path in plan.Strokes)
            {
                if (board.Count(CellType.Block) == 0)
                    break;
                if (path.Count == 0 || path.Count > state.Budget)
                    return null;
                if (!IsDrawable(board, path))
                    return null;

                paid = true;
                minAfterPay = Math.Min(minAfterPay, state.Budget - path.Count);
                ReleaseResolver.Resolve(state, path);
            }

            if (board.Count(CellType.Block) != 0 || state.Budget < 1)
                return null;

            return new PlanStats(state.Budget, paid ? minAfterPay : state.Budget);
        }

        /// <summary>Yol cizilebilir mi: hucreler bos, ardisik hucreler komsu, tekrar yok.</summary>
        private static bool IsDrawable(Board board, IReadOnlyList<CellPos> path)
        {
            for (int k = 0; k < path.Count; k++)
            {
                CellPos p = path[k];
                if (!board.IsInside(p) || !board.IsEmpty(p))
                    return false;
                if (k > 0 && !path[k - 1].IsAdjacentTo(p))
                    return false;
                for (int j = 0; j < k; j++)
                {
                    if (path[j] == p)
                        return false;
                }
            }
            return true;
        }
    }
}
