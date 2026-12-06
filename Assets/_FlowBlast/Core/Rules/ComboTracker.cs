using System;

namespace FlowBlast.Core
{
    /// <summary>
    /// V2 kombo ve bonus kurallari (algoritma-v2, kural 2, 8 ve 9):
    ///  - Kombo: art arda TEMIZ biten tur sayisi. Tahta temizlenince (ALL CLEAR) ve tur boyunca hic tas birakilmadiysa
    ///    kombo +1; tas birakan bir tur komboyu sifirlar. Her ComboClearsToStart kombo'da bir +1 hak.
    ///  - Kombo carpani: x1, x1.5, x2... (ComboStreakStep adimlarla, ComboMaxMultiplier'da durur).
    ///  - Coklu patlama ayrica carpar: 2 hat x2, 3 hat x3...
    ///  - Tahta her temizlendiginde tur bonusu puani (ALL CLEAR).
    /// ReleaseResolver'in V1 puanini geri alip V2 puanini yazar; bonus hak, oyun bitti kararindan once eklenir.
    /// </summary>
    public sealed class ComboTracker
    {
        private readonly GameConfig _config;

        /// <summary>Su anki seri: arka arkaya hat patlatan cizgi sayisi.</summary>
        public int Streak { get; private set; }

        /// <summary>Bu turda tas birakan bir cizgi cizildi mi (1) yoksa tur simdiye kadar temiz mi (0)? (Kayit alani eski adiyla.)</summary>
        public int BonusStep { get; private set; }

        /// <summary>Kombo sayisi (art arda temiz biten tur).</summary>
        public int ClearCount => Streak;

        /// <summary>Kombo var mi (en az 1 temiz tur).</summary>
        public bool IsActive => Streak >= 1;

        /// <summary>Puana yansiyan kombo carpani.</summary>
        public double ActiveMultiplier => StreakMultiplier(Streak);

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
            bool comboIncreased = false;

            // Tas birakan cizgi turu "kirli" yapar; kombo tur bittiginde karara baglanir.
            if (result.NewRocks.Count > 0)
                BonusStep = 1;

            // Bu cizginin puani, cizgi baslarken gecerli kombo carpaniyla hesaplanir.
            double multiplier = ActiveMultiplier * LinesMultiplier(lines);

            int roundBonus = 0;
            int perfectBonus = 0;
            bool perfect = false;
            if (result.RoundComplete)
            {
                // ALL CLEAR = tahta her temizlendiginde (turun tum bloklari patladi).
                perfect = true;
                roundBonus = _config.PerfectBonusScore;
                perfectBonus = _config.PerfectBonusBudget;

                if (BonusStep == 0)
                {
                    // Temiz bitti: kombo +1, her ComboClearsToStart kombo'da bir hak.
                    Streak++;
                    comboIncreased = true;
                    if (Streak % Math.Max(1, _config.ComboClearsToStart) == 0)
                        comboBonus = _config.ComboClearBonusBudget;
                }
                else
                {
                    Streak = 0;
                }
                BonusStep = 0;
            }

            if (lines > 0)
                gained = (int)Math.Floor(result.BlocksCleared * _config.PointsPerBlock * multiplier);

            int bonusBudget = comboBonus + perfectBonus;
            state.Score += gained + roundBonus;
            state.Budget += bonusBudget;

            result.Gained = gained + roundBonus;
            result.RoundBonusScore = roundBonus;
            result.ScoreMultiplier = multiplier;
            result.ComboStreak = Streak;
            result.ComboIncreased = comboIncreased;
            result.ComboBonusBudget = comboBonus;
            result.BonusBudget = bonusBudget;
            result.IsPerfect = perfect;
            // Bonus hak, cizginin sonunda hakki 0'dan kurtarabilir.
            result.GameOver = state.Budget <= 0;
        }

        /// <summary>Bir turda kazanilabilecek en yuksek bonus hak (altin kural icin).</summary>
        public static int MaxBonusPerRound(GameConfig config, int maxStrokesPerRound)
        {
            // Bir tur en fazla bir ALL CLEAR verir: ALL CLEAR hakki + (sirasi gelmisse) kombo hakki.
            return config.PerfectBonusBudget + config.ComboClearBonusBudget;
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
