using System.Collections;
using FlowBlast.Core;
using UnityEngine;

namespace FlowBlast.Game
{
    /// <summary>
    /// Oyunun baslangic noktasi (composition root). Sahnede tek bir nesnede durur;
    /// oturumu olusturur, tahta, girdi ve arayuzu birbirine baglar ve tur gecislerini yonetir.
    /// </summary>
    public sealed class GameBootstrap : MonoBehaviour
    {
        [Header("Sahne baglantilari")]
        [Tooltip("Bos birakilirsa sahnedeki Main Camera kullanilir.")]
        [SerializeField] private Camera mainCamera;
        [SerializeField] private BoardView boardView;
        [SerializeField] private BoardInput boardInput;
        [SerializeField] private GameHud hud;
        [Tooltip("Bos birakilirsa bu nesneye otomatik eklenir.")]
        [SerializeField] private SfxPlayer sfx;
        [Tooltip("Bos birakilirsa bu nesneye otomatik eklenir.")]
        [SerializeField] private FeedbackDirector feedback;
        [Tooltip("Bos birakilirsa Board nesnesine otomatik eklenir.")]
        [SerializeField] private TutorialGhost tutorialGhost;

        [Header("Oyun")]
        [SerializeField] private bool startWithTutorial;
        [Tooltip("Tur tamamlaninca yeni tura gecmeden once beklenen sure (saniye).")]
        [SerializeField, Min(0f)] private float nextRoundDelay = 0.35f;

        [Header("Test")]
        [Tooltip("Acikken oyun hep ayni seed ile baslar; bir hatayi tekrar oynatmak icin.")]
        [SerializeField] private bool useFixedSeed;
        [SerializeField] private uint fixedSeed = 1;

        private GameSession _session;
        private bool _transitioning;

        public GameSession Session => _session;

        private void Start()
        {
            if (!ValidateReferences())
            {
                enabled = false;
                return;
            }

            Application.targetFrameRate = 60;

            _session = new GameSession(new GameConfig(), new PlayerPrefsScoreStorage(),
                useFixedSeed ? fixedSeed : (uint?)null);

            boardView.Bind(_session, mainCamera);
            boardInput.Bind(_session, boardView, CanDraw);
            hud.Bind(_session, this, boardView);

            if (sfx == null)
                sfx = GetComponent<SfxPlayer>();
            if (sfx == null)
                sfx = gameObject.AddComponent<SfxPlayer>();
            if (feedback == null)
                feedback = GetComponent<FeedbackDirector>();
            if (feedback == null)
                feedback = gameObject.AddComponent<FeedbackDirector>();
            feedback.Bind(_session, boardView, hud, sfx);
            Haptics.EnsureAndroidPermission();

            if (tutorialGhost == null)
                tutorialGhost = boardView.GetComponent<TutorialGhost>();
            if (tutorialGhost == null)
                tutorialGhost = boardView.gameObject.AddComponent<TutorialGhost>();
            tutorialGhost.Bind(_session, boardView, CanDraw);

            _session.TutorialCompleted += OnTutorialCompleted;

            boardView.ClearFinished += OnClearFinished;
            boardInput.PressStarted += OnPressStarted;

            // Ilk acilista tutorial otomatik baslar; bitince bir daha gelmez
            NewGame(startWithTutorial || !TutorialDone);
        }

        private void OnDestroy()
        {
            if (boardView != null)
                boardView.ClearFinished -= OnClearFinished;
            if (boardInput != null)
                boardInput.PressStarted -= OnPressStarted;
            if (_session != null)
                _session.TutorialCompleted -= OnTutorialCompleted;
        }

        private const string TutorialDoneKey = "flowblast.tutorialDone";

        private static bool TutorialDone => PlayerPrefs.GetInt(TutorialDoneKey, 0) == 1;

        private void OnTutorialCompleted()
        {
            PlayerPrefs.SetInt(TutorialDoneKey, 1);
            PlayerPrefs.Save();
        }

        public void NewGame(bool tutorial)
        {
            StopAllCoroutines();
            _transitioning = false;
            _session.StartNewGame(tutorial);
            Debug.Log($"[FlowBlast] Yeni oyun basladi. seed: {_session.CurrentSeed}");
        }

        private bool CanDraw()
        {
            return !_transitioning && !boardView.IsBusy && !hud.IsMenuOpen && !hud.IsLessonActive;
        }

        private void OnPressStarted()
        {
            if (_session.IsOver && CanDraw())
                NewGame(false);
        }

        private void OnClearFinished(ReleaseResult result)
        {
            if (result.RoundComplete && !result.GameOver)
                StartCoroutine(NextRoundAfterDelay());
        }

        private IEnumerator NextRoundAfterDelay()
        {
            _transitioning = true;
            yield return new WaitForSeconds(nextRoundDelay);
            _transitioning = false;
            _session.StartNextRound();
        }

        private bool ValidateReferences()
        {
            if (mainCamera == null)
                mainCamera = Camera.main;

            bool ok = true;
            if (mainCamera == null)
            {
                Debug.LogError("[FlowBlast] Kamera bulunamadi. Sahnede 'MainCamera' etiketli bir kamera olmali.", this);
                ok = false;
            }
            if (boardView == null)
            {
                Debug.LogError("[FlowBlast] GameBootstrap: 'Board View' alani bos. Inspector'dan Board nesnesini surukle.", this);
                ok = false;
            }
            if (boardInput == null)
            {
                Debug.LogError("[FlowBlast] GameBootstrap: 'Board Input' alani bos. Inspector'dan Board nesnesini surukle.", this);
                ok = false;
            }
            if (hud == null)
            {
                Debug.LogError("[FlowBlast] GameBootstrap: 'Hud' alani bos. Inspector'dan HUD nesnesini surukle.", this);
                ok = false;
            }
            return ok;
        }
    }
}
