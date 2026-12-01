using System.Collections;
using FlowBlast.Core;
using UnityEngine;

namespace FlowBlast.Game
{
    /// <summary>
    /// Oyunun baslangic noktasi (composition root). Sahnede tek bir nesnede durur;
    /// oturumu olusturur, tahta, girdi, arayuz, ses ve acilis ekranini birbirine baglar ve akisi yonetir:
    ///   Acilis ekrani -> BASLA -> (ilk sefer) tutorial / (kayit varsa) kaldigi yerden devam / yeni oyun.
    /// </summary>
    public sealed class GameBootstrap : MonoBehaviour
    {
        [Header("Sahne baglantilari")]
        [Tooltip("Bos birakilirsa sahnedeki Main Camera kullanilir.")]
        [SerializeField] private Camera mainCamera;
        [SerializeField] private BoardView boardView;
        [SerializeField] private BoardInput boardInput;
        [SerializeField] private GameHud hud;
        [SerializeField] private MainMenu mainMenu;
        [Tooltip("Bos birakilirsa bu nesneye otomatik eklenir.")]
        [SerializeField] private SfxPlayer sfx;
        [Tooltip("Bos birakilirsa bu nesneye otomatik eklenir.")]
        [SerializeField] private FeedbackDirector feedback;
        [Tooltip("Bos birakilirsa Board nesnesine otomatik eklenir.")]
        [SerializeField] private TutorialGhost tutorialGhost;
        [Tooltip("Bos birakilirsa bu nesneye otomatik eklenir.")]
        [SerializeField] private AdMobService ads;

        [Header("Oyun")]
        [SerializeField] private bool startWithTutorial;
        [Tooltip("Tur tamamlaninca yeni tura gecmeden once beklenen en kisa sure (saniye). Kutlama yazisi varsa onu bekler.")]
        [SerializeField, Min(0f)] private float nextRoundDelay = 0.35f;

        [Header("Test")]
        [Tooltip("Acikken oyun hep ayni seed ile baslar; bir hatayi tekrar oynatmak icin.")]
        [SerializeField] private bool useFixedSeed;
        [SerializeField] private uint fixedSeed = 1;
        [Tooltip("Acikken acilis ekrani atlanir, oyun dogrudan baslar (hizli test icin).")]
        [SerializeField] private bool skipMainMenu;
        [Tooltip("Oyun algoritmasi. V1 = eski kurallar, V2 = algoritma-v2 (maliyet egrisi, hak tavani yok, kombo ve bonus hak). " +
                 "Degistirince kayitli oyun devam ettirilmez, yeni oyun baslar.")]
        [SerializeField] private AlgorithmVersion algorithm = AlgorithmVersion.V2;

        private const string TutorialDoneKey = "flowblast.tutorialDone";

        private GameSession _session;
        private TelemetryDirector _telemetry;
        private AdPolicy _adPolicy;
        private bool _adShowing;

        private const string GamesPlayedKey = "flowblast.gamesPlayed";
        private bool _transitioning;
        private bool _gameStarted;

        public GameSession Session => _session;

        private static bool TutorialDone => PlayerPrefs.GetInt(TutorialDoneKey, 0) == 1;

        private void Start()
        {
            if (!ValidateReferences())
            {
                enabled = false;
                return;
            }

            Application.targetFrameRate = 60;

            _session = new GameSession(new GameConfig { Algorithm = algorithm }, new PlayerPrefsScoreStorage(),
                useFixedSeed ? fixedSeed : (uint?)null, new PlayerPrefsSaveStorage());

            boardView.Bind(_session, mainCamera);
            boardInput.Bind(_session, boardView, CanDraw);
            hud.Bind(_session, this, boardView);

            // V2 kombo ve bonus hak gostergesi (V1'de gorunmez)
            ComboHud comboHud = hud.GetComponent<ComboHud>();
            if (comboHud == null)
                comboHud = hud.gameObject.AddComponent<ComboHud>();
            comboHud.Bind(_session, hud);

            if (sfx == null)
                sfx = GetComponent<SfxPlayer>();
            if (sfx == null)
                sfx = gameObject.AddComponent<SfxPlayer>();
            if (feedback == null)
                feedback = GetComponent<FeedbackDirector>();
            if (feedback == null)
                feedback = gameObject.AddComponent<FeedbackDirector>();
            feedback.Bind(_session, boardView, hud, sfx);
            feedback.BindMenu(mainMenu);

            // Tur sonu konfeti / balon efektleri. GameHud'dan sonra baglanmali: onun kutlama yazisini gunceller.
            CelebrationFx celebration = hud.GetComponent<CelebrationFx>();
            if (celebration == null)
                celebration = hud.gameObject.AddComponent<CelebrationFx>();
            celebration.Bind(_session, boardView, hud, sfx);

            // Olcum ve cokme raporu (Firebase)
            if (GetComponent<FirebaseService>() == null)
                gameObject.AddComponent<FirebaseService>();
            _telemetry = GetComponent<TelemetryDirector>();
            if (_telemetry == null)
                _telemetry = gameObject.AddComponent<TelemetryDirector>();
            _telemetry.Bind(_session);

            // Reklamlar (AdMob) ve gosterim sikligi kurali
            if (ads == null)
                ads = GetComponent<AdMobService>();
            if (ads == null)
                ads = gameObject.AddComponent<AdMobService>();
            hud.SetAdService(ads);

            // Oyun sonu ekrani: odullu reklamla devam + skor/rekor + Tekrar Oyna / Ana Menu
            GameOverPanel gameOver = hud.GetComponent<GameOverPanel>();
            if (gameOver == null)
                gameOver = hud.gameObject.AddComponent<GameOverPanel>();
            gameOver.Bind(_session, hud, ads, RestartAfterGameOver, GoHome);
            _adPolicy = new AdPolicy(PlayerPrefs.GetInt(GamesPlayedKey, 0));
            _session.GameEnded += OnGameEnded;
            Haptics.EnsureAndroidPermission();

            if (tutorialGhost == null)
                tutorialGhost = boardView.GetComponent<TutorialGhost>();
            if (tutorialGhost == null)
                tutorialGhost = boardView.gameObject.AddComponent<TutorialGhost>();
            tutorialGhost.Bind(_session, boardView, CanDraw);

            boardView.ClearFinished += OnClearFinished;
            boardInput.PressStarted += OnPressStarted;
            _session.TutorialCompleted += OnTutorialCompleted;
            mainMenu.PlayPressed += StartPlaying;
            mainMenu.SettingsPressed += OnMenuSettings;

            if (skipMainMenu)
                StartPlaying();
            else
                ShowMainMenu();
        }

        private void OnDestroy()
        {
            if (boardView != null)
                boardView.ClearFinished -= OnClearFinished;
            if (boardInput != null)
                boardInput.PressStarted -= OnPressStarted;
            if (_session != null)
            {
                _session.TutorialCompleted -= OnTutorialCompleted;
                _session.GameEnded -= OnGameEnded;
            }
            if (mainMenu != null)
            {
                mainMenu.PlayPressed -= StartPlaying;
                mainMenu.SettingsPressed -= OnMenuSettings;
            }
        }

        public void ShowMainMenu()
        {
            mainMenu.Show();
        }

        /// <summary>
        /// BASLA: suren oyun varsa ona doner; yoksa ilk sefer tutorial, kayit varsa oradan devam, aksi halde yeni oyun.
        /// </summary>
        public void StartPlaying()
        {
            if (_gameStarted && !_session.IsOver)
            {
                mainMenu.Hide();
                return;
            }

            if (startWithTutorial || !TutorialDone)
            {
                NewGame(true);
            }
            else if (!useFixedSeed && _session.ContinueSavedGame())
            {
                _gameStarted = true;
                _telemetry.GameStarted(false, true);
                mainMenu.Hide();
                Debug.Log($"[FlowBlast] Kayitli oyundan devam ediliyor. Tur {_session.State.Round}, seed {_session.CurrentSeed}");
            }
            else
            {
                NewGame(false);
            }
        }

        public void NewGame(bool tutorial)
        {
            StopAllCoroutines();
            _transitioning = false;
            _session.StartNewGame(tutorial);
            _telemetry.GameStarted(tutorial, false);
            _gameStarted = true;
            mainMenu.Hide();
            Debug.Log($"[FlowBlast] Yeni oyun basladi. algoritma: {_session.Config.Algorithm}, seed: {_session.CurrentSeed}");
        }

        private void OnMenuSettings()
        {
            hud.OpenSettings(true);
        }

        private void OnTutorialCompleted()
        {
            PlayerPrefs.SetInt(TutorialDoneKey, 1);
            PlayerPrefs.Save();
        }

        private bool CanDraw()
        {
            return _session != null && _session.State != null && !mainMenu.IsVisible
                   && !_transitioning && !_adShowing && !boardView.IsBusy && !hud.IsMenuOpen && !hud.IsLessonActive;
        }

        private void OnPressStarted()
        {
            // Oyun bittiginde yeniden baslatma artik oyun sonu ekranindaki butonlarla yapilir.
        }

        /// <summary>Oyun sonu ekranindan ana menuye don. BASLA yeni oyun acar (biten oyunun kaydi silinmistir).</summary>
        private void GoHome()
        {
            mainMenu.Show();
        }

        private void OnGameEnded()
        {
            _adPolicy.RecordGameOver();
            PlayerPrefs.SetInt(GamesPlayedKey, _adPolicy.TotalGamesPlayed);
            PlayerPrefs.Save();
        }

        /// <summary>Oyun bitti, oyuncu tekrar oynamak icin dokundu: kural izin veriyorsa once gecis reklami.</summary>
        private void RestartAfterGameOver()
        {
            float now = Time.realtimeSinceStartup;
            if (!_adPolicy.ShouldShowInterstitial(now) || !ads.IsInterstitialReady)
            {
                NewGame(false);
                return;
            }

            _adShowing = true;
            FirebaseService.LogEvent("ad_interstitial_show");
            ads.ShowInterstitial(() =>
            {
                _adPolicy.RecordInterstitialShown(Time.realtimeSinceStartup);
                _adShowing = false;
                NewGame(false);
            });
        }

        private void OnClearFinished(ReleaseResult result)
        {
            if (result.RoundComplete && !result.GameOver)
                StartCoroutine(NextRoundAfterDelay());
        }

        private IEnumerator NextRoundAfterDelay()
        {
            _transitioning = true;
            yield return null; // arayuz kutlamayi baslatsin, suresini bilelim
            float wait = Mathf.Max(nextRoundDelay, hud.CelebrationTimeLeft + 0.1f);
            yield return new WaitForSeconds(wait);
            _transitioning = false;
            _session.StartNextRound();
        }

        private bool ValidateReferences()
        {
            if (mainCamera == null)
                mainCamera = Camera.main;

            bool ok = true;
            ok &= Require(mainCamera, "Kamera bulunamadi. Sahnede 'MainCamera' etiketli bir kamera olmali.");
            ok &= Require(boardView, "'Board View' alani bos. Inspector'dan Board nesnesini surukle.");
            ok &= Require(boardInput, "'Board Input' alani bos. Inspector'dan Board nesnesini surukle.");
            ok &= Require(hud, "'Hud' alani bos. Inspector'dan HUD nesnesini surukle.");
            ok &= Require(mainMenu, "'Main Menu' alani bos. Inspector'dan MainMenu nesnesini surukle.");
            return ok;
        }

        private bool Require(Object reference, string message)
        {
            if (reference != null)
                return true;
            Debug.LogError("[FlowBlast] GameBootstrap: " + message, this);
            return false;
        }
    }
}
