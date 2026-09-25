using System;
using UnityEngine;
#if UNITY_IOS && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace FlowBlast.Game
{
    /// <summary>Titresim turleri. Platformda en yakin karsiligina cevrilir.</summary>
    public enum HapticType
    {
        /// <summary>Cok hafif tik (cizgiye hucre eklenmesi).</summary>
        Selection,
        Light,
        Medium,
        Heavy,
        Success,
        Warning,
        Failure
    }

    /// <summary>
    /// Kisa ve net dokunsal geri bildirim.
    ///  - iOS: Apple'in UIFeedbackGenerator API'si (Plugins/iOS/FlowBlastHaptics.mm).
    ///  - Android 10+: sistemin hazir efektleri (tik, klik, agir klik, cift klik).
    ///  - Android 8-9: kisa, ayarli siddette titresim. Daha eski: kisa titresim.
    ///  - Editor: hicbir sey yapmaz (titresim sadece gercek cihazda hissedilir).
    /// Titresim kapaliysa (GameSettings.HapticsEnabled) calismaz.
    /// </summary>
    public static class Haptics
    {
        private const float SelectionInterval = 0.035f;
        private static float _lastSelection = -1f;
        private static bool _neverTrue;

        public static void Play(HapticType type)
        {
            if (!GameSettings.HapticsEnabled)
                return;

            // Hizli cizimde tiklar ust uste binmesin
            if (type == HapticType.Selection)
            {
                float now = Time.unscaledTime;
                if (now - _lastSelection < SelectionInterval)
                    return;
                _lastSelection = now;
            }

#if UNITY_IOS && !UNITY_EDITOR
            PlayIos(type);
#elif UNITY_ANDROID && !UNITY_EDITOR
            AndroidHaptics.Play(type);
#endif
        }

        /// <summary>
        /// Unity, Android'de titresim iznini (VIBRATE) sadece kodda Handheld.Vibrate referansi gorurse ekler.
        /// Bu metot o referansi saglar; icindeki cagri hic calismaz.
        /// </summary>
        public static void EnsureAndroidPermission()
        {
            if (_neverTrue)
                Handheld.Vibrate();
        }

#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern void _fbHapticSelection();
        [DllImport("__Internal")] private static extern void _fbHapticImpact(int style);
        [DllImport("__Internal")] private static extern void _fbHapticNotification(int type);

        private static void PlayIos(HapticType type)
        {
            switch (type)
            {
                case HapticType.Selection: _fbHapticSelection(); break;
                case HapticType.Light: _fbHapticImpact(0); break;
                case HapticType.Medium: _fbHapticImpact(1); break;
                case HapticType.Heavy: _fbHapticImpact(2); break;
                case HapticType.Success: _fbHapticNotification(0); break;
                case HapticType.Warning: _fbHapticNotification(1); break;
                case HapticType.Failure: _fbHapticNotification(2); break;
            }
        }
#endif

#if UNITY_ANDROID && !UNITY_EDITOR
        private static class AndroidHaptics
        {
            // android.os.VibrationEffect sabitleri
            private const int EffectClick = 0;
            private const int EffectDoubleClick = 1;
            private const int EffectTick = 2;
            private const int EffectHeavyClick = 5;

            private static bool _initialized;
            private static int _sdk;
            private static AndroidJavaObject _vibrator;
            private static AndroidJavaClass _effectClass;

            public static void Play(HapticType type)
            {
                if (!_initialized)
                    Init();
                if (_vibrator == null)
                    return;

                try
                {
                    if (_sdk >= 29)
                    {
                        int effect;
                        switch (type)
                        {
                            case HapticType.Selection:
                            case HapticType.Light: effect = EffectTick; break;
                            case HapticType.Medium: effect = EffectClick; break;
                            case HapticType.Heavy:
                            case HapticType.Warning: effect = EffectHeavyClick; break;
                            default: effect = EffectDoubleClick; break;
                        }
                        using (AndroidJavaObject fx = _effectClass.CallStatic<AndroidJavaObject>("createPredefined", effect))
                            _vibrator.Call("vibrate", fx);
                        return;
                    }

                    long ms;
                    int amplitude;
                    switch (type)
                    {
                        case HapticType.Selection: ms = 8; amplitude = 60; break;
                        case HapticType.Light: ms = 12; amplitude = 90; break;
                        case HapticType.Medium: ms = 20; amplitude = 160; break;
                        case HapticType.Heavy: ms = 30; amplitude = 255; break;
                        case HapticType.Success: ms = 25; amplitude = 180; break;
                        case HapticType.Warning: ms = 35; amplitude = 220; break;
                        default: ms = 50; amplitude = 255; break;
                    }

                    if (_sdk >= 26)
                    {
                        using (AndroidJavaObject fx = _effectClass.CallStatic<AndroidJavaObject>("createOneShot", ms, amplitude))
                            _vibrator.Call("vibrate", fx);
                    }
                    else
                    {
                        _vibrator.Call("vibrate", ms);
                    }
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[FlowBlast] Titresim calismadi: " + e.Message);
                }
            }

            private static void Init()
            {
                _initialized = true;
                try
                {
                    using (var version = new AndroidJavaClass("android.os.Build$VERSION"))
                        _sdk = version.GetStatic<int>("SDK_INT");

                    using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                    using (AndroidJavaObject activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                        _vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");

                    if (_sdk >= 26)
                        _effectClass = new AndroidJavaClass("android.os.VibrationEffect");

                    if (_vibrator != null && !_vibrator.Call<bool>("hasVibrator"))
                        _vibrator = null;
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[FlowBlast] Titresim baslatilamadi: " + e.Message);
                    _vibrator = null;
                }
            }
        }
#endif
    }
}
