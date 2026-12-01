using System;
using System.Collections.Generic;
using FlowBlast.Core;
using UnityEngine;
using UnityEngine.UI;

namespace FlowBlast.Game
{
    /// <summary>
    /// Oyun sonu ekrani, iki asamali:
    ///  1. "Devam et?" - hak bitince odullu reklamla +N hak (oyun basina 1 kez). 5 saniyelik geri sayim halkasi;
    ///     sure dolarsa ya da "Hayir, tesekkurler" denirse 2. asamaya gecer. Reklam hazir degilse bu asama atlanir.
    ///  2. "Oyun bitti" - skor 0'dan sayarak gelir; rekor kirildiysa konfeti ve "Yeni rekor!", kirilmadiysa
    ///     rekora kalan puan. "Tekrar Oyna" (gecis reklami kurali GameBootstrap'ta) ve "Ana Menu".
    /// GameHud'un canvas'ina kendi katmanini ekler; menu ve dersler bu katmanin ustunde kalir.
    /// </summary>
    public sealed class GameOverPanel : MonoBehaviour
    {
        [Header("Renkler")]
        [SerializeField] private Color dimColor = new Color(0.04f, 0.02f, 0.12f, 0.8f);
        [SerializeField] private Color cardColor = new Color(0.141f, 0.11f, 0.361f);
        [SerializeField] private Color cardEdge = new Color(0.3f, 0.25f, 0.62f);
        [SerializeField] private Color accent = new Color(1f, 0.91f, 0.165f);
        [SerializeField] private Color green = new Color(0.36f, 0.78f, 0.3f);
        [SerializeField] private Color greenShade = new Color(0.2f, 0.52f, 0.16f);
        [SerializeField] private Color teal = new Color(0.36f, 0.78f, 0.86f);
        [SerializeField] private Color tealShade = new Color(0.2f, 0.52f, 0.6f);
        [SerializeField] private Color secondary = new Color(0.227f, 0.2f, 0.502f);
        [SerializeField] private Color secondaryShade = new Color(0.15f, 0.12f, 0.36f);
        [SerializeField] private Color textColor = Color.white;
        [SerializeField] private Color mutedColor = new Color(1f, 1f, 1f, 0.7f);

        [Header("Davranis")]
        [SerializeField, Min(1f)] private float countdown = 5f;
        [SerializeField, Min(0.1f)] private float countUpDuration = 0.9f;
        [Tooltip("Hak bitince oyun sonu ekrani acilmadan once beklenecek sure (son patlama gorunsun).")]
        [SerializeField, Min(0f)] private float openDelay = 0.6f;

        private enum Stage { Hidden, Waiting, Continue, Watching, Results }

        private GameSession _session;
        private GameHud _hud;
        private IAdService _ads;
        private Action _playAgain;
        private Action _home;
        private Font _font;

        private RectTransform _root;
        private CanvasGroup _rootGroup;
        private RectTransform _continueCard;
        private RectTransform _resultsCard;
        private Image _ring;
        private Text _ringText;
        private Text _bonusText;
        private Text _scoreText;
        private Text _bestText;
        private Text _recordText;
        private Text _hintText;
        private Image _crown;

        private Stage _stage = Stage.Hidden;
        private float _time;
        private float _fade;
        private int _bonus;
        private int _finalScore;
        private bool _newBest;
        private int _shownScore = -1;
        private readonly List<Confetti> _confetti = new List<Confetti>();

        private sealed class Confetti
        {
            public Image Image;
            public Vector2 Pos;
            public Vector2 Vel;
            public float Spin;
            public float Age;
            public float Life;
            public bool Active;
        }

        private static readonly Color[] ConfettiColors =
        {
            new Color(1f, 0.36f, 0.45f), new Color(1f, 0.71f, 0.28f), new Color(1f, 0.88f, 0.3f),
            new Color(0.37f, 0.88f, 0.54f), new Color(0.25f, 0.82f, 0.88f), new Color(0.36f, 0.55f, 1f),
            new Color(0.69f, 0.42f, 1f), new Color(1f, 0.48f, 0.85f)
        };

        public bool IsVisible => _stage != Stage.Hidden && _stage != Stage.Waiting;

        public void Bind(GameSession session, GameHud hud, IAdService ads, Action playAgain, Action home)
        {
            _session = session;
            _hud = hud;
            _ads = ads;
            _playAgain = playAgain;
            _home = home;

            if (_root == null && hud != null)
                Build(hud);

            Loc.Changed -= OnLanguageChanged;
            Loc.Changed += OnLanguageChanged;
        }

        private void OnDestroy()
        {
            Loc.Changed -= OnLanguageChanged;
        }

        private void OnLanguageChanged()
        {
            RefreshTexts();
        }

        // ------------------------------------------------------------------
        // Kurulum
        // ------------------------------------------------------------------

        private void Build(GameHud hud)
        {
            _font = hud.UiFont != null ? hud.UiFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Transform canvas = hud.transform;

            Image dim = NewImage("GameOverPanel", canvas, null, dimColor);
            _root = dim.rectTransform;
            Stretch(_root);
            _rootGroup = dim.gameObject.AddComponent<CanvasGroup>();
            // Menu (ayarlar) ve dersler ustte kalsin: ComboHud'dan sonra, menuden once
            Transform menu = canvas.Find("SafeArea/Menu") ?? canvas.Find("Menu");
            if (menu != null && menu.parent == canvas)
                _root.SetSiblingIndex(menu.GetSiblingIndex());

            BuildContinueCard();
            BuildResultsCard();
            _root.gameObject.SetActive(false);
        }

        private void BuildContinueCard()
        {
            _continueCard = NewCard("ContinueCard", new Vector2(920f, 1040f));

            Text title = NewText("Title", _continueCard, 92, textColor);
            Place(title.rectTransform, new Vector2(0f, 400f), new Vector2(880f, 130f));
            AddShadow(title, 6f);
            title.gameObject.name = "over.outOfMoves";

            // Geri sayim halkasi
            Image ringBack = NewImage("RingBack", _continueCard, ShapeSprites.Circle, new Color(0f, 0f, 0f, 0.25f));
            Place(ringBack.rectTransform, new Vector2(0f, 150f), new Vector2(250f, 250f));
            _ring = NewImage("Ring", _continueCard, ShapeSprites.Circle, accent);
            _ring.type = Image.Type.Filled;
            _ring.fillMethod = Image.FillMethod.Radial360;
            _ring.fillOrigin = (int)Image.Origin360.Top;
            _ring.fillClockwise = false;
            Place(_ring.rectTransform, new Vector2(0f, 150f), new Vector2(250f, 250f));
            Image ringInner = NewImage("RingInner", _continueCard, ShapeSprites.Circle, cardColor);
            Place(ringInner.rectTransform, new Vector2(0f, 150f), new Vector2(200f, 200f));
            _ringText = NewText("Count", _continueCard, 110, accent);
            Place(_ringText.rectTransform, new Vector2(0f, 150f), new Vector2(200f, 200f));

            RectTransform watch = NewButton("Watch", _continueCard, new Vector2(0f, -120f), new Vector2(780f, 200f), green, greenShade, OnWatch);
            Text watchLabel = NewText("over.watchContinue", watch, 66, textColor);
            Place(watchLabel.rectTransform, new Vector2(0f, 30f), new Vector2(760f, 90f));
            AddShadow(watchLabel, 4f);
            _bonusText = NewText("Bonus", watch, 54, new Color(1f, 1f, 0.75f));
            Place(_bonusText.rectTransform, new Vector2(0f, -42f), new Vector2(760f, 70f));
            AddShadow(_bonusText, 3f);

            RectTransform skip = NewRect("Skip", _continueCard);
            Place(skip, new Vector2(0f, -330f), new Vector2(600f, 110f));
            Image skipHit = skip.gameObject.AddComponent<Image>();
            skipHit.color = new Color(0f, 0f, 0f, 0f);
            Button skipButton = skip.gameObject.AddComponent<Button>();
            skipButton.transition = Selectable.Transition.None;
            skipButton.onClick.AddListener(() => { _hud.NotifyButtonClicked(); ShowResults(); });
            Text skipLabel = NewText("over.noThanks", skip, 52, mutedColor);
            Stretch(skipLabel.rectTransform);
        }

        private void BuildResultsCard()
        {
            _resultsCard = NewCard("ResultsCard", new Vector2(920f, 1180f));

            Text title = NewText("game.over", _resultsCard, 100, textColor);
            Place(title.rectTransform, new Vector2(0f, 470f), new Vector2(880f, 140f));
            AddShadow(title, 6f);

            Text scoreLabel = NewText("over.score", _resultsCard, 48, mutedColor);
            Place(scoreLabel.rectTransform, new Vector2(0f, 340f), new Vector2(880f, 70f));

            _scoreText = NewText("Score", _resultsCard, 190, accent);
            Place(_scoreText.rectTransform, new Vector2(0f, 210f), new Vector2(880f, 230f));
            AddShadow(_scoreText, 10f);

            // Rekor satiri: tac + en iyi skor
            RectTransform bestRow = NewRect("BestRow", _resultsCard);
            Place(bestRow, new Vector2(0f, 50f), new Vector2(520f, 110f));
            Image bestBg = bestRow.gameObject.AddComponent<Image>();
            bestBg.sprite = ShapeSprites.RoundedRect(0.5f);
            bestBg.type = Image.Type.Sliced;
            bestBg.color = secondary;
            bestBg.raycastTarget = false;
            _crown = NewImage("Crown", bestRow, _hud.CrownIcon, accent);
            _crown.preserveAspect = true;
            Place(_crown.rectTransform, new Vector2(-150f, 0f), new Vector2(84f, 70f));
            _bestText = NewText("Best", bestRow, 72, textColor);
            Place(_bestText.rectTransform, new Vector2(40f, 0f), new Vector2(360f, 100f));

            _recordText = NewText("Record", _resultsCard, 96, accent);
            Place(_recordText.rectTransform, new Vector2(0f, 50f), new Vector2(880f, 130f));
            AddShadow(_recordText, 6f);

            _hintText = NewText("Hint", _resultsCard, 50, mutedColor);
            Place(_hintText.rectTransform, new Vector2(0f, -70f), new Vector2(880f, 80f));

            RectTransform again = NewButton("PlayAgain", _resultsCard, new Vector2(0f, -250f), new Vector2(780f, 190f), teal, tealShade, OnPlayAgain);
            Text againLabel = NewText("over.playAgain", again, 80, new Color(0.06f, 0.05f, 0.2f));
            Stretch(againLabel.rectTransform);

            RectTransform home = NewButton("Home", _resultsCard, new Vector2(0f, -440f), new Vector2(780f, 140f), secondary, secondaryShade, OnHome);
            Text homeLabel = NewText("over.home", home, 60, textColor);
            Stretch(homeLabel.rectTransform);
        }

        // ------------------------------------------------------------------
        // Her kare
        // ------------------------------------------------------------------

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            UpdateConfetti(dt);

            if (_session == null || _root == null)
                return;

            bool over = _session.State != null && _session.IsOver && !_session.TutorialActive;

            switch (_stage)
            {
                case Stage.Hidden:
                    if (over)
                    {
                        _stage = Stage.Waiting;
                        _time = 0f;
                    }
                    break;

                case Stage.Waiting:
                    if (!over)
                    {
                        _stage = Stage.Hidden;
                        break;
                    }
                    _time += dt;
                    if (_time >= openDelay)
                        Open();
                    break;

                case Stage.Continue:
                    _time += dt;
                    float left = Mathf.Max(0f, countdown - _time);
                    _ring.fillAmount = left / countdown;
                    _ringText.text = Mathf.CeilToInt(left).ToString();
                    if (left <= 0f)
                        ShowResults();
                    break;

                case Stage.Results:
                    if (!over)
                    {
                        Close();
                        break;
                    }
                    _time += dt;
                    float k = Mathf.Clamp01(_time / countUpDuration);
                    int value = Mathf.RoundToInt(_finalScore * (1f - (1f - k) * (1f - k) * (1f - k)));
                    if (value != _shownScore)
                    {
                        _shownScore = value;
                        _scoreText.text = value.ToString();
                    }
                    if (k >= 1f && _newBest && !_recordText.gameObject.activeSelf)
                        Celebrate();
                    break;

                case Stage.Watching:
                    break;
            }

            if (_stage != Stage.Hidden && _stage != Stage.Waiting)
            {
                _fade = Mathf.MoveTowards(_fade, 1f, dt * 5f);
                _rootGroup.alpha = _fade;
                RectTransform card = _stage == Stage.Results ? _resultsCard : _continueCard;
                float s = Mathf.Lerp(0.85f, 1f, EaseOutBack(_fade));
                card.localScale = Vector3.one * s;
            }
        }

        // ------------------------------------------------------------------
        // Asamalar
        // ------------------------------------------------------------------

        private void Open()
        {
            _fade = 0f;
            _root.gameObject.SetActive(true);
            _root.SetAsLastSibling();
            MoveBelowMenu();

            bool offer = _session.CanRevive && _ads != null && _ads.IsRewardedReady;
            if (offer)
                ShowContinue();
            else
                ShowResults();
        }

        private void ShowContinue()
        {
            _stage = Stage.Continue;
            _time = 0f;
            _bonus = _session.ReviveBonus();
            _continueCard.gameObject.SetActive(true);
            _resultsCard.gameObject.SetActive(false);
            RefreshTexts();
            FirebaseService.LogEvent("revive_offer");
        }

        private void ShowResults()
        {
            _stage = Stage.Results;
            _time = 0f;
            _fade = Mathf.Min(_fade, 0.6f);
            _finalScore = _session.State.Score;
            _newBest = _session.NewBest;
            _shownScore = -1;
            _continueCard.gameObject.SetActive(false);
            _resultsCard.gameObject.SetActive(true);
            _recordText.gameObject.SetActive(false);
            RefreshTexts();
        }

        private void Close()
        {
            _stage = Stage.Hidden;
            _root.gameObject.SetActive(false);
        }

        private void Celebrate()
        {
            _recordText.gameObject.SetActive(true);
            _crown.transform.parent.gameObject.SetActive(false);
            SpawnConfetti(70);
            Haptics.Play(HapticType.Success);
        }

        private void OnWatch()
        {
            if (_stage != Stage.Continue || _ads == null)
                return;

            _hud.NotifyButtonClicked();
            _stage = Stage.Watching;
            FirebaseService.LogEvent("revive_accept");
            int bonus = _bonus;
            _ads.ShowRewarded(rewarded =>
            {
                if (rewarded && _session.Revive(bonus))
                {
                    FirebaseService.LogEvent("revive_done");
                    Close();
                    Haptics.Play(HapticType.Success);
                }
                else
                {
                    ShowResults();
                }
            });
        }

        private void OnPlayAgain()
        {
            _hud.NotifyButtonClicked();
            Close();
            _playAgain?.Invoke();
        }

        private void OnHome()
        {
            _hud.NotifyButtonClicked();
            Close();
            _home?.Invoke();
        }

        private void RefreshTexts()
        {
            if (_root == null)
                return;

            foreach (Text t in _root.GetComponentsInChildren<Text>(true))
            {
                string key = t.gameObject.name;
                if (key.Contains("."))
                    t.text = Loc.Get(key);
            }

            if (_bonusText != null)
                _bonusText.text = string.Format(Loc.Get("over.bonusMoves"), _bonus);

            if (_session != null && _session.State != null && _stage == Stage.Results)
            {
                _crown.transform.parent.gameObject.SetActive(!_newBest || !_recordText.gameObject.activeSelf);
                _bestText.text = _session.Best.ToString();
                _recordText.text = Loc.Get("game.newRecord");
                int gap = _session.Best - _finalScore;
                _hintText.text = !_newBest && gap > 0 ? string.Format(Loc.Get("over.toRecord"), gap) : string.Empty;
            }
        }

        private void MoveBelowMenu()
        {
            Transform canvas = _root.parent;
            for (int i = 0; i < canvas.childCount; i++)
            {
                Transform child = canvas.GetChild(i);
                if (child.name == "Menu" || child.name == "Lesson")
                {
                    _root.SetSiblingIndex(Mathf.Max(0, child.GetSiblingIndex()));
                    return;
                }
            }
        }

        // ------------------------------------------------------------------
        // Konfeti
        // ------------------------------------------------------------------

        private void SpawnConfetti(int count)
        {
            float w = _root.rect.width;
            float h = _root.rect.height;
            for (int i = 0; i < count; i++)
            {
                Confetti c = null;
                foreach (Confetti candidate in _confetti)
                {
                    if (!candidate.Active)
                    {
                        c = candidate;
                        break;
                    }
                }
                if (c == null)
                {
                    Image img = NewImage("Confetti", _root, ShapeSprites.Square, Color.white);
                    c = new Confetti { Image = img };
                    _confetti.Add(c);
                }

                c.Image.color = ConfettiColors[UnityEngine.Random.Range(0, ConfettiColors.Length)];
                c.Image.rectTransform.sizeDelta = new Vector2(UnityEngine.Random.Range(18f, 30f), UnityEngine.Random.Range(30f, 50f));
                c.Pos = new Vector2(UnityEngine.Random.Range(-w * 0.5f, w * 0.5f), h * 0.5f + UnityEngine.Random.Range(20f, 400f));
                c.Vel = new Vector2(UnityEngine.Random.Range(-160f, 160f), UnityEngine.Random.Range(-900f, -500f));
                c.Spin = UnityEngine.Random.Range(-540f, 540f);
                c.Age = 0f;
                c.Life = UnityEngine.Random.Range(2.2f, 3.2f);
                c.Active = true;
                c.Image.gameObject.SetActive(true);
                c.Image.rectTransform.SetAsLastSibling();
            }
        }

        private void UpdateConfetti(float dt)
        {
            foreach (Confetti c in _confetti)
            {
                if (!c.Active)
                    continue;
                c.Age += dt;
                if (c.Age >= c.Life)
                {
                    c.Active = false;
                    c.Image.gameObject.SetActive(false);
                    continue;
                }
                c.Pos += c.Vel * dt;
                c.Pos.x += Mathf.Sin(c.Age * 6f + c.Spin) * 60f * dt;
                RectTransform r = c.Image.rectTransform;
                r.anchoredPosition = c.Pos;
                r.localRotation = Quaternion.Euler(0f, 0f, c.Spin * c.Age);
                r.localScale = new Vector3(Mathf.Cos(c.Age * 8f + c.Spin), 1f, 1f);
            }
        }

        // ------------------------------------------------------------------
        // Yardimcilar
        // ------------------------------------------------------------------

        private RectTransform NewCard(string name, Vector2 size)
        {
            Image edge = NewImage(name, _root, ShapeSprites.RoundedRect(0.7f), cardEdge);
            edge.type = Image.Type.Sliced;
            Place(edge.rectTransform, Vector2.zero, size);
            Image fill = NewImage("Fill", edge.rectTransform, ShapeSprites.RoundedRect(0.64f), cardColor);
            fill.type = Image.Type.Sliced;
            Stretch(fill.rectTransform);
            fill.rectTransform.offsetMin = new Vector2(8f, 8f);
            fill.rectTransform.offsetMax = new Vector2(-8f, -8f);
            return edge.rectTransform;
        }

        private RectTransform NewButton(string name, Transform parent, Vector2 pos, Vector2 size, Color face, Color shade, Action onClick)
        {
            // Alttaki koyu katman 3B "basilabilir" gorunum verir
            Image shadow = NewImage(name, parent, ShapeSprites.RoundedRect(0.6f), shade);
            shadow.type = Image.Type.Sliced;
            Place(shadow.rectTransform, pos, size);

            Image top = NewImage("Face", shadow.rectTransform, ShapeSprites.RoundedRect(0.6f), face);
            top.type = Image.Type.Sliced;
            top.raycastTarget = true;
            Stretch(top.rectTransform);
            top.rectTransform.offsetMin = new Vector2(0f, 14f);

            Button button = top.gameObject.AddComponent<Button>();
            ColorBlock colors = button.colors;
            colors.pressedColor = new Color(0.85f, 0.85f, 0.85f);
            button.colors = colors;
            button.onClick.AddListener(() => onClick());
            return top.rectTransform;
        }

        private Text NewText(string name, Transform parent, int size, Color color)
        {
            RectTransform rect = NewRect(name, parent);
            var text = rect.gameObject.AddComponent<Text>();
            text.font = _font;
            text.fontSize = size;
            text.color = color;
            text.alignment = TextAnchor.MiddleCenter;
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
            image.raycastTarget = sprite == null; // sadece arka plan karartmasi dokunusu yutar
            return image;
        }

        private static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        private static void Place(RectTransform rect, Vector2 pos, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = pos;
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

        private static void AddShadow(Text text, float distance)
        {
            var shadow = text.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.4f);
            shadow.effectDistance = new Vector2(0f, -distance);
        }

        private static float EaseOutBack(float x)
        {
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            float p = x - 1f;
            return 1f + c3 * p * p * p + c1 * p * p;
        }
    }
}
