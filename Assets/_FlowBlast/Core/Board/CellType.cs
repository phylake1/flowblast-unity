namespace FlowBlast.Core
{
    /// <summary>
    /// Tahtadaki bir hucrenin icerigi.
    /// Oyuncunun cektigi cizgi, birakildiginda Rock'a donusur (prototiple ayni).
    /// </summary>
    public enum CellType : byte
    {
        /// <summary>Bos hucre; cizgi buradan gecebilir.</summary>
        Empty = 0,

        /// <summary>Patlatilinca hak geri veren blok.</summary>
        Block = 1,

        /// <summary>Cizgiden kalan tas; patlayinca hak vermez.</summary>
        Rock = 2
    }
}
