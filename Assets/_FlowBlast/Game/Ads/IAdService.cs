using System;

namespace FlowBlast.Game
{
    /// <summary>
    /// Reklam servisi. Oyun kodu sadece bu arayuzu tanir; AdMob, onay formu (UMP) ve
    /// iOS izin sureci AdMobService'in icinde kalir. Ileride reklam agi degisirse sadece o sinif degisir.
    /// </summary>
    public interface IAdService
    {
        /// <summary>Onay alindi ve reklam SDK'si hazir.</summary>
        bool IsInitialized { get; }

        /// <summary>Gosterilmeye hazir bir odullu reklam var.</summary>
        bool IsRewardedReady { get; }

        /// <summary>Gosterilmeye hazir bir gecis reklami var.</summary>
        bool IsInterstitialReady { get; }

        /// <summary>Oyuncuya ayarlarda "Gizlilik secenekleri" sunulmasi gerekiyor (AB/Turkiye onay kurallari).</summary>
        bool PrivacyOptionsRequired { get; }

        /// <summary>Odullu reklam gosterir. Callback: oyuncu odulu hak etti mi (reklami sonuna kadar izledi mi).</summary>
        void ShowRewarded(Action<bool> onFinished);

        /// <summary>Gecis reklami gosterir; kapaninca (veya gosterilemezse) callback cagrilir.</summary>
        void ShowInterstitial(Action onClosed);

        /// <summary>Oyuncunun onay tercihlerini degistirebilecegi formu acar.</summary>
        void ShowPrivacyOptions(Action onClosed);
    }
}
