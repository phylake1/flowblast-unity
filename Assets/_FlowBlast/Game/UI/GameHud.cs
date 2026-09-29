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
    /// Oyun ici arayuz (uGUI). Tum ogeler kodla olusturulur; Inspector'dan sadece font, ikonlar,
    /// renkler ve dikey yerlesim oranlari ayarlanir.
    ///
    /// Yerlesim (yukaridan asagi): tac + en iyi skor | disli, sari anlik skor, beyaz hak sayisi
    /// ve yaninda cizim sirasinda beliren -N (harcanacak) / +N (geri kazanilacak) rozetleri.
    /// Cizerken parmagi takip eden -N balonu cikar.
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

        [Header("Dikey yerlesim (ekranin ustunden, yukseklige oran)")]
        [SerializeField, Range(0f, 1f)] private float topRowY = 0.085f;
        [SerializeField, Range(0f, 1f)] private float scoreY = 0.21f;
        [SerializeField, Range(0f, 1f)] private float budgetY = 0.33f;

        [Header("Parmak balonu")]
        [Tooltip("Balonun parmagin ne kadar ustunde duracagi (canvas birimi).")]
        [SerializeField] private float popupOffset = 170f;

        private const float ReferenceWidth = 1080f;
        private const float ReferenceHeight = 2340f;
        private const float FloatDuration = 0.95f;

        private GameSession _session;
        private GameBootstrap _bootstrap;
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
        private GameObject _menu;
        private GameObject _gameOver;
        private Text _gameOverScore;
        private Text _gameOverRecord;
        private Text _tutorialCaption;
        private int _captionStep = int.MinValue;

        private static readonly string[] TutorialCaptions =
        {
            "Parlayan kutuların üzerinden çiz ve satırı doldur",
            "Patlayan her blok sana hak kazandırır",
            "Çizgi hakkından düşer. Hakkın bitmeden tahtayı temizle!"
        };

        private float _shownScore;
        private int _displayedScore = int.MinValue;
        private int _displayedBest = int.MinValue;
        private int _displayedBudget = int.MinValue;
        private int _displayedCost = int.MinValue;
        private int _displayedGain = int.MinValue;
        private int _lastBudget = int.MinValue;
        private float _budgetPunch;
        private Color _budgetFlash;
        private readonly List<FloatingText> _floating = new List<FloatingText>();

        public bool IsMenuOpen => _menu != null && _menu.activeSelf;

        /// <summary>Bir arayuz butonuna basildi (ses ve titresim icin).</summary>
        public event Action ButtonClicked;

        /// <summary>Hak anlatimi sirasinda hak sayisi bir adim degisti (yeni deger, artti mi).</summary>
        public event Action<int, bool> LessonTick;

        /// <summary>Hak anlatimi (ara sahne) suruyor; bu sirada cizim yapilmaz.</summary>
        public bool IsLessonActive => _lessonActive;

        private RectTransform _lessonRoot;
        private CanvasGroup _lessonGroup;
        private Image[] _lessonDim;
        private Text _lessonCaption;
        private Text _lessonHint;
        private bool _lessonActive;
        private bool _lessonReady;
        private int _lessonBudget;
        private bool _lessonPending;
        private int _lessonBefore;
        private int _lessonCost;
        private int _lessonGain;

        private sealed class SwitchView
        {
            public Image Track;
            public RectTransform Knob;
            public Func<bool> Get;
            public float Position;
        }

        private readonly List<SwitchView> _switches = new List<SwitchView>();
        private static readonly Color SwitchOff = new Color(0.36f, 0.33f, 0.55f);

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
        }

        private void OnDestroy()
        {
            Unbind();
        }

        private void Unbind()
        {
            if (_session == null)
                return;

            _session.Released -= OnReleased;
            _session.RoundStarted -= OnRoundStarted;
            _session.TutorialCompleted -= OnTutorialCompleted;
            if (_board != null)
                _board.ClearFinished -= OnBoardClearFinished;
            _session = null;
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
            gearButton.onClick.AddListener(() => { ButtonClicked?.Invoke(); SetMenuOpen(!IsMenuOpen); });

            // Anlik skor
            _scoreText = NewText("Score", _safeArea, 190, scoreColor, TextAnchor.MiddleCenter);
            Place(_scoreText.rectTransform, new Vector2(0.5f, 1f - scoreY), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1000f, 240f));

            // Hak ve rozetler
            _budgetText = NewText("Budget", _safeArea, 150, textColor, TextAnchor.MiddleCenter);
            _budgetRect = _budgetText.rectTransform;
            Place(_budgetRect, new Vector2(0.5f, 1f - budgetY), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(300f, 200f));

            _costBadge = new Badge(this, _safeArea, "Cost", costFill, costAccent, 58, new Vector2(118f, 90f));
            Place(_costBadge.Rect, new Vector2(0.5f, 1f - budgetY), new Vector2(0.5f, 0.5f), new Vector2(-185f, -4f), new Vector2(118f, 90f));

            _gainBadge = new Badge(this, _safeArea, "Gain", gainFill, gainAccent, 58, new Vector2(118f, 90f));
            Place(_gainBadge.Rect, new Vector2(0.5f, 1f - budgetY), new Vector2(0.5f, 0.5f), new Vector2(185f, -4f), new Vector2(118f, 90f));

            // Parmagi takip eden balon (guvenli alan disinda, tum canvas'ta serbest)
            _popup = new Badge(this, _canvasRect, "FingerPopup", costFill, costAccent, 92, new Vector2(190f, 140f));
            Place(_popup.Rect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(190f, 140f));

            _tutorialCaption = NewText("TutorialCaption", _safeArea, 50, textColor, TextAnchor.MiddleCenter);
            _tutorialCaption.horizontalOverflow = HorizontalWrapMode.Wrap;
            Place(_tutorialCaption.rectTransform, new Vector2(0.5f, 0.085f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(920f, 170f));
            _tutorialCaption.gameObject.SetActive(false);

            BuildGameOver();
            BuildLesson();
            BuildMenu();

            _costBadge.SetVisible(false);
            _gainBadge.SetVisible(false);
            _popup.SetVisible(false);
        }

        private void BuildGameOver()
        {
            Image overlay = NewImage("GameOver", _canvasRect, null, new Color(0.05f, 0.03f, 0.15f, 0.72f));
            Stretch(overlay.rectTransform);
            overlay.raycastTarget = false; // dokunus tahtaya gecsin: dokununca yeni oyun
            _gameOver = overlay.gameObject;

            Text title = NewText("Title", overlay.rectTransform, 120, textColor, TextAnchor.MiddleCenter);
            Place(title.rectTransform, new Vector2(0.5f, 0.6f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1000f, 160f));
            title.text = "Oyun bitti";

            _gameOverScore = NewText("FinalScore", overlay.rectTransform, 170, scoreColor, TextAnchor.MiddleCenter);
            Place(_gameOverScore.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1000f, 220f));

            _gameOverRecord = NewText("Record", overlay.rectTransform, 70, gainAccent, TextAnchor.MiddleCenter);
            Place(_gameOverRecord.rectTransform, new Vector2(0.5f, 0.42f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1000f, 110f));
            _gameOverRecord.text = "Yeni rekor!";

            Text hint = NewText("Hint", overlay.rectTransform, 52, new Color(1f, 1f, 1f, 0.7f), TextAnchor.MiddleCenter);
            Place(hint.rectTransform, new Vector2(0.5f, 0.3f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1000f, 90f));
            hint.text = "Tekrar oynamak için dokun";

            _gameOver.SetActive(false);
        }

        private void BuildMenu()
        {
            Image blocker = NewImage("Menu", _canvasRect, null, new Color(0.05f, 0.03f, 0.15f, 0.75f));
            Stretch(blocker.rectTransform);
            blocker.raycastTarget = true; // menu acikken tahtaya dokunulmasin
            _menu = blocker.gameObject;

            Image panel = NewImage("Panel", blocker.rectTransform, ShapeSprites.RoundedRect(0.4f), panelColor);
            panel.type = Image.Type.Sliced;
            Place(panel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(820f, 1180f));

            Text title = NewText("Title", panel.rectTransform, 84, textColor, TextAnchor.MiddleCenter);
            Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(740f, 130f));
            title.text = "Ayarlar";

            AddToggleRow(panel.rectTransform, "Ses", -250f, () => GameSettings.SoundEnabled, v => GameSettings.SoundEnabled = v);
            AddToggleRow(panel.rectTransform, "Titreşim", -400f, () => GameSettings.HapticsEnabled, v => GameSettings.HapticsEnabled = v);

            Image divider = NewImage("Divider", panel.rectTransform, null, new Color(1f, 1f, 1f, 0.1f));
            divider.raycastTarget = false;
            Place(divider.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -500f), new Vector2(660f, 4f));

            AddMenuButton(panel.rectTransform, "Yeni oyun", -620f, () => { SetMenuOpen(false); _bootstrap.NewGame(false); });
            AddMenuButton(panel.rectTransform, "Nasıl oynanır", -810f, () => { SetMenuOpen(false); _bootstrap.NewGame(true); });
            AddMenuButton(panel.rectTransform, "Kapat", -1000f, () => SetMenuOpen(false));

            _menu.SetActive(false);
        }

        /// <summary>Solda yazi, sagda kaydirmali acik/kapali anahtari olan satir.</summary>
        private void AddToggleRow(RectTransform parent, string label, float y, Func<bool> get, Action<bool> set)
        {
            Text text = NewText(label, parent, 64, textColor, TextAnchor.MiddleLeft);
            Place(text.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, 0.5f), new Vector2(-320f, y), new Vector2(420f, 120f));
            text.text = label;

            Image track = NewImage(label + " Switch", parent, ShapeSprites.RoundedRect(0.44f), SwitchOff);
            track.type = Image.Type.Sliced;
            Place(track.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(235f, y), new Vector2(170f, 92f));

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

        private void AddMenuButton(RectTransform parent, string label, float y, Action onClick)
        {
            Image bg = NewImage(label, parent, ShapeSprites.RoundedRect(0.3f), buttonColor);
            bg.type = Image.Type.Sliced;
            Place(bg.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, y), new Vector2(640f, 150f));

            var button = bg.gameObject.AddComponent<Button>();
            ColorBlock colors = button.colors;
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f);
            button.colors = colors;
            button.onClick.AddListener(() => { ButtonClicked?.Invoke(); onClick(); });

            Text text = NewText("Label", bg.rectTransform, 56, textColor, TextAnchor.MiddleCenter);
            Stretch(text.rectTransform);
            text.text = label;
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
        // Her kare
        // ------------------------------------------------------------------

        private void Update()
        {
            UpdateSwitches(Time.unscaledDeltaTime);

            if (_session == null || _session.State == null || _canvasRect == null)
                return;

            if (Screen.safeArea != _appliedSafeArea)
                ApplySafeArea();

            GameState st = _session.State;

            // Skor yuvarlanarak artar
            float speed = Mathf.Max(1f, Mathf.Abs(st.Score - _shownScore)) * 8f;
            _shownScore = st.Score < _shownScore ? st.Score : Mathf.MoveTowards(_shownScore, st.Score, speed * Time.deltaTime);
            SetNumber(_scoreText, ref _displayedScore, Mathf.RoundToInt(_shownScore), null);
            SetNumber(_bestText, ref _displayedBest, Mathf.Max(_session.Best, st.Score), null);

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
            SetNumber(_budgetText, ref _displayedBudget, _lessonActive ? _lessonBudget : st.Budget, null);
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

            bool over = _session.IsOver;
            if (_gameOver.activeSelf != over)
            {
                _gameOver.SetActive(over);
                if (over)
                {
                    SetMenuOpen(false);
                    _gameOverScore.text = st.Score.ToString();
                    _gameOverRecord.gameObject.SetActive(_session.NewBest);
                }
            }
        }

        private static void SetNumber(Text text, ref int displayed, int value, string prefix)
        {
            if (displayed == value)
                return;
            displayed = value;
            text.text = prefix == null ? value.ToString() : prefix + value;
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

        // ------------------------------------------------------------------
        // Olaylar
        // ------------------------------------------------------------------

        private void OnReleased(ReleaseResult result)
        {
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
            SpawnFloating("+" + result.Gained, local, 120, scoreColor);
            if (result.IsCombo)
                SpawnFloating("KOMBO x" + _session.Config.ComboMultiplier, local + new Vector2(0f, -130f), 80, textColor);
        }

        // ------------------------------------------------------------------
        // Hak anlatimi (ara sahne)
        // ------------------------------------------------------------------

        private void BuildLesson()
        {
            _lessonRoot = NewRect("Lesson", _canvasRect);
            Stretch(_lessonRoot);
            _lessonGroup = _lessonRoot.gameObject.AddComponent<CanvasGroup>();

            // Hak bolumunun etrafini karartan dort parca (ortada aydinlik bir pencere kalir)
            var dim = new Color(0.03f, 0.02f, 0.1f, 0.84f);
            _lessonDim = new Image[4];
            for (int i = 0; i < 4; i++)
            {
                _lessonDim[i] = NewImage("Dim" + i, _lessonRoot, null, dim);
                _lessonDim[i].raycastTarget = true;
            }

            _lessonCaption = NewText("Caption", _lessonRoot, 58, textColor, TextAnchor.MiddleCenter);
            _lessonCaption.horizontalOverflow = HorizontalWrapMode.Wrap;
            Place(_lessonCaption.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(920f, 220f));

            _lessonHint = NewText("Hint", _lessonRoot, 44, new Color(1f, 1f, 1f, 0.7f), TextAnchor.MiddleCenter);
            Place(_lessonHint.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(920f, 90f));

            // Tum ekrana dokunma alani (gorunmez)
            Image tap = NewImage("Tap", _lessonRoot, null, new Color(0f, 0f, 0f, 0f));
            Stretch(tap.rectTransform);
            var tapButton = tap.gameObject.AddComponent<Button>();
            tapButton.transition = Selectable.Transition.None;
            tapButton.onClick.AddListener(OnLessonTap);

            _lessonRoot.gameObject.SetActive(false);
        }

        private void OnBoardClearFinished(ReleaseResult result)
        {
            if (!_lessonPending)
                return;

            _lessonPending = false;
            StartCoroutine(LessonRoutine());
        }

        /// <summary>Hak bolumunu cevreleyecek sekilde karartma parcalarini yerlestirir.</summary>
        private void LayoutLessonWindow(out float windowBottom)
        {
            Vector2 canvas = _canvasRect.rect.size;
            Vector2 c = CanvasPositionOf(_budgetRect);
            float hw = Mathf.Min(canvas.x * 0.5f, 380f);
            float hh = 150f;
            float left = -canvas.x * 0.5f, right = canvas.x * 0.5f;
            float bottom = -canvas.y * 0.5f, top = canvas.y * 0.5f;

            SetDim(_lessonDim[0], left, right, c.y + hh, top);        // ust
            SetDim(_lessonDim[1], left, right, bottom, c.y - hh);     // alt
            SetDim(_lessonDim[2], left, c.x - hw, c.y - hh, c.y + hh); // sol
            SetDim(_lessonDim[3], c.x + hw, right, c.y - hh, c.y + hh); // sag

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

        private IEnumerator LessonRoutine()
        {
            _lessonActive = true;
            _lessonReady = false;
            _lessonBudget = _lessonBefore;

            LayoutLessonWindow(out float windowBottom);
            _lessonCaption.rectTransform.anchoredPosition = new Vector2(0f, windowBottom - 150f);
            _lessonHint.rectTransform.anchoredPosition = new Vector2(0f, windowBottom - 320f);
            _lessonHint.gameObject.SetActive(false);
            _costBadge.SetVisible(false);
            _gainBadge.SetVisible(false);
            _lessonRoot.gameObject.SetActive(true);

            _lessonCaption.text = "Bu sayı senin hakkın: en fazla bu kadar kutu çizebilirsin";
            yield return FadeLesson(0f, 1f, 0.3f);
            yield return new WaitForSecondsRealtime(1.6f);

            _lessonCaption.text = "Çizdiğin her kutu hakkından 1 düşer";
            _costBadge.SetText("-" + _lessonCost);
            _costBadge.SetVisible(true);
            yield return new WaitForSecondsRealtime(0.6f);
            for (int i = 0; i < _lessonCost; i++)
            {
                _lessonBudget--;
                _budgetPunch = 1f;
                _budgetFlash = costAccent;
                LessonTick?.Invoke(_lessonBudget, false);
                yield return new WaitForSecondsRealtime(0.25f);
            }
            yield return new WaitForSecondsRealtime(0.8f);

            _lessonCaption.text = "Patlayan her blok sana 1 hak geri verir";
            _gainBadge.SetText("+" + _lessonGain);
            _gainBadge.SetVisible(true);
            yield return new WaitForSecondsRealtime(0.6f);
            for (int i = 0; i < _lessonGain; i++)
            {
                _lessonBudget++;
                _budgetPunch = 1f;
                _budgetFlash = gainAccent;
                LessonTick?.Invoke(_lessonBudget, true);
                yield return new WaitForSecondsRealtime(0.25f);
            }
            yield return new WaitForSecondsRealtime(0.8f);

            _lessonCaption.text = "Hakkın bitmeden tahtayı temizlemeye çalış!";
            _lessonHint.text = "Devam etmek için dokun";
            _lessonHint.gameObject.SetActive(true);
            _lessonReady = true;
        }

        private void OnLessonTap()
        {
            if (!_lessonReady)
                return;

            _lessonReady = false;
            ButtonClicked?.Invoke();
            StartCoroutine(CloseLesson());
        }

        private IEnumerator CloseLesson()
        {
            yield return FadeLesson(1f, 0f, 0.25f);
            _lessonRoot.gameObject.SetActive(false);
            _lessonActive = false;
            _displayedCost = int.MinValue;
            _displayedGain = int.MinValue;
            _costBadge.Rect.localScale = Vector3.one;
            _gainBadge.Rect.localScale = Vector3.one;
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

        private void UpdateTutorialCaption()
        {
            int step = _session.TutorialActive ? _session.TutorialStep : -1;
            if (step == _captionStep)
                return;

            _captionStep = step;
            bool show = step >= 0 && step < TutorialCaptions.Length;
            _tutorialCaption.gameObject.SetActive(show);
            if (show)
                _tutorialCaption.text = TutorialCaptions[step];
        }

        private void OnTutorialCompleted()
        {
            SpawnFloating("Hazırsın!", CanvasPositionOf(_budgetRect) + new Vector2(0f, -170f), 96, gainAccent);
        }

        private void OnRoundStarted()
        {
            if (_session.LastExcess <= 0)
                return;

            int bonus = _session.LastExcess * _session.Config.ExcessBonus;
            Vector2 local = CanvasPositionOf(_budgetRect) + new Vector2(0f, -150f);
            SpawnFloating("+" + bonus + " bonus", local, 70, scoreColor);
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
                var shadow = text.gameObject.AddComponent<Shadow>();
                shadow.effectColor = new Color(0f, 0f, 0f, 0.35f);
                shadow.effectDistance = new Vector2(5f, -5f);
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
