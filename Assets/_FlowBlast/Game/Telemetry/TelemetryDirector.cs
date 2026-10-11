using FlowBlast.Core;
using Firebase.Analytics;
using UnityEngine;

namespace FlowBlast.Game
{
    /// <summary>
    /// Oyundaki anlari olcume (Analytics) ve cokme raporu bilgisine (Crashlytics) cevirir.
    /// Oyun kurallari bundan habersizdir; bu bilesen sadece GameSession olaylarini dinler.
    ///
    ///  Olay                 Ne zaman                              Ne ogretir
    ///  game_start           yeni oyun / devam                     kac oyun basliyor, kaci devam
    ///  tutorial_begin       tutorial basladi                      ilk acilis sayisi
    ///  tutorial_complete    tutorial bitti                        tutorial'i bitirme orani
    ///  level_start          tur basladi                           hangi tura kac kisi ulasiyor
    ///  level_end            tur bitti (basarili / elendi)         en cok hangi turda eleniliyor
    ///  game_over            oyun bitti                            ortalama tur ve skor
    ///  post_score           oyun bitti                            skor dagilimi (GA4 onerilen olay)
    ///  settings_change      ses/titresim degisti                  oyuncular sesi kapatiyor mu
    ///
    /// Crashlytics'e her turda seed, tur ve hak yazilir: cokme raporundaki seed ile ayni oyun tekrar oynatilabilir.
    /// </summary>
    public sealed class TelemetryDirector : MonoBehaviour
    {
        private GameSession _session;

        public void Bind(GameSession session)
        {
            Unbind();
            _session = session;
            if (_session == null)
                return;

            _session.RoundStarted += OnRoundStarted;
            _session.Released += OnReleased;
            _session.GameEnded += OnGameEnded;
            _session.TutorialCompleted += OnTutorialCompleted;
            GameSettings.Changed += OnSettingsChanged;
            Loc.Changed += OnLanguageChanged;

            FirebaseService.SetUserProperty("language", LanguageCode());
        }

        private void OnDestroy()
        {
            Unbind();
        }

        private void Unbind()
        {
            GameSettings.Changed -= OnSettingsChanged;
            Loc.Changed -= OnLanguageChanged;
            if (_session == null)
                return;

            _session.RoundStarted -= OnRoundStarted;
            _session.Released -= OnReleased;
            _session.GameEnded -= OnGameEnded;
            _session.TutorialCompleted -= OnTutorialCompleted;
            _session = null;
        }

        /// <summary>Bootstrap cagirir: oyun basladi (tutorial mi, kayittan devam mi).</summary>
        public void GameStarted(bool tutorial, bool resumed)
        {
            if (tutorial)
                FirebaseService.LogEvent(FirebaseAnalytics.EventTutorialBegin);

            FirebaseService.LogEvent("game_start",
                new Parameter("tutorial", tutorial ? 1L : 0L),
                new Parameter("resumed", resumed ? 1L : 0L));

            FirebaseService.SetCrashKey("seed", _session.CurrentSeed.ToString());
            FirebaseService.Breadcrumb((resumed ? "Kayittan devam" : tutorial ? "Tutorial basladi" : "Yeni oyun") + ", seed " + _session.CurrentSeed);
        }

        private void OnRoundStarted()
        {
            GameState st = _session.State;
            string kind = _session.Kind.ToString().ToLowerInvariant();

            FirebaseService.LogEvent(FirebaseAnalytics.EventLevelStart,
                new Parameter(FirebaseAnalytics.ParameterLevelName, "round_" + st.Round),
                new Parameter("round", st.Round),
                new Parameter("kind", kind),
                new Parameter("budget", st.Budget));

            FirebaseService.SetCrashKey("seed", _session.CurrentSeed.ToString());
            FirebaseService.SetCrashKey("round", st.Round.ToString());
            FirebaseService.SetCrashKey("budget", st.Budget.ToString());
            FirebaseService.Breadcrumb("Tur " + st.Round + " basladi (" + kind + "), hak " + st.Budget);
        }

        private void OnReleased(ReleaseResult result)
        {
            GameState st = _session.State;
            FirebaseService.SetCrashKey("budget", st.Budget.ToString());

            if (result.RoundComplete && !result.GameOver)
            {
                FirebaseService.LogEvent(FirebaseAnalytics.EventLevelEnd,
                    new Parameter(FirebaseAnalytics.ParameterLevelName, "round_" + st.Round),
                    new Parameter(FirebaseAnalytics.ParameterSuccess, 1L),
                    new Parameter("round", st.Round),
                    new Parameter("strokes", st.Strokes),
                    new Parameter("budget_left", st.Budget));
            }
        }

        private void OnGameEnded()
        {
            GameState st = _session.State;

            FirebaseService.LogEvent(FirebaseAnalytics.EventLevelEnd,
                new Parameter(FirebaseAnalytics.ParameterLevelName, "round_" + st.Round),
                new Parameter(FirebaseAnalytics.ParameterSuccess, 0L),
                new Parameter("round", st.Round),
                new Parameter("strokes", st.Strokes));

            FirebaseService.LogEvent("game_over",
                new Parameter("round", st.Round),
                new Parameter("score", st.Score),
                new Parameter("new_best", _session.NewBest ? 1L : 0L));

            FirebaseService.LogEvent(FirebaseAnalytics.EventPostScore,
                new Parameter(FirebaseAnalytics.ParameterScore, st.Score),
                new Parameter(FirebaseAnalytics.ParameterLevel, st.Round));

            FirebaseService.Breadcrumb("Oyun bitti: tur " + st.Round + ", skor " + st.Score);
        }

        private void OnTutorialCompleted()
        {
            FirebaseService.LogEvent(FirebaseAnalytics.EventTutorialComplete);
        }

        private void OnSettingsChanged()
        {
            FirebaseService.LogEvent("settings_change",
                new Parameter("sound", GameSettings.SoundEnabled ? 1L : 0L),
                new Parameter("haptics", GameSettings.HapticsEnabled ? 1L : 0L));
        }

        private void OnLanguageChanged()
        {
            FirebaseService.SetUserProperty("language", LanguageCode());
            FirebaseService.LogEvent("language_change", new Parameter("language", LanguageCode()));
        }

        private static string LanguageCode()
        {
            return Loc.Current == Language.Turkish ? "tr" : "en";
        }
    }
}
