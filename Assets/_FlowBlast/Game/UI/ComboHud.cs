using System.Collections.Generic;
using System.Globalization;
using FlowBlast.Core;
using UnityEngine;
using UnityEngine.UI;

namespace FlowBlast.Game
{
    /// <summary>
    /// V2 kombo ve bonus hak gosterimi (Block Blast tarzi). GameHud'un canvas'ina kendi ogelerini ekler:
    ///  - Patlatan her kombo cizgisinde ekranin ortasinda buyuyerek patlayan yazi: "KOMBO x3!" ve altinda puan carpani.
    ///    Seri buyudukce renk sari -> turuncu -> pembe -> mor olur; x5 ve ustunde kivilcim, sarsinti ve guclu titresim.
    ///  - Bonus hak gelince ayni stilde yesil "+1 HAK!" yazisi.
    ///  - Hak sayisinin altinda sade bir seri gostergesi ("KOMBO x3"); seri bozulunca soner.
    /// V1'de hicbir sey gostermez.
    /// </summary>
    public sealed class ComboHud : MonoBehaviour
    {
        [Header("Gorunum")]
        [Tooltip("Bos birakilirsa GameHud'un fontu kullanilir.")]
        [SerializeField] private Font font;
        [SerializeField] private Color outlineColor = new Color(0.07f, 0.04f, 0.2f, 1f);
        [SerializeField] private Color bonusColor = new Color(0.55f, 0.9f, 0.3f);
        [SerializeField] private Color pillFill = new Color(0.17f, 0.13f, 0.42f, 0.9f);

        [Header("Yerlesim")]
        [Tooltip("Patlama yazisinin ekran yuksekligine gore dikey konumu (0 alt, 1 ust).")]
        [SerializeField, Range(0f, 1f)] private float burstY = 0.55f;
        [Tooltip("Seri gostergesinin hak sayisinin ne kadar altinda duracagi.")]
        [SerializeField] private float pillOffset = 120f;

        [Header("Davranis")]
        [SerializeField, Min(1)] private int showFromStreak = 2;
        [SerializeField, Min(0.4f)] private float burstDuration = 1.1f;

        private static readonly Color[] Tiers =
        {
            new Color(1f, 0.91f, 0.165f),  // x2-3 sari
            new Color(1f, 0.6f, 0.15f),    // x4-5 turuncu
            new Color(1f, 0.36f, 0.62f),   // x6-8 pembe
            new Color(0.72f, 0.48f, 1f)    // x9+ mor
        };

        private GameSession _session;
        private RectTransform _root;
        private RectTransform _budget;
        private RectTransform _pill;
        private CanvasGroup _pillGroup;
        private Text _pillText;
        private int _shownStreak = -1;
        private float _pillVisible;
        private float _pillPunch;
        private float _shake;

        private readonly List<Burst> _bursts = new List<Burst>();
        private readonly List<Spark> _sparks = new List<Spark>();

        private sealed class Burst
        {
            public RectTransform Rect;
            public Text Main;
            public Text Sub;
            public CanvasGroup Group;
            public Vector2 Start;
            public float Age;
            public float Delay;
            public float Tilt;
            public bool Active;
        }

        private sealed class Spark
        {
            public Image Image;
            public Vector2 Pos;
            public Vector2 Vel;
            public float Age;
            public float Life;
            public float Size;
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
            _shownStreak = -1;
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

            _budget = canvas.Find("SafeArea/Budget") as RectTransform;

            _root = NewRect("ComboHud", canvas);
            _root.anchorMin = Vector2.zero;
            _root.anchorMax = Vector2.one;
            _root.offsetMin = Vector2.zero;
            _root.offsetMax = Vector2.zero;
            // Oyun alaninin ustunde, oyun bitti / menu katmanlarinin altinda
            _root.SetSiblingIndex(Mathf.Min(1, canvas.childCount - 1));

            Image pill = NewImage("ComboPill", _root, ShapeSprites.RoundedRect(0.4f), pillFill);
            pill.type = Image.Type.Sliced;
            _pill = pill.rectTransform;
            _pill.anchorMin = _pill.anchorMax = new Vector2(0.5f, 0.5f);
            _pill.sizeDelta = new Vector2(300f, 84f);
            _pillGroup = pill.gameObject.AddComponent<CanvasGroup>();
            _pillGroup.blocksRaycasts = false;

            _pillText = NewText("Label", _pill, 48, Tiers[0]);
            Stretch(_pillText.rectTransform);
            AddOutline(_pillText, 3f);
            pill.gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------
        // Her kare
        // ------------------------------------------------------------------

        private void Update()
        {
            float dt = Time.deltaTime;
            UpdateBursts(dt);
            UpdateSparks(dt);

            _shake = Mathf.MoveTowards(_shake, 0f, dt * 4f);
            if (_root != null)
                _root.anchoredPosition = _shake > 0f
                    ? new Vector2(Random.Range(-1f, 1f), Random.Range(-1f, 1f)) * 18f * _shake * _shake
                    : Vector2.zero;

            if (_session == null || _session.State == null || _pill == null)
                return;

            int streak = _session.IsV2 ? _session.ComboStreak : 0;
            if (streak != _shownStreak)
            {
                if (_shownStreak >= 0 && streak > _shownStreak)
                    _pillPunch = 1f;
                _shownStreak = streak;
                _pillText.text = Loc.Get("game.combo") + " x" + streak;
                _pillText.color = TierColor(streak);
            }

            bool show = _session.IsV2 && streak >= showFromStreak && !_session.IsOver && !_session.TutorialActive;
            _pillVisible = Mathf.MoveTowards(_pillVisible, show ? 1f : 0f, dt * 5f);
            _pillPunch = Mathf.MoveTowards(_pillPunch, 0f, dt * 3f);

            bool active = _pillVisible > 0f;
            if (_pill.gameObject.activeSelf != active)
                _pill.gameObject.SetActive(active);
            if (!active)
                return;

            _pillGroup.alpha = _pillVisible;
            _pill.localScale = Vector3.one * (Mathf.Lerp(0.6f, 1f, EaseOut(_pillVisible)) * (1f + 0.25f * _pillPunch * _pillPunch));
            _pill.anchoredPosition = BudgetPosition() + new Vector2(0f, -pillOffset);
        }

        // ------------------------------------------------------------------
        // Olaylar
        // ------------------------------------------------------------------

        private void OnReleased(ReleaseResult result)
        {
            if (_session == null || !_session.IsV2 || _root == null || _session.TutorialActive)
                return;

            Vector2 center = new Vector2(0f, (burstY - 0.5f) * _root.rect.height);
            int streak = result.ComboStreak;
            bool combo = streak >= showFromStreak && result.ClearedCells.Count > 0;

            if (combo)
            {
                Color c = TierColor(streak);
                int size = Mathf.Min(170, 130 + streak * 5);
                string mult = "x" + _session.ComboMultiplier.ToString("0.#", CultureInfo.InvariantCulture) + " " + Loc.Get("game.points");
                SpawnBurst(Loc.Get("game.combo") + " x" + streak + "!", mult, center, size, c, 0f);

                if (streak >= 5)
                {
                    _shake = Mathf.Min(1f, 0.5f + streak * 0.05f);
                    SpawnSparks(center, c, 14 + Mathf.Min(16, streak * 2));
                    Haptics.Play(HapticType.Heavy);
                }
                else
                {
                    SpawnSparks(center, c, 8);
                    Haptics.Play(HapticType.Medium);
                }
            }

            int bonus = result.ComboBonusBudget;
            int perfectBudget = result.BonusBudget - result.ComboBonusBudget;
            if (result.IsPerfect && perfectBudget > 0)
                bonus += perfectBudget;

            if (bonus > 0)
            {
                string reason = result.IsPerfect && perfectBudget > 0 ? Loc.Get("bonus.allClear") : Loc.Get("game.combo") + " " + streak;
                Vector2 pos = center + new Vector2(0f, combo ? -230f : 0f);
                SpawnBurst(string.Format(Loc.Get("bonus.moves"), bonus), reason, pos, 130, bonusColor, combo ? 0.3f : 0f, !combo);
                SpawnSparks(pos, bonusColor, 12);
                Haptics.Play(HapticType.Success);
            }
        }

        // ------------------------------------------------------------------
        // Patlama yazilari
        // ------------------------------------------------------------------

        private void SpawnBurst(string main, string sub, Vector2 position, int size, Color color, float delay, bool replaceOthers = true)
        {
            Burst b = null;
            foreach (Burst candidate in _bursts)
            {
                if (!candidate.Active)
                {
                    b = candidate;
                    break;
                }
            }
            if (b == null)
            {
                RectTransform rect = NewRect("ComboBurst", _root);
                rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
                rect.sizeDelta = new Vector2(1000f, 300f);
                var group = rect.gameObject.AddComponent<CanvasGroup>();
                group.blocksRaycasts = false;

                Text mainText = NewText("Main", rect, size, color);
                mainText.rectTransform.anchorMin = mainText.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                mainText.rectTransform.sizeDelta = new Vector2(1000f, 220f);
                mainText.rectTransform.anchoredPosition = new Vector2(0f, 30f);
                AddOutline(mainText, 8f);
                AddShadowTo(mainText, 10f);

                Text subText = NewText("Sub", rect, 54, Color.white);
                subText.rectTransform.anchorMin = subText.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                subText.rectTransform.sizeDelta = new Vector2(1000f, 90f);
                subText.rectTransform.anchoredPosition = new Vector2(0f, -95f);
                AddOutline(subText, 4f);

                b = new Burst { Rect = rect, Main = mainText, Sub = subText, Group = group };
                _bursts.Add(b);
            }

            // Ayni anda tek kombo yazisi: eskiler hizla kaybolsun
            foreach (Burst other in _bursts)
            {
                if (replaceOthers && other != b && other.Active && other.Delay <= 0f && other.Age < burstDuration * 0.7f)
                    other.Age = Mathf.Max(other.Age, burstDuration * 0.7f);
            }

            b.Main.text = main;
            b.Main.fontSize = size;
            b.Main.color = color;
            b.Sub.text = sub;
            b.Sub.gameObject.SetActive(!string.IsNullOrEmpty(sub));
            b.Start = position;
            b.Age = 0f;
            b.Delay = delay;
            b.Tilt = Random.Range(-7f, 7f);
            b.Active = true;
            b.Group.alpha = 0f;
            b.Rect.gameObject.SetActive(true);
            b.Rect.SetAsLastSibling();
        }

        private void UpdateBursts(float dt)
        {
            foreach (Burst b in _bursts)
            {
                if (!b.Active)
                    continue;

                if (b.Delay > 0f)
                {
                    b.Delay -= dt;
                    continue;
                }

                b.Age += dt;
                float k = b.Age / burstDuration;
                if (k >= 1f)
                {
                    b.Active = false;
                    b.Rect.gameObject.SetActive(false);
                    continue;
                }

                // 0-0.22: 0 -> 1.3 buyume (geri yaylanarak), 0.22-0.35: 1.3 -> 1, sonra sabit; son %30'da yukselip kaybolma
                float scale;
                if (k < 0.22f)
                    scale = Mathf.Lerp(0.2f, 1.3f, EaseOutBack(k / 0.22f));
                else if (k < 0.35f)
                    scale = Mathf.Lerp(1.3f, 1f, EaseOut((k - 0.22f) / 0.13f));
                else
                    scale = 1f + 0.04f * Mathf.Sin((k - 0.35f) * 18f) * (1f - k);

                float fade = k < 0.7f ? 1f : 1f - (k - 0.7f) / 0.3f;
                float rise = k < 0.7f ? 0f : EaseOut((k - 0.7f) / 0.3f) * 120f;

                b.Rect.localScale = Vector3.one * scale;
                b.Rect.localRotation = Quaternion.Euler(0f, 0f, b.Tilt * Mathf.Max(0f, 1f - k * 3f));
                b.Rect.anchoredPosition = b.Start + new Vector2(0f, rise);
                b.Group.alpha = Mathf.Clamp01(k * 12f) * fade;
            }
        }

        // ------------------------------------------------------------------
        // Kivilcimlar
        // ------------------------------------------------------------------

        private void SpawnSparks(Vector2 center, Color color, int count)
        {
            for (int i = 0; i < count; i++)
            {
                Spark s = null;
                foreach (Spark candidate in _sparks)
                {
                    if (!candidate.Active)
                    {
                        s = candidate;
                        break;
                    }
                }
                if (s == null)
                {
                    Image img = NewImage("Spark", _root, ShapeSprites.Circle, color);
                    img.rectTransform.anchorMin = img.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                    s = new Spark { Image = img };
                    _sparks.Add(s);
                }

                float angle = Random.Range(0f, Mathf.PI * 2f);
                float speed = Random.Range(700f, 1500f);
                s.Pos = center + new Vector2(Random.Range(-60f, 60f), Random.Range(-30f, 30f));
                s.Vel = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle) * 0.7f + 0.3f) * speed;
                s.Age = 0f;
                s.Life = Random.Range(0.45f, 0.8f);
                s.Size = Random.Range(18f, 34f);
                Color c = Color.Lerp(color, Color.white, Random.Range(0f, 0.45f));
                s.Image.color = c;
                s.Active = true;
                s.Image.gameObject.SetActive(true);
                s.Image.rectTransform.SetAsLastSibling();
            }
        }

        private void UpdateSparks(float dt)
        {
            foreach (Spark s in _sparks)
            {
                if (!s.Active)
                    continue;

                s.Age += dt;
                float k = s.Age / s.Life;
                if (k >= 1f)
                {
                    s.Active = false;
                    s.Image.gameObject.SetActive(false);
                    continue;
                }

                s.Vel *= 1f - 3.2f * dt;
                s.Vel += new Vector2(0f, -1400f * dt);
                s.Pos += s.Vel * dt;
                s.Image.rectTransform.anchoredPosition = s.Pos;
                float size = s.Size * (1f - k * 0.7f);
                s.Image.rectTransform.sizeDelta = new Vector2(size, size);
                Color c = s.Image.color;
                c.a = 1f - k * k;
                s.Image.color = c;
            }
        }

        // ------------------------------------------------------------------
        // Yardimcilar
        // ------------------------------------------------------------------

        private static Color TierColor(int streak)
        {
            if (streak >= 9) return Tiers[3];
            if (streak >= 6) return Tiers[2];
            if (streak >= 4) return Tiers[1];
            return Tiers[0];
        }

        private Vector2 BudgetPosition()
        {
            if (_budget == null)
                return new Vector2(0f, _root.rect.height * 0.17f);

            Vector2 screen = RectTransformUtility.WorldToScreenPoint(null, _budget.position);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_root, screen, null, out Vector2 local);
            return local - _root.anchoredPosition;
        }

        private static float EaseOut(float x)
        {
            return 1f - (1f - x) * (1f - x);
        }

        private static float EaseOutBack(float x)
        {
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            float p = x - 1f;
            return 1f + c3 * p * p * p + c1 * p * p;
        }

        private void AddOutline(Text text, float distance)
        {
            var outline = text.gameObject.AddComponent<Outline>();
            outline.effectColor = outlineColor;
            outline.effectDistance = new Vector2(distance, -distance);
            var outline2 = text.gameObject.AddComponent<Outline>();
            outline2.effectColor = outlineColor;
            outline2.effectDistance = new Vector2(-distance, distance);
        }

        private static void AddShadowTo(Text text, float distance)
        {
            var shadow = text.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.45f);
            shadow.effectDistance = new Vector2(0f, -distance);
        }

        private static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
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
    }
}
