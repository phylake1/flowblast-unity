using System;

namespace FlowBlast.Core
{
    /// <summary>
    /// Oyunun o anki durumu: tahta, hak, puan, tur.
    /// Degerler disaridan okunur ama sadece Core icindeki kurallar degistirebilir (internal set).
    /// </summary>
    public sealed class GameState
    {
        public GameConfig Config { get; }
        public Board Board { get; }

        /// <summary>Kalan hak: cizginin en fazla kac hucre olabilecegi.</summary>
        public int Budget { get; internal set; }

        public int Score { get; internal set; }

        /// <summary>Kacinci turdayiz (ilk tur baslayinca 1).</summary>
        public int Round { get; internal set; }

        /// <summary>Bu turda cekilen cizgi sayisi.</summary>
        public int Strokes { get; internal set; }

        public bool IsOver { get; internal set; }

        public GameState(GameConfig config = null)
        {
            Config = config ?? new GameConfig();
            Board = new Board(Config.BoardSize, Config.BoardSize);
            Budget = Config.StartBudget;
        }

        /// <summary>
        /// Var olan bir tahta ve hak ile gecici durum olusturur.
        /// Tur ureteci ve simulator, planlari denemek icin kullanir.
        /// </summary>
        internal GameState(GameConfig config, Board board, int budget)
        {
            Config = config ?? throw new ArgumentNullException(nameof(config));
            Board = board ?? throw new ArgumentNullException(nameof(board));
            Budget = budget;
        }
    }
}
