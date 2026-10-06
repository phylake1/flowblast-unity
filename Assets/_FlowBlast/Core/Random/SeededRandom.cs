using System;
using System.Collections.Generic;

namespace FlowBlast.Core
{
    /// <summary>
    /// Seed'li rastgele sayi ureteci. Prototipteki mulberry32'nin (rng.ts) bit-bit aynisi:
    /// ayni seed ile web prototipi ve Unity ayni sayilari, dolayisiyla ayni tahtalari uretir.
    /// Ayni seed -> her zaman ayni oyun. Gunluk challenge, replay ve bug tekrari icin temel.
    /// </summary>
    public sealed class SeededRandom
    {
        private uint _state;

        public SeededRandom(uint seed)
        {
            _state = seed;
        }

        /// <summary>
        /// Ureticinin anlik durumu. new SeededRandom(State) ayni noktadan devam eden bir uretici olusturur
        /// (kaldigi yerden devam icin).
        /// </summary>
        public uint State => _state;

        /// <summary>Ham 32-bit deger.</summary>
        public uint NextUInt()
        {
            unchecked
            {
                _state += 0x6D2B79F5u;
                uint t = _state;
                t = (t ^ (t >> 15)) * (t | 1u);
                t ^= t + (t ^ (t >> 7)) * (t | 61u);
                return t ^ (t >> 14);
            }
        }

        /// <summary>[0, 1) araliginda sayi. Prototipteki rng() ile ayni.</summary>
        public double NextDouble()
        {
            return NextUInt() / 4294967296.0;
        }

        /// <summary>[min, max] araliginda tam sayi (iki uc dahil). Prototipteki randInt ile ayni.</summary>
        public int Range(int minInclusive, int maxInclusive)
        {
            if (maxInclusive < minInclusive)
                throw new ArgumentException($"max ({maxInclusive}) min'den ({minInclusive}) kucuk olamaz.");

            return minInclusive + (int)Math.Floor(NextDouble() * (maxInclusive - minInclusive + 1));
        }

        /// <summary>Listeden rastgele bir eleman. Prototipteki pick ile ayni.</summary>
        public T Pick<T>(IReadOnlyList<T> items)
        {
            if (items == null) throw new ArgumentNullException(nameof(items));
            if (items.Count == 0) throw new ArgumentException("Bos listeden secim yapilamaz.", nameof(items));

            return items[(int)Math.Floor(NextDouble() * items.Count)];
        }

        /// <summary>Karistirilmis yeni bir liste dondurur (orijinal degismez). Prototipteki shuffle ile ayni.</summary>
        public List<T> Shuffle<T>(IReadOnlyList<T> items)
        {
            if (items == null) throw new ArgumentNullException(nameof(items));

            var result = new List<T>(items);
            for (int i = result.Count - 1; i > 0; i--)
            {
                int j = (int)Math.Floor(NextDouble() * (i + 1));
                T tmp = result[i];
                result[i] = result[j];
                result[j] = tmp;
            }
            return result;
        }
    }
}
