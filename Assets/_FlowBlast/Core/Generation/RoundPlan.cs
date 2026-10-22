using System.Collections.Generic;

namespace FlowBlast.Core
{
    /// <summary>
    /// Bir turun plani: tahtaya konacak bloklar + turu cozen cizgiler.
    /// Cizgiler oyuncuya gosterilmez; turun cozulebilir oldugunun kanitidir.
    /// </summary>
    public sealed class RoundPlan
    {
        public RoundKind Kind { get; }

        /// <summary>Tahtaya yerlestirilecek bloklar.</summary>
        public IReadOnlyList<CellPos> Blocks { get; }

        /// <summary>Niyet edilen cozum: sirayla cekilecek cizgiler (en fazla 3).</summary>
        public IReadOnlyList<IReadOnlyList<CellPos>> Strokes { get; }

        /// <summary>True ise tur baslamadan once tahtadaki taslar silinir.</summary>
        public bool ClearRocks { get; internal set; }

        /// <summary>
        /// Hak ve sikisiklik hedefi tutturulamadiysa true.
        /// Tur yine de cozulebilir; sadece istenen zorluk ayarina tam uymuyor.
        /// </summary>
        public bool Relaxed { get; internal set; }

        // ---------- Sadece V2 ----------

        /// <summary>V2: uretecinin hedefledigi net maliyet (egrinin istedigi, oyuncunun hakiyla sinirlanmis).</summary>
        public int TargetCost { get; internal set; }

        /// <summary>V2: maliyet egrisinin bu tur icin istedigi net maliyet (sinirlanmadan once).</summary>
        public int CurveCost { get; internal set; }

        /// <summary>V2: hak yetmedigi icin hedef maliyet egrinin altina cekildi mi?</summary>
        public bool BudgetCapped { get; internal set; }

        /// <summary>V2: niyet edilen cozumun net maliyeti (cizgi uzunluklari - patlayan blok).</summary>
        public int NetCost { get; internal set; }

        /// <summary>V2: niyet edilen cozumu oynayip sonunda en az 1 hakla kalmak icin gereken en az hak.</summary>
        public int RequiredBudget { get; internal set; }

        /// <summary>V2: bu tur tahtadaki taslari da temizletmeyi amacliyor mu (kurtarma dalgasi)?</summary>
        public bool Rescue { get; internal set; }

        /// <summary>V2: niyet edilen cozumle temizlenen tas sayisi.</summary>
        public int RocksCleared { get; internal set; }

        internal RoundPlan(RoundKind kind, IReadOnlyList<CellPos> blocks, IReadOnlyList<IReadOnlyList<CellPos>> strokes)
        {
            Kind = kind;
            Blocks = blocks;
            Strokes = strokes;
        }
    }
}
