using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace FlowBlast.Game
{
    /// <summary>
    /// Acilis ekrani: logo, BASLA ve AYARLAR butonlari. Tum ogeler kodla olusturulur.
    ///  - Giris: logo yaylanarak buyur, butonlar sirayla asagidan belirir.
    ///  - Bosta: logo hafifce suzulur, butonlar nefes alir gibi buyuyup kuculur.
    ///  - Basinca: butonlar jole gibi ezilip yaylanir (SquishButton).
    ///  - Arka planda oyun renklerinde soluk bloklar yavasca yukselir.
    /// Buton yazilari dile gore degisir (Loc); butonlarin kendi egimleriyle ayni aciyla yazilir.
    /// </summary>
    public sealed class MainMenu : MonoBehaviour
    {
        [Header("Gorseller")]
        [SerializeField] private Sprite logo;
        [SerializeField] private Sprite playButton;
        [SerializeField] private Sprite settingsButton;
        [SerializeField] private Font font;

        [Header("Renkler")]
        [SerializeField] private Color background = new Color(0.086f, 0.063f, 0.247f);
        [SerializeField] private Color playTextColor = new Color(0.082f, 0.451f, 0.22f);
        [SerializeField] private Color settingsTextColor = new Color(0.071f, 0.494f, 0.616f);
        [SerializeField] private Color[] decorationColors =
        {
            new Color(0.871f, 0f, 0.471f), new Color(1f, 0.541f, 0.122f), new Color(0.098f, 0.765f, 0.867f),
            new Color(0.247f, 0.8f, 0.361f), new Color(0.612f, 0.361f, 1f), new Color(0.651f, 0.847f, 0.173f)
        };

        [Header("Yerlesim (ekranin altindan, yukseklige oran)")]
        [SerializeField, Range(0f, 1f)] private float logoY = 0.66f;
        [SerializeField, Range(0f, 1f)] private float playY = 0.37f;
        [SerializeField, Range(0f, 1f)] private float settingsY = 0.255f;
        [SerializeField] private float logoWidth = 860f;
        [SerializeField] private float buttonWidth = 600f;

        [Header("Buton yazilari")]
        [SerializeField] private int labelSize = 96;
        [Tooltip("Buton gorsellerinin egimi (derece). Yazi da ayni aciyla durur.")]
        [SerializeField] private float playTilt = 4.8f;
        [SerializeField] private float settingsTilt = -4.3f;

        [Header("Bosta animasyon")]
        [SerializeField] private float logoFloat = 16f;
        [SerializeField] private float logoFloatSpeed = 1.3f;
        [SerializeField, Range(0f, 0.1f)] private float buttonBreathe = 0.025f;
        [SerializeField] private float buttonBreatheSpeed = 2.4f;

        /// <summary>BASLA'ya basildi.</summary>
        public event Action PlayPressed;

        /// <summary>AYARLAR'a basildi.</summary>
        public event Action SettingsPressed;

        /// <summary>Herhangi bir butona basildi (ses ve titresim icin).</summary>
        public event Action ButtonClicked;

        public bool IsVisible => _root != null && _root.gameObject.activeSelf;

        private const float ReferenceWidth = 1080f;
        private const float ReferenceHeight = 2340f;

        private RectTransform _root;
        private CanvasGroup _group;
        private RectTransform _logo;
        private MenuButton _play;
        private MenuButton _settings;
        private readonly List<Decoration> _decorations = new List<Decoration>();
        private float _time;
        private bool _hiding;

        private sealed class MenuButton
        {
            public RectTransform Rect;
            public Text Label;
            public SquishButton Squish;
            public float AppearDelay;
            public float Phase;
            public string Key;
        }

        private sealed class Decoration
        {
            public RectTransform Rect;
            public float Speed;
            public float Spin;
            public float Sway;
            public float Phase;
        }

        private void Awake()
        {
            Build();
            Loc.Changed += RefreshTexts;
        }

        private void OnDestroy()
        {
            Loc.Changed -= RefreshTexts;
        }

        // ------------------------------------------------------------------
        // Gosterme / gizleme
        // ------------------------------------------------------------------

        public void Show()
        {
            StopAllCoroutines();
            _hiding = false;
            _time = 0f;
            _group.alpha = 1f;
            _group.interactable = true;
            _group.blocksRaycasts = true;
            _root.localScale = Vector3.one;
            _root.gameObject.SetActive(true);
            RefreshTexts();
        }

        public void Hide(Action onHidden = null)
        {
            if (!IsVisible || _hiding)
            {
                onHidden?.Invoke();
                return;
            }
            StartCoroutine(HideRoutine(onHidden));
        }

        private IEnumerator HideRoutine(Action onHidden)
        {
            _hiding = true;
            _group.interactable = false;
            const float duration = 0.28f;
            float t = 0f;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / duration);
                _group.alpha = 1f - k;
                _root.localScale = Vector3.one * (1f + 0.06f * k);
                yield return null;
            }
            _root.gameObject.SetActive(false);
            _group.blocksRaycasts = false;
            _hiding = false;
            onHidden?.Invoke();
        }

        // ------------------------------------------------------------------
        // Kurulum
        // ------------------------------------------------------------------

        private void Build()
        {
            if (font == null)
                font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var canvasGo = new GameObject("MainMenuCanvas", typeof(RectTransform));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 20;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(ReferenceWidth, ReferenceHeight);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0f;
            canvasGo.AddComponent<GraphicRaycaster>();

            _root = NewRect("Root", canvasGo.transform);
            Stretch(_root);
            _group = _root.gameObject.AddComponent<CanvasGroup>();

            var bg = NewImage("Background", _root, null, background);
            Stretch(bg.rectTransform);
            bg.raycastTarget = true; // arkadaki oyuna dokunulmasin

            BuildDecorations();

            var logoImage = NewImage("Logo", _root, logo, Color.white);
            logoImage.preserveAspect = true;
            logoImage.raycastTarget = false;
            _logo = logoImage.rectTransform;
            float logoAspect = logo != null ? logo.rect.height / logo.rect.width : 0.83f;
            Place(_logo, new Vector2(0.5f, logoY), new Vector2(logoWidth, logoWidth * logoAspect));

            _play = CreateButton("Play", playButton, "menu.play", playTextColor, playTilt, playY, 0.28f, 0f);
            _play.Rect.GetComponent<Button>().onClick.AddListener(() =>
            {
                ButtonClicked?.Invoke();
                PlayPressed?.Invoke();
            });

            _settings = CreateButton("Settings", settingsButton, "menu.settings", settingsTextColor, settingsTilt, settingsY, 0.4f, 1.3f);
            _settings.Rect.GetComponent<Button>().onClick.AddListener(() =>
            {
                ButtonClicked?.Invoke();
                SettingsPressed?.Invoke();
            });

            _root.gameObject.SetActive(false);
        }

        private MenuButton CreateButton(string name, Sprite sprite, string key, Color textColor, float tilt, float y, float delay, float phase)
        {
            Image image = NewImage(name, _root, sprite, Color.white);
            image.preserveAspect = true;
            float aspect = sprite != null ? sprite.rect.height / sprite.rect.width : 0.4f;
            Place(image.rectTransform, new Vector2(0.5f, y), new Vector2(buttonWidth, buttonWidth * aspect));

            var button = image.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            var squish = image.gameObject.AddComponent<SquishButton>();

            var labelRect = NewRect("Label", image.rectTransform);
            Stretch(labelRect);
            labelRect.localRotation = Quaternion.Euler(0f, 0f, tilt);
            var label = labelRect.gameObject.AddComponent<Text>();
            label.font = font;
            label.fontSize = labelSize;
            label.color = textColor;
            label.alignment = TextAnchor.MiddleCenter;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.raycastTarget = false;
            label.text = Loc.Get(key);

            return new MenuButton { Rect = image.rectTransform, Label = label, Squish = squish, AppearDelay = delay, Phase = phase, Key = key };
        }

        private void BuildDecorations()
        {
            var rnd = new System.Random(42);
            Sprite sprite = ShapeSprites.RoundedRect(0.24f);
            for (int i = 0; i < 14; i++)
            {
                Color c = decorationColors[i % decorationColors.Length];
                c.a = 0.13f;
                Image img = NewImage("Deco", _root, sprite, c);
                img.type = Image.Type.Sliced;
                img.raycastTarget = false;
                float size = 70f + (float)rnd.NextDouble() * 90f;
                var rect = img.rectTransform;
                rect.anchorMin = rect.anchorMax = new Vector2((float)rnd.NextDouble(), (float)rnd.NextDouble());
                rect.pivot = new Vector2(0.5f, 0.5f);
                rect.sizeDelta = new Vector2(size, size);
                rect.localRotation = Quaternion.Euler(0f, 0f, (float)rnd.NextDouble() * 360f);
                _decorations.Add(new Decoration
                {
                    Rect = rect,
                    Speed = 0.012f + (float)rnd.NextDouble() * 0.02f,
                    Spin = -20f + (float)rnd.NextDouble() * 40f,
                    Sway = 10f + (float)rnd.NextDouble() * 25f,
                    Phase = (float)rnd.NextDouble() * 10f
                });
            }
        }

        private void RefreshTexts()
        {
            if (_play == null)
                return;
            _play.Label.text = Loc.Get(_play.Key);
            _settings.Label.text = Loc.Get(_settings.Key);
        }

        // ------------------------------------------------------------------
        // Animasyon
        // ------------------------------------------------------------------

        private void Update()
        {
            if (!IsVisible)
                return;

            float dt = Time.unscaledDeltaTime;
            _time += dt;

            // Logo: giriste yaylanarak buyur, sonra suzulur
            float logoIn = EaseOutBack(Mathf.Clamp01(_time / 0.55f));
            float floatY = Mathf.Sin(_time * logoFloatSpeed) * logoFloat;
            _logo.anchoredPosition = new Vector2(0f, floatY);
            _logo.localScale = Vector3.one * logoIn;
            _logo.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(_time * 0.8f) * 1.5f);

            AnimateButton(_play);
            AnimateButton(_settings);

            foreach (Decoration d in _decorations)
            {
                Vector2 a = d.Rect.anchorMin;
                a.y += d.Speed * dt;
                if (a.y > 1.1f)
                    a.y = -0.1f;
                d.Rect.anchorMin = d.Rect.anchorMax = a;
                d.Rect.anchoredPosition = new Vector2(Mathf.Sin(_time * 0.6f + d.Phase) * d.Sway, 0f);
                d.Rect.localRotation *= Quaternion.Euler(0f, 0f, d.Spin * dt);
            }
        }

        private void AnimateButton(MenuButton b)
        {
            float appear = Mathf.Clamp01((_time - b.AppearDelay) / 0.45f);
            float pop = EaseOutBack(appear);
            float breathe = 1f + buttonBreathe * Mathf.Sin(_time * buttonBreatheSpeed + b.Phase);
            b.Rect.localScale = Vector3.one * (pop * breathe * b.Squish.Value);
            b.Rect.anchoredPosition = new Vector2(0f, (1f - appear) * -90f);
            b.Rect.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(_time * 1.7f + b.Phase) * 1.2f);
        }

        // ------------------------------------------------------------------
        // Yardimcilar
        // ------------------------------------------------------------------

        private static float EaseOutBack(float x)
        {
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            float p = x - 1f;
            return 1f + c3 * p * p * p + c1 * p * p;
        }

        private static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        private static Image NewImage(string name, Transform parent, Sprite sprite, Color color)
        {
            RectTransform rect = NewRect(name, parent);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            return image;
        }

        private static void Place(RectTransform rect, Vector2 anchor, Vector2 size)
        {
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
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
    }
}
