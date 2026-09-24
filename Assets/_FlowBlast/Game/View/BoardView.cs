using System;
using System.Collections;
using System.Collections.Generic;
using FlowBlast.Core;
using UnityEngine;

namespace FlowBlast.Game
{
    /// <summary>
    /// Tahtayi ekrana cizer ve animasyonlari oynatir. Kural bilmez; sadece GameSession'daki durumu gosterir.
    /// Hucreler calisma aninda kare sprite'lardan olusturulur (gorsel tema sonra eklenecek).
    /// Inspector'daki renk ve animasyon ayarlari oyun calisirken bile degistirilip denenebilir.
    /// </summary>
    public sealed class BoardView : MonoBehaviour
    {
        [Header("Yerlesim")]
        [SerializeField, Min(0.1f)] private float cellSize = 1f;
        [Tooltip("Hucreler arasi bosluk, hucre boyutuna oranla.")]
        [SerializeField, Range(0f, 0.4f)] private float cellGap = 0.1f;
        [Tooltip("Tahta ile ekran kenari arasindaki bosluk (dunya birimi).")]
        [SerializeField, Min(0f)] private float screenMargin = 0.4f;
        [Tooltip("Tahtanin ustunde ve altinda bilgi yazilari icin birakilan bosluk.")]
        [SerializeField, Min(0f)] private float hudSpace = 2f;

        [Header("Renkler")]
        [SerializeField] private Color backgroundColor = new Color(0.09f, 0.10f, 0.13f);
        [SerializeField] private Color boardColor = new Color(0.14f, 0.15f, 0.19f);
        [SerializeField] private Color emptyColor = new Color(0.21f, 0.23f, 0.28f);
        [SerializeField] private Color blockColor = new Color(0.36f, 0.78f, 0.45f);
        [SerializeField] private Color rockColor = new Color(0.48f, 0.43f, 0.39f);
        [SerializeField] private Color pathColor = new Color(0.33f, 0.66f, 0.98f);
        [SerializeField] private Color pathHeadColor = new Color(0.65f, 0.85f, 1f);
        [SerializeField] private Color flashColor = Color.white;

        [Header("Animasyon")]
        [SerializeField, Min(0.01f)] private float clearDuration = 0.3f;
        [SerializeField, Min(0.01f)] private float popInDuration = 0.2f;
        [SerializeField, Min(0f)] private float popInStagger = 0.015f;

        /// <summary>Patlama animasyonu bitti (patlama olmasa bile her birakmada bir kez tetiklenir).</summary>
        public event Action<ReleaseResult> ClearFinished;

        private GameSession _session;
        private Camera _camera;
        private Sprite _sprite;
        private SpriteRenderer[] _cells;
        private bool[] _animating;
        private int _size;
        private int _busy;
        private Vector2Int _lastScreenSize;
        private Coroutine _popIn;
        private readonly List<int> _popInCells = new List<int>();

        /// <summary>Patlama animasyonu suruyor; bu sirada cizim yapilmaz.</summary>
        public bool IsBusy => _busy > 0;

        public float CellSize => cellSize;

        private float CellScale => cellSize * (1f - cellGap);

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
            if (_camera != null && (Screen.width != _lastScreenSize.x || Screen.height != _lastScreenSize.y))
                FitCamera();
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
            if (_sprite == null)
                _sprite = CreateSquareSprite();

            float boardExtent = size * cellSize + cellSize * cellGap;
            CreateSquare("Board Background", Vector2.zero, boardExtent, boardColor, -1);

            _cells = new SpriteRenderer[size * size];
            _animating = new bool[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                    _cells[y * size + x] = CreateSquare($"Cell {x},{y}", CellCenter(x, y), CellScale, emptyColor, 0);
            }
        }

        private SpriteRenderer CreateSquare(string objectName, Vector2 localPos, float scale, Color color, int order)
        {
            var go = new GameObject(objectName);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = Vector3.one * scale;

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = _sprite;
            sr.color = color;
            sr.sortingOrder = order;
            return sr;
        }

        /// <summary>1x1 birimlik beyaz kare sprite; renk SpriteRenderer.color ile verilir.</summary>
        private static Sprite CreateSquareSprite()
        {
            const int px = 4;
            var tex = new Texture2D(px, px, TextureFormat.RGBA32, false)
            {
                name = "FlowBlast Square",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            var pixels = new Color32[px * px];
            for (int i = 0; i < pixels.Length; i++)
                pixels[i] = new Color32(255, 255, 255, 255);
            tex.SetPixels32(pixels);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, px, px), new Vector2(0.5f, 0.5f), px);
        }

        /// <summary>Kamerayi tahtanin ekrana sigacagi sekilde ayarlar (dikey ve yatay ekranda).</summary>
        private void FitCamera()
        {
            _lastScreenSize = new Vector2Int(Screen.width, Screen.height);
            if (_camera == null || !_camera.orthographic)
                return;

            _camera.backgroundColor = backgroundColor;

            float halfBoard = _size * cellSize * 0.5f;
            float neededHalfWidth = halfBoard + screenMargin;
            float neededHalfHeight = halfBoard + screenMargin + hudSpace;
            _camera.orthographicSize = Mathf.Max(neededHalfHeight, neededHalfWidth / _camera.aspect);

            Vector3 camPos = _camera.transform.position;
            _camera.transform.position = new Vector3(transform.position.x, transform.position.y, camPos.z);
        }

        // ------------------------------------------------------------------
        // Cizim
        // ------------------------------------------------------------------

        private void Render()
        {
            if (_session == null || _session.State == null || _cells == null)
                return;

            Board board = _session.State.Board;
            for (int y = 0; y < _size; y++)
            {
                for (int x = 0; x < _size; x++)
                {
                    int i = y * _size + x;
                    if (_animating[i])
                        continue;

                    _cells[i].color = ColorFor(board.Get(x, y));
                    _cells[i].transform.localScale = Vector3.one * CellScale;
                }
            }

            IReadOnlyList<CellPos> path = _session.CurrentPath;
            for (int k = 0; k < path.Count; k++)
            {
                int i = path[k].Y * _size + path[k].X;
                if (_animating[i])
                    continue;
                _cells[i].color = k == path.Count - 1 ? pathHeadColor : pathColor;
            }
        }

        private Color ColorFor(CellType type)
        {
            switch (type)
            {
                case CellType.Block: return blockColor;
                case CellType.Rock: return rockColor;
                default: return emptyColor;
            }
        }

        // ------------------------------------------------------------------
        // Animasyonlar
        // ------------------------------------------------------------------

        private void OnReleased(ReleaseResult result)
        {
            StartCoroutine(ClearRoutine(result));
        }

        /// <summary>Patlayan hucreler beyaz parlar, buyuyup kuculur ve bosalir.</summary>
        private IEnumerator ClearRoutine(ReleaseResult result)
        {
            _busy++;

            var indices = new List<int>(result.ClearedCells.Count);
            foreach (CellPos c in result.ClearedCells)
            {
                int i = c.Y * _size + c.X;
                indices.Add(i);
                _animating[i] = true;
            }

            if (indices.Count > 0)
            {
                float t = 0f;
                while (t < clearDuration)
                {
                    t += Time.deltaTime;
                    float k = Mathf.Clamp01(t / clearDuration);
                    Color color = Color.Lerp(flashColor, emptyColor, k * k);
                    float scale = CellScale * (1f + 0.25f * Mathf.Sin(k * Mathf.PI));

                    foreach (int i in indices)
                    {
                        _cells[i].color = color;
                        _cells[i].transform.localScale = Vector3.one * scale;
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
            for (int i = 0; i < _cells.Length; i++)
            {
                if (board.Get(i % _size, i / _size) != CellType.Block)
                    continue;

                _popInCells.Add(i);
                _animating[i] = true;
                _cells[i].color = blockColor;
                _cells[i].transform.localScale = Vector3.zero;
            }

            float total = popInDuration + popInStagger * Mathf.Max(0, _popInCells.Count - 1);
            float t = 0f;
            while (t < total)
            {
                t += Time.deltaTime;
                for (int j = 0; j < _popInCells.Count; j++)
                {
                    float local = Mathf.Clamp01((t - j * popInStagger) / popInDuration);
                    _cells[_popInCells[j]].transform.localScale = Vector3.one * (CellScale * EaseOutBack(local));
                }
                yield return null;
            }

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
                _cells[i].transform.localScale = Vector3.one * CellScale;
            }
            _popInCells.Clear();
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
