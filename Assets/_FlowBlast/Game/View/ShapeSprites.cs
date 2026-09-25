using System.Collections.Generic;
using UnityEngine;

namespace FlowBlast.Game
{
    /// <summary>
    /// Calisma aninda uretilen temel sekiller. Gorsel dosyasi gerektirmez.
    /// Yuvarlak kose sprite'lari 9-slice'tir: hangi boyuta cekilirse cekilsin kose yaricapi sabit kalir.
    /// </summary>
    public static class ShapeSprites
    {
        private const int RoundTexSize = 64;
        private const int RoundRadiusPx = 24;
        private const int CircleTexSize = 64;

        private static Texture2D _roundTex;
        private static Sprite _square;
        private static Sprite _circle;
        private static readonly Dictionary<int, Sprite> Rounded = new Dictionary<int, Sprite>();

        /// <summary>1x1 birim beyaz kare.</summary>
        public static Sprite Square
        {
            get
            {
                if (_square == null)
                {
                    Texture2D tex = CreateTexture(4, (x, y) => 1f);
                    _square = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
                }
                return _square;
            }
        }

        /// <summary>1 birim capli beyaz daire (parcaciklar icin).</summary>
        public static Sprite Circle
        {
            get
            {
                if (_circle == null)
                {
                    float r = CircleTexSize * 0.5f;
                    Texture2D tex = CreateTexture(CircleTexSize, (x, y) =>
                    {
                        float dx = x - r, dy = y - r;
                        return Mathf.Clamp01(r - Mathf.Sqrt(dx * dx + dy * dy));
                    });
                    _circle = Sprite.Create(tex, new Rect(0, 0, CircleTexSize, CircleTexSize), new Vector2(0.5f, 0.5f), CircleTexSize);
                }
                return _circle;
            }
        }

        /// <summary>
        /// Kose yaricapi <paramref name="radius"/> olan beyaz yuvarlak kare (sliced).
        /// SpriteRenderer'da dunya birimi; UI Image'da 1 birim = 100 canvas birimi.
        /// </summary>
        public static Sprite RoundedRect(float radius)
        {
            int key = Mathf.RoundToInt(radius * 10000f);
            if (Rounded.TryGetValue(key, out Sprite cached) && cached != null)
                return cached;

            if (_roundTex == null)
                _roundTex = CreateRoundTexture();

            float ppu = RoundRadiusPx / Mathf.Max(0.0001f, radius);
            var border = new Vector4(RoundRadiusPx, RoundRadiusPx, RoundRadiusPx, RoundRadiusPx);
            Sprite sprite = Sprite.Create(_roundTex, new Rect(0, 0, RoundTexSize, RoundTexSize),
                new Vector2(0.5f, 0.5f), ppu, 0, SpriteMeshType.FullRect, border);
            sprite.name = "RoundedRect r" + radius;
            Rounded[key] = sprite;
            return sprite;
        }

        private static Texture2D CreateRoundTexture()
        {
            float half = RoundTexSize * 0.5f;
            float inner = half - RoundRadiusPx;
            return CreateTexture(RoundTexSize, (x, y) =>
            {
                // Yuvarlak dikdortgenin isaretli mesafe fonksiyonu; kenarda yumusak gecis (anti-aliasing)
                float qx = Mathf.Abs(x - half) - inner;
                float qy = Mathf.Abs(y - half) - inner;
                float outside = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude;
                float d = outside + Mathf.Min(Mathf.Max(qx, qy), 0f) - RoundRadiusPx;
                return Mathf.Clamp01(0.5f - d);
            });
        }

        private static Texture2D CreateTexture(int size, System.Func<float, float, float> alphaAt)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave
            };

            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float a = alphaAt(x + 0.5f, y + 0.5f);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            return tex;
        }
    }
}
