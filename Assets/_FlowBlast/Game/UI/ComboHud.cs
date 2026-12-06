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

        [Header("Yerlesim")]
        [Tooltip("Patlama yazisinin ekran yuksekligine gore dikey konumu (0 alt, 1 ust).")]
        [SerializeField, Range(0f, 1f)] private float burstY = 0.55f;

        [Header("Davranis")]
        [SerializeField, Min(1)] private int showFromStreak = 2;
        [SerializeField, Min(0.4f)] private float burstDuration = 0.85f;

        private static readonly Color[] Tiers =
        {
            new Color(1f, 0.91f, 0.165f),  // x2-3 sari
            new Color(1f, 0.6f, 0.15f),    // x4-5 turuncu
            new Color(1f, 0.36f, 0.62f),   // x6-8 pembe
            new Color(0.72f, 0.48f, 1f)    // x9+ mor
        };

        private GameSession _session;
        private GameHud _hud;
        private RectTransform _root;
        private RectTransform _budget;
        private RectTransform _scoreRect;
        private RectTransform _tile;
        private CanvasGroup _tileGroup;
        private Image _tileBorder;
        private Image _tileFill;
        private float _tileVisible;
        private float _tilePhase;

        // Kombo karesinin renk dongusu
        private static readonly Color[] TileColors =
        {
            new Color(1f, 0.91f, 0.165f),
            new Color(1f, 0.42f, 0.64f),
            new Color(0.3f, 0.85f, 1f),
            new Color(0.549f, 0.776f, 0.247f),
            new Color(1f, 0.6f, 0.2f),
            new Color(0.72f, 0.5f, 1f)
        };
        private float _shake;

        private readonly List<Burst> _bursts = new List<Burst>();
        private readonly List<Chip> _chips = new List<Chip>();
        private float _lastHeadline = -10f;
        private int _lastHeadlinePriority;
        private float _budgetPunch;

        /// <summary>Ortadaki yazilar arasindaki en kisa sure (daha onemli bir an bunu asabilir).</summary>
        private const float HeadlineGap = 1.0f;

        private sealed class Chip
        {
            public RectTransform Rect;
            public Text Text;
            public Vector2 From;
            public float Age;
            public float Delay;
            public bool Active;
        }
        private readonly List<Spark> _sparks = new List<Spark>();

        private sealed class Burst
        {
            public RectTransform Rect;
            public Text Main;
            public Text Sub;
            public Outline[] MainOutlines;
            public Outline[] SubOutlines;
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
            _hud = hud;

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

            // Kombo karesi: puanin arkasinda (GameHud'un guvenli alaninda, en arkada) renk renk yanip soner.
            RectTransform safe = canvas.Find("SafeArea") as RectTransform;
            _scoreRect = canvas.Find("SafeArea/Score") as RectTransform;
            if (safe != null && _scoreRect != null)
            {
                _tileBorder = NewImage("ComboTile", safe, ShapeSprites.RoundedRect(0.3f), Color.white);
                _tileBorder.type = Image.Type.Sliced;
                _tileBorder.raycastTarget = false;
                _tile = _tileBorder.rectTransform;
                _tile.anchorMin = _tile.anchorMax = new Vector2(0.5f, 0.5f);
                _tile.sizeDelta = new Vector2(250f, 250f);
                _tileGroup = _tileBorder.gameObject.AddComponent<CanvasGroup>();
                _tileGroup.blocksRaycasts = false;

                _tileFill = NewImage("Fill", _tile, ShapeSprites.RoundedRect(0.3f), Color.white);
                _tileFill.type = Image.Type.Sliced;
                _tileFill.raycastTarget = false;
                Stretch(_tileFill.rectTransform);
                _tileFill.rectTransform.offsetMin = new Vector2(14f, 14f);
                _tileFill.rectTransform.offsetMax = new Vector2(-14f, -14f);

                _tile.SetAsFirstSibling();
                _tile.gameObject.SetActive(false);
            }
        }

        // ------------------------------------------------------------------
        // Her kare
        // ------------------------------------------------------------------

        private void Update()
        {
            float dt = Time.deltaTime;
            UpdateBursts(dt);
            UpdateSparks(dt);
            UpdateChips(dt);

            if (_budget != null && _budgetPunch > 0f)
            {
                _budgetPunch = Mathf.MoveTowards(_budgetPunch, 0f, dt * 3.5f);
                _budget.localScale = Vector3.one * (1f + 0.3f * _budgetPunch * _budgetPunch);
            }

            _shake = Mathf.MoveTowards(_shake, 0f, dt * 4f);
            if (_root != null)
                _root.anchoredPosition = _shake > 0f
                    ? new Vector2(Random.Range(-1f, 1f), Random.Range(-1f, 1f)) * 18f * _shake * _shake
                    : Vector2.zero;

            if (_session == null || _session.State == null || _tile == null || _scoreRect == null)
                return;

            int streak = _session.IsV2 ? _session.ComboStreak : 0;
            bool show = streak >= showFromStreak && !_session.IsOver && !_session.TutorialActive;
            _tileVisible = Mathf.MoveTowards(_tileVisible, show ? 1f : 0f, dt * 3f);

            bool active = _tileVisible > 0f;
            if (_tile.gameObject.activeSelf != active)
                _tile.gameObject.SetActive(active);
            if (!active)
                return;

            // Kombo buyudukce daha hizli yanip soner
            _tilePhase += dt * (1.2f + 0.18f * Mathf.Min(streak, 10));
            int n = TileColors.Length;
            int idx = Mathf.FloorToInt(_tilePhase) % n;
            float f = _tilePhase - Mathf.Floor(_tilePhase);
            f = f * f * (3f - 2f * f);
            Color c = Color.Lerp(TileColors[idx], TileColors[(idx + 1) % n], f);
            float pulse = 0.5f + 0.5f * Mathf.Sin(_tilePhase * Mathf.PI * 2f);

            _tileFill.color = c;
            _tileBorder.color = new Color(c.r * 0.6f, c.g * 0.6f, c.b * 0.6f, 1f);
            // Puan okunsun: kare soluk kalir
            _tileGroup.alpha = Mathf.Lerp(0.13f, 0.3f, pulse) * _tileVisible;
            _tile.localScale = Vector3.one * (Mathf.Lerp(0.9f, 1.04f, EaseOut(_tileVisible)) * Mathf.Lerp(0.96f, 1.06f, pulse));
            _tile.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(_tilePhase * Mathf.PI) * 4f);
            _tile.anchoredPosition = _scoreRect.anchoredPosition;
        }

        // ------------------------------------------------------------------
        // Olaylar
        // ------------------------------------------------------------------

        /// <summary>
        /// Tek kanal: her cizgide en fazla BIR ortadaki yazi, oncelik sirasiyla:
        ///   3. ALL CLEAR (nadir kurtaris)  2. Kombo esigi (+hak)  1. Coklu hat (2+ hat ayni anda)
        /// Siradan patlamalar ve kucuk kombolar yazisizdir (hucre parcalari + kucuk puan + seri gostergesi).
        /// Bonus hak yazi degil: patlamadan hak sayacina ucan "+1" parcasi.
        /// </summary>
        private void OnReleased(ReleaseResult result)
        {
            if (_session == null || !_session.IsV2 || _root == null || _session.TutorialActive)
                return;

            // Yazilar tahtanin tam ortasinda cikar.
            Vector2 center = _hud != null && _hud.BoardCenterCanvas != Vector2.zero
                ? _hud.BoardCenterCanvas
                : new Vector2(0f, (burstY - 0.5f) * _root.rect.height);
            int lines = result.ClearedRows.Count + result.ClearedColumns.Count;
            int streak = result.ComboStreak;

            // Kombo her arttiginda ortada "COMBO xN" yazisi; tebrik yazilari onunla karismaz.
            bool comboUp = result.ComboIncreased && streak >= showFromStreak;
            float secondDelay = 0f;
            if (comboUp)
            {
                Color comboColor = TierColor(streak);
                string comboSub = "x" + _session.ComboMultiplier.ToString("0.#", CultureInfo.InvariantCulture) + " " + Loc.Get("game.points");
                SpawnBurst(Loc.Get("game.combo") + " x" + streak + "!", comboSub, center, 150, comboColor, 0f);
                SpawnSparks(center, comboColor, 14);
                _lastHeadline = Time.unscaledTime;
                _lastHeadlinePriority = 3;
                secondDelay = burstDuration * 0.95f;
            }

            int priority = 0;
            string main = null, sub = null;
            Color color = Tiers[0];
            int size = 140;

            // Tahtada hata yapip (tas birakip) ardindan her sey temizlenince: ALL CLEAR
            bool recovery = result.RoundComplete
                            && ComboTracker.OldRocksCleared(result) > 0
                            && _session.State.Board.Count(CellType.Rock) == 0;
            Color? subColor = null;

            if (result.ComboBonusBudget > 0)
            {
                // +1 hak: buyuk kutlama (balonlar CelebrationFx'te) + tebrik yazisi (kombo yazisindan sonra)
                priority = 3;
                main = Loc.GetRandom("celebrate.bonus");
                sub = string.Format(Loc.Get("bonus.moves"), result.ComboBonusBudget);
                color = TierColor(streak);
                subColor = bonusColor;
                size = 150;
            }
            else if (!comboUp && recovery)
            {
                priority = 2;
                main = Loc.Get("bonus.allClear");
                color = Color.Lerp(Tiers[0], Color.white, 0.15f);
                size = 150;
            }
            else if (!comboUp && lines >= 2)
            {
                priority = 1;
                main = Loc.Get(lines >= 4 ? "celebrate.lines4" : lines == 3 ? "celebrate.lines3" : "celebrate.lines2");
                color = TierColor(lines >= 4 ? 9 : lines == 3 ? 6 : 4);
                size = lines >= 3 ? 140 : 124;
            }

            bool recent = !comboUp && Time.unscaledTime - _lastHeadline < HeadlineGap;
            if (priority > 0 && (!recent || priority > _lastHeadlinePriority))
            {
                SpawnBurst(main, sub, center, size, color, secondDelay, !comboUp, subColor);
                if (!comboUp)
                    SpawnSparks(center, color, priority >= 2 ? 18 : 10);
                _lastHeadline = Time.unscaledTime + secondDelay;
                _lastHeadlinePriority = priority;

                // Titresim: sadece buyuk kutlamada tek hafif vurus (diger anlar FeedbackDirector'da zaten titretir)
                if (priority == 3)
                {
                    _shake = 0.35f;
                    Haptics.Play(HapticType.Medium);
                }
            }

            int bonus = result.BonusBudget;
            for (int i = 0; i < bonus; i++)
                SpawnChip(center + new Vector2(0f, -150f), 0.35f + secondDelay + i * 0.15f);
        }

        // ------------------------------------------------------------------
        // Patlama yazilari
        // ------------------------------------------------------------------

        private void SpawnBurst(string main, string sub, Vector2 position, int size, Color color, float delay, bool replaceOthers = true, Color? subColor = null)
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
                Outline[] mainOutlines = AddOutline(mainText, 4f, color);
                AddShadowTo(mainText, 6f);

                Text subText = NewText("Sub", rect, 54, Color.white);
                subText.rectTransform.anchorMin = subText.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                subText.rectTransform.sizeDelta = new Vector2(1000f, 90f);
                subText.rectTransform.anchoredPosition = new Vector2(0f, -95f);
                Outline[] subOutlines = AddOutline(subText, 2f, Color.white);

                b = new Burst { Rect = rect, Main = mainText, Sub = subText, MainOutlines = mainOutlines, SubOutlines = subOutlines, Group = group };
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
            SetOutlineColor(b.MainOutlines, color);
            b.Sub.color = subColor ?? Color.white;
            SetOutlineColor(b.SubOutlines, b.Sub.color);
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

        /// <summary>Yazinin kenar cizgisi: yazi rengi ne ise onun koyusu.</summary>
        private Outline[] AddOutline(Text text, float distance, Color textColor)
        {
            var outline = text.gameObject.AddComponent<Outline>();
            outline.effectDistance = new Vector2(distance, -distance);
            var outline2 = text.gameObject.AddComponent<Outline>();
            outline2.effectDistance = new Vector2(-distance, distance);
            var pair = new[] { outline, outline2 };
            SetOutlineColor(pair, textColor);
            return pair;
        }

        private static void SetOutlineColor(Outline[] outlines, Color textColor)
        {
            if (outlines == null)
                return;
            var dark = new Color(textColor.r * 0.4f, textColor.g * 0.4f, textColor.b * 0.4f, 1f);
            foreach (Outline o in outlines)
                o.effectColor = dark;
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
    

        // ------------------------------------------------------------------
        // Bonus hak parcasi: patlamadan hak sayacina ucar
        // ------------------------------------------------------------------

        private void SpawnChip(Vector2 from, float delay)
        {
            Chip c = null;
            foreach (Chip candidate in _chips)
            {
                if (!candidate.Active)
                {
                    c = candidate;
                    break;
                }
            }
            if (c == null)
            {
                Image bg = NewImage("BonusChip", _root, ShapeSprites.RoundedRect(0.5f), bonusColor);
                bg.type = Image.Type.Sliced;
                RectTransform rect = bg.rectTransform;
                rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
                rect.sizeDelta = new Vector2(150f, 100f);
                Text text = NewText("Label", rect, 64, Color.white);
                Stretch(text.rectTransform);
                AddOutline(text, 2f, Color.white);
                c = new Chip { Rect = rect, Text = text };
                _chips.Add(c);
            }

            c.Text.text = "+1";
            c.From = from;
            c.Age = 0f;
            c.Delay = delay;
            c.Active = true;
            c.Rect.localScale = Vector3.zero;
            c.Rect.anchoredPosition = from;
            c.Rect.gameObject.SetActive(true);
            c.Rect.SetAsLastSibling();
        }

        private void UpdateChips(float dt)
        {
            const float pop = 0.25f;
            const float fly = 0.5f;
            foreach (Chip c in _chips)
            {
                if (!c.Active)
                    continue;

                if (c.Delay > 0f)
                {
                    c.Delay -= dt;
                    continue;
                }

                c.Age += dt;
                if (c.Age < pop)
                {
                    c.Rect.localScale = Vector3.one * EaseOutBack(c.Age / pop);
                    continue;
                }

                float k = Mathf.Clamp01((c.Age - pop) / fly);
                Vector2 to = BudgetPosition();
                Vector2 control = (c.From + to) * 0.5f + new Vector2(260f, 0f);
                float e = k * k * (3f - 2f * k);
                Vector2 a = Vector2.Lerp(c.From, control, e);
                Vector2 b = Vector2.Lerp(control, to, e);
                c.Rect.anchoredPosition = Vector2.Lerp(a, b, e);
                c.Rect.localScale = Vector3.one * Mathf.Lerp(1f, 0.45f, e);

                if (k >= 1f)
                {
                    c.Active = false;
                    c.Rect.gameObject.SetActive(false);
                    _budgetPunch = 1f;
                }
            }
        }
}
}
