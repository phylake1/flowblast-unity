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

        internal RoundPlan(RoundKind kind, IReadOnlyList<CellPos> blocks, IReadOnlyList<IReadOnlyList<CellPos>> strokes)
        {
            Kind = kind;
            Blocks = blocks;
            Strokes = strokes;
        }
    }
}
