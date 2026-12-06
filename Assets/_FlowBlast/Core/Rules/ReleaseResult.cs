using System.Collections.Generic;

namespace FlowBlast.Core
{
    /// <summary>
    /// Parmak birakildiginda ne oldugunun ozeti. Gorsel katman animasyonlari bundan uretir.
    /// Prototipteki ReleaseResult (state.ts) ile ayni alanlar; V2 kombo/bonus alanlari ComboTracker doldurur.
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

        /// <summary>Patlayan blok sayisi = geri kazanilan hak (bonus hak haric).</summary>
        public int BlocksCleared { get; }

        /// <summary>Bu hamleden gelen puan (V2'de kombo carpani ve tur bonusu dahil).</summary>
        public int Gained { get; internal set; }

        /// <summary>Ayni anda 2+ satir/sutun patladi mi?</summary>
        public bool IsCombo { get; }

        /// <summary>Yolun patlamadan kalan, tasa donusen hucreleri.</summary>
        public IReadOnlyList<CellPos> NewRocks { get; }

        /// <summary>Tahtada blok kalmadi.</summary>
        public bool RoundComplete { get; }

        /// <summary>Hak bitti.</summary>
        public bool GameOver { get; internal set; }

        // ---------- Sadece V2 ----------

        /// <summary>V2: bu cizgiden sonraki kombo serisi (arka arkaya hat patlatan cizgi sayisi; 0 = seri kirildi).</summary>
        public int ComboStreak { get; internal set; }

        /// <summary>Bu cizgiyle kombo arttı mi (temiz biten tur)?</summary>
        public bool ComboIncreased { get; internal set; }

        /// <summary>V2: bu cizginin puanina uygulanan toplam carpan (seri x coklu patlama).</summary>
        public double ScoreMultiplier { get; internal set; } = 1.0;

        /// <summary>V2: bu cizgiyle kazanilan bonus hak (kombo esigi + tamamen bos tahta).</summary>
        public int BonusBudget { get; internal set; }

        /// <summary>V2: kombo esiginden gelen bonus hak (BonusBudget'in parcasi).</summary>
        public int ComboBonusBudget { get; internal set; }

        /// <summary>V2: tur tamamlandi ve tahta taslar dahil tamamen bos ("PERFECT!").</summary>
        public bool IsPerfect { get; internal set; }

        /// <summary>V2: tur bonusu puani (Gained'e dahil).</summary>
        public int RoundBonusScore { get; internal set; }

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
