using System.Collections.Generic;
using System.Globalization;
using FlowBlast.Core;
using UnityEngine;
using UnityEngine.UI;

namespace FlowBlast.Game
{
    /// <summary>
    /// V2 kombo ve bonus hak gostergesi. GameHud'un canvas'ina kendi ogelerini ekler:
    ///  - Hakkin saginda kombo kutusu: "KOMBO 4/5" (siradaki +1 hak esigine kadar) ve buyuk carpan "x2.5".
    ///    Seri 2'den itibaren gorunur, her yeni kombo cizgisinde ziplar.
    ///  - Bonus hak gelince sebebiyle ucan yazi: "KOMBO 5: +1 HAK" veya "TERTEMİZ: +1 HAK".
    ///  - Seri kirilinca kutunun altinda kisa "KOMBO BİTTİ".
    /// V1'de hicbir sey gostermez.
    /// </summary>
    public sealed class ComboHud : MonoBehaviour
    {
        [Header("Gorunum")]
        [Tooltip("Bos birakilirsa GameHud'un fontu kullanilir.")]
        [SerializeField] private Font font;
        [SerializeField] private Color fillColor = new Color(0.17f, 0.13f, 0.42f, 0.95f);
        [SerializeField] private Color accentColor = new Color(1f, 0.91f, 0.165f);
        [SerializeField] private Color labelColor = Color.white;
        [SerializeField] private Color bonusColor = new Color(0.549f, 0.776f, 0.247f);
        [SerializeField] private Color brokenColor = new Color(0.784f, 0.125f, 0.173f);

        [Header("Yerlesim (canvas birimi, hak sayisina gore)")]
        [SerializeField] private Vector2 boxOffset = new Vector2(385f, 0f);
        [SerializeField] private Vector2 boxSize = new Vector2(250f, 180f);
        [Tooltip("Bonus yazisinin hak sayisinin ne kadar altinda cikacagi.")]
        [SerializeField] private float bonusOffset = 200f;

        [Header("Davranis")]
        [Tooltip("Kombo kutusu bu seriden itibaren gorunur.")]
        [SerializeField, Min(1)] private int showFromStreak = 2;
        [SerializeField, Min(0.3f)] private float floatDuration = 1.5f;

        private GameSession _session;
        private RectTransform _root;
        private RectTransform _budget;
        private RectTransform _box;
        private CanvasGroup _boxGroup;
        private Text _label;
        private Text _multiplier;

        private int _shownStreak = -1;
        private int _shownThreshold = int.MinValue;
        private float _visible;
        private float _punch;
        private readonly List<Floater> _floaters = new List<Floater>();

        private sealed class Floater
        {
            public Text Text;
            public Color Color;
            public Vector2 Start;
            public float Rise;
            public float Age;
            public bool Active;
        }

        public void Bind(GameSession session, GameHud hud)
        {
            Unbind();
            _session = session;

            if (_root == null && hud != null)
                Build(hud);

            if (_session != null)
                _session.Released += OnReleased;
            Loc.Changed += OnLanguageChanged;
        }

        private void OnDestroy()
        {
            Unbind();
        }

        private void Unbind()
        {
            Loc.Changed -= OnLanguageChanged;
            if (_session != null)
                _session.Released -= OnReleased;
            _session = null;
        }

        private void OnLanguageChanged()
        {
            _shownStreak = -1; // metin yeniden yazilsin
        }

        // ------------------------------------------------------------------
        // Kurulum
        // ------------------------------------------------------------------

        private void Build(GameHud hud)
        {
            Transform canvas = hud.transform;

            if (font == null)
            {
                foreach (Text t in hud.GetComponentsInChildren<Text>(true))
                {
                    if (t.font != null)
                    {
                        font = t.font;
                        break;
                    }
                }
            }
            if (font == null)
                font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            // GameHud hak sayisini "SafeArea/Budget" adiyla olusturur.
            _budget = canvas.Find("SafeArea/Budget") as RectTransform;

            _root = NewRect("ComboHud", canvas);
            _root.anchorMin = Vector2.zero;
            _root.anchorMax = Vector2.one;
            _root.offsetMin = Vector2.zero;
            _root.offsetMax = Vector2.zero;
            // Oyun alaninin ustunde, oyun bitti / menu katmanlarinin altinda
            _root.SetSiblingIndex(Mathf.Min(1, canvas.childCount - 1));

            float border = 7f;
            Image outer = NewImage("ComboBox", _root, ShapeSprites.RoundedRect(0.4f), accentColor);
            outer.type = Image.Type.Sliced;
            _box = outer.rectTransform;
            _box.anchorMin = _box.anchorMax = new Vector2(0.5f, 0.5f);
            _box.pivot = new Vector2(0.5f, 0.5f);
            _box.sizeDelta = boxSize;
            _boxGroup = outer.gameObject.AddComponent<CanvasGroup>();
            _boxGroup.blocksRaycasts = false;
            _boxGroup.interactable = false;

            Image inner = NewImage("Fill", _box, ShapeSprites.RoundedRect(0.34f), fillColor);
            inner.type = Image.Type.Sliced;
            inner.rectTransform.anchorMin = Vector2.zero;
            inner.rectTransform.anchorMax = Vector2.one;
            inner.rectTransform.offsetMin = new Vector2(border, border);
            inner.rectTransform.offsetMax = new Vector2(-border, -border);

            _label = NewText("Label", _box, 42, labelColor);
            _label.rectTransform.anchorMin = new Vector2(0f, 0.58f);
            _label.rectTransform.anchorMax = new Vector2(1f, 0.95f);
            _label.rectTransform.offsetMin = Vector2.zero;
            _label.rectTransform.offsetMax = Vector2.zero;

            _multiplier = NewText("Multiplier", _box, 84, accentColor);
            _multiplier.rectTransform.anchorMin = new Vector2(0f, 0.04f);
            _multiplier.rectTransform.anchorMax = new Vector2(1f, 0.62f);
            _multiplier.rectTransform.offsetMin = Vector2.zero;
            _multiplier.rectTransform.offsetMax = Vector2.zero;
            AddShadow(_multiplier, 5f);

            outer.gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------
        // Her kare
        // ------------------------------------------------------------------

        private void Update()
        {
            UpdateFloaters(Time.deltaTime);

            if (_session == null || _session.State == null || _box == null)
                return;

            bool v2 = _session.IsV2;
            int streak = v2 ? _session.ComboStreak : 0;
            int threshold = v2 ? _session.NextComboThreshold : -1;

            if (streak != _shownStreak || threshold != _shownThreshold)
            {
                if (_shownStreak >= 0 && streak > _shownStreak)
                    _punch = 1f;

                _shownStreak = streak;
                _shownThreshold = threshold;

                string combo = Loc.Get("game.combo");
                _label.text = threshold > 0 ? combo + " " + streak + "/" + threshold : combo + " " + streak;
                _multiplier.text = "x" + _session.ComboMultiplier.ToString("0.#", CultureInfo.InvariantCulture);
            }

            bool show = v2 && streak >= showFromStreak && !_session.IsOver && !_session.TutorialActive;
            _visible = Mathf.MoveTowards(_visible, show ? 1f : 0f, Time.deltaTime * 6f);
            _punch = Mathf.MoveTowards(_punch, 0f, Time.deltaTime * 3.5f);

            bool active = _visible > 0f;
            if (_box.gameObject.activeSelf != active)
                _box.gameObject.SetActive(active);
            if (!active)
                return;

            _boxGroup.alpha = _visible;
            float scale = Mathf.Lerp(0.7f, 1f, EaseOut(_visible)) * (1f + 0.28f * _punch * _punch);
            _box.localScale = Vector3.one * scale;
            _box.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(_punch * 14f) * 6f * _punch);
            _box.anchoredPosition = BudgetPosition() + boxOffset;
        }

        // ------------------------------------------------------------------
        // Olaylar
        // ------------------------------------------------------------------

        private void OnReleased(ReleaseResult result)
        {
            if (_session == null || !_session.IsV2 || _root == null)
                return;

            Vector2 below = BudgetPosition() + new Vector2(0f, -bonusOffset);
            bool bonusShown = false;

            if (result.ComboBonusBudget > 0)
            {
                Spawn(string.Format(Loc.Get("bonus.combo"), result.ComboStreak, result.ComboBonusBudget), below, 66, bonusColor, 90f);
                bonusShown = true;
            }

            int perfectBudget = result.BonusBudget - result.ComboBonusBudget;
            if (result.IsPerfect && perfectBudget > 0)
            {
                Vector2 pos = bonusShown ? below + new Vector2(0f, -95f) : below;
                Spawn(string.Format(Loc.Get("bonus.perfect"), perfectBudget), pos, 66, bonusColor, 90f);
                bonusShown = true;
            }

            if (bonusShown)
                Haptics.Play(HapticType.Success);

            // Seri kirildi (Update henuz calismadi: _shownStreak birakmadan onceki seri)
            if (result.ComboStreak == 0 && _shownStreak >= showFromStreak)
                Spawn(Loc.Get("game.comboBroken"), _box.anchoredPosition + new Vector2(0f, -boxSize.y * 0.5f - 50f), 50, brokenColor, 40f);
        }

        // ------------------------------------------------------------------
        // Ucan yazilar
        // ------------------------------------------------------------------

        private void Spawn(string content, Vector2 position, int size, Color color, float rise)
        {
            Floater f = null;
            foreach (Floater candidate in _floaters)
            {
                if (!candidate.Active)
                {
                    f = candidate;
                    break;
                }
            }
            if (f == null)
            {
                Text text = NewText("ComboFloat", _root, size, color);
                text.rectTransform.anchorMin = text.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                text.rectTransform.sizeDelta = new Vector2(1000f, 140f);
                var outline = text.gameObject.AddComponent<Outline>();
                outline.effectColor = new Color(0.05f, 0.03f, 0.15f, 0.9f);
                outline.effectDistance = new Vector2(4f, -4f);
                f = new Floater { Text = text };
                _floaters.Add(f);
            }

            f.Text.text = content;
            f.Text.fontSize = size;
            f.Color = color;
            f.Start = position;
            f.Rise = rise;
            f.Age = 0f;
            f.Active = true;
            f.Text.gameObject.SetActive(true);
            f.Text.transform.SetAsLastSibling();
        }

        private void UpdateFloaters(float dt)
        {
            foreach (Floater f in _floaters)
            {
                if (!f.Active)
                    continue;

                f.Age += dt;
                float k = f.Age / floatDuration;
                if (k >= 1f)
                {
                    f.Active = false;
                    f.Text.gameObject.SetActive(false);
                    continue;
                }

                f.Text.rectTransform.anchoredPosition = f.Start + new Vector2(0f, f.Rise * EaseOut(k));
                float pop = k < 0.12f ? Mathf.Lerp(0.3f, 1.2f, k / 0.12f) : Mathf.Lerp(1.2f, 1f, Mathf.Clamp01((k - 0.12f) / 0.2f));
                f.Text.rectTransform.localScale = Vector3.one * pop;
                Color c = f.Color;
                c.a = k < 0.7f ? 1f : 1f - (k - 0.7f) / 0.3f;
                f.Text.color = c;
            }
        }

        // ------------------------------------------------------------------
        // Yardimcilar
        // ------------------------------------------------------------------

        /// <summary>Hak sayisinin bu katmandaki konumu; bulunamazsa ekranin ust kismi.</summary>
        private Vector2 BudgetPosition()
        {
            if (_budget == null)
                return new Vector2(0f, _root.rect.height * 0.17f);

            Vector2 screen = RectTransformUtility.WorldToScreenPoint(null, _budget.position);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_root, screen, null, out Vector2 local);
            return local;
        }

        private static float EaseOut(float x)
        {
            return 1f - (1f - x) * (1f - x);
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
            image.raycastTarget = false;
            return image;
        }

        private Text NewText(string name, Transform parent, int size, Color color)
        {
            RectTransform rect = NewRect(name, parent);
            var text = rect.gameObject.AddComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.color = color;
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            return text;
        }

        private static void AddShadow(Text text, float distance)
        {
            var shadow = text.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.4f);
            shadow.effectDistance = new Vector2(0f, -distance);
        }
    }
}
