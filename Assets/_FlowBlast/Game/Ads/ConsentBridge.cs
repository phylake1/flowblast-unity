using System;
using UnityEngine;

namespace FlowBlast.Game
{
    /// <summary>
    /// Google'in onay formunda (UMP) verilen karari Firebase Analytics'e tasir.
    ///
    /// UMP secimi IAB TCF standardinda cihaza yazar:
    ///  - IABTCF_gdprApplies      : 1 ise oyuncu GDPR kapsaminda (AB/EEA, Birlesik Krallik, Isvicre)
    ///  - IABTCF_PurposeConsents  : "1011..." seklinde; n. karakter n. amaca izin verildi mi
    ///
    /// Google'in onerdigi eslestirme:
    ///  - ad_storage / analytics_storage : Amac 1 (cihazda bilgi saklama/okuma)
    ///  - ad_user_data                   : Amac 1 ve 7 (reklam performansini olcme)
    ///  - ad_personalization             : Amac 3 ve 4 (kisisellestirilmis reklam profili)
    /// GDPR kapsami disindaki oyuncularda hepsi izinli sayilir.
    /// </summary>
    public static class ConsentBridge
    {
        private const string GdprAppliesKey = "IABTCF_gdprApplies";
        private const string PurposeConsentsKey = "IABTCF_PurposeConsents";

        public static void ApplyToFirebase()
        {
#if UNITY_EDITOR
            return;
#else
            ReadTcf(out int gdprApplies, out string purposes);

            if (gdprApplies != 1)
            {
                FirebaseService.SetConsent(true, true, true, true);
                return;
            }

            bool storage = HasPurpose(purposes, 1);
            bool measurement = HasPurpose(purposes, 7);
            bool personalization = HasPurpose(purposes, 3) && HasPurpose(purposes, 4);

            FirebaseService.SetConsent(
                analyticsStorage: storage,
                adStorage: storage,
                adUserData: storage && measurement,
                adPersonalization: personalization);

            Debug.Log("[FlowBlast] GDPR onayi Firebase'e iletildi: depolama=" + storage
                      + ", olcum=" + measurement + ", kisisellestirme=" + personalization);
#endif
        }

        private static bool HasPurpose(string purposes, int purpose)
        {
            return !string.IsNullOrEmpty(purposes) && purposes.Length >= purpose && purposes[purpose - 1] == '1';
        }

        private static void ReadTcf(out int gdprApplies, out string purposes)
        {
            gdprApplies = -1;
            purposes = string.Empty;

            try
            {
#if UNITY_ANDROID
                // UMP, Android'de uygulamanin varsayilan SharedPreferences dosyasina yazar
                // (Unity'nin PlayerPrefs dosyasindan farkli bir dosya).
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var manager = new AndroidJavaClass("android.preference.PreferenceManager"))
                using (var prefs = manager.CallStatic<AndroidJavaObject>("getDefaultSharedPreferences", activity))
                {
                    gdprApplies = prefs.Call<int>("getInt", GdprAppliesKey, -1);
                    purposes = prefs.Call<string>("getString", PurposeConsentsKey, string.Empty) ?? string.Empty;
                }
#else
                // iOS'ta UMP NSUserDefaults'a yazar; Unity'nin PlayerPrefs'i de ayni yeri okur.
                gdprApplies = PlayerPrefs.GetInt(GdprAppliesKey, -1);
                purposes = PlayerPrefs.GetString(PurposeConsentsKey, string.Empty);
#endif
            }
            catch (Exception e)
            {
                Debug.LogWarning("[FlowBlast] Onay bilgisi okunamadi: " + e.Message);
            }
        }
    }
}
