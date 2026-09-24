namespace FlowBlast.Core
{
    /// <summary>
    /// Skorlarin nereye kaydedilecegi. Core nasil kaydedildigini bilmez:
    /// oyunda PlayerPrefs/dosya, testlerde bellek kullanilir.
    /// </summary>
    public interface IScoreStorage
    {
        int LoadBest();
        void SaveBest(int score);
        int LoadLast();
        void SaveLast(int score);
    }

    /// <summary>Sadece bellekte tutan kayit; testler ve editor denemeleri icin.</summary>
    public sealed class InMemoryScoreStorage : IScoreStorage
    {
        public int Best { get; set; }
        public int Last { get; set; }

        public int LoadBest() => Best;
        public void SaveBest(int score) => Best = score;
        public int LoadLast() => Last;
        public void SaveLast(int score) => Last = score;
    }
}
