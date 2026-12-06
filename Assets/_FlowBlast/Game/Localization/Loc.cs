using System;
using System.Collections.Generic;
using UnityEngine;

namespace FlowBlast.Game
{
    public enum Language
    {
        Turkish = 0,
        English = 1
    }

    /// <summary>
    /// Oyundaki tum metinler (Turkce / Ingilizce). Ilk acilista telefonun dili Turkce ise Turkce,
    /// degilse Ingilizce secilir; oyuncu ayarlardan degistirebilir ve tercih kaydedilir.
    /// Yeni metin eklemek icin Table'a bir satir eklemek yeterli.
    /// </summary>
    public static class Loc
    {
        private const string Key = "flowblast.language";

        private static bool _loaded;
        private static Language _current;

        /// <summary>Dil degisti; ekrandaki metinler yenilenmeli.</summary>
        public static event Action Changed;

        public static Language Current
        {
            get
            {
                if (!_loaded)
                {
                    _current = PlayerPrefs.HasKey(Key)
                        ? (Language)PlayerPrefs.GetInt(Key)
                        : Application.systemLanguage == SystemLanguage.Turkish ? Language.Turkish : Language.English;
                    _loaded = true;
                }
                return _current;
            }
            set
            {
                if (Current == value)
                    return;
                _current = value;
                PlayerPrefs.SetInt(Key, (int)value);
                PlayerPrefs.Save();
                Changed?.Invoke();
            }
        }

        public static string Get(string key)
        {
            if (Table.TryGetValue(key, out string[] values))
            {
                string value = values[(int)Current];
                return string.IsNullOrEmpty(value) ? values[(int)Language.English] : value;
            }
            Debug.LogWarning("[FlowBlast] Ceviri bulunamadi: " + key);
            return key;
        }

        /// <summary>Bir kategoriden (ornegin "celebrate.perfect") rastgele bir metin: "celebrate.perfect.0", ".1"...</summary>
        public static string GetRandom(string prefix)
        {
            int count = 0;
            while (Table.ContainsKey(prefix + "." + count))
                count++;
            return count == 0 ? Get(prefix) : Get(prefix + "." + UnityEngine.Random.Range(0, count));
        }

        //                                   Turkce                                                   Ingilizce
        private static readonly Dictionary<string, string[]> Table = new Dictionary<string, string[]>
        {
            // Ana menu
            ["menu.play"] = new[] { "BAŞLA", "PLAY" },
            ["menu.settings"] = new[] { "AYARLAR", "SETTINGS" },

            // Ayarlar
            ["settings.title"] = new[] { "Ayarlar", "Settings" },
            ["settings.sound"] = new[] { "Ses", "Sound" },
            ["settings.haptics"] = new[] { "Titreşim", "Vibration" },
            ["settings.language"] = new[] { "Dil", "Language" },
            ["settings.languageValue"] = new[] { "Türkçe", "English" },
            ["settings.newGame"] = new[] { "Yeni oyun", "New game" },
            ["settings.howToPlay"] = new[] { "Nasıl oynanır", "How to play" },
            ["settings.mainMenu"] = new[] { "Ana menü", "Main menu" },
            ["settings.close"] = new[] { "Kapat", "Close" },
            ["settings.privacyPolicy"] = new[] { "Gizlilik politikası", "Privacy policy" },
            ["settings.privacy"] = new[] { "Gizlilik seçenekleri", "Privacy options" },
            ["settings.testCrash"] = new[] { "Test: Çökme", "Test: Crash" },

            // Oyun
            ["game.over"] = new[] { "Oyun bitti", "Game over" },
            ["game.newRecord"] = new[] { "Yeni rekor!", "New record!" },
            ["game.tapToRestart"] = new[] { "Tekrar oynamak için dokun", "Tap to play again" },
            ["game.combo"] = new[] { "KOMBO", "COMBO" },
            ["game.bonus"] = new[] { "bonus", "bonus" },
            ["game.comboBroken"] = new[] { "KOMBO BİTTİ", "COMBO LOST" },

            // Bonus hak (V2): {0} = kombo serisi / hak, {1} = hak
            ["bonus.combo"] = new[] { "KOMBO {0}: +{1} HAK", "COMBO {0}: +{1} MOVE" },
            ["bonus.perfect"] = new[] { "TERTEMİZ: +{0} HAK", "ALL CLEAR: +{0} MOVE" },
            ["game.points"] = new[] { "PUAN", "POINTS" },
            ["celebrate.lines2"] = new[] { "Harika!", "Great!" },
            ["celebrate.lines3"] = new[] { "Muhteşem!", "Amazing!" },
            ["celebrate.lines4"] = new[] { "Efsane!", "Legendary!" },
            ["bonus.allClear"] = new[] { "TERTEMİZ!", "ALL CLEAR!" },
            ["bonus.moves"] = new[] { "+{0} HAK!", "+{0} MOVES!" },
            ["over.outOfMoves"] = new[] { "Hakların bitti!", "Out of moves!" },
            ["over.watchContinue"] = new[] { "İzle ve devam et", "Watch & continue" },
            ["over.bonusMoves"] = new[] { "+{0} hak", "+{0} moves" },
            ["over.noThanks"] = new[] { "Hayır, teşekkürler", "No, thanks" },
            ["over.score"] = new[] { "SKOR", "SCORE" },
            ["over.toRecord"] = new[] { "Rekora {0} puan kaldı", "{0} points to your best" },
            ["over.playAgain"] = new[] { "Tekrar Oyna", "Play Again" },
            ["over.home"] = new[] { "Ana Menü", "Home" },

            // Tur sonu kutlamalari
            ["celebrate.perfect.0"] = new[] { "MÜKEMMEL!", "PERFECT!" },
            ["celebrate.perfect.1"] = new[] { "KUSURSUZ!", "FLAWLESS!" },
            ["celebrate.excellent.0"] = new[] { "HARİKA!", "EXCELLENT!" },
            ["celebrate.excellent.1"] = new[] { "MUHTEŞEM!", "AMAZING!" },
            ["celebrate.great.0"] = new[] { "SÜPER!", "GREAT!" },
            ["celebrate.great.1"] = new[] { "ÇOK İYİ!", "NICE!" },
            ["celebrate.great.2"] = new[] { "BRAVO!", "BRAVO!" },

            // V2: tahta taslar dahil tamamen bos / bloklar bitti ama taslar duruyor
            ["celebrate.allclear.0"] = new[] { "TERTEMİZ!", "ALL CLEAR!" },
            ["celebrate.allclear.1"] = new[] { "KUSURSUZ!", "FLAWLESS!" },
            ["celebrate.cleared.0"] = new[] { "TEMİZLENDİ!", "CLEARED!" },
            ["celebrate.cleared.1"] = new[] { "BRAVO!", "BRAVO!" },
            ["celebrate.cleared.2"] = new[] { "SÜPER!", "GREAT!" },

            // +1 hak kazanilinca buyuk kutlama (Great/Harika'dan farkli)
            ["celebrate.bonus.0"] = new[] { "İNANILMAZ!", "INCREDIBLE!" },
            ["celebrate.bonus.1"] = new[] { "DURDURULAMAZ!", "UNSTOPPABLE!" },
            ["celebrate.bonus.2"] = new[] { "MUAZZAM!", "SPECTACULAR!" },
            ["celebrate.bonus.3"] = new[] { "ALEV ALEV!", "ON FIRE!" },

            // Tutorial
            ["tutorial.step0"] = new[] { "Parlayan kutuların üzerinden çiz ve satırı doldur", "Draw over the glowing boxes to fill the row" },
            ["tutorial.step1"] = new[] { "Patlayan her blok sana hak kazandırır", "Every block you pop gives you moves back" },
            ["tutorial.step2"] = new[] { "Hakkın bitmeden tahtayı temizle!", "Clear the board before you run out of moves!" },
            ["tutorial.ready"] = new[] { "Hazırsın!", "You're ready!" },

            // Hak anlatimi (ara sahne)
            ["lesson.intro"] = new[] { "Bu sayı senin hakkın.\nEn fazla bu kadar kutu çizebilirsin.", "This number is your moves.\nYou can draw at most this many boxes." },
            ["lesson.cost"] = new[] { "Çizdiğin her kutu\nhakkından 1 düşer.", "Every box you draw\ncosts 1 move." },
            ["lesson.gain"] = new[] { "Patlayan her blok\nsana 1 hak geri verir.", "Every block you pop\ngives 1 move back." },
            ["lesson.goal"] = new[] { "Hakkın bitmeden\ntahtayı temizlemeye çalış!", "Try to clear the board\nbefore your moves run out!" },
            ["lesson.tap"] = new[] { "Devam etmek için dokun", "Tap to continue" },
        };
    }
}
