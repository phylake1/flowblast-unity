using System;
using UnityEngine;

namespace FlowBlast.Game
{
    /// <summary>
    /// Oyuncu tercihleri (ses, titresim). Cihazda PlayerPrefs ile saklanir; varsayilan ikisi de acik.
    /// Degerler bir kez okunup bellekte tutulur, her karede diske gidilmez.
    /// </summary>
    public static class GameSettings
    {
        private const string SoundKey = "flowblast.sound";
        private const string HapticsKey = "flowblast.haptics";

        private static bool _loaded;
        private static bool _sound;
        private static bool _haptics;

        /// <summary>Bir ayar degisti.</summary>
        public static event Action Changed;

        public static bool SoundEnabled
        {
            get
            {
                EnsureLoaded();
                return _sound;
            }
            set
            {
                EnsureLoaded();
                if (_sound == value)
                    return;
                _sound = value;
                PlayerPrefs.SetInt(SoundKey, value ? 1 : 0);
                PlayerPrefs.Save();
                Changed?.Invoke();
            }
        }

        public static bool HapticsEnabled
        {
            get
            {
                EnsureLoaded();
                return _haptics;
            }
            set
            {
                EnsureLoaded();
                if (_haptics == value)
                    return;
                _haptics = value;
                PlayerPrefs.SetInt(HapticsKey, value ? 1 : 0);
                PlayerPrefs.Save();
                Changed?.Invoke();
            }
        }

        private static void EnsureLoaded()
        {
            if (_loaded)
                return;

            _sound = PlayerPrefs.GetInt(SoundKey, 1) == 1;
            _haptics = PlayerPrefs.GetInt(HapticsKey, 1) == 1;
            _loaded = true;
        }
    }
}
