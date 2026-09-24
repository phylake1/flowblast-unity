namespace FlowBlast.Core
{
    /// <summary>
    /// Oyunun temel ayarlari. Varsayilanlar web prototipiyle ayni (src/game/config.ts).
    /// Ileride bu degerler Unity'de ScriptableObject'ten doldurulacak.
    /// </summary>
    public sealed class GameConfig
    {
        /// <summary>Tahtanin kenar uzunlugu (kare tahta).</summary>
        public int BoardSize { get; set; } = 6;

        /// <summary>Oyun basindaki hak.</summary>
        public int StartBudget { get; set; } = 6;

        /// <summary>Patlayan her blok icin puan.</summary>
        public int PointsPerBlock { get; set; } = 5;

        /// <summary>Ayni anda 2+ satir/sutun patlayinca puan carpani.</summary>
        public int ComboMultiplier { get; set; } = 2;
    }
}
