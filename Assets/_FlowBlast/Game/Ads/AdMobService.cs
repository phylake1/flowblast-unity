using System;
using System.Collections;
using System.Collections.Generic;
using GoogleMobileAds.Api;
using GoogleMobileAds.Ump.Api;
using UnityEngine;

namespace FlowBlast.Game
{
    /// <summary>
    /// AdMob reklam servisi.
    ///
    /// Acilis sirasi (Google'in onerdigi akis):
    ///  1. Onay bilgisi guncellenir (UMP). Oyuncu AB/Turkiye gibi onay gereken bir bolgedeyse
    ///     ve henuz secim yapmadiysa onay formu gosterilir. AdMob panelinde "IDFA aciklama mesaji"
    ///     tanimliysa iOS takip izni (ATT) penceresi de bu adimda, aciklamasiyla birlikte cikar.
    ///  2. Reklam istenebilir hale gelince (CanRequestAds) reklam SDK'si baslatilir.
    ///  3. Odullu ve gecis reklamlari onceden yuklenir; gosterilince yenisi yuklenir.
    ///     Yukleme basarisiz olursa artan aralarla (2, 4, 8 ... en fazla 64 sn) tekrar denenir.
    ///
    /// Reklam kimlikleri su an Google'in resmi TEST kimlikleri. Gercek kimlikler AdMob hesabindan
    /// alininca Inspector'daki alanlara yazilacak.
    /// </summary>
    public sealed class AdMobService : MonoBehaviour, IAdService
    {
        // Google'in resmi test reklam kimlikleri: gelistirirken bunlar kullanilir.
        // Kendi gercek reklamlarini izlemek/tiklamak AdMob politikalarina aykiri ve hesabi riske atar.
        private const string TestAndroidRewarded = "ca-app-pub-3940256099942544/5224354917";
        private const string TestIosRewarded = "ca-app-pub-3940256099942544/1712485313";
        private const string TestAndroidInterstitial = "ca-app-pub-3940256099942544/1033173712";
        private const string TestIosInterstitial = "ca-app-pub-3940256099942544/4411468910";

        [Header("Gercek reklam kimlikleri (sadece magaza build'lerinde kullanilir)")]
        [SerializeField] private string androidRewardedId = "ca-app-pub-1352463034607110/7354613853";
        [SerializeField] private string iosRewardedId = "ca-app-pub-1352463034607110/4233626498";
        [SerializeField] private string androidInterstitialId = "ca-app-pub-1352463034607110/9054533321";
        [SerializeField] private string iosInterstitialId = "ca-app-pub-1352463034607110/9886153289";

        [Tooltip("Acikken normal build'de de test reklami gosterilir. Editor ve Development Build zaten her zaman test reklami kullanir.")]
        [SerializeField] private bool forceTestAds;

        [Header("Onay formu testi (sadece Development Build)")]
        [Tooltip("Acikken Development Build'de cihaz Avrupa'daymis gibi davranir ve GDPR onay formu cikar.")]
        [SerializeField] private bool debugAsEea = true;

        [Tooltip("Her acilista onceki onay secimini siler; formu tekrar tekrar gormek icin.")]
        [SerializeField] private bool resetConsentOnLaunch;

        [Tooltip("Gercek cihazlarda Avrupa testi icin cihazin kimligi gerekir. Uygulama ilk acildiginda Xcode/Logcat konsolunda 'testDeviceIdentifiers' / 'addTestDeviceHashedId' satirinda yazan kimligi buraya ekle.")]
        [SerializeField] private List<string> consentTestDeviceIds = new List<string>();

        /// <summary>Reklam SDK'si hazir oldu.</summary>
        public event Action Initialized;

        public bool IsInitialized { get; private set; }
        public bool IsRewardedReady => _rewarded != null && _rewarded.CanShowAd();
        public bool IsInterstitialReady => _interstitial != null && _interstitial.CanShowAd();

        public bool PrivacyOptionsRequired =>
            ConsentInformation.PrivacyOptionsRequirementStatus == PrivacyOptionsRequirementStatus.Required;

        // Google'in bazi geri cagrilari ana is parcacigi disinda gelebilir; Unity'ye dokunmadan once buraya alinir
        private readonly System.Collections.Concurrent.ConcurrentQueue<Action> _mainThread = new System.Collections.Concurrent.ConcurrentQueue<Action>();
        private bool _initStarted;
        private bool _quitting;
        private RewardedAd _rewarded;
        private InterstitialAd _interstitial;
        private float _rewardedRetry = 2f;
        private float _interstitialRetry = 2f;

        private Action<bool> _rewardedCallback;
        private bool _rewardEarned;
        private Action _interstitialCallback;

        /// <summary>Editor ve Development Build'lerde (ya da forceTestAds acikken) test reklamlari.</summary>
        private bool UseTestAds => forceTestAds || Debug.isDebugBuild;

        private string RewardedId =>
#if UNITY_IOS
            UseTestAds ? TestIosRewarded : iosRewardedId;
#else
            UseTestAds ? TestAndroidRewarded : androidRewardedId;
#endif

        private string InterstitialId =>
#if UNITY_IOS
            UseTestAds ? TestIosInterstitial : iosInterstitialId;
#else
            UseTestAds ? TestAndroidInterstitial : androidInterstitialId;
#endif

        private void Start()
        {
            GatherConsent();
        }

        private void Update()
        {
            while (_mainThread.TryDequeue(out Action action))
                action();
        }

        private void OnMain(Action action)
        {
            _mainThread.Enqueue(action);
        }

        // ------------------------------------------------------------------
        // Onay (UMP) ve baslatma
        // ------------------------------------------------------------------

        private void GatherConsent()
        {
            // Onceki oturumdaki secim (varsa) beklemeden Firebase'e iletilir
            ConsentBridge.ApplyToFirebase();

            var request = new ConsentRequestParameters();

            if (Debug.isDebugBuild)
            {
                if (resetConsentOnLaunch)
                {
                    ConsentInformation.Reset();
                    Debug.Log("[FlowBlast] Onay secimi sifirlandi (test).");
                }

                if (debugAsEea)
                {
                    request.ConsentDebugSettings = new ConsentDebugSettings
                    {
                        DebugGeography = DebugGeography.EEA,
                        TestDeviceHashedIds = new List<string>(consentTestDeviceIds)
                    };
                    Debug.Log("[FlowBlast] Onay testi: cihaz Avrupa'da kabul ediliyor (" + consentTestDeviceIds.Count + " test cihazi).");
                }
            }

            ConsentInformation.Update(request, updateError => OnMain(() =>
            {
                if (updateError != null)
                    Debug.LogWarning("[FlowBlast] Onay bilgisi guncellenemedi: " + updateError.Message);

                ConsentForm.LoadAndShowConsentFormIfRequired(formError => OnMain(() =>
                {
                    if (formError != null)
                        Debug.LogWarning("[FlowBlast] Onay formu gosterilemedi: " + formError.Message);

                    // Oyuncunun (yeni) secimi Firebase'e iletilir
                    ConsentBridge.ApplyToFirebase();

                    if (ConsentInformation.CanRequestAds())
                        InitializeAds();
                }));
            }));

            // Onceki oturumda onay verildiyse beklemeden basla
            if (ConsentInformation.CanRequestAds())
                InitializeAds();
        }

        private void InitializeAds()
        {
            if (_initStarted)
                return;
            _initStarted = true;

            // Reklam olaylarinin Unity ana is parcaciginda gelmesi icin (arayuzu guvenle guncelleyebilelim)
            MobileAds.RaiseAdEventsOnUnityMainThread = true;
            MobileAds.Initialize(status => OnMain(() =>
            {
                IsInitialized = true;
                Debug.Log("[FlowBlast] AdMob hazir (" + (UseTestAds ? "TEST reklamlari" : "gercek reklamlar") + ").");
                LoadRewarded();
                LoadInterstitial();
                Initialized?.Invoke();
            }));
        }

        // ------------------------------------------------------------------
        // Odullu reklam
        // ------------------------------------------------------------------

        private void LoadRewarded()
        {
            if (_rewarded != null)
            {
                _rewarded.Destroy();
                _rewarded = null;
            }

            RewardedAd.Load(RewardedId, new AdRequest(), (ad, error) => OnMain(() =>
            {
                if (error != null || ad == null)
                {
                    Debug.LogWarning("[FlowBlast] Odullu reklam yuklenemedi: " + error?.GetMessage());
                    StartCoroutine(RetryLater(_rewardedRetry, LoadRewarded));
                    _rewardedRetry = Mathf.Min(_rewardedRetry * 2f, 64f);
                    return;
                }

                _rewardedRetry = 2f;
                _rewarded = ad;
                ad.OnAdFullScreenContentClosed += () => OnMain(() => FinishRewarded(_rewardEarned));
                ad.OnAdFullScreenContentFailed += failure =>
                {
                    Debug.LogWarning("[FlowBlast] Odullu reklam gosterilemedi: " + failure.GetMessage());
                    FinishRewarded(false);
                };
            }));
        }

        public void ShowRewarded(Action<bool> onFinished)
        {
            if (!IsRewardedReady)
            {
                onFinished?.Invoke(false);
                return;
            }

            _rewardEarned = false;
            _rewardedCallback = onFinished;
            AudioListener.pause = true;
            _rewarded.Show(reward => OnMain(() => _rewardEarned = true));
        }

        private void FinishRewarded(bool earned)
        {
            AudioListener.pause = false;
            Action<bool> callback = _rewardedCallback;
            _rewardedCallback = null;
            callback?.Invoke(earned);
            LoadRewarded();
        }

        // ------------------------------------------------------------------
        // Gecis reklami
        // ------------------------------------------------------------------

        private void LoadInterstitial()
        {
            if (_interstitial != null)
            {
                _interstitial.Destroy();
                _interstitial = null;
            }

            InterstitialAd.Load(InterstitialId, new AdRequest(), (ad, error) => OnMain(() =>
            {
                if (error != null || ad == null)
                {
                    Debug.LogWarning("[FlowBlast] Gecis reklami yuklenemedi: " + error?.GetMessage());
                    StartCoroutine(RetryLater(_interstitialRetry, LoadInterstitial));
                    _interstitialRetry = Mathf.Min(_interstitialRetry * 2f, 64f);
                    return;
                }

                _interstitialRetry = 2f;
                _interstitial = ad;
                ad.OnAdFullScreenContentClosed += () => OnMain(FinishInterstitial);
                ad.OnAdFullScreenContentFailed += failure =>
                {
                    Debug.LogWarning("[FlowBlast] Gecis reklami gosterilemedi: " + failure.GetMessage());
                    FinishInterstitial();
                };
            }));
        }

        public void ShowInterstitial(Action onClosed)
        {
            if (!IsInterstitialReady)
            {
                onClosed?.Invoke();
                return;
            }

            _interstitialCallback = onClosed;
            AudioListener.pause = true;
            _interstitial.Show();
        }

        private void FinishInterstitial()
        {
            AudioListener.pause = false;
            Action callback = _interstitialCallback;
            _interstitialCallback = null;
            callback?.Invoke();
            LoadInterstitial();
        }

        // ------------------------------------------------------------------
        // Gizlilik secenekleri
        // ------------------------------------------------------------------

        public void ShowPrivacyOptions(Action onClosed)
        {
            ConsentForm.ShowPrivacyOptionsForm(error => OnMain(() =>
            {
                if (error != null)
                    Debug.LogWarning("[FlowBlast] Gizlilik secenekleri acilamadi: " + error.Message);

                // Oyuncu secimini degistirmis olabilir
                ConsentBridge.ApplyToFirebase();

                // Oyuncu onay verdiyse ve SDK henuz baslamadiysa simdi baslat
                if (ConsentInformation.CanRequestAds())
                    InitializeAds();

                onClosed?.Invoke();
            }));
        }

        // ------------------------------------------------------------------

        private static IEnumerator RetryLater(float delay, Action action)
        {
            yield return new WaitForSecondsRealtime(delay);
            action();
        }

        private void OnApplicationQuit()
        {
            _quitting = true;
        }

        private void OnDestroy()
        {
#if UNITY_EDITOR
            // Editorde Play'den cikarken reklamlar kapatilirsa SDK'nin sahte reklam nesnesi (AdBehaviour)
            // sahne kapanirken yeniden olusur ve Unity "Some objects were not cleaned up" uyarisi verir.
            // Uygulama zaten kapaniyor; reklamlari kapatmaya gerek yok.
            if (_quitting)
                return;
#endif
            _rewarded?.Destroy();
            _interstitial?.Destroy();
        }
    }
}
