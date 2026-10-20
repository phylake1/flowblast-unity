namespace FlowBlast.Core
{
    /// <summary>
    /// Oyun sonu (gecis) reklaminin ne zaman gosterilecegine karar verir. Oyuncuyu bikturmamak icin:
    ///  - Ilk birkac oyun tamamen reklamsiz (yeni oyuncu once oyunu sevsin).
    ///  - Sonra her N oyunda en fazla bir reklam.
    ///  - Iki reklam arasinda en az belirli bir sure.
    ///  - Oyuncu odullu reklam izlediyse bir sure araya reklam girmez.
    /// Saat disaridan verilir (saniye), boylece kural Unity'den bagimsiz ve test edilebilir.
    /// </summary>
    public sealed class AdPolicy
    {
        /// <summary>Hic reklam gosterilmeyen ilk oyun sayisi.</summary>
        public int GracePeriodGames { get; set; } = 3;

        /// <summary>Iki gecis reklami arasinda en az kac oyun bitmeli.</summary>
        public int GamesBetweenInterstitials { get; set; } = 2;

        /// <summary>Iki gecis reklami arasinda en az kac saniye gecmeli.</summary>
        public double MinSecondsBetweenInterstitials { get; set; } = 120;

        /// <summary>Odullu reklamdan sonra gecis reklami icin beklenecek sure.</summary>
        public double MinSecondsAfterRewarded { get; set; } = 60;

        /// <summary>Bu cihazda bugune kadar biten oyun sayisi (kalici olarak saklanir).</summary>
        public int TotalGamesPlayed { get; private set; }

        private int _gamesSinceInterstitial;
        private double _lastInterstitial = double.NegativeInfinity;
        private double _lastRewarded = double.NegativeInfinity;

        public AdPolicy(int totalGamesPlayed = 0)
        {
            TotalGamesPlayed = totalGamesPlayed;
        }

        /// <summary>Bir oyun bitti.</summary>
        public void RecordGameOver()
        {
            TotalGamesPlayed++;
            _gamesSinceInterstitial++;
        }

        /// <summary>Simdi gecis reklami gosterilebilir mi?</summary>
        public bool ShouldShowInterstitial(double now)
        {
            return TotalGamesPlayed > GracePeriodGames
                   && _gamesSinceInterstitial >= GamesBetweenInterstitials
                   && now - _lastInterstitial >= MinSecondsBetweenInterstitials
                   && now - _lastRewarded >= MinSecondsAfterRewarded;
        }

        public void RecordInterstitialShown(double now)
        {
            _lastInterstitial = now;
            _gamesSinceInterstitial = 0;
        }

        public void RecordRewardedShown(double now)
        {
            _lastRewarded = now;
        }
    }
}
