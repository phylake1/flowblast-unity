using FlowBlast.Core;
using UnityEngine;

namespace FlowBlast.Game
{
    /// <summary>
    /// Skorlari cihazda saklar (PlayerPrefs). Anahtarlar prototipteki STORAGE_KEYS ile ayni.
    /// </summary>
    public sealed class PlayerPrefsScoreStorage : IScoreStorage
    {
        private const string BestKey = "flowblast.best";
        private const string LastKey = "flowblast.last";

        public int LoadBest() => PlayerPrefs.GetInt(BestKey, 0);

        public void SaveBest(int score)
        {
            PlayerPrefs.SetInt(BestKey, score);
            PlayerPrefs.Save();
        }

        public int LoadLast() => PlayerPrefs.GetInt(LastKey, 0);

        public void SaveLast(int score)
        {
            PlayerPrefs.SetInt(LastKey, score);
            PlayerPrefs.Save();
        }
    }
}
