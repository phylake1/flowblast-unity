using System;
using System.Collections;
using System.Collections.Generic;
using FlowBlast.Core;
using UnityEngine;

namespace FlowBlast.Game
{
    /// <summary>Bir turun renk cifti.</summary>
    [Serializable]
    public struct RoundPalette
    {
        [Tooltip("Blok dolgusu ve oyuncu cizgisinin cercevesi.")]
        public Color light;

        [Tooltip("Blok cercevesi ve oyuncu cizgisinin dolgusu.")]
        public Color dark;

        public RoundPalette(Color light, Color dark)
        {
            this.light = light;
            this.dark = dark;
        }
    }

    /// <summary>
    /// Tahtayi ekrana cizer ve animasyonlari oynatir. Kural bilmez; sadece GameSession'daki durumu gosterir.
    ///
    /// Gorsel dil:
    ///  - Bos hucre: koyu mor yuvarlak kare.
    ///  - Blok: acik dolgu + koyu cerceve. Oyuncu cizgisi: tersi (koyu dolgu + acik cerceve).
    ///  - Komsu bloklar (ve cizginin ardisik hucreleri) aralarindaki bogumla birlesir: iki hucre merkezi
    ///    arasina daha dar bir kopru cizilir; once tum cerceveler, sonra tum dolgular cizildigi icin
    ///    birlesim yerleri kendiliginden kaynasir.
    ///  - Her turda renk cifti degisir.
    /// Inspector'daki tum ayarlar oyun calisirken degistirilip denenebilir.
    /// </summary>
    public sealed class BoardView : MonoBehaviour
    {
        private const int OrderEmpty = 0;
        private const int OrderBorder = 10;
        private const int OrderFill = 11;
        private const int OrderPathBorder = 20;
        private const int OrderPathFill = 21;
        private const int OrderParticles = 30;

        [Header("Yerlesim")]
        [SerializeField, Min(0.1f)] private float cellSize = 1f;
        [Tooltip("Hucreler arasi bosluk, hucre boyutuna oranla.")]
        [SerializeField, Range(0f, 0.4f)] private float cellGap = 0.125f;
        [SerializeField, Range(0f, 0.5f)] private float cornerRadius = 0.16f;
        [SerializeField, Range(0.01f, 0.2f)] private float borderWidth = 0.05f;
        [Tooltip("Komsu hucreleri birlestiren bogumun kalinligi, hucreye oranla.")]
        [SerializeField, Range(0.3f, 1f)] private float neckRatio = 0.72f;
        [Tooltip("Ekranin ustu ile tahtanin ust kenari arasi (ekran yuksekligine oran). Skor ve hak burada durur.")]
        [SerializeField, Range(0f, 0.6f)] private float topFraction = 0.40f;
        [Tooltip("Tahtanin altinda birakilacak en az bosluk (ekran yuksekligine oran).")]
        [SerializeField, Range(0f, 0.4f)] private float bottomFraction = 0.12f;
        [SerializeField, Min(0f)] private float sideMargin = 0.3f;

        [Header("Renkler")]
        [SerializeField] private Color backgroundColor = Hex(0x16103F);
        [SerializeField] private Color emptyColor = Hex(0x33306E);
        [Tooltip("Bosa cizilen cizgilerden kalan taslar: tum turlarda ayni gri.")]
        [SerializeField] private Color rockFill = Hex(0x8B8B96);
        [SerializeField] private Color rockBorder = Hex(0x50505A);
        [SerializeField] private Color flashColor = Color.white;
        [Tooltip("Her tur sirayla bir sonraki renk cifti kullanilir.")]
        [SerializeField] private RoundPalette[] palettes =
        {
            new RoundPalette(Hex(0xDE0078), Hex(0x8C004A)), // pembe
            new RoundPalette(Hex(0xFF8A1F), Hex(0xA34800)), // turuncu
            new RoundPalette(Hex(0x19C3DD), Hex(0x08698A)), // camgobegi
            new RoundPalette(Hex(0x3FCC5C), Hex(0x187332)), // yesil
            new RoundPalette(Hex(0x9C5CFF), Hex(0x5226AD)), // mor
            new RoundPalette(Hex(0xFF4F5A), Hex(0xA0182B)), // kirmizi
            new RoundPalette(Hex(0x3F86FF), Hex(0x1B43A3)), // mavi
            new RoundPalette(Hex(0xA6D82C), Hex(0x557A0E)), // limon
        };

        [Header("Animasyon")]
        [SerializeField, Min(0.05f)] private float clearDuration = 0.38f;
        [Tooltip("Patlayan hucrelerin sirayla patlamasi icin hucre basina gecikme.")]
        [SerializeField, Min(0f)] private float clearStagger = 0.015f;
        [SerializeField, Min(0.05f)] private float popInDuration = 0.24f;
        [SerializeField, Min(0f)] private float popInStagger = 0.018f;
        [Tooltip("Cizim sirasinda patlayacak hatlarin nabiz buyuklugu.")]
        [SerializeField, Range(0f, 0.2f)] private float previewPulse = 0.06f;
        [SerializeField, Min(0f)] private float previewPulseSpeed = 11f;

        [Header("Sarsinti")]
        [SerializeField, Min(0f)] private float shakeStrength = 0.07f;
        [SerializeField, Min(0f)] private float comboShakeStrength = 0.16f;
        [SerializeField, Min(0.01f)] private float shakeDuration = 0.22f;

        [Header("Parcaciklar")]
        [SerializeField, Range(0, 30)] private int particlesPerCell = 7;
        [SerializeField, Min(0f)] private float particleSpeed = 4.5f;
        [SerializeField, Min(0.05f)] private float particleLifetime = 0.6f;
        [SerializeField, Min(0.01f)] private float particleSize = 0.2f;
        [SerializeField] private float particleGravity = -12f;

        /// <summary>Patlama animasyonu bitti (patlama olmasa bile her birakmada bir kez tetiklenir).</summary>
        public event Action<ReleaseResult> ClearFinished;

        private sealed class CellVisual
        {
            public Transform Root;
            public SpriteRenderer Empty;
            public SpriteRenderer Border;
            public SpriteRenderer Fill;
        }

        private sealed class Bridge
        {
            public int A;
            public int B;
            public SpriteRenderer Border;
            public SpriteRenderer Fill;
        }

        private GameSession _session;
        private Camera _camera;
        private CellVisual[] _cells;
        private Bridge[] _bridges;
        private bool[] _animating;
        private int[] _pathOrder;
        private int _size;
        private int _busy;
        private Vector2Int _lastScreenSize;
        private Vector3 _cameraBase;
        private float _shakeTime;
        private float _shakeAmount;
        private Coroutine _popIn;
        private readonly List<int> _popInCells = new List<int>();
        private readonly List<int> _pulsing = new List<int>();
        private readonly List<int> _pulseNext = new List<int>();
        private ParticlePool _particles;

        /// <summary>Patlama animasyonu suruyor; bu sirada cizim yapilmaz.</summary>
        public bool IsBusy => _busy > 0;

        public float CellSize => cellSize;

        /// <summary>Tahtanin dunya biriminde yarim yuksekligi (hucre izgarasi).</summary>
        public float HalfExtent => _size * cellSize * 0.5f;
        public Camera TargetCamera => _camera;

        /// <summary>Bu turun renk cifti.</summary>
        public RoundPalette CurrentPalette
        {
            get
            {
                if (palettes == null || palettes.Length == 0)
                    return new RoundPalette(Hex(0xDE0078), Hex(0x8C004A));
                int round = _session != null && _session.State != null ? _session.State.Round : 1;
                return palettes[Mathf.Max(0, round - 1) % palettes.Length];
            }
        }

        private float VisualSize => cellSize * (1f - cellGap);

        /// <summary>Hucrenin ekrandaki kenar uzunlugu (bosluk haric).</summary>
        public float VisualCellSize => VisualSize;

        public float CornerRadius => cornerRadius;

        public void Bind(GameSession session, Camera targetCamera)
        {
            Unbind();

            _session = session ?? throw new ArgumentNullException(nameof(session));
            _camera = targetCamera;

            _session.Updated += Render;
            _session.RoundStarted += OnRoundStarted;
            _session.Released += OnReleased;

            Build();
            FitCamera();
            Render();
        }

        private void OnDestroy()
        {
            Unbind();
        }

        private void Unbind()
        {
            if (_session == null)
                return;

            _session.Updated -= Render;
            _session.RoundStarted -= OnRoundStarted;
            _session.Released -= OnReleased;
            _session = null;
        }

        private void Update()
        {
            if (_camera == null || _cells == null)
                return;

            if (Screen.width != _lastScreenSize.x || Screen.height != _lastScreenSize.y)
                FitCamera();

            UpdatePreviewPulse();
            _particles?.Tick(Time.deltaTime);
            UpdateShake();
        }

        // ------------------------------------------------------------------
        // Koordinatlar
        // ------------------------------------------------------------------

        /// <summary>Hucrenin tahtaya gore yerel merkezi. (0,0) sol ust hucre.</summary>
        public Vector2 CellCenter(int x, int y)
        {
            float half = (_size - 1) * 0.5f;
            return new Vector2((x - half) * cellSize, (half - y) * cellSize);
        }

        /// <summary>Hucrenin dunya koordinatindaki merkezi (arayuzde yazi cikarmak icin).</summary>
        public Vector3 CellWorldPosition(CellPos cell)
        {
            return transform.TransformPoint(CellCenter(cell.X, cell.Y));
        }

        /// <summary>Ekran noktasini tahtanin yerel koordinatina cevirir.</summary>
        public Vector2 ScreenToLocal(Vector2 screenPos)
        {
            if (_camera == null)
                return new Vector2(float.MaxValue, float.MaxValue);

            Vector3 world = _camera.ScreenToWorldPoint(new Vector3(screenPos.x, screenPos.y, 0f));
            return transform.InverseTransformPoint(world);
        }

        /// <summary>Yerel noktanin denk geldigi hucre. Tahtanin disindaysa false.</summary>
        public bool TryGetCellFromLocal(Vector2 local, out CellPos cell)
        {
            float half = _size * cellSize * 0.5f;
            int x = Mathf.FloorToInt((local.x + half) / cellSize);
            int y = Mathf.FloorToInt((half - local.y) / cellSize);
            cell = new CellPos(x, y);
            return x >= 0 && x < _size && y >= 0 && y < _size;
        }

        // ------------------------------------------------------------------
        // Kurulum
        // ------------------------------------------------------------------

        private void Build()
        {
            int size = _session.Config.BoardSize;
            if (_cells != null && _size == size)
                return;

            for (int i = transform.childCount - 1; i >= 0; i--)
                Destroy(transform.GetChild(i).gameObject);

            _size = size;
            int count = size * size;
            _cells = new CellVisual[count];
            _animating = new bool[count];
            _pathOrder = new int[count];

            float s = VisualSize;
            float b = borderWidth;
            Sprite outer = ShapeSprites.RoundedRect(cornerRadius);
            Sprite inner = ShapeSprites.RoundedRect(Mathf.Max(0.01f, cornerRadius - b));

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    var root = new GameObject($"Cell {x},{y}").transform;
                    root.SetParent(transform, false);
                    root.localPosition = CellCenter(x, y);

                    _cells[y * size + x] = new CellVisual
                    {
                        Root = root,
                        Empty = CreateSliced(root, "Empty", outer, new Vector2(s, s), emptyColor, OrderEmpty),
                        Border = CreateSliced(root, "Border", outer, new Vector2(s, s), Color.white, OrderBorder),
                        Fill = CreateSliced(root, "Fill", inner, new Vector2(s - 2f * b, s - 2f * b), Color.white, OrderFill)
                    };
                }
            }

            // Bogumlar: her yatay ve dikey komsu cift icin bir kopru
            var bridges = new List<Bridge>();
            var bridgeRoot = new GameObject("Bridges").transform;
            bridgeRoot.SetParent(transform, false);
            float t = s * neckRatio;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    if (x + 1 < size)
                        bridges.Add(CreateBridge(bridgeRoot, x, y, x + 1, y, new Vector2(cellSize, t), new Vector2(cellSize, t - 2f * b)));
                    if (y + 1 < size)
                        bridges.Add(CreateBridge(bridgeRoot, x, y, x, y + 1, new Vector2(t, cellSize), new Vector2(t - 2f * b, cellSize)));
                }
            }
            _bridges = bridges.ToArray();

            var fxRoot = new GameObject("Particles").transform;
            fxRoot.SetParent(transform, false);
            _particles = new ParticlePool(fxRoot, 240, OrderParticles);
        }

        private Bridge CreateBridge(Transform parent, int ax, int ay, int bx, int by, Vector2 borderSize, Vector2 fillSize)
        {
            var go = new GameObject($"Bridge {ax},{ay}-{bx},{by}");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = (CellCenter(ax, ay) + CellCenter(bx, by)) * 0.5f;

            return new Bridge
            {
                A = ay * _size + ax,
                B = by * _size + bx,
                Border = CreateScaled(go.transform, "Border", borderSize, OrderBorder),
                Fill = CreateScaled(go.transform, "Fill", fillSize, OrderFill)
            };
        }

        private static SpriteRenderer CreateSliced(Transform parent, string name, Sprite sprite, Vector2 size, Color color, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.drawMode = SpriteDrawMode.Sliced;
            sr.size = size;
            sr.color = color;
            sr.sortingOrder = order;
            return sr;
        }

        private static SpriteRenderer CreateScaled(Transform parent, string name, Vector2 size, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localScale = new Vector3(size.x, size.y, 1f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = ShapeSprites.Square;
            sr.sortingOrder = order;
            sr.enabled = false;
            return sr;
        }

        /// <summary>
        /// Tahtayi ekrana yerlestirir: yanlardan tasmaz, ustte skor ve hak icin yer birakir.
        /// </summary>
        private void FitCamera()
        {
            _lastScreenSize = new Vector2Int(Screen.width, Screen.height);
            if (_camera == null || !_camera.orthographic)
                return;

            _camera.backgroundColor = backgroundColor;

            float halfBoard = _size * cellSize * 0.5f;
            float usable = Mathf.Max(0.1f, 1f - topFraction - bottomFraction);
            float byWidth = (halfBoard + sideMargin) / _camera.aspect;
            float byHeight = halfBoard / usable;
            float ortho = Mathf.Max(byWidth, byHeight);
            _camera.orthographicSize = ortho;

            // Tahtanin ust kenari ekranin ustunden topFraction kadar asagida olsun
            Vector3 boardPos = transform.position;
            float camY = boardPos.y + halfBoard + 2f * ortho * topFraction - ortho;
            _cameraBase = new Vector3(boardPos.x, camY, _camera.transform.position.z);
            _camera.transform.position = _cameraBase;
        }

        // ------------------------------------------------------------------
        // Cizim
        // ------------------------------------------------------------------

        private void Render()
        {
            if (_session == null || _session.State == null || _cells == null)
                return;

            Board board = _session.State.Board;
            RoundPalette palette = CurrentPalette;

            for (int i = 0; i < _pathOrder.Length; i++)
                _pathOrder[i] = -1;
            IReadOnlyList<CellPos> path = _session.CurrentPath;
            for (int k = 0; k < path.Count; k++)
                _pathOrder[path[k].Y * _size + path[k].X] = k;

            for (int i = 0; i < _cells.Length; i++)
            {
                if (_animating[i])
                    continue;

                CellVisual cell = _cells[i];
                cell.Root.localScale = Vector3.one;
                cell.Empty.color = emptyColor;

                if (_pathOrder[i] >= 0)
                {
                    SetCell(cell, palette.light, palette.dark, OrderPathBorder, OrderPathFill);
                    continue;
                }

                switch (board.Get(i % _size, i / _size))
                {
                    case CellType.Block:
                        SetCell(cell, palette.dark, palette.light, OrderBorder, OrderFill);
                        break;
                    case CellType.Rock:
                        SetCell(cell, rockBorder, rockFill, OrderBorder, OrderFill);
                        break;
                    default:
                        cell.Border.enabled = false;
                        cell.Fill.enabled = false;
                        break;
                }
            }

            foreach (Bridge br in _bridges)
            {
                bool show = false;
                Color border = default, fill = default;
                int orderBorder = OrderBorder, orderFill = OrderFill;

                if (!_animating[br.A] && !_animating[br.B])
                {
                    int pa = _pathOrder[br.A], pb = _pathOrder[br.B];
                    if (pa >= 0 && pb >= 0 && Mathf.Abs(pa - pb) == 1)
                    {
                        show = true;
                        border = palette.light;
                        fill = palette.dark;
                        orderBorder = OrderPathBorder;
                        orderFill = OrderPathFill;
                    }
                    else if (pa < 0 && pb < 0)
                    {
                        CellType ta = board.Get(br.A % _size, br.A / _size);
                        CellType tb = board.Get(br.B % _size, br.B / _size);
                        if (ta == tb && ta == CellType.Block)
                        {
                            show = true;
                            border = palette.dark;
                            fill = palette.light;
                        }
                        else if (ta == tb && ta == CellType.Rock)
                        {
                            show = true;
                            border = rockBorder;
                            fill = rockFill;
                        }
                    }
                }

                br.Border.enabled = show;
                br.Fill.enabled = show;
                if (!show)
                    continue;

                br.Border.color = border;
                br.Fill.color = fill;
                br.Border.sortingOrder = orderBorder;
                br.Fill.sortingOrder = orderFill;
            }
        }

        private static void SetCell(CellVisual cell, Color border, Color fill, int orderBorder, int orderFill)
        {
            cell.Border.enabled = true;
            cell.Fill.enabled = true;
            cell.Border.color = border;
            cell.Fill.color = fill;
            cell.Border.sortingOrder = orderBorder;
            cell.Fill.sortingOrder = orderFill;
        }

        /// <summary>Cizim sirasinda: parmak birakilirsa patlayacak hatlar nabiz gibi atar.</summary>
        private void UpdatePreviewPulse()
        {
            _pulseNext.Clear();
            ReleaseResult preview = _session != null && !IsBusy ? _session.Preview : null;
            if (preview != null)
            {
                foreach (CellPos c in preview.ClearedCells)
                {
                    int i = c.Y * _size + c.X;
                    if (!_animating[i])
                        _pulseNext.Add(i);
                }
            }

            foreach (int i in _pulsing)
            {
                if (!_pulseNext.Contains(i) && !_animating[i])
                    _cells[i].Root.localScale = Vector3.one;
            }

            _pulsing.Clear();
            float scale = 1f + previewPulse * (0.5f + 0.5f * Mathf.Sin(Time.time * previewPulseSpeed));
            foreach (int i in _pulseNext)
            {
                _cells[i].Root.localScale = Vector3.one * scale;
                _pulsing.Add(i);
            }
        }

        // ------------------------------------------------------------------
        // Animasyonlar
        // ------------------------------------------------------------------

        private void OnReleased(ReleaseResult result)
        {
            StartCoroutine(ClearRoutine(result));
        }

        /// <summary>
        /// Patlama: hucreler sirayla beyaz parlar, sisip kuculerek kaybolur; renkli parcaciklar sacilir;
        /// ekran hafifce sarsilir (kombo'da daha guclu).
        /// </summary>
        private IEnumerator ClearRoutine(ReleaseResult result)
        {
            _busy++;

            int n = result.ClearedCells.Count;
            var indices = new List<int>(n);
            var fills = new List<Color>(n);
            var borders = new List<Color>(n);

            foreach (CellPos c in result.ClearedCells)
            {
                int i = c.Y * _size + c.X;
                indices.Add(i);
                _animating[i] = true;
            }

            if (n > 0)
            {
                // Kopruleri gizle (animasyondaki hucrelere bagli olanlar)
                Render();

                RoundPalette palette = CurrentPalette;
                foreach (int i in indices)
                {
                    CellVisual cell = _cells[i];
                    Color fill = cell.Fill.enabled ? cell.Fill.color : palette.light;
                    Color border = cell.Border.enabled ? cell.Border.color : palette.dark;
                    fills.Add(fill);
                    borders.Add(border);
                    cell.Border.enabled = true;
                    cell.Fill.enabled = true;

                    Vector2 center = CellCenter(i % _size, i / _size);
                    _particles.Emit(center, fill, particlesPerCell, particleSpeed, particleLifetime, particleSize, particleGravity);
                }

                Shake(result.IsCombo ? comboShakeStrength : shakeStrength);

                float total = clearDuration + clearStagger * (n - 1);
                float t = 0f;
                while (t < total)
                {
                    t += Time.deltaTime;
                    for (int j = 0; j < n; j++)
                    {
                        float k = Mathf.Clamp01((t - j * clearStagger) / clearDuration);
                        CellVisual cell = _cells[indices[j]];

                        // 0-0.3: beyaza parlayip siser, 0.3-1: kuculerek kaybolur
                        float flash = k < 0.3f ? k / 0.3f : 1f - (k - 0.3f) / 0.7f;
                        float scale = k < 0.3f ? Mathf.Lerp(1f, 1.18f, k / 0.3f) : Mathf.Lerp(1.18f, 0f, EaseInBack((k - 0.3f) / 0.7f));
                        cell.Fill.color = Color.Lerp(fills[j], flashColor, flash);
                        cell.Border.color = Color.Lerp(borders[j], flashColor, flash * 0.6f);
                        cell.Root.localScale = Vector3.one * Mathf.Max(0f, scale);
                    }
                    yield return null;
                }
            }

            foreach (int i in indices)
                _animating[i] = false;

            _busy--;
            Render();
            ClearFinished?.Invoke(result);
        }

        private void OnRoundStarted()
        {
            StopPopIn();
            _popIn = StartCoroutine(PopInRoutine());
        }

        /// <summary>Yeni turun bloklari sirayla "pit" diye belirir.</summary>
        private IEnumerator PopInRoutine()
        {
            Board board = _session.State.Board;
            RoundPalette palette = CurrentPalette;

            for (int i = 0; i < _cells.Length; i++)
            {
                if (board.Get(i % _size, i / _size) != CellType.Block)
                    continue;

                _popInCells.Add(i);
                _animating[i] = true;
                SetCell(_cells[i], palette.dark, palette.light, OrderBorder, OrderFill);
                _cells[i].Root.localScale = Vector3.zero;
            }

            float total = popInDuration + popInStagger * Mathf.Max(0, _popInCells.Count - 1);
            float t = 0f;
            while (t < total)
            {
                t += Time.deltaTime;
                for (int j = 0; j < _popInCells.Count; j++)
                {
                    float k = Mathf.Clamp01((t - j * popInStagger) / popInDuration);
                    _cells[_popInCells[j]].Root.localScale = Vector3.one * EaseOutBack(k);
                }
                yield return null;
            }

            _popIn = null;
            StopPopIn();
            Render();
        }

        private void StopPopIn()
        {
            if (_popIn != null)
            {
                StopCoroutine(_popIn);
                _popIn = null;
            }

            foreach (int i in _popInCells)
            {
                _animating[i] = false;
                _cells[i].Root.localScale = Vector3.one;
            }
            _popInCells.Clear();
        }

        /// <summary>Tur temizlendi: tahtanin her yerinden turun renginde konfeti.</summary>
        public void Celebrate()
        {
            if (_particles == null || _cells == null)
                return;

            RoundPalette palette = CurrentPalette;
            for (int i = 0; i < _cells.Length; i += 2)
            {
                Vector2 center = CellCenter(i % _size, i / _size);
                Color color = (i / 2) % 3 == 0 ? Color.white : palette.light;
                _particles.Emit(center, color, 3, particleSpeed * 1.3f, particleLifetime * 1.5f, particleSize * 0.9f, particleGravity * 0.6f);
            }
            Shake(comboShakeStrength * 0.6f);
        }

        /// <summary>Ekrani kisa sure sallar.</summary>
        public void Shake(float amount)
        {
            _shakeAmount = Mathf.Max(_shakeAmount, amount);
            _shakeTime = shakeDuration;
        }

        private void UpdateShake()
        {
            if (_shakeTime <= 0f)
                return;

            _shakeTime -= Time.deltaTime;
            if (_shakeTime <= 0f)
            {
                _shakeAmount = 0f;
                _camera.transform.position = _cameraBase;
                return;
            }

            float k = _shakeTime / shakeDuration;
            Vector2 offset = UnityEngine.Random.insideUnitCircle * (_shakeAmount * k * k);
            _camera.transform.position = _cameraBase + (Vector3)offset;
        }

        private static float EaseOutBack(float x)
        {
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            float p = x - 1f;
            return 1f + c3 * p * p * p + c1 * p * p;
        }

        private static float EaseInBack(float x)
        {
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            return c3 * x * x * x - c1 * x * x;
        }

        private static Color Hex(int rgb)
        {
            return new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f);
        }

        // ------------------------------------------------------------------
        // Parcaciklar
        // ------------------------------------------------------------------

        /// <summary>
        /// Hafif parcacik havuzu: onceden olusturulmus kucuk sprite'lar tekrar tekrar kullanilir.
        /// Unity'nin Particle System'i yerine bunu seciyoruz cunku renk her turda degisiyor ve
        /// ek materyal/shader ayari gerektirmiyor.
        /// </summary>
        private sealed class ParticlePool
        {
            private sealed class Particle
            {
                public Transform T;
                public SpriteRenderer Sr;
                public Vector2 Pos;
                public Vector2 Vel;
                public float Age;
                public float Life;
                public float Size;
                public float Spin;
                public Color Color;
                public bool Active;
            }

            private readonly Particle[] _pool;
            private int _next;

            public ParticlePool(Transform parent, int capacity, int order)
            {
                _pool = new Particle[capacity];
                for (int i = 0; i < capacity; i++)
                {
                    var go = new GameObject("P");
                    go.transform.SetParent(parent, false);
                    var sr = go.AddComponent<SpriteRenderer>();
                    sr.sprite = i % 2 == 0 ? ShapeSprites.Circle : ShapeSprites.Square;
                    sr.sortingOrder = order;
                    sr.enabled = false;
                    _pool[i] = new Particle { T = go.transform, Sr = sr };
                }
            }

            public void Emit(Vector2 origin, Color color, int count, float speed, float life, float size, float gravity)
            {
                for (int n = 0; n < count; n++)
                {
                    Particle p = _pool[_next];
                    _next = (_next + 1) % _pool.Length;

                    float angle = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                    float spd = speed * UnityEngine.Random.Range(0.4f, 1f);
                    p.Pos = origin + UnityEngine.Random.insideUnitCircle * 0.2f;
                    p.Vel = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * spd + Vector2.up * speed * 0.35f;
                    p.Age = 0f;
                    p.Life = life * UnityEngine.Random.Range(0.7f, 1.2f);
                    p.Size = size * UnityEngine.Random.Range(0.6f, 1.3f);
                    p.Spin = UnityEngine.Random.Range(-540f, 540f);
                    p.Color = Color.Lerp(color, Color.white, UnityEngine.Random.Range(0f, 0.35f));
                    p.Active = true;
                    p.Sr.enabled = true;
                    p.Sr.color = p.Color;
                    p.T.localPosition = p.Pos;
                    p.T.localRotation = Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(0f, 360f));
                    p.T.localScale = Vector3.one * p.Size;
                    Gravity = gravity;
                }
            }

            private float Gravity { get; set; }

            public void Tick(float dt)
            {
                foreach (Particle p in _pool)
                {
                    if (!p.Active)
                        continue;

                    p.Age += dt;
                    if (p.Age >= p.Life)
                    {
                        p.Active = false;
                        p.Sr.enabled = false;
                        continue;
                    }

                    p.Vel.y += Gravity * dt;
                    p.Vel *= 1f - 1.5f * dt;
                    p.Pos += p.Vel * dt;

                    float k = p.Age / p.Life;
                    p.T.localPosition = p.Pos;
                    p.T.localRotation *= Quaternion.Euler(0f, 0f, p.Spin * dt);
                    p.T.localScale = Vector3.one * (p.Size * (1f - k * 0.6f));
                    Color c = p.Color;
                    c.a = 1f - k * k;
                    p.Sr.color = c;
                }
            }
        }
    }
}
