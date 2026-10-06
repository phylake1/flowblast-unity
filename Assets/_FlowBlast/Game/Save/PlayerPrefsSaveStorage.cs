using FlowBlast.Core;
using UnityEngine;

namespace FlowBlast.Game
{
    /// <summary>Devam eden oyunu cihazda saklar (PlayerPrefs). Her cizgiden ve tur baslangicindan sonra guncellenir.</summary>
    public sealed class PlayerPrefsSaveStorage : ISaveStorage
    {
        private const string Key = "flowblast.save";

        public string Load() => PlayerPrefs.GetString(Key, null);

        public void Save(string data)
        {
            PlayerPrefs.SetString(Key, data);
            PlayerPrefs.Save();
        }

        public void Clear()
        {
            PlayerPrefs.DeleteKey(Key);
            PlayerPrefs.Save();
        }
    }
}
