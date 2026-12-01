using System;

namespace FlowBlast.Core
{
    /// <summary>
    /// V2 kombo ve bonus kurallari (algoritma-v2, kural 2, 8 ve 9):
    ///  - Kombo serisi: arka arkaya "temiz" cizgiler. Temiz cizgi en az bir hat patlatir ve arkasinda tas birakmaz
    ///    (cizginin tum hucreleri patlar). Tas birakan ya da hic patlatmayan cizgi seriyi sifirlar.
    ///    Bu oyunda turlar cizgilerle temizlenmek uzere kuruldugu icin "patlatti mi" degil "temiz mi" beceri olcusudur.
    ///  - Seri carpani: x1, x1.5, x2... (ComboStreakStep adimlarla, ComboMaxMultiplier'da durur).
    ///  - Coklu patlama ayrica carpar: 2 hat x2, 3 hat x3...
    ///  - Artan esikli kombo odulu: seri 5'e, sonra 10'a, sonra 20'ye... ulasinca +1 hak.
    ///  - Bloklar bitti, taslar duruyor: tur bonusu puani (orta kutlama).
    ///  - Tahta taslar dahil tamamen bos VE bu cizgi onceden kalan en az PerfectMinRocks tasi da temizledi:
    ///    buyuk bonus puani + 1 hak ("ALL CLEAR!"). Siradan tur sonu (tas yokken) All Clear sayilmaz; nadir bir kurtaris anidir.
    /// ReleaseResolver'in V1 puanini geri alip V2 puanini yazar; bonus hak, oyun bitti kararindan once eklenir.
    /// </summary>
    public sealed class ComboTracker
    {
        private readonly GameConfig _config;

        /// <summary>Su anki seri: arka arkaya hat patlatan cizgi sayisi.</summary>
        public int Streak { get; private set; }

        /// <summary>Bu seride kac kombo esigi gecildi (ComboBonusThresholds icindeki siradaki esigin indeksi).</summary>
        public int BonusStep { get; private set; }

        public ComboTracker(GameConfig config, int streak = 0, int bonusStep = 0)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
            Streak = Math.Max(0, streak);
            BonusStep = Math.Max(0, bonusStep);
        }

        public ComboTracker Clone()
        {
            return new ComboTracker(_config, Streak, BonusStep);
        }

        /// <summary>Seri carpani: seri 1 -> x1, 2 -> x1.5, 3 -> x2 ... ust sinirda durur. Seri 0 -> x1.</summary>
        public double StreakMultiplier(int streak)
        {
            if (streak <= 1)
                return 1.0;
            return Math.Min(_config.ComboMaxMultiplier, 1.0 + _config.ComboStreakStep * (streak - 1));
        }

        /// <summary>Ayni anda patlayan hat sayisina gore carpan: 1 hat x1, 2 hat x2, 3 hat x3...</summary>
        public double LinesMultiplier(int lines)
        {
            return lines >= 2 ? _config.ComboMultiplier + (lines - 2) : 1.0;
        }

        /// <summary>Siradaki kombo esigi; esikler bittiyse -1.</summary>
        public int NextThreshold
        {
            get
            {
                int[] th = _config.ComboBonusThresholds;
                return th != null && BonusStep < th.Length ? th[BonusStep] : -1;
            }
        }

        /// <summary>
        /// ReleaseResolver.Resolve'dan hemen sonra cagrilir: seriyi gunceller, V2 puanini ve bonus hakki uygular,
        /// sonucun V2 alanlarini doldurur.
        /// </summary>
        public void Apply(GameState state, ReleaseResult result)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            if (result == null) throw new ArgumentNullException(nameof(result));

            // V1 puanini geri al; V2 puani asagida yeniden hesaplanir.
            state.Score -= result.Gained;

            int lines = result.ClearedRows.Count + result.ClearedColumns.Count;
            int gained = 0;
            int comboBonus = 0;
            double multiplier = 1.0;

            bool clean = lines > 0 && result.NewRocks.Count == 0;
            if (clean)
            {
                Streak++;
                int next = NextThreshold;
                if (next > 0 && Streak >= next)
                {
                    comboBonus = 1;
                    BonusStep++;
                }
            }
            else
            {
                Streak = 0;
                BonusStep = 0;
            }

            if (lines > 0)
            {
                multiplier = StreakMultiplier(Streak) * LinesMultiplier(lines);
                gained = (int)Math.Floor(result.BlocksCleared * _config.PointsPerBlock * multiplier);
            }

            int roundBonus = 0;
            int perfectBonus = 0;
            bool perfect = false;
            if (result.RoundComplete)
            {
                bool empty = state.Board.Count(CellType.Rock) == 0 && state.Board.Count(CellType.Block) == 0;
                perfect = empty && OldRocksCleared(result) >= _config.PerfectMinRocks;
                roundBonus = perfect ? _config.PerfectBonusScore : _config.ClearBonusScore;
                if (perfect)
                    perfectBonus = _config.PerfectBonusBudget;
            }

            int bonusBudget = comboBonus + perfectBonus;
            state.Score += gained + roundBonus;
            state.Budget += bonusBudget;

            result.Gained = gained + roundBonus;
            result.RoundBonusScore = roundBonus;
            result.ScoreMultiplier = multiplier;
            result.ComboStreak = Streak;
            result.ComboBonusBudget = comboBonus;
            result.BonusBudget = bonusBudget;
            result.IsPerfect = perfect;
            // Bonus hak, cizginin sonunda hakki 0'dan kurtarabilir.
            result.GameOver = state.Budget <= 0;
        }

        /// <summary>Bir turda kazanilabilecek en yuksek bonus hak (altin kural icin).</summary>
        public static int MaxBonusPerRound(GameConfig config, int maxStrokesPerRound)
        {
            int perfect = config.PerfectBonusBudget;
            int[] th = config.ComboBonusThresholds;
            if (th == null || th.Length == 0)
                return perfect;

            // Esikler arasindaki en kucuk aralik: bir turun cizgileri en fazla bu kadar esik gecebilir.
            int minGap = th[0];
            for (int i = 1; i < th.Length; i++)
                minGap = Math.Min(minGap, th[i] - th[i - 1]);
            minGap = Math.Max(1, minGap);

            int combo = (maxStrokesPerRound + minGap - 1) / minGap;
            return perfect + combo;
        }
    

        /// <summary>
        /// Bu cizgiden ONCE tahtada olan ve bu cizgiyle patlayan tas sayisi
        /// (patlayan hucreler - patlayan bloklar - cizginin kendi patlayan hucreleri).
        /// </summary>
        public static int OldRocksCleared(ReleaseResult result)
        {
            int pathCleared = result.Path.Count - result.NewRocks.Count;
            return Math.Max(0, result.ClearedCells.Count - result.BlocksCleared - pathCleared);
        }
}
}
