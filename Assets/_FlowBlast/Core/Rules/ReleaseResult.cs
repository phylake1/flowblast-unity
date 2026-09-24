using System.Collections.Generic;

namespace FlowBlast.Core
{
    /// <summary>
    /// Parmak birakildiginda ne oldugunun ozeti. Gorsel katman animasyonlari bundan uretir.
    /// Prototipteki ReleaseResult (state.ts) ile ayni alanlar.
    /// </summary>
    public sealed class ReleaseResult
    {
        /// <summary>Birakilan yol.</summary>
        public IReadOnlyList<CellPos> Path { get; }

        /// <summary>Patlayan satirlar (y degerleri, kucukten buyuge).</summary>
        public IReadOnlyList<int> ClearedRows { get; }

        /// <summary>Patlayan sutunlar (x degerleri, kucukten buyuge).</summary>
        public IReadOnlyList<int> ClearedColumns { get; }

        /// <summary>Temizlenen tum hucreler; once satirlar, sonra sutunlar, tekrarsiz.</summary>
        public IReadOnlyList<CellPos> ClearedCells { get; }

        /// <summary>Patlayan blok sayisi = geri kazanilan hak.</summary>
        public int BlocksCleared { get; }

        /// <summary>Bu hamleden gelen puan.</summary>
        public int Gained { get; }

        /// <summary>Ayni anda 2+ satir/sutun patladi mi?</summary>
        public bool IsCombo { get; }

        /// <summary>Yolun patlamadan kalan, tasa donusen hucreleri.</summary>
        public IReadOnlyList<CellPos> NewRocks { get; }

        /// <summary>Tahtada blok kalmadi.</summary>
        public bool RoundComplete { get; }

        /// <summary>Hak bitti.</summary>
        public bool GameOver { get; }

        internal ReleaseResult(
            IReadOnlyList<CellPos> path,
            IReadOnlyList<int> clearedRows,
            IReadOnlyList<int> clearedColumns,
            IReadOnlyList<CellPos> clearedCells,
            int blocksCleared,
            int gained,
            bool isCombo,
            IReadOnlyList<CellPos> newRocks,
            bool roundComplete,
            bool gameOver)
        {
            Path = path;
            ClearedRows = clearedRows;
            ClearedColumns = clearedColumns;
            ClearedCells = clearedCells;
            BlocksCleared = blocksCleared;
            Gained = gained;
            IsCombo = isCombo;
            NewRocks = newRocks;
            RoundComplete = roundComplete;
            GameOver = gameOver;
        }
    }
}
