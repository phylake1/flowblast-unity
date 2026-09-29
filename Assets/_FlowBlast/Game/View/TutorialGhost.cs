using System;
using System.Collections.Generic;
using FlowBlast.Core;
using UnityEngine;

namespace FlowBlast.Game
{
    /// <summary>
    /// Tutorial'da cizilecek yolu gosterir: hedef hucreler nabiz gibi parlar, hayalet bir parmak
    /// yolu bastan sona cizer ve tekrar eder (prototipteki tutorialGhost.ts'in karsiligi).
    /// Oyuncu cizmeye baslayinca gizlenir, parmagini kaldirinca geri gelir.
    /// </summary>
    public sealed class TutorialGhost : MonoBehaviour
    {
        [Header("Renkler")]
        [SerializeField] private Color highlightColor = new Color(1f, 1f, 1f, 0.16f);
        [SerializeField] private Color trailColor = new Color(1f, 1f, 1f, 0.42f);
        [SerializeField] private Color fingerColor = new Color(1f, 1f, 1f, 0.95f);
        [SerializeField] private Color ringColor = new Color(1f, 0.91f, 0.165f);

        [Header("Zamanlama (saniye)")]
        [SerializeField, Min(0.5f)] private float cycle = 3.2f;
        [SerializeField, Min(0f)] private float tapTime = 0.5f;
        [SerializeField, Min(0.1f)] private float moveTime = 1.5f;

        private const int OrderHighlight = 5;
        private const int OrderShadow = 39;
        private const int OrderRing = 40;
        private const int OrderFinger = 41;

        private GameSession _session;
        private BoardView _board;
        private Func<bool> _canShow;
        private Transform _root;
        private readonly List<SpriteRenderer> _highlights = new List<SpriteRenderer>();
        private Transform _finger;
        private SpriteRenderer _fingerFill;
        private SpriteRenderer _fingerRing;
        private SpriteRenderer _fingerShadow;
        private float _time;

        public void Bind(GameSession session, BoardView board, Func<bool> canShow)
        {
            _session = session;
            _board = board;
            _canShow = canShow ?? (() => true);
            Build();
        }

        private void Build()
        {
            if (_root != null)
                return;

            _root = new GameObject("Tutorial Ghost").transform;
            _root.SetParent(_board.transform, false);

            _finger = new GameObject("Finger").transform;
            _finger.SetParent(_root, false);
            _fingerShadow = CreateCircle(_finger, "Shadow", 0.6f, new Color(0f, 0f, 0f, 0.3f), OrderShadow);
            _fingerShadow.transform.localPosition = new Vector3(0.04f, -0.06f, 0f);
            _fingerRing = CreateCircle(_finger, "Ring", 0.6f, ringColor, OrderRing);
            _fingerFill = CreateCircle(_finger, "Fill", 0.5f, fingerColor, OrderFinger);

            SetVisible(false);
        }

        private static SpriteRenderer CreateCircle(Transform parent, string name, float size, Color color, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localScale = Vector3.one * size;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = ShapeSprites.Circle;
            sr.color = color;
            sr.sortingOrder = order;
            return sr;
        }

        private SpriteRenderer GetHighlight(int index)
        {
            while (_highlights.Count <= index)
            {
                var go = new GameObject("Highlight");
                go.transform.SetParent(_root, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = ShapeSprites.RoundedRect(_board.CornerRadius);
                sr.drawMode = SpriteDrawMode.Sliced;
                sr.size = Vector2.one * _board.VisualCellSize;
                sr.sortingOrder = OrderHighlight;
                _highlights.Add(sr);
            }
            return _highlights[index];
        }

        private void Update()
        {
            if (_session == null || _root == null)
                return;

            IReadOnlyList<CellPos> target = _session.TutorialTarget;
            bool show = target != null && target.Count > 0 && _session.CurrentPath.Count == 0 && _canShow();
            if (!show)
            {
                SetVisible(false);
                _time = 0f;
                return;
            }

            _time += Time.deltaTime;
            float t = _time % cycle;
            float pulse = 0.5f + 0.5f * Mathf.Sin(_time * 4f);

            // Parmagin yol uzerindeki ilerlemesi
            int segments = target.Count - 1;
            float move = EaseInOut(Mathf.Clamp01((t - tapTime) / moveTime));
            float progress = move * segments;

            // Hedef hucreler: nabiz; parmagin gectigi hucreler daha parlak (iz)
            for (int k = 0; k < target.Count; k++)
            {
                SpriteRenderer hl = GetHighlight(k);
                hl.enabled = true;
                hl.transform.localPosition = _board.CellCenter(target[k].X, target[k].Y);
                bool reached = t > tapTime && progress >= k - 0.001f;
                Color c = reached ? trailColor : highlightColor;
                c.a *= 0.65f + 0.35f * pulse;
                hl.color = c;
            }
            for (int k = target.Count; k < _highlights.Count; k++)
                _highlights[k].enabled = false;

            // Parmak konumu
            Vector2 pos;
            if (segments <= 0)
            {
                pos = _board.CellCenter(target[0].X, target[0].Y);
            }
            else
            {
                int i = Mathf.Min(segments - 1, Mathf.FloorToInt(progress));
                float local = progress - i;
                Vector2 a = _board.CellCenter(target[i].X, target[i].Y);
                Vector2 b = _board.CellCenter(target[i + 1].X, target[i + 1].Y);
                pos = Vector2.Lerp(a, b, local);
            }
            _finger.localPosition = pos;

            // Belir, bas, cek, birak, kaybol
            float appear = Mathf.Clamp01(t / 0.25f);
            float fade = 1f - Mathf.Clamp01((t - (tapTime + moveTime + 0.45f)) / 0.3f);
            bool pressed = t > 0.2f && t < tapTime + moveTime + 0.4f;
            float alpha = appear * fade;

            _finger.localScale = Vector3.one * (pressed ? 0.85f : 1f);
            SetAlpha(_fingerFill, fingerColor, alpha);
            SetAlpha(_fingerRing, ringColor, alpha);
            SetAlpha(_fingerShadow, new Color(0f, 0f, 0f, 0.3f), alpha);
            _finger.gameObject.SetActive(alpha > 0.001f);
        }

        private void SetVisible(bool visible)
        {
            if (_finger != null && _finger.gameObject.activeSelf != visible)
                _finger.gameObject.SetActive(visible);

            if (!visible)
            {
                foreach (SpriteRenderer hl in _highlights)
                    hl.enabled = false;
            }
        }

        private static void SetAlpha(SpriteRenderer sr, Color baseColor, float alpha)
        {
            Color c = baseColor;
            c.a *= alpha;
            sr.color = c;
        }

        private static float EaseInOut(float x)
        {
            return x < 0.5f ? 2f * x * x : 1f - Mathf.Pow(-2f * x + 2f, 2f) / 2f;
        }
    }
}
