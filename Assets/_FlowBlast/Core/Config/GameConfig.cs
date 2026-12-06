namespace FlowBlast.Core
{
    /// <summary>
    /// Oyunun tum ayarlari. V1 varsayilanlari web prototipiyle ayni (src/game/config.ts).
    /// Ileride bu degerler Unity'de ScriptableObject'ten doldurulacak; simulator farkli
    /// degerleri denemek icin kendi GameConfig'ini olusturabilir.
    /// </summary>
    public sealed class GameConfig
    {
        // ---------- Algoritma secimi ----------

        /// <summary>Kullanilan algoritma. Varsayilan V1: eski davranis hic degismez.</summary>
        public AlgorithmVersion Algorithm { get; set; } = AlgorithmVersion.V1;

        // ---------- Temel kurallar ----------

        /// <summary>Tahtanin kenar uzunlugu (kare tahta).</summary>
        public int BoardSize { get; set; } = 6;

        /// <summary>Oyun basindaki hak.</summary>
        public int StartBudget { get; set; } = 6;

        /// <summary>
        /// V2: hakkin normal yoldan (blok iadesi) cikabilecegi en yuksek deger. Fazlasi puana doner (ExcessBonus).
        /// Sadece kombo hakki (ComboClearBonusBudget) bu siniri asabilir. 0 = sinirsiz.
        /// </summary>
        public int MaxBudget { get; set; } = 12;

        /// <summary>Patlayan her blok icin puan.</summary>
        public int PointsPerBlock { get; set; } = 5;

        /// <summary>
        /// Ayni anda 2+ satir/sutun patlayinca puan carpani.
        /// V2'de her ek hat +1 ekler: 2 hat x2, 3 hat x3...
        /// </summary>
        public int ComboMultiplier { get; set; } = 2;

        // ---------- V1: Zorluk ----------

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

        // ---------- V1: Hak tavani ----------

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

        // ---------- V1: Tur ureteci ----------

        /// <summary>Bir turdaki en az blok sayisi.</summary>
        public int MinBlocks { get; set; } = 5;

        /// <summary>Bir turdaki en fazla blok sayisi.</summary>
        public int MaxBlocks { get; set; } = 14;

        /// <summary>Uygun plan aranirken yapilan en fazla deneme (V1 ve V2 ortak).</summary>
        public int MaxGenerationAttempts { get; set; } = 400;

        // ---------- V2: Maliyet egrisi (yukselen testere disi) ----------
        // Turun net maliyeti = cizgilerin toplam uzunlugu - patlayan blok sayisi.
        // Negatif maliyet = oyuncu o turdan hak kazanir.

        /// <summary>Tur 1'in egilim maliyeti.</summary>
        public double V2CostStart { get; set; } = -3.0;

        /// <summary>Her turda egilime eklenen maliyet.</summary>
        public double V2CostSlope { get; set; } = 0.35;

        /// <summary>Testere disinin boyu (tur). Her dongunun ilk turu nefes turudur.</summary>
        public int V2SawPeriod { get; set; } = 4;

        /// <summary>Dongu icinde her turda eklenen maliyet (nefes turunda 0).</summary>
        public double V2SawStep { get; set; } = 1.0;

        /// <summary>Nefes disi turlara eklenen rastgele dalgalanma (+/-).</summary>
        public double V2CostJitter { get; set; } = 0.5;

        /// <summary>Bu turdan itibaren maliyet, bir turda kazanilabilecek en yuksek bonus haktan buyuk tutulur.</summary>
        public int V2GoldenRuleFromRound { get; set; } = 16;

        // ---------- V2: Tur ureteci ----------

        /// <summary>Bu turdan itibaren turlar 2 cizgiye bolunur (oncesi tek cizgi).</summary>
        public int V2TwoStrokesFromRound { get; set; } = 4;

        /// <summary>Bu turdan itibaren turlar 2 veya 3 cizgi olur.</summary>
        public int V2ThreeStrokesFromRound { get; set; } = 10;

        /// <summary>Gec turlarda 3 cizgilik tur cikma olasiligi.</summary>
        public double V2ThreeStrokeChance { get; set; } = 0.5;

        /// <summary>
        /// Testler ve simulator icin "hak sinirsiz" kabul edilen deger. Oyunda uretici oyuncunun gercek hakini kullanir:
        /// tur hicbir zaman cozumsuz dogmaz (hedef maliyet en fazla hak - 1).
        /// </summary>
        public int V2VirtualBudget { get; set; } = 99;

        /// <summary>V2'de bir turdaki en az blok sayisi (uzun cizgili pahali turlarda blok azdir).</summary>
        public int V2MinBlocks { get; set; } = 2;

        /// <summary>V2'de bir turdaki en fazla blok sayisi.</summary>
        public int V2MaxBlocks { get; set; } = 16;

        /// <summary>Tahtada tas varken yeni turun taslari da temizleyen "kurtarma dalgasi" olma olasiligi.</summary>
        public double V2RescueChance { get; set; } = 0.7;

        // ---------- V2: Kombo ve bonus ----------

        /// <summary>Kombo serisinde her ek cizginin puan carpanina ekledigi deger (x1, x1.5, x2...).</summary>
        public double ComboStreakStep { get; set; } = 0.5;

        /// <summary>Seri carpaninin ust siniri.</summary>
        public double ComboMaxMultiplier { get; set; } = 5.0;

        /// <summary>Seri bu uzunluklara ulastikca +1 hak verir. Seri kirilinca esikler bastan baslar.</summary>
        public int[] ComboBonusThresholds { get; set; } = new int[0];

        /// <summary>Tahta tamamen bosalinca (taslar dahil) verilen hak.</summary>
        public int PerfectBonusBudget { get; set; } = 0;

        /// <summary>
        /// Kombo = art arda temiz biten (tas birakmayan) tur sayisi. Her bu kadar kombo'da bir hak verilir
        /// (3 = her 3. kombo). Tas birakan bir tur komboyu sifirlar.
        /// </summary>
        public int ComboClearsToStart { get; set; } = 3;

        /// <summary>Her ComboClearsToStart ALL CLEAR'da verilen hak (MaxBudget'i asabilir).</summary>
        public int ComboClearBonusBudget { get; set; } = 1;

        /// <summary>
        /// All Clear icin cizginin, kendisinden once tahtada olan en az bu kadar tasi da temizlemesi gerekir.
        /// Tas yokken biten siradan tur All Clear sayilmaz.
        /// </summary>
        public int PerfectMinRocks { get; set; } = 1;

        /// <summary>Tahta tamamen bosalinca verilen puan.</summary>
        public int PerfectBonusScore { get; set; } = 50;

        /// <summary>Bloklar bitince (taslar kalsa da) verilen puan.</summary>
        public int ClearBonusScore { get; set; } = 20;

        // ---------- Devam et (odullu reklam) ----------

        /// <summary>Elenince odullu reklamla devam etmede verilen en az hak.</summary>
        public int ReviveMinBonus { get; set; } = 3;

        /// <summary>Elenince odullu reklamla devam etmede verilen en fazla hak.</summary>
        public int ReviveMaxBonus { get; set; } = 5;
    }
}
