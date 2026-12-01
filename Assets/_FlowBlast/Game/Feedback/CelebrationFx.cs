using System.Collections.Generic;
using FlowBlast.Core;
using UnityEngine;
using UnityEngine.UI;

namespace FlowBlast.Game
{
    /// <summary>
    /// Tur sonu kutlama efektleri (GameHud'un canvas'inda, kodla uretilir; gorsel dosyasi gerekmez):
    ///  - Tur temizlendi: tahtanin ortasindan yukari dogru konfeti patlamasi (turun paleti + canli renkler).
    ///  - Tahta taslar dahil tamamen bos (TERTEMIZ): daha buyuk konfeti, asagidan yukselip patlayan balonlar,
    ///    tahta sarsintisi ve daha buyuk kutlama yazisi.
    ///  - V2'de kutlama yazisi duruma gore: "TERTEMIZ!" / "TEMIZLENDI!".
    /// GameHud kutlama yazisini gosterdikten hemen sonra calisir (ayni olayi ondan sonra dinler).
    /// </summary>
    public sealed class CelebrationFx : MonoBehaviour
    {
        [Header("Konfeti")]
        [SerializeField, Min(0)] private int confettiCount = 60;
        [SerializeField, Min(0)] private int allClearConfettiCount = 140;
        [Tooltip("Konfeti cikis hizi araligi (canvas birimi / sn).")]
        [SerializeField] private Vector2 confettiSpeed = new Vector2(1300f, 2500f);
        [SerializeField, Min(0f)] private float gravity = 3000f;
        [SerializeField] private Vector2 confettiLife = new Vector2(1.5f, 2.2f);

        [Header("Balonlar (tahta tamamen bos)")]
        [SerializeField, Min(0)] private int balloonCount = 8;
        [SerializeField] private Vector2 balloonSpeed = new Vector2(900f, 1300f);
        [Tooltip("Balonlarin hepsinin cikmasi icin gecen sure (sn).")]
        [SerializeField, Min(0f)] private float balloonSpawnWindow = 0.5f;
        [SerializeField, Min(0)] private int balloonPopPieces = 16;

        [Header("Tahta tamamen bos")]
        [SerializeField, Min(0f)] private float allClearShake = 0.3f;
        [SerializeField, Min(1f)] private float allClearTextScale = 1.25f;

        [Header("Renkler")]
        [SerializeField] private Color[] colors =
        {
            new Color(1f, 0.91f, 0.165f),
            new Color(1f, 0.42f, 0.64f),
            new Color(0.3f, 0.85f, 1f),
            new Color(0.549f, 0.776f, 0.247f),
            new Color(1f, 0.6f, 0.2f),
            new Color(0.72f, 0.5f, 1f),
            Color.white
        };

        private GameSession _session;
        private BoardView _board;
        private SfxPlayer _sfx;
        private RectTransform _root;
        private Text _celebrateText;
        private int _baseFontSize;
        private Color _paletteLight = Color.white;
        private Color _paletteDark = Color.white;
        private readonly List<Piece> _pieces = new List<Piece>();
        private readonly List<Balloon> _balloons = new List<Balloon>();

        private sealed class Piece
        {
            public RectTransform Rect;
            public Image Image;
            public Color Color;
            public Vector2 Pos;
            public Vector2 Vel;
            public float Angle;
            public float Spin;
            public float Flutter;
            public float Phase;
            public float Age;
            public float Life;
            public bool Active;
        }

        private sealed class Balloon
        {
            public RectTransform Rect;
            public Image Body;
            public Color Color;
            public Vector2 Pos;
            public float Speed;
            public float PopY;
            public float Phase;
            public float Delay;
            public float Age;
            public bool Active;
        }

        public void Bind(GameSession session, BoardView board, GameHud hud, SfxPlayer sfx)
        {
            Unbind();
            _session = session;
            _board = board;
            _sfx = sfx;

            if (_root == null && hud != null)
                Build(hud);

            if (_board != null)
                _board.ClearFinished += OnClearFinished;
        }

        private void OnDestroy()
        {
            Unbind();
        }

        private void Unbind()
        {
            if (_board != null)
                _board.ClearFinished -= OnClearFinished;
            _board = null;
            _session = null;
        }

        private void Build(GameHud hud)
        {
            Transform canvas = hud.transform;

            // GameHud kutlama yazisini canvas'ta "Celebrate" adiyla olusturur.
            Transform celebrate = canvas.Find("Celebrate");
            _celebrateText = celebrate != null ? celebrate.GetComponent<Text>() : null;
            if (_celebrateText != null)
                _baseFontSize = _celebrateText.fontSize;

            var go = new GameObject("CelebrationFx", typeof(RectTransform));
            go.transform.SetParent(canvas, false);
            _root = (RectTransform)go.transform;
            _root.anchorMin = Vector2.zero;
            _root.anchorMax = Vector2.one;
            _root.offsetMin = Vector2.zero;
            _root.offsetMax = Vector2.zero;

            // Kutlama yazisinin altinda; oyun bitti / menu katmanlarinin altinda
            if (celebrate != null)
                _root.SetSiblingIndex(celebrate.GetSiblingIndex());
        }

        // ------------------------------------------------------------------
        // Olay
        // ------------------------------------------------------------------

        private void OnClearFinished(ReleaseResult result)
        {
            if (_session == null || _session.State == null || _root == null)
                return;
            if (!result.RoundComplete || result.GameOver)
                return;

            // V2: siradan tur sonu sessiz gecer (sadece tahta parlamasi, GameHud'da). Yalnizca nadir All Clear
            // (eski taslar da temizlendi) kutlanir: tahtadan konfeti patlamasi + hafif sarsinti. Balon ve yazi yok;
            // "ALL CLEAR!" yazisini tek kanal olan ComboHud gosterir.
            if (_session.IsV2)
            {
                if (!result.IsPerfect || _session.TutorialActive)
                    return;
                if (_board != null)
                {
                    RoundPalette p = _board.CurrentPalette;
                    _paletteLight = p.light;
                    _paletteDark = p.dark;
                }
                Burst(BoardCenter(), Mathf.RoundToInt(allClearConfettiCount * 0.6f), null, false, confettiSpeed, 75f);
                if (_board != null && allClearShake > 0f)
                    _board.Shake(allClearShake * 0.6f);
                return;
            }

            // GameHud kutlamayi bastirdiysa (tutorial sonu) biz de kutlamayiz
            if (_celebrateText != null && !_celebrateText.gameObject.activeSelf)
                return;

            Board b = _session.State.Board;
            bool allClear = b.Count(CellType.Rock) == 0 && b.Count(CellType.Block) == 0;

            if (_board != null)
            {
                RoundPalette palette = _board.CurrentPalette;
                _paletteLight = palette.light;
                _paletteDark = palette.dark;
            }

            if (_celebrateText != null)
            {
                if (_session.IsV2)
                    _celebrateText.text = Loc.GetRandom(allClear ? "celebrate.allclear" : "celebrate.cleared");
                _celebrateText.fontSize = allClear ? Mathf.RoundToInt(_baseFontSize * allClearTextScale) : _baseFontSize;
            }

            Vector2 center = BoardCenter();
            Burst(center, allClear ? allClearConfettiCount : confettiCount, null, false, confettiSpeed, 75f);

            if (allClear)
            {
                SpawnBalloons();
                if (_board != null && allClearShake > 0f)
                    _board.Shake(allClearShake);
            }
        }

        // ------------------------------------------------------------------
        // Konfeti
        // ------------------------------------------------------------------

        /// <param name="spreadDegrees">Yukari yonden sapma; 180 = her yone.</param>
        private void Burst(Vector2 origin, int count, Color? color, bool round, Vector2 speed, float spreadDegrees)
        {
            for (int i = 0; i < count; i++)
            {
                Piece p = TakePiece();
                float angle = (90f + Random.Range(-spreadDegrees, spreadDegrees)) * Mathf.Deg2Rad;
                float s = Random.Range(speed.x, speed.y);

                p.Color = color ?? PickColor();
                p.Image.sprite = round ? ShapeSprites.Circle : ShapeSprites.Square;
                float size = round ? Random.Range(14f, 26f) : Random.Range(18f, 34f);
                p.Rect.sizeDelta = round ? new Vector2(size, size) : new Vector2(size, size * Random.Range(0.45f, 0.7f));
                p.Pos = origin + Random.insideUnitCircle * 40f;
                p.Vel = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * s;
                p.Angle = Random.Range(0f, 360f);
                p.Spin = Random.Range(-720f, 720f);
                p.Flutter = Random.Range(6f, 14f);
                p.Phase = Random.Range(0f, Mathf.PI * 2f);
                p.Age = 0f;
                p.Life = Random.Range(confettiLife.x, confettiLife.y);
                p.Active = true;
                p.Rect.gameObject.SetActive(true);
            }
        }

        private Piece TakePiece()
        {
            foreach (Piece p in _pieces)
            {
                if (!p.Active)
                    return p;
            }

            var go = new GameObject("Confetti", typeof(RectTransform));
            go.transform.SetParent(_root, false);
            var image = go.AddComponent<Image>();
            image.raycastTarget = false;
            var piece = new Piece { Rect = (RectTransform)go.transform, Image = image };
            piece.Rect.anchorMin = piece.Rect.anchorMax = new Vector2(0.5f, 0.5f);
            _pieces.Add(piece);
            return piece;
        }

        private Color PickColor()
        {
            int extra = 2; // turun paletinden iki renk
            int total = (colors != null ? colors.Length : 0) + extra;
            int i = Random.Range(0, total);
            if (i == 0)
                return _paletteLight;
            if (i == 1)
                return _paletteDark;
            return colors[i - extra];
        }

        // ------------------------------------------------------------------
        // Balonlar
        // ------------------------------------------------------------------

        private void SpawnBalloons()
        {
            Rect area = _root.rect;
            for (int i = 0; i < balloonCount; i++)
            {
                Balloon b = TakeBalloon();
                b.Color = PickColor();
                if (b.Color == Color.white)
                    b.Color = colors[0];
                b.Body.color = b.Color;

                float t = balloonCount <= 1 ? 0.5f : i / (float)(balloonCount - 1);
                float x = Mathf.Lerp(-area.width * 0.4f, area.width * 0.4f, t) + Random.Range(-40f, 40f);
                b.Pos = new Vector2(x, -area.height * 0.5f - 160f);
                b.Speed = Random.Range(balloonSpeed.x, balloonSpeed.y);
                b.PopY = Random.Range(-area.height * 0.05f, area.height * 0.32f);
                b.Phase = Random.Range(0f, Mathf.PI * 2f);
                b.Delay = Random.Range(0f, balloonSpawnWindow);
                b.Age = 0f;
                b.Active = true;
                b.Rect.anchoredPosition = b.Pos;
                b.Rect.gameObject.SetActive(false);
            }
        }

        private Balloon TakeBalloon()
        {
            foreach (Balloon b in _balloons)
            {
                if (!b.Active)
                    return b;
            }

            var go = new GameObject("Balloon", typeof(RectTransform));
            go.transform.SetParent(_root, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(120f, 145f);

            Image str = NewImage("String", rect, ShapeSprites.Square, new Color(1f, 1f, 1f, 0.55f));
            str.rectTransform.sizeDelta = new Vector2(4f, 90f);
            str.rectTransform.anchoredPosition = new Vector2(0f, -115f);

            Image body = NewImage("Body", rect, ShapeSprites.Circle, Color.white);
            body.rectTransform.sizeDelta = new Vector2(120f, 145f);

            Image knot = NewImage("Knot", body.rectTransform, ShapeSprites.Circle, new Color(0f, 0f, 0f, 0.18f));
            knot.rectTransform.sizeDelta = new Vector2(18f, 14f);
            knot.rectTransform.anchoredPosition = new Vector2(0f, -72f);

            Image shine = NewImage("Shine", body.rectTransform, ShapeSprites.Circle, new Color(1f, 1f, 1f, 0.45f));
            shine.rectTransform.sizeDelta = new Vector2(28f, 40f);
            shine.rectTransform.anchoredPosition = new Vector2(-28f, 30f);
            shine.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 25f);

            var balloon = new Balloon { Rect = rect, Body = body };
            _balloons.Add(balloon);
            return balloon;
        }

        private void PopBalloon(Balloon b, Vector2 at)
        {
            b.Active = false;
            b.Rect.gameObject.SetActive(false);
            Burst(at, balloonPopPieces, b.Color, true, new Vector2(500f, 1100f), 180f);
            Burst(at, balloonPopPieces / 2, null, false, new Vector2(400f, 900f), 180f);
            Haptics.Play(HapticType.Medium);
            if (_sfx != null)
                _sfx.Pop(1, false);
        }

        // ------------------------------------------------------------------
        // Her kare
        // ------------------------------------------------------------------

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f)
                return;

            UpdatePieces(dt);
            UpdateBalloons(dt);
        }

        private void UpdatePieces(float dt)
        {
            float drag = Mathf.Clamp01(1f - 1.4f * dt);
            foreach (Piece p in _pieces)
            {
                if (!p.Active)
                    continue;

                p.Age += dt;
                if (p.Age >= p.Life)
                {
                    p.Active = false;
                    p.Rect.gameObject.SetActive(false);
                    continue;
                }

                p.Vel.y -= gravity * dt;
                p.Vel *= drag;
                p.Pos += p.Vel * dt;
                p.Pos.x += Mathf.Sin(p.Age * p.Flutter + p.Phase) * 90f * dt;
                p.Angle += p.Spin * dt;

                p.Rect.anchoredPosition = p.Pos;
                p.Rect.localRotation = Quaternion.Euler(0f, 0f, p.Angle);
                // Kagit gibi donme: yatay olcek salinir
                float flip = Mathf.Max(0.2f, Mathf.Abs(Mathf.Cos(p.Age * p.Flutter + p.Phase)));
                p.Rect.localScale = new Vector3(flip, 1f, 1f);

                float k = p.Age / p.Life;
                Color c = p.Color;
                c.a = k < 0.7f ? 1f : 1f - (k - 0.7f) / 0.3f;
                p.Image.color = c;
            }
        }

        private void UpdateBalloons(float dt)
        {
            foreach (Balloon b in _balloons)
            {
                if (!b.Active)
                    continue;

                b.Age += dt;
                if (b.Age < b.Delay)
                    continue;
                if (!b.Rect.gameObject.activeSelf)
                    b.Rect.gameObject.SetActive(true);

                float live = b.Age - b.Delay;
                b.Pos.y += b.Speed * dt;
                float sway = Mathf.Sin(live * 2.4f + b.Phase) * 35f;
                Vector2 at = new Vector2(b.Pos.x + sway, b.Pos.y);
                b.Rect.anchoredPosition = at;
                b.Rect.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(live * 2.4f + b.Phase + 1f) * 8f);

                if (b.Pos.y >= b.PopY)
                {
                    // Patlamadan hemen once hafif sisme
                    PopBalloon(b, at);
                }
                else
                {
                    float remaining = b.PopY - b.Pos.y;
                    float swell = remaining < 120f ? 1f + 0.12f * (1f - remaining / 120f) : 1f;
                    b.Rect.localScale = Vector3.one * swell;
                }
            }
        }

        // ------------------------------------------------------------------
        // Yardimcilar
        // ------------------------------------------------------------------

        private Vector2 BoardCenter()
        {
            if (_board == null)
                return Vector2.zero;

            Camera cam = _board.TargetCamera != null ? _board.TargetCamera : Camera.main;
            if (cam == null)
                return Vector2.zero;

            Vector3 screen = cam.WorldToScreenPoint(_board.transform.position);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_root, screen, null, out Vector2 local);
            return local;
        }

        private static Image NewImage(string name, Transform parent, Sprite sprite, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var image = go.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            return image;
        }
    }
}
