namespace FlowBlast.Core
{
    /// <summary>
    /// Oyunun tum ayarlari. Varsayilanlar web prototipiyle ayni (src/game/config.ts).
    /// Ileride bu degerler Unity'de ScriptableObject'ten doldurulacak; simulator farkli
    /// degerleri denemek icin kendi GameConfig'ini olusturabilir.
    /// </summary>
    public sealed class GameConfig
    {
        // ---------- Temel kurallar ----------

        /// <summary>Tahtanin kenar uzunlugu (kare tahta).</summary>
        public int BoardSize { get; set; } = 6;

        /// <summary>Oyun basindaki hak.</summary>
        public int StartBudget { get; set; } = 6;

        /// <summary>Patlayan her blok icin puan.</summary>
        public int PointsPerBlock { get; set; } = 5;

        /// <summary>Ayni anda 2+ satir/sutun patlayinca puan carpani.</summary>
        public int ComboMultiplier { get; set; } = 2;

        // ---------- Zorluk ----------

        /// <summary>Ilk turlarin zorluk sirasi. Tur 1 = dizinin ilk elemani.</summary>
        public RoundKind[] RoundLadder { get; set; } =
        {
            RoundKind.Easy, RoundKind.Medium, RoundKind.Medium, RoundKind.Hard,
            RoundKind.Medium, RoundKind.Hard, RoundKind.Hard
        };

        /// <summary>Merdiven bitince tekrarlanan gec oyun dongusu.</summary>
        public RoundKind[] LateCycle { get; set; } =
        {
            RoundKind.Hard, RoundKind.Hard, RoundKind.Medium
        };

        // ---------- Hak tavani ----------

        /// <summary>Tur basinda izin verilen en yuksek hak (ilk turlarda).</summary>
        public int CeilingStart { get; set; } = 8;

        /// <summary>Tavanin inebilecegi en dusuk deger.</summary>
        public int CeilingMin { get; set; } = 3;

        /// <summary>Tavan her kac turda bir 1 duser.</summary>
        public int CeilingEvery { get; set; } = 2;

        /// <summary>Tavani asan her hak bu kadar puana cevrilir.</summary>
        public int ExcessBonus { get; set; } = 10;

        /// <summary>Kolay tur en az bu kadar hakla bitmeye calisir (nefes aldirma).</summary>
        public int EasyRecoverTo { get; set; } = 6;

        // ---------- Tur ureteci ----------

        /// <summary>Bir turdaki en az blok sayisi.</summary>
        public int MinBlocks { get; set; } = 5;

        /// <summary>Bir turdaki en fazla blok sayisi.</summary>
        public int MaxBlocks { get; set; } = 14;

        /// <summary>Uygun plan aranirken yapilan en fazla deneme.</summary>
        public int MaxGenerationAttempts { get; set; } = 400;
    }
}
