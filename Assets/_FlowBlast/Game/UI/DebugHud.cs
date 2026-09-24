using FlowBlast.Core;
using UnityEngine;

namespace FlowBlast.Game
{
    /// <summary>
    /// GECICI bilgi ekrani: tur, hak, puan ve oyun sonu. Unity'nin en basit arayuz sistemiyle (OnGUI) cizilir.
    /// Oynanabilir ilk surumu hizla gormek icin; tasarim asamasinda gercek arayuzle degistirilecek.
    /// </summary>
    public sealed class DebugHud : MonoBehaviour
    {
        [SerializeField] private Color textColor = new Color(0.92f, 0.94f, 0.97f);
        [SerializeField] private Color accentColor = new Color(0.65f, 0.85f, 1f);

        private GameSession _session;
        private GameBootstrap _bootstrap;
        private GUIStyle _big;
        private GUIStyle _normal;
        private GUIStyle _small;
        private GUIStyle _button;
        private GUIStyle _panel;
        private int _stylesForHeight;

        public void Bind(GameSession session, GameBootstrap bootstrap)
        {
            _session = session;
            _bootstrap = bootstrap;
        }

        private void OnGUI()
        {
            if (_session == null || _session.State == null)
                return;

            EnsureStyles();

            float u = Screen.height / 1000f;
            Rect safe = GuiSafeArea();
            float m = 24f * u;
            GameState st = _session.State;

            // Ust: tur ve zorluk, hak, puan
            float y = safe.yMin + m;
            GUI.Label(new Rect(safe.xMin, y, safe.width, 40f * u), $"Tur {st.Round}  ·  {KindName(_session.Kind)}", _normal);
            y += 44f * u;

            int drawing = _session.CurrentPath.Count;
            string budget = drawing > 0 ? $"Hak {st.Budget - drawing}  (−{drawing})" : $"Hak {st.Budget}";
            GUI.Label(new Rect(safe.xMin, y, safe.width, 70f * u), budget, _big);
            y += 74f * u;

            GUI.Label(new Rect(safe.xMin, y, safe.width, 40f * u), $"Puan {st.Score}   ·   En iyi {_session.Best}", _normal);

            // Alt: butonlar ve seed
            float bw = 220f * u, bh = 64f * u, gap = 20f * u;
            float by = safe.yMax - m - bh - 34f * u;
            float bx = safe.center.x - bw - gap * 0.5f;
            if (GUI.Button(new Rect(bx, by, bw, bh), "Yeni oyun", _button))
                _bootstrap.NewGame(false);
            if (GUI.Button(new Rect(bx + bw + gap, by, bw, bh), "Tutorial", _button))
                _bootstrap.NewGame(true);

            GUI.Label(new Rect(safe.xMin, safe.yMax - m - 26f * u, safe.width, 26f * u), $"seed {_session.CurrentSeed}", _small);

            // Oyun sonu paneli
            if (_session.IsOver)
            {
                float pw = Mathf.Min(safe.width - 2f * m, 600f * u), ph = 280f * u;
                var panel = new Rect(safe.center.x - pw * 0.5f, safe.center.y - ph * 0.5f, pw, ph);
                GUI.Box(panel, GUIContent.none, _panel);

                string text = $"Oyun bitti\nPuan {st.Score}";
                if (_session.NewBest)
                    text += "\nYeni rekor!";
                text += "\n\nYeni oyun icin dokun";
                GUI.Label(panel, text, _big);
            }
        }

        private static string KindName(RoundKind kind)
        {
            switch (kind)
            {
                case RoundKind.Easy: return "Kolay";
                case RoundKind.Medium: return "Orta";
                default: return "Zor";
            }
        }

        /// <summary>Centik ve yuvarlak koseleri hesaba katan alan (OnGUI koordinatlarinda, y yukaridan asagi).</summary>
        private static Rect GuiSafeArea()
        {
            Rect s = Screen.safeArea;
            return new Rect(s.x, Screen.height - s.yMax, s.width, s.height);
        }

        private void EnsureStyles()
        {
            if (_big != null && _stylesForHeight == Screen.height)
                return;

            _stylesForHeight = Screen.height;
            float u = Screen.height / 1000f;

            _normal = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = Mathf.RoundToInt(30f * u),
                normal = { textColor = textColor }
            };
            _big = new GUIStyle(_normal)
            {
                fontSize = Mathf.RoundToInt(52f * u),
                fontStyle = FontStyle.Bold,
                normal = { textColor = accentColor }
            };
            _small = new GUIStyle(_normal)
            {
                fontSize = Mathf.RoundToInt(20f * u),
                normal = { textColor = new Color(textColor.r, textColor.g, textColor.b, 0.4f) }
            };
            _button = new GUIStyle(GUI.skin.button)
            {
                fontSize = Mathf.RoundToInt(28f * u)
            };
            _panel = new GUIStyle(GUI.skin.box);
        }
    }
}
