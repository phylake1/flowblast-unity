using System;
using System.Collections;
using System.Collections.Generic;
using FlowBlast.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace FlowBlast.Game
{
    /// <summary>
    /// Oyun ici arayuz (uGUI). Tum ogeler kodla olusturulur; Inspector'dan font, ikonlar, renkler ve
    /// dikey yerlesim oranlari ayarlanir. Tum metinler Loc uzerinden iki dilli.
    ///
    ///  - Ust: tac + en iyi skor | disli. Orta: sari skor, beyaz hak ve -N / +N rozetleri.
    ///  - Cizerken parmagi takip eden -N balonu.
    ///  - Tutorial ipucu, ilk patlamadan sonra dokunarak ilerleyen hak anlatimi.
    ///  - Tur temizlenince kutlama yazisi (MUKEMMEL / HARIKA / SUPER).
    ///  - Ayarlar paneli (ses, titresim, dil, yeni oyun, nasil oynanir, ana menu).
    /// Metinler sadece degerleri degistiginde guncellenir (her kare yeni string uretilmez).
    /// </summary>
    public sealed class GameHud : MonoBehaviour
    {
        [Header("Varliklar")]
        [Tooltip("Bos birakilirsa Unity'nin varsayilan fontu kullanilir.")]
        [SerializeField] private Font font;
        [SerializeField] private Sprite crownIcon;
        [SerializeField] private Sprite gearIcon;

        [Header("Renkler")]
        [SerializeField] private Color textColor = Color.white;
        [SerializeField] private Color scoreColor = new Color(1f, 0.91f, 0.165f);
        [SerializeField] private Color crownColor = new Color(1f, 0.91f, 0.165f);
        [SerializeField] private Color costFill = new Color(0.431f, 0f, 0.031f);
        [SerializeField] private Color costAccent = new Color(0.784f, 0.125f, 0.173f);
        [SerializeField] private Color gainFill = new Color(0.306f, 0.478f, 0.118f);
        [SerializeField] private Color gainAccent = new Color(0.549f, 0.776f, 0.247f);
        [SerializeField] private Color panelColor = new Color(0.141f, 0.11f, 0.361f);
        [SerializeField] private Color buttonColor = new Color(0.227f, 0.2f, 0.502f);
        [SerializeField] private Color captionPanelColor = new Color(0.17f, 0.13f, 0.42f, 0.95f);

        [Header("Dikey yerlesim (ekranin ustunden, yukseklige oran)")]
        [SerializeField, Range(0f, 1f)] private float topRowY = 0.085f;
        [SerializeField, Range(0f, 1f)] private float scoreY = 0.21f;
        [SerializeField, Range(0f, 1f)] private float budgetY = 0.33f;
        [Tooltip("Tutorial ipucunun ekranin altindan yuksekligi (oran).")]
        [SerializeField, Range(0f, 1f)] private float captionY = 0.09f;

        [Header("Parmak balonu")]
        [Tooltip("Balonun parmagin ne kadar ustunde duracagi (canvas birimi).")]
        [SerializeField] private float popupOffset = 170f;

        [Header("Kutlama yazisi")]
        [SerializeField] private int celebrateSize = 150;
        [SerializeField, Min(0.3f)] private float celebrateDuration = 1.2f;

        private const float ReferenceWidth = 1080f;
        private const float ReferenceHeight = 2340f;
        private const float FloatDuration = 0.95f;
        private static readonly Color SwitchOff = new Color(0.36f, 0.33f, 0.55f);

        /// <summary>Bir arayuz butonuna basildi (ses ve titresim icin).</summary>
        public event Action ButtonClicked;

        /// <summary>Hak anlatimi sirasinda hak sayisi bir adim degisti (yeni deger, artti mi).</summary>
        public event Action<int, bool> LessonTick;

        /// <summary>Arayuz fontu (diger katmanlar ayni fontu kullansin diye).</summary>
        public Font UiFont => font;

        /// <summary>Tac ikonu (rekor gosterimi).</summary>
        public Sprite CrownIcon => crownIcon;

        /// <summary>Baska bir katmandaki buton icin tiklama sesi/titresimi tetikler.</summary>
        public void NotifyButtonClicked() => ButtonClicked?.Invoke();

        public bool IsMenuOpen => _menu != null && _menu.activeSelf;

        /// <summary>Hak anlatimi (ara sahne) suruyor; bu sirada cizim yapilmaz.</summary>
        public bool IsLessonActive => _lessonActive;

        /// <summary>Kutlama yazisinin bitmesine kalan sure (yeni tur bunu bekler).</summary>
        public float CelebrationTimeLeft => _celebrateTime >= 0f ? Mathf.Max(0f, celebrateDuration - _celebrateTime) : 0f;

        private GameSession _session;
        private GameBootstrap _bootstrap;
        private IAdService _ads;
        private BoardView _board;

        private RectTransform _canvasRect;
        private RectTransform _safeArea;
        private Rect _appliedSafeArea;
        private Text _bestText;
        private Text _scoreText;
        private Text _budgetText;
        private RectTransform _budgetRect;
        private Badge _costBadge;
        private Badge _gainBadge;
        private Badge _popup;
        private GameObject _gameOver;
        private Text _gameOverScore;
        private Text _gameOverRecord;
        private readonly List<KeyValuePair<Text, string>> _localized = new List<KeyValuePair<Text, string>>();

        // Ayarlar
        private GameObject _menu;
        private RectTransform _menuPanel;
        private Text _languageValue;
        private readonly List<MenuEntry> _menuButtons = new List<MenuEntry>();
        private readonly List<SwitchView> _switches = new List<SwitchView>();

        // Tutorial ipucu
        private GameObject _captionPanel;
        private Text _tutorialCaption;
        private int _captionStep = int.MinValue;

        // Hak anlatimi
        private RectTransform _lessonRoot;
        private CanvasGroup _lessonGroup;
        private Image[] _lessonDim;
        private Text _lessonCaption;
        private Text _lessonHint;
        private string _lessonKey;
        private bool _lessonActive;
        private bool _lessonWaiting;
        private bool _lessonTapped;
        private int _lessonBudget;
        private bool _lessonPending;
        private int _lessonBefore;
        private int _lessonCost;
        private int _lessonGain;

        // Kutlama
        private Text _celebrate;
        private float _celebrateTime = -1f;
        private bool _roundHadCombo;
        private bool _suppressCelebration;

        // Sayilar
        private float _shownScore;
        private int _displayedScore = int.MinValue;
        private int _displayedBest = int.MinValue;
        private int _displayedBudget = int.MinValue;
        private int _displayedCost = int.MinValue;
        private int _displayedGain = int.MinValue;
        private int _lastBudget = int.MinValue;
        private int _lastScoreValue;
        private float _scorePunch;
        private float _scoreGrow;
        private float _budgetPunch;
        private Color _budgetFlash;
        private readonly List<FloatingText> _floating = new List<FloatingText>();

        public void Bind(GameSession session, GameBootstrap bootstrap, BoardView board)
        {
            Unbind();

            _session = session ?? throw new ArgumentNullException(nameof(session));
            _bootstrap = bootstrap;
            _board = board;

            if (_canvasRect == null)
                Build();

            _session.Released += OnReleased;
            _session.RoundStarted += OnRoundStarted;
            _session.TutorialCompleted += OnTutorialCompleted;
            if (_board != null)
                _board.ClearFinished += OnBoardClearFinished;
            Loc.Changed += RefreshTexts;
        }

        private void OnDestroy()
        {
            Unbind();
        }

        private void Unbind()
        {
            Loc.Changed -= RefreshTexts;
            if (_session == null)
                return;

            _session.Released -= OnReleased;
            _session.RoundStarted -= OnRoundStarted;
            _session.TutorialCompleted -= OnTutorialCompleted;
            if (_board != null)
                _board.ClearFinished -= OnBoardClearFinished;
            _session = null;
        }

        /// <summary>Reklam servisi: ayarlardaki "Gizlilik secenekleri" butonu icin.</summary>
        public void SetAdService(IAdService ads)
        {
            _ads = ads;
        }

        /// <summary>Ayarlar panelini acar. Ana menuden acildiysa "Ana menu" butonu gizlenir.</summary>
        /// <summary>Herkese gorunen gizlilik politikasi (Apple 5.1.1 ve Google Play bunu uygulama icinde istiyor).</summary>
        private const string PrivacyPolicyUrl = "https://slidepop.app/privacy";

        public void OpenSettings(bool fromMainMenu)
        {
            foreach (MenuEntry entry in _menuButtons)
            {
                if (entry.Key == "settings.mainMenu")
                    entry.Rect.gameObject.SetActive(!fromMainMenu);
                else if (entry.Key == "settings.privacy")
                    entry.Rect.gameObject.SetActive(_ads != null && _ads.PrivacyOptionsRequired);
            }
            LayoutMenu();
            SetMenuOpen(true);
        }

        // ------------------------------------------------------------------
        // Kurulum
        // ------------------------------------------------------------------

        private void Build()
        {
            if (font == null)
                font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            EnsureEventSystem();

            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;

            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(ReferenceWidth, ReferenceHeight);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0f; // dikey oyun: genislige gore olcekle

            gameObject.AddComponent<GraphicRaycaster>();
            _canvasRect = (RectTransform)transform;

            _safeArea = NewRect("SafeArea", _canvasRect);
            Stretch(_safeArea);
            ApplySafeArea();

            // Ust satir: tac + en iyi skor, disli
            Image crown = NewImage("Crown", _safeArea, crownIcon, crownColor);
            Place(crown.rectTransform, new Vector2(0f, 1f - topRowY), new Vector2(0f, 0.5f), new Vector2(64f, 0f), new Vector2(112f, 112f));
            crown.preserveAspect = true;
            crown.raycastTarget = false;

            _bestText = NewText("Best", _safeArea, 96, textColor, TextAnchor.MiddleLeft);
            Place(_bestText.rectTransform, new Vector2(0f, 1f - topRowY), new Vector2(0f, 0.5f), new Vector2(200f, 4f), new Vector2(600f, 140f));

            Image gear = NewImage("Settings", _safeArea, gearIcon, textColor);
            Place(gear.rectTransform, new Vector2(1f, 1f - topRowY), new Vector2(1f, 0.5f), new Vector2(-64f, 0f), new Vector2(104f, 104f));
            gear.preserveAspect = true;
            var gearButton = gear.gameObject.AddComponent<Button>();
            gearButton.transition = Selectable.Transition.None;
            gearButton.onClick.AddListener(() =>
            {
                ButtonClicked?.Invoke();
                if (IsMenuOpen)
                    SetMenuOpen(false);
                else
                    OpenSettings(false);
            });

            // Anlik skor
            _scoreText = NewText("Score", _safeArea, 215, scoreColor, TextAnchor.MiddleCenter);
            Place(_scoreText.rectTransform, new Vector2(0.5f, 1f - scoreY), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1000f, 240f));

            var scoreOutline = _scoreText.gameObject.AddComponent<Outline>();
            scoreOutline.effectColor = new Color(0.07f, 0.04f, 0.2f, 0.9f);
            scoreOutline.effectDistance = new Vector2(4f, -4f);

            // Hak ve rozetler
            _budgetText = NewText("Budget", _safeArea, 130, textColor, TextAnchor.MiddleCenter);
            _budgetRect = _budgetText.rectTransform;
            Place(_budgetRect, new Vector2(0.5f, 1f - budgetY), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(300f, 200f));

            _costBadge = new Badge(this, _safeArea, "Cost", costFill, costAccent, 58, new Vector2(118f, 90f));
            Place(_costBadge.Rect, new Vector2(0.5f, 1f - budgetY), new Vector2(0.5f, 0.5f), new Vector2(-185f, -4f), new Vector2(118f, 90f));

            _gainBadge = new Badge(this, _safeArea, "Gain", gainFill, gainAccent, 58, new Vector2(118f, 90f));
            Place(_gainBadge.Rect, new Vector2(0.5f, 1f - budgetY), new Vector2(0.5f, 0.5f), new Vector2(185f, -4f), new Vector2(118f, 90f));

            // Tutorial ipucu (okunabilsin diye koyu bir panelin ustunde)
            Image captionBg = NewImage("TutorialCaption", _safeArea, ShapeSprites.RoundedRect(0.4f), captionPanelColor);
            captionBg.type = Image.Type.Sliced;
            captionBg.raycastTarget = false;
            Place(captionBg.rectTransform, new Vector2(0.5f, captionY), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(980f, 190f));
            _captionPanel = captionBg.gameObject;
            _tutorialCaption = NewText("Text", captionBg.rectTransform, 54, textColor, TextAnchor.MiddleCenter);
            _tutorialCaption.horizontalOverflow = HorizontalWrapMode.Wrap;
            _tutorialCaption.lineSpacing = 0.85f;
            Stretch(_tutorialCaption.rectTransform);
            _tutorialCaption.rectTransform.offsetMin = new Vector2(40f, 0f);
            _tutorialCaption.rectTransform.offsetMax = new Vector2(-40f, 0f);
            AddShadow(_tutorialCaption, 4f);
            _captionPanel.SetActive(false);

            // Kutlama yazisi
            _celebrate = NewText("Celebrate", _canvasRect, celebrateSize, Color.white, TextAnchor.MiddleCenter);
            _celebrate.rectTransform.sizeDelta = new Vector2(1000f, 300f);
            var outline = _celebrate.gameObject.AddComponent<Outline>();
            outline.effectDistance = new Vector2(4f, -4f);
            AddShadow(_celebrate, 8f);
            _celebrate.gameObject.SetActive(false);

            // Parmagi takip eden balon (guvenli alan disinda, tum canvas'ta serbest)
            _popup = new Badge(this, _canvasRect, "FingerPopup", costFill, costAccent, 92, new Vector2(190f, 140f));
            Place(_popup.Rect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(190f, 140f));

            BuildGameOver();
            BuildLesson();
            BuildMenu();

            _costBadge.SetVisible(false);
            _gainBadge.SetVisible(false);
            _popup.SetVisible(false);
        }

        private void BuildGameOver()
        {
            Image overlay = NewImage("GameOver", _canvasRect, null, new Color(0.05f, 0.03f, 0.15f, 0.75f));
            Stretch(overlay.rectTransform);
            overlay.raycastTarget = false; // dokunus tahtaya gecsin: dokununca yeni oyun
            _gameOver = overlay.gameObject;

            Text title = NewText("Title", overlay.rectTransform, 120, textColor, TextAnchor.MiddleCenter);
            Place(title.rectTransform, new Vector2(0.5f, 0.6f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1000f, 170f));
            Localize(title, "game.over");

            _gameOverScore = NewText("FinalScore", overlay.rectTransform, 170, scoreColor, TextAnchor.MiddleCenter);
            Place(_gameOverScore.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1000f, 230f));

            _gameOverRecord = NewText("Record", overlay.rectTransform, 72, gainAccent, TextAnchor.MiddleCenter);
            Place(_gameOverRecord.rectTransform, new Vector2(0.5f, 0.42f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1000f, 120f));
            Localize(_gameOverRecord, "game.newRecord");

            Text hint = NewText("Hint", overlay.rectTransform, 52, new Color(1f, 1f, 1f, 0.75f), TextAnchor.MiddleCenter);
            Place(hint.rectTransform, new Vector2(0.5f, 0.3f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1000f, 100f));
            Localize(hint, "game.tapToRestart");

            _gameOver.SetActive(false);
        }

        // ------------------------------------------------------------------
        // Ayarlar paneli
        // ------------------------------------------------------------------

        private sealed class MenuEntry
        {
            public RectTransform Rect;
            public string Key;
        }

        private sealed class SwitchView
        {
            public Image Track;
            public RectTransform Knob;
            public Func<bool> Get;
            public float Position;
        }

        private void BuildMenu()
        {
            Image blocker = NewImage("Menu", _canvasRect, null, new Color(0.05f, 0.03f, 0.15f, 0.78f));
            Stretch(blocker.rectTransform);
            blocker.raycastTarget = true; // menu acikken arkadakilere dokunulmasin
            _menu = blocker.gameObject;

            // Ana menunun de ustunde acilabilsin diye kendi cizim sirasi
            var sub = _menu.AddComponent<Canvas>();
            sub.overrideSorting = true;
            sub.sortingOrder = 30;
            _menu.AddComponent<GraphicRaycaster>();

            Image panel = NewImage("Panel", blocker.rectTransform, ShapeSprites.RoundedRect(0.4f), panelColor);
            panel.type = Image.Type.Sliced;
            _menuPanel = panel.rectTransform;
            Place(_menuPanel, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(840f, 1300f));

            Text title = NewText("Title", _menuPanel, 86, textColor, TextAnchor.MiddleCenter);
            Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -60f), new Vector2(760f, 140f));
            Localize(title, "settings.title");

            AddToggleRow(_menuPanel, "settings.sound", -250f, () => GameSettings.SoundEnabled, v => GameSettings.SoundEnabled = v);
            AddToggleRow(_menuPanel, "settings.haptics", -390f, () => GameSettings.HapticsEnabled, v => GameSettings.HapticsEnabled = v);
            AddLanguageRow(_menuPanel, -530f);

            Image divider = NewImage("Divider", _menuPanel, null, new Color(1f, 1f, 1f, 0.1f));
            divider.raycastTarget = false;
            Place(divider.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -630f), new Vector2(680f, 4f));

            AddMenuButton(_menuPanel, "settings.newGame", () => { SetMenuOpen(false); _bootstrap.NewGame(false); });
            AddMenuButton(_menuPanel, "settings.howToPlay", () => { SetMenuOpen(false); _bootstrap.NewGame(true); });
            AddMenuButton(_menuPanel, "settings.mainMenu", () => { SetMenuOpen(false); _bootstrap.ShowMainMenu(); });
            AddMenuButton(_menuPanel, "settings.privacyPolicy", () => { SetMenuOpen(false); Application.OpenURL(PrivacyPolicyUrl); });
            AddMenuButton(_menuPanel, "settings.privacy", () => { SetMenuOpen(false); _ads?.ShowPrivacyOptions(null); });
            if (Debug.isDebugBuild)
                AddMenuButton(_menuPanel, "settings.testCrash", () => { SetMenuOpen(false); FirebaseService.TestCrash(); });
            AddMenuButton(_menuPanel, "settings.close", () => SetMenuOpen(false));

            LayoutMenu();
            _menu.SetActive(false);
        }

        /// <summary>Gorunur butonlari alt alta dizer ve paneli boylarina gore ayarlar.</summary>
        private void LayoutMenu()
        {
            float y = -740f;
            foreach (MenuEntry entry in _menuButtons)
            {
                if (!entry.Rect.gameObject.activeSelf)
                    continue;
                entry.Rect.anchoredPosition = new Vector2(0f, y);
                y -= 175f;
            }
            _menuPanel.sizeDelta = new Vector2(840f, -y + 10f);
        }

        private void AddMenuButton(RectTransform parent, string key, Action onClick)
        {
            Image bg = NewImage(key, parent, ShapeSprites.RoundedRect(0.3f), buttonColor);
            bg.type = Image.Type.Sliced;
            Place(bg.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(660f, 145f));

            var button = bg.gameObject.AddComponent<Button>();
            ColorBlock colors = button.colors;
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f);
            button.colors = colors;
            button.onClick.AddListener(() =>
            {
                ButtonClicked?.Invoke();
                onClick();
            });

            Text text = NewText("Label", bg.rectTransform, 58, textColor, TextAnchor.MiddleCenter);
            Stretch(text.rectTransform);
            Localize(text, key);

            _menuButtons.Add(new MenuEntry { Rect = bg.rectTransform, Key = key });
        }

        /// <summary>Solda yazi, sagda kaydirmali acik/kapali anahtari olan satir.</summary>
        private void AddToggleRow(RectTransform parent, string key, float y, Func<bool> get, Action<bool> set)
        {
            Text text = NewText(key, parent, 64, textColor, TextAnchor.MiddleLeft);
            Place(text.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, 0.5f), new Vector2(-340f, y), new Vector2(440f, 120f));
            Localize(text, key);

            Image track = NewImage(key + " Switch", parent, ShapeSprites.RoundedRect(0.44f), SwitchOff);
            track.type = Image.Type.Sliced;
            Place(track.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(245f, y), new Vector2(170f, 92f));

            Image knob = NewImage("Knob", track.rectTransform, ShapeSprites.RoundedRect(0.35f), Color.white);
            knob.type = Image.Type.Sliced;
            knob.raycastTarget = false;
            Place(knob.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(72f, 72f));

            var sw = new SwitchView { Track = track, Knob = knob.rectTransform, Get = get, Position = get() ? 1f : 0f };
            _switches.Add(sw);
            ApplySwitch(sw);

            var button = track.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(() =>
            {
                set(!get());
                ButtonClicked?.Invoke(); // ses yeni acildiysa klik duyulur, kapandiysa duyulmaz
            });
        }

        /// <summary>Dil satiri: sagdaki butona her basista Turkce / English arasinda gecer.</summary>
        private void AddLanguageRow(RectTransform parent, float y)
        {
            Text text = NewText("Language", parent, 64, textColor, TextAnchor.MiddleLeft);
            Place(text.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, 0.5f), new Vector2(-340f, y), new Vector2(380f, 120f));
            Localize(text, "settings.language");

            Image pill = NewImage("LanguageButton", parent, ShapeSprites.RoundedRect(0.4f), buttonColor);
            pill.type = Image.Type.Sliced;
            Place(pill.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(205f, y), new Vector2(270f, 96f));

            _languageValue = NewText("Value", pill.rectTransform, 50, textColor, TextAnchor.MiddleCenter);
            Stretch(_languageValue.rectTransform);
            Localize(_languageValue, "settings.languageValue");

            var button = pill.gameObject.AddComponent<Button>();
            button.onClick.AddListener(() =>
            {
                Loc.Current = Loc.Current == Language.Turkish ? Language.English : Language.Turkish;
                ButtonClicked?.Invoke();
            });
        }

        private void UpdateSwitches(float dt)
        {
            foreach (SwitchView sw in _switches)
            {
                float target = sw.Get() ? 1f : 0f;
                if (Mathf.Approximately(sw.Position, target))
                    continue;
                sw.Position = Mathf.MoveTowards(sw.Position, target, dt * 7f);
                ApplySwitch(sw);
            }
        }

        private void ApplySwitch(SwitchView sw)
        {
            float k = Mathf.SmoothStep(0f, 1f, sw.Position);
            sw.Knob.anchoredPosition = new Vector2(Mathf.Lerp(-39f, 39f, k), 0f);
            sw.Track.color = Color.Lerp(SwitchOff, gainAccent, k);
        }

        private void SetMenuOpen(bool open)
        {
            if (_menu != null)
                _menu.SetActive(open);
        }

        private static void EnsureEventSystem()
        {
            if (EventSystem.current != null)
                return;

            var go = new GameObject("EventSystem");
            go.AddComponent<EventSystem>();
            go.AddComponent<InputSystemUIInputModule>();
        }

        // ------------------------------------------------------------------
        // Dil
        // ------------------------------------------------------------------

        private void Localize(Text text, string key)
        {
            text.text = Loc.Get(key);
            _localized.Add(new KeyValuePair<Text, string>(text, key));
        }

        private void RefreshTexts()
        {
            foreach (KeyValuePair<Text, string> pair in _localized)
                pair.Key.text = Loc.Get(pair.Value);

            _captionStep = int.MinValue; // tutorial ipucu yeniden yazilsin
            if (_lessonActive && _lessonKey != null)
                _lessonCaption.text = Loc.Get(_lessonKey);
            _lessonHint.text = Loc.Get("lesson.tap");
        }

        // ------------------------------------------------------------------
        // Her kare
        // ------------------------------------------------------------------

        private void Update()
        {
            UpdateSwitches(Time.unscaledDeltaTime);

            if (_session == null || _session.State == null || _canvasRect == null)
                return;

            if (Screen.safeArea != _appliedSafeArea)
                ApplySafeArea();

            LayoutTopStack();

            GameState st = _session.State;

            // Skor yuvarlanarak artar
            float speed = Mathf.Max(1f, Mathf.Abs(st.Score - _shownScore)) * 8f;
            _shownScore = st.Score < _shownScore ? st.Score : Mathf.MoveTowards(_shownScore, st.Score, speed * Time.deltaTime);
            SetNumber(_scoreText, ref _displayedScore, Mathf.RoundToInt(_shownScore));

            // Skor arttikca buyur, sayarken biraz sisik kalir, sonra yerine oturur
            if (st.Score > _lastScoreValue)
                _scorePunch = Mathf.Clamp01(0.45f + (st.Score - _lastScoreValue) / 120f);
            _lastScoreValue = st.Score;
            _scorePunch = Mathf.MoveTowards(_scorePunch, 0f, Time.deltaTime * 2.8f);
            float counting = Mathf.Abs(st.Score - _shownScore) > 0.5f ? 1f : 0f;
            _scoreGrow = Mathf.MoveTowards(_scoreGrow, counting, Time.deltaTime * 6f);
            _scoreText.rectTransform.localScale = Vector3.one * (1f + 0.1f * _scoreGrow + 0.22f * _scorePunch * _scorePunch);
            SetNumber(_bestText, ref _displayedBest, Mathf.Max(_session.Best, st.Score));

            // Hak degisince zipla ve renk ver
            if (st.Budget != _lastBudget)
            {
                if (_lastBudget != int.MinValue)
                {
                    _budgetPunch = 1f;
                    _budgetFlash = st.Budget > _lastBudget ? gainAccent : costAccent;
                }
                _lastBudget = st.Budget;
            }
            _budgetPunch = Mathf.MoveTowards(_budgetPunch, 0f, Time.deltaTime * 4f);
            SetNumber(_budgetText, ref _displayedBudget, _lessonActive ? _lessonBudget : st.Budget);
            _budgetRect.localScale = Vector3.one * (1f + 0.22f * _budgetPunch * _budgetPunch);
            _budgetText.color = Color.Lerp(textColor, _budgetFlash, _budgetPunch);

            // Cizim sirasinda rozetler ve parmak balonu
            int drawing = _session.CurrentPath.Count;
            ReleaseResult preview = drawing > 0 ? _session.Preview : null;
            int gain = preview != null ? preview.BlocksCleared : 0;

            if (_lessonActive)
            {
                float lessonPulse = 1f + 0.08f * Mathf.Sin(Time.unscaledTime * 8f);
                _costBadge.Rect.localScale = Vector3.one * lessonPulse;
                _gainBadge.Rect.localScale = Vector3.one * lessonPulse;
                if (_lessonWaiting)
                {
                    Color c = _lessonHint.color;
                    c.a = 0.45f + 0.35f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 4f));
                    _lessonHint.color = c;
                }
            }
            else
            {
                _costBadge.SetVisible(drawing > 0);
                _gainBadge.SetVisible(gain > 0);
                if (drawing != _displayedCost)
                {
                    _displayedCost = drawing;
                    _costBadge.SetText("-" + drawing);
                    _popup.SetText("-" + drawing);
                }
                if (gain != _displayedGain)
                {
                    _displayedGain = gain;
                    _gainBadge.SetText("+" + gain);
                }

                // Tutorial'da cizerken rozetler dikkat ceksin
                float pulse = _session.TutorialActive && drawing > 0 ? 1f + 0.12f * Mathf.Sin(Time.unscaledTime * 10f) : 1f;
                _costBadge.Rect.localScale = Vector3.one * pulse;
                _gainBadge.Rect.localScale = Vector3.one * (_session.TutorialActive && gain > 0 ? pulse : 1f);
            }

            UpdateFingerPopup(drawing);
            UpdateFloating(Time.deltaTime);
            UpdateTutorialCaption();
            UpdateCelebration(Time.deltaTime);

            // Oyun sonu ekrani artik GameOverPanel'de; eski katman hep kapali kalir.
            if (_gameOver.activeSelf)
                _gameOver.SetActive(false);
        }

        private static void SetNumber(Text text, ref int displayed, int value)
        {
            if (displayed == value)
                return;
            displayed = value;
            text.text = value.ToString();
        }

        private void UpdateFingerPopup(int drawing)
        {
            Pointer pointer = Pointer.current;
            bool show = drawing > 0 && pointer != null && pointer.press.isPressed;
            _popup.SetVisible(show);
            if (!show)
                return;

            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvasRect, pointer.position.ReadValue(), null, out Vector2 local))
                _popup.Rect.anchoredPosition = local + new Vector2(0f, popupOffset);
        }

        private void UpdateTutorialCaption()
        {
            int step = _session.TutorialActive ? _session.TutorialStep : -1;
            if (step == _captionStep)
                return;

            _captionStep = step;
            bool show = step >= 0 && step <= 2;
            _captionPanel.SetActive(show);
            if (show)
                _tutorialCaption.text = Loc.Get("tutorial.step" + step);
        }

        // ------------------------------------------------------------------
        // Olaylar
        // ------------------------------------------------------------------

        private void OnReleased(ReleaseResult result)
        {
            if (result.IsCombo)
                _roundHadCombo = true;

            // Tutorial'in ilk cizgisi patladiysa, patlama animasyonu bitince hak anlatimini goster
            if (_session.TutorialActive && _session.TutorialStep == 1 && result.BlocksCleared > 0)
            {
                _lessonPending = true;
                _lessonCost = result.Path.Count;
                _lessonGain = result.BlocksCleared;
                _lessonBefore = _session.State.Budget + _lessonCost - _lessonGain;
            }

            if (result.Gained <= 0 || _board == null || result.ClearedCells.Count == 0)
                return;

            Vector3 center = Vector3.zero;
            foreach (CellPos c in result.ClearedCells)
                center += _board.CellWorldPosition(c);
            center /= result.ClearedCells.Count;

            Vector2 local = WorldToCanvas(center);
            // Puan, patlayan hattin uzerinde kucuk ve kisa gorunur; buyuk yazilar ComboHud'un tek kanalinda.
            SpawnFloating("+" + result.Gained, local, _session.IsV2 ? 88 : 120, scoreColor);
            if (result.IsCombo && !_session.IsV2)
                SpawnFloating(Loc.Get("game.combo") + " x" + _session.Config.ComboMultiplier, local + new Vector2(0f, -130f), 80, textColor);
        }

        private void OnRoundStarted()
        {
            _roundHadCombo = false;
            _suppressCelebration = false;

            if (_session.LastExcess <= 0)
                return;

            int bonus = _session.LastExcess * _session.Config.ExcessBonus;
            Vector2 local = CanvasPositionOf(_budgetRect) + new Vector2(0f, -150f);
            SpawnFloating("+" + bonus + " " + Loc.Get("game.bonus"), local, 70, scoreColor);
        }

        private void OnTutorialCompleted()
        {
            _suppressCelebration = true;
            SpawnFloating(Loc.Get("tutorial.ready"), CanvasPositionOf(_budgetRect) + new Vector2(0f, -170f), 100, gainAccent);
        }

        private void OnBoardClearFinished(ReleaseResult result)
        {
            if (_lessonPending)
            {
                _lessonPending = false;
                StartCoroutine(LessonRoutine());
                return;
            }

            if (result.RoundComplete && !result.GameOver && !_suppressCelebration)
                Celebrate();
        }

        // ------------------------------------------------------------------
        // Kutlama yazisi
        // ------------------------------------------------------------------

        /// <summary>
        /// Tur temizlendi. Derece: planlanan cizgi sayisinda veya daha az bitirdiyse MUKEMMEL,
        /// turda kombo yaptiysa HARIKA, degilse SUPER.
        /// </summary>
        private void Celebrate()
        {
            // V2: siradan tur sonu yazisiz; tahta kisa bir parlama yapar, yeni bloklar akar. Nadir anlar ComboHud'da.
            if (_session.IsV2)
            {
                if (_board != null)
                    _board.Celebrate();
                return;
            }

            int planned = _session.Plan != null ? _session.Plan.Strokes.Count : 2;
            string tier = _session.State.Strokes <= planned ? "celebrate.perfect"
                : _roundHadCombo ? "celebrate.excellent"
                : "celebrate.great";

            RoundPalette palette = _board != null ? _board.CurrentPalette : new RoundPalette(scoreColor, costFill);
            _celebrate.text = Loc.GetRandom(tier);
            _celebrate.color = Color.Lerp(palette.light, Color.white, 0.15f);
            _celebrate.GetComponent<Outline>().effectColor = palette.dark;

            Vector2 pos = _board != null ? WorldToCanvas(_board.transform.position) : Vector2.zero;
            _celebrate.rectTransform.anchoredPosition = pos;
            _celebrate.transform.SetAsLastSibling();
            _celebrate.gameObject.SetActive(true);
            _celebrateTime = 0f;

            if (_board != null)
                _board.Celebrate();
        }

        private void UpdateCelebration(float dt)
        {
            if (_celebrateTime < 0f)
                return;

            _celebrateTime += dt;
            float t = _celebrateTime;
            float d = celebrateDuration;
            if (t >= d)
            {
                _celebrateTime = -1f;
                _celebrate.gameObject.SetActive(false);
                return;
            }

            const float popIn = 0.3f;
            float fadeStart = d - 0.3f;
            float scale, angle, alpha = 1f;
            if (t < popIn)
            {
                float k = t / popIn;
                scale = EaseOutBack(k) * 1.1f;
                angle = Mathf.Lerp(-10f, 0f, k);
            }
            else if (t < fadeStart)
            {
                scale = 1.1f - 0.1f * Mathf.Clamp01((t - popIn) / 0.2f) + 0.03f * Mathf.Sin((t - popIn) * 9f);
                angle = Mathf.Sin((t - popIn) * 6f) * 2f;
            }
            else
            {
                float k = (t - fadeStart) / (d - fadeStart);
                scale = 1f + 0.3f * k;
                angle = 0f;
                alpha = 1f - k;
            }

            _celebrate.rectTransform.localScale = Vector3.one * Mathf.Max(0f, scale);
            _celebrate.rectTransform.localRotation = Quaternion.Euler(0f, 0f, angle);
            Color c = _celebrate.color;
            c.a = alpha;
            _celebrate.color = c;
        }

        // ------------------------------------------------------------------
        // Hak anlatimi (ara sahne, dokunarak ilerler)
        // ------------------------------------------------------------------

        private void BuildLesson()
        {
            _lessonRoot = NewRect("Lesson", _canvasRect);
            Stretch(_lessonRoot);
            _lessonGroup = _lessonRoot.gameObject.AddComponent<CanvasGroup>();

            // Hak bolumunun etrafini karartan dort parca (ortada aydinlik bir pencere kalir)
            var dim = new Color(0.03f, 0.02f, 0.1f, 0.86f);
            _lessonDim = new Image[4];
            for (int i = 0; i < 4; i++)
            {
                _lessonDim[i] = NewImage("Dim" + i, _lessonRoot, null, dim);
                _lessonDim[i].raycastTarget = true;
            }

            Image captionBg = NewImage("CaptionPanel", _lessonRoot, ShapeSprites.RoundedRect(0.4f), captionPanelColor);
            captionBg.type = Image.Type.Sliced;
            captionBg.raycastTarget = false;
            Place(captionBg.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(980f, 260f));

            _lessonCaption = NewText("Caption", captionBg.rectTransform, 62, textColor, TextAnchor.MiddleCenter);
            _lessonCaption.horizontalOverflow = HorizontalWrapMode.Wrap;
            _lessonCaption.lineSpacing = 0.85f;
            Stretch(_lessonCaption.rectTransform);
            _lessonCaption.rectTransform.offsetMin = new Vector2(40f, 10f);
            _lessonCaption.rectTransform.offsetMax = new Vector2(-40f, -10f);
            AddShadow(_lessonCaption, 4f);

            _lessonHint = NewText("Hint", _lessonRoot, 48, new Color(1f, 1f, 1f, 0.75f), TextAnchor.MiddleCenter);
            Place(_lessonHint.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(980f, 90f));
            _lessonHint.text = Loc.Get("lesson.tap");

            // Tum ekrana dokunma alani (gorunmez)
            Image tap = NewImage("Tap", _lessonRoot, null, new Color(0f, 0f, 0f, 0f));
            Stretch(tap.rectTransform);
            var tapButton = tap.gameObject.AddComponent<Button>();
            tapButton.transition = Selectable.Transition.None;
            tapButton.onClick.AddListener(OnLessonTap);

            _lessonRoot.gameObject.SetActive(false);
        }

        private void LayoutLessonWindow(out float windowBottom)
        {
            Vector2 canvas = _canvasRect.rect.size;
            Vector2 c = CanvasPositionOf(_budgetRect);
            float hw = Mathf.Min(canvas.x * 0.5f, 380f);
            float hh = 150f;
            float left = -canvas.x * 0.5f, right = canvas.x * 0.5f;
            float bottom = -canvas.y * 0.5f, top = canvas.y * 0.5f;

            SetDim(_lessonDim[0], left, right, c.y + hh, top);
            SetDim(_lessonDim[1], left, right, bottom, c.y - hh);
            SetDim(_lessonDim[2], left, c.x - hw, c.y - hh, c.y + hh);
            SetDim(_lessonDim[3], c.x + hw, right, c.y - hh, c.y + hh);

            windowBottom = c.y - hh;
        }

        private static void SetDim(Image image, float xMin, float xMax, float yMin, float yMax)
        {
            RectTransform r = image.rectTransform;
            r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
            r.pivot = new Vector2(0.5f, 0.5f);
            r.anchoredPosition = new Vector2((xMin + xMax) * 0.5f, (yMin + yMax) * 0.5f);
            r.sizeDelta = new Vector2(Mathf.Max(0f, xMax - xMin), Mathf.Max(0f, yMax - yMin));
        }

        private void SetLessonCaption(string key)
        {
            _lessonKey = key;
            _lessonCaption.text = Loc.Get(key);
        }

        private IEnumerator LessonRoutine()
        {
            _lessonActive = true;
            _lessonBudget = _lessonBefore;

            LayoutLessonWindow(out float windowBottom);
            ((RectTransform)_lessonCaption.transform.parent).anchoredPosition = new Vector2(0f, windowBottom - 200f);
            _lessonHint.rectTransform.anchoredPosition = new Vector2(0f, windowBottom - 400f);
            _lessonHint.gameObject.SetActive(false);
            _costBadge.SetVisible(false);
            _gainBadge.SetVisible(false);
            _lessonRoot.gameObject.SetActive(true);

            // 1) Hak nedir
            SetLessonCaption("lesson.intro");
            yield return FadeLesson(0f, 1f, 0.3f);
            yield return WaitForLessonTap();

            // 2) Cizmek hak harcar
            SetLessonCaption("lesson.cost");
            _costBadge.SetText("-" + _lessonCost);
            _costBadge.SetVisible(true);
            yield return new WaitForSecondsRealtime(0.45f);
            for (int i = 0; i < _lessonCost; i++)
            {
                _lessonBudget--;
                _budgetPunch = 1f;
                _budgetFlash = costAccent;
                LessonTick?.Invoke(_lessonBudget, false);
                yield return new WaitForSecondsRealtime(0.3f);
            }
            yield return WaitForLessonTap();

            // 3) Patlayan blok hak kazandirir
            SetLessonCaption("lesson.gain");
            _gainBadge.SetText("+" + _lessonGain);
            _gainBadge.SetVisible(true);
            yield return new WaitForSecondsRealtime(0.45f);
            for (int i = 0; i < _lessonGain; i++)
            {
                _lessonBudget++;
                _budgetPunch = 1f;
                _budgetFlash = gainAccent;
                LessonTick?.Invoke(_lessonBudget, true);
                yield return new WaitForSecondsRealtime(0.3f);
            }
            yield return WaitForLessonTap();

            // 4) Hedef
            SetLessonCaption("lesson.goal");
            yield return WaitForLessonTap();

            yield return FadeLesson(1f, 0f, 0.25f);
            _lessonRoot.gameObject.SetActive(false);
            _lessonActive = false;
            _lessonKey = null;
            _displayedCost = int.MinValue;
            _displayedGain = int.MinValue;
            _costBadge.Rect.localScale = Vector3.one;
            _gainBadge.Rect.localScale = Vector3.one;
        }

        private IEnumerator WaitForLessonTap()
        {
            yield return new WaitForSecondsRealtime(0.35f); // yanlislikla cift dokunusla adim atlanmasin
            _lessonHint.text = Loc.Get("lesson.tap");
            _lessonHint.gameObject.SetActive(true);
            _lessonTapped = false;
            _lessonWaiting = true;
            while (!_lessonTapped)
                yield return null;
            _lessonWaiting = false;
            _lessonHint.gameObject.SetActive(false);
        }

        private void OnLessonTap()
        {
            if (!_lessonWaiting)
                return;
            _lessonTapped = true;
            ButtonClicked?.Invoke();
        }

        private IEnumerator FadeLesson(float from, float to, float duration)
        {
            float t = 0f;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                _lessonGroup.alpha = Mathf.Lerp(from, to, t / duration);
                yield return null;
            }
            _lessonGroup.alpha = to;
        }

        // ------------------------------------------------------------------
        // Ucan yazilar
        // ------------------------------------------------------------------

        private sealed class FloatingText
        {
            public Text Text;
            public Color Color;
            public Vector2 Start;
            public float Age;
            public bool Active;
        }

        private void SpawnFloating(string content, Vector2 canvasPos, int size, Color color)
        {
            FloatingText ft = null;
            foreach (FloatingText f in _floating)
            {
                if (!f.Active)
                {
                    ft = f;
                    break;
                }
            }
            if (ft == null)
            {
                Text text = NewText("Floating", _canvasRect, size, color, TextAnchor.MiddleCenter);
                text.rectTransform.sizeDelta = new Vector2(900f, 200f);
                AddShadow(text, 5f);
                ft = new FloatingText { Text = text };
                _floating.Add(ft);
            }

            ft.Text.text = content;
            ft.Text.fontSize = size;
            ft.Color = color;
            ft.Start = canvasPos;
            ft.Age = 0f;
            ft.Active = true;
            ft.Text.gameObject.SetActive(true);
            ft.Text.transform.SetAsLastSibling();
        }

        private void UpdateFloating(float dt)
        {
            foreach (FloatingText ft in _floating)
            {
                if (!ft.Active)
                    continue;

                ft.Age += dt;
                float k = ft.Age / FloatDuration;
                if (k >= 1f)
                {
                    ft.Active = false;
                    ft.Text.gameObject.SetActive(false);
                    continue;
                }

                float rise = 1f - (1f - k) * (1f - k);
                ft.Text.rectTransform.anchoredPosition = ft.Start + new Vector2(0f, 140f * rise);
                float pop = k < 0.15f ? Mathf.Lerp(0.4f, 1.15f, k / 0.15f) : Mathf.Lerp(1.15f, 1f, (k - 0.15f) / 0.85f);
                ft.Text.rectTransform.localScale = Vector3.one * pop;
                Color c = ft.Color;
                c.a = k < 0.6f ? 1f : 1f - (k - 0.6f) / 0.4f;
                ft.Text.color = c;
            }
        }

        // ------------------------------------------------------------------
        // Yardimcilar
        // ------------------------------------------------------------------

        // Tahtanin ustundeki dikey dizilim (canvas birimi): hak tahtanin hemen ustunde, puan (arkasinda kombo karesiyle) onun ustunde.
        private const float StackBudgetGap = 124f;
        private const float StackScoreGap = 205f;

        /// <summary>Tahta merkezi (canvas koordinati).</summary>
        public Vector2 BoardCenterCanvas => _board != null ? WorldToCanvas(_board.transform.position) : Vector2.zero;

        /// <summary>Puan, hak ve rozetleri tahtanin ustune orantili dizer: birbirine binmez, puanin arkasindaki kombo karesine yer kalir.</summary>
        private void LayoutTopStack()
        {
            if (_board == null || _canvasRect == null || _safeArea == null || _scoreText == null || _budgetText == null)
                return;

            Vector2 top = WorldToCanvas(_board.transform.position + _board.transform.up * _board.HalfExtent);
            float budgetY = top.y + StackBudgetGap;
            float scoreY = budgetY + StackScoreGap;

            PlaceCanvas(_scoreText.rectTransform, new Vector2(top.x, scoreY));
            PlaceCanvas(_budgetRect, new Vector2(top.x, budgetY));
            PlaceCanvas(_costBadge.Rect, new Vector2(top.x - 185f, budgetY - 4f));
            PlaceCanvas(_gainBadge.Rect, new Vector2(top.x + 185f, budgetY - 4f));
        }

        private void PlaceCanvas(RectTransform rect, Vector2 canvasPoint)
        {
            Vector3 world = _canvasRect.TransformPoint(new Vector3(canvasPoint.x, canvasPoint.y, 0f));
            Vector3 local = _safeArea.InverseTransformPoint(world);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(local.x, local.y) - _safeArea.rect.center;
        }

        private Vector2 WorldToCanvas(Vector3 world)
        {
            Camera cam = _board != null ? _board.TargetCamera : Camera.main;
            if (cam == null)
                return Vector2.zero;

            Vector3 screen = cam.WorldToScreenPoint(world);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvasRect, screen, null, out Vector2 local);
            return local;
        }

        private Vector2 CanvasPositionOf(RectTransform rect)
        {
            Vector2 screen = RectTransformUtility.WorldToScreenPoint(null, rect.position);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvasRect, screen, null, out Vector2 local);
            return local;
        }

        private void ApplySafeArea()
        {
            _appliedSafeArea = Screen.safeArea;
            if (Screen.width <= 0 || Screen.height <= 0)
                return;

            _safeArea.anchorMin = new Vector2(_appliedSafeArea.xMin / Screen.width, _appliedSafeArea.yMin / Screen.height);
            _safeArea.anchorMax = new Vector2(_appliedSafeArea.xMax / Screen.width, _appliedSafeArea.yMax / Screen.height);
        }

        private static float EaseOutBack(float x)
        {
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            float p = x - 1f;
            return 1f + c3 * p * p * p + c1 * p * p;
        }

        private static void AddShadow(Text text, float distance)
        {
            var shadow = text.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.4f);
            shadow.effectDistance = new Vector2(0f, -distance);
        }

        private static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        private Text NewText(string name, Transform parent, int size, Color color, TextAnchor anchor)
        {
            RectTransform rect = NewRect(name, parent);
            var text = rect.gameObject.AddComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.color = color;
            text.alignment = anchor;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            return text;
        }

        private static Image NewImage(string name, Transform parent, Sprite sprite, Color color)
        {
            RectTransform rect = NewRect(name, parent);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            return image;
        }

        private static void Place(RectTransform rect, Vector2 anchor, Vector2 pivot, Vector2 offset, Vector2 size)
        {
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.anchoredPosition = offset;
            rect.sizeDelta = size;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        /// <summary>Koyu dolgulu, renkli cerceveli ve ayni renkte yazili rozet (-3 / +3).</summary>
        private sealed class Badge
        {
            public readonly RectTransform Rect;
            private readonly Text _text;

            public Badge(GameHud hud, Transform parent, string name, Color fill, Color accent, int fontSize, Vector2 size)
            {
                float radius = size.y * 0.24f / 100f;
                float border = Mathf.Max(6f, size.y * 0.09f);

                Image outer = NewImage(name, parent, ShapeSprites.RoundedRect(radius), accent);
                outer.type = Image.Type.Sliced;
                outer.raycastTarget = false;
                Rect = outer.rectTransform;

                Image inner = NewImage("Fill", Rect, ShapeSprites.RoundedRect(Mathf.Max(0.01f, radius - border / 100f)), fill);
                inner.type = Image.Type.Sliced;
                inner.raycastTarget = false;
                Stretch(inner.rectTransform);
                inner.rectTransform.offsetMin = new Vector2(border, border);
                inner.rectTransform.offsetMax = new Vector2(-border, -border);

                _text = hud.NewText("Label", Rect, fontSize, accent, TextAnchor.MiddleCenter);
                Stretch(_text.rectTransform);
                _text.rectTransform.anchoredPosition = new Vector2(0f, 2f);
            }

            public void SetText(string value)
            {
                _text.text = value;
            }

            public void SetVisible(bool visible)
            {
                if (Rect.gameObject.activeSelf != visible)
                    Rect.gameObject.SetActive(visible);
            }
        }
    }
}
