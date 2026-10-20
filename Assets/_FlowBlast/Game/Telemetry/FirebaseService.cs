using System;
using System.Collections.Generic;
using Firebase;
using Firebase.Analytics;
using Firebase.Crashlytics;
using Firebase.Extensions;
using UnityEngine;

namespace FlowBlast.Game
{
    /// <summary>
    /// Firebase baglantisi: Analytics (olcum) ve Crashlytics (cokme raporu).
    /// Firebase acilista eszamansiz (async) hazirlanir; hazir olana kadar gelen istekler siraya alinir,
    /// hazir olunca sirayla gonderilir. Oyunun geri kalani sadece bu sinifin statik metotlarini kullanir.
    /// Editorde Analytics ve Crashlytics veri gondermez; gercek test telefonda yapilir.
    /// </summary>
    public sealed class FirebaseService : MonoBehaviour
    {
        private const int MaxPending = 200;

        private static readonly Queue<Action> Pending = new Queue<Action>();
        private static bool _initStarted;

        /// <summary>Firebase hazir ve kullanilabilir.</summary>
        public static bool IsReady { get; private set; }

        private void Awake()
        {
            if (_initStarted)
                return;
            _initStarted = true;

#if UNITY_EDITOR
            // Firebase editorde veri gondermez ve Apple Silicon editorunde yerel kutuphanesi yuklenemiyor.
            // Sadece cihazda baslatilir; editorde cagrilar sessizce yok sayilir.
            Debug.Log("[FlowBlast] Firebase editorde devre disi (sadece cihazda calisir).");
#else
            try
            {
                Initialize();
            }
            catch (Exception e)
            {
                Debug.LogWarning("[FlowBlast] Firebase baslatilamadi: " + e.Message);
            }
#endif
        }

        private static void Initialize()
        {
            FirebaseApp.CheckAndFixDependenciesAsync().ContinueWithOnMainThread(task =>
            {
                if (task.IsFaulted || task.IsCanceled || task.Result != DependencyStatus.Available)
                {
                    Debug.LogWarning("[FlowBlast] Firebase baslatilamadi: " + (task.IsFaulted ? task.Exception?.Message : task.Result.ToString()));
                    return;
                }

                FirebaseApp app = FirebaseApp.DefaultInstance;
                Crashlytics.ReportUncaughtExceptionsAsFatal = true;
                FirebaseAnalytics.SetAnalyticsCollectionEnabled(true);

                IsReady = true;
                while (Pending.Count > 0)
                    SafeInvoke(Pending.Dequeue());

                Debug.Log("[FlowBlast] Firebase hazir: " + app.Name);
            });
        }

        // ------------------------------------------------------------------
        // Analytics
        // ------------------------------------------------------------------

        public static void LogEvent(string name)
        {
            Run(() => FirebaseAnalytics.LogEvent(name));
        }

        public static void LogEvent(string name, params Parameter[] parameters)
        {
            Run(() => FirebaseAnalytics.LogEvent(name, parameters));
        }

        public static void SetUserProperty(string name, string value)
        {
            Run(() => FirebaseAnalytics.SetUserProperty(name, value));
        }

        /// <summary>
        /// Oyuncunun gizlilik secimini Analytics'e iletir (Google Consent Mode).
        /// Izin verilmeyen alanlarda Analytics tanimlayici kullanmaz, sadece kisitli/anonim veri gonderir.
        /// </summary>
        public static void SetConsent(bool analyticsStorage, bool adStorage, bool adUserData, bool adPersonalization)
        {
            var consent = new Dictionary<ConsentType, ConsentStatus>
            {
                { ConsentType.AnalyticsStorage, analyticsStorage ? ConsentStatus.Granted : ConsentStatus.Denied },
                { ConsentType.AdStorage, adStorage ? ConsentStatus.Granted : ConsentStatus.Denied },
                { ConsentType.AdUserData, adUserData ? ConsentStatus.Granted : ConsentStatus.Denied },
                { ConsentType.AdPersonalization, adPersonalization ? ConsentStatus.Granted : ConsentStatus.Denied }
            };
            Run(() => FirebaseAnalytics.SetConsent(consent));
        }


        // ------------------------------------------------------------------
        // Crashlytics
        // ------------------------------------------------------------------

        /// <summary>Cokme raporuna eklenecek anahtar-deger (ornegin seed, tur).</summary>
        public static void SetCrashKey(string key, string value)
        {
            Run(() => Crashlytics.SetCustomKey(key, value));
        }

        /// <summary>Cokme raporunda "cokmeden once neler oldu" listesine bir satir ekler.</summary>
        public static void Breadcrumb(string message)
        {
            Run(() => Crashlytics.Log(message));
        }

        /// <summary>Oyunu durdurmayan ama kaydedilmesi gereken hatalar.</summary>
        public static void LogNonFatal(Exception exception)
        {
            Run(() => Crashlytics.LogException(exception));
        }

        /// <summary>Kurulumu dogrulamak icin bilerek hata firlatir (sadece gelistirme surumlerinde).</summary>
        public static void TestCrash()
        {
            Breadcrumb("Test cokmesi tetiklendi");
            throw new InvalidOperationException("SlidePop Crashlytics test cokmesi");
        }

        // ------------------------------------------------------------------

        private static void Run(Action action)
        {
#if UNITY_EDITOR
            return;
#endif
            if (IsReady)
            {
                SafeInvoke(action);
                return;
            }

            if (Pending.Count < MaxPending)
                Pending.Enqueue(action);
        }

        private static void SafeInvoke(Action action)
        {
            try
            {
                action();
            }
            catch (Exception e)
            {
                Debug.LogWarning("[FlowBlast] Firebase cagrisi basarisiz: " + e.Message);
            }
        }
    }
}
