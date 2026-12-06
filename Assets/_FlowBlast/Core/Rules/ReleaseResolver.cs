using System;
using System.Collections.Generic;

namespace FlowBlast.Core
{
    /// <summary>
    /// Parmak birakildiginda cizgiyi cozumler ve durumu gunceller.
    /// Prototipteki resolveRelease (state.ts) ile birebir ayni:
    ///  1. Yolun hucreleri tasa doner.
    ///  2. Tamamen dolu satir ve sutunlar patlar (icindeki bloklar, taslar ve yol hucreleri temizlenir).
    ///  3. Sadece patlayan bloklar hak geri verir; taslar vermez.
    ///  4. Puan = patlayan blok x blok puani (2+ satir/sutun ayni anda patlarsa x kombo carpani).
    ///  5. Hak = hak - yol uzunlugu + patlayan blok.
    /// </summary>
    public static class ReleaseResolver
    {
        public static ReleaseResult Resolve(GameState state, IReadOnlyList<CellPos> path)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            if (path == null) throw new ArgumentNullException(nameof(path));

            Board board = state.Board;
            GameConfig config = state.Config;

            var pathCopy = new List<CellPos>(path);
            var clearedRows = new List<int>();
            var clearedColumns = new List<int>();
            var clearedCells = new List<CellPos>();
            var newRocks = new List<CellPos>();

            if (pathCopy.Count == 0)
            {
                return new ReleaseResult(pathCopy, clearedRows, clearedColumns, clearedCells,
                    blocksCleared: 0, gained: 0, isCombo: false, newRocks, roundComplete: false, gameOver: false);
            }

            // 1. Yolu tasa cevir
            for (int i = 0; i < pathCopy.Count; i++)
            {
                CellPos p = pathCopy[i];
                if (!board.IsInside(p) || !board.IsEmpty(p))
                    throw new ArgumentException($"Yol gecersiz: {p} bos bir hucre degil ya da tahtanin disinda.", nameof(path));

                board.Set(p, CellType.Rock);
            }

            // 2. Dolu satir ve sutunlari bul
            for (int y = 0; y < board.Height; y++)
            {
                if (board.IsRowFull(y))
                    clearedRows.Add(y);
            }
            for (int x = 0; x < board.Width; x++)
            {
                if (board.IsColumnFull(x))
                    clearedColumns.Add(x);
            }

            // Temizlenecek hucreler: once satirlar, sonra sutunlar, tekrarsiz
            var marked = new bool[board.CellCount];
            foreach (int y in clearedRows)
            {
                for (int x = 0; x < board.Width; x++)
                    Mark(board, marked, clearedCells, new CellPos(x, y));
            }
            foreach (int x in clearedColumns)
            {
                for (int y = 0; y < board.Height; y++)
                    Mark(board, marked, clearedCells, new CellPos(x, y));
            }

            // 3. Patlayan bloklari say, hucreleri bosalt
            int blocksCleared = 0;
            foreach (CellPos c in clearedCells)
            {
                if (board.Get(c) == CellType.Block)
                    blocksCleared++;
                board.Set(c, CellType.Empty);
            }

            // Yolun patlamadan kalan kismi tas olarak kalir
            foreach (CellPos p in pathCopy)
            {
                if (!marked[board.IndexOf(p)])
                    newRocks.Add(p);
            }

            // 4. Puan
            bool isCombo = clearedRows.Count + clearedColumns.Count >= 2;
            int gained = blocksCleared * config.PointsPerBlock * (isCombo ? config.ComboMultiplier : 1);

            // 5. Durumu guncelle
            state.Budget = state.Budget - pathCopy.Count + blocksCleared;
            state.Score += gained;
            state.Strokes += 1;

            bool roundComplete = board.Count(CellType.Block) == 0;
            // Hak 0: blok kalmissa yanma; tur tamamlansa bile oynanacak hak kalmamistir.
            bool gameOver = state.Budget <= 0;

            return new ReleaseResult(pathCopy, clearedRows, clearedColumns, clearedCells,
                blocksCleared, gained, isCombo, newRocks, roundComplete, gameOver);
        }

        /// <summary>
        /// V2 hak tavani (sadece gercek oyunda; uretici/cozucu sanal hakla calisir). Blok iadesi tavani (MaxBudget) asamaz,
        /// fazlasi puana doner (ExcessBonus). Kombo hakki daha once tavani astiysa kalir: tavan, cizgi maliyeti dusulmus
        /// onceki hakkin altina inmez.
        /// </summary>
        public static void ApplyBudgetCap(GameState state, int budgetBefore, int pathLength)
        {
            GameConfig config = state.Config;
            if (config.Algorithm != AlgorithmVersion.V2 || config.MaxBudget <= 0)
                return;

            int limit = Math.Max(config.MaxBudget, budgetBefore - pathLength);
            if (state.Budget > limit)
            {
                state.Score += (state.Budget - limit) * config.ExcessBonus;
                state.Budget = limit;
            }
        }

        private static void Mark(Board board, bool[] marked, List<CellPos> clearedCells, CellPos pos)
        {
            int index = board.IndexOf(pos);
            if (marked[index])
                return;

            marked[index] = true;
            clearedCells.Add(pos);
        }
    }
}
