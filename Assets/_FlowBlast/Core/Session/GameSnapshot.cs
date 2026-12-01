using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace FlowBlast.Core
{
    /// <summary>
    /// Devam eden bir oyunun kaydi: tahta, hak, puan, tur ve rastgele sayi ureticisinin anlik durumu.
    /// Ureticinin durumu da saklandigi icin devam eden oyun, hic kapanmamis gibi ayni turlarla surer.
    /// Basit "anahtar=deger;" metni olarak saklanir; surum numarasi ileride bicim degisirse eski kayitlari ayirt etmek icin.
    /// V2 alanlari (algo, streak, cstep) istege baglidir: eksikse V1 ve 0 kabul edilir, eski kayitlar bozulmaz.
    /// </summary>
    public sealed class GameSnapshot
    {
        public const int CurrentVersion = 1;

        public uint Seed;
        public uint RngState;
        public int Round;
        public int Budget;
        public int Score;
        public int Strokes;
        public RoundKind Kind;
        public int BoardSize;
        public CellType[] Cells;

        /// <summary>Kaydin hangi algoritmayla oynandigi.</summary>
        public AlgorithmVersion Algorithm;

        /// <summary>V2: kombo serisi.</summary>
        public int ComboStreak;

        /// <summary>V2: bu seride gecilen kombo esigi sayisi.</summary>
        public int ComboStep;

        /// <summary>Bu oyunda odullu reklamla devam hakki kullanildi mi? (Oyun basina 1 kez.)</summary>
        public bool Revived;

        public string Serialize()
        {
            var sb = new StringBuilder(128);
            Append(sb, "v", CurrentVersion.ToString(CultureInfo.InvariantCulture));
            Append(sb, "seed", Seed.ToString(CultureInfo.InvariantCulture));
            Append(sb, "rng", RngState.ToString(CultureInfo.InvariantCulture));
            Append(sb, "round", Round.ToString(CultureInfo.InvariantCulture));
            Append(sb, "budget", Budget.ToString(CultureInfo.InvariantCulture));
            Append(sb, "score", Score.ToString(CultureInfo.InvariantCulture));
            Append(sb, "strokes", Strokes.ToString(CultureInfo.InvariantCulture));
            Append(sb, "kind", ((int)Kind).ToString(CultureInfo.InvariantCulture));
            Append(sb, "size", BoardSize.ToString(CultureInfo.InvariantCulture));

            if (Algorithm != AlgorithmVersion.V1)
            {
                Append(sb, "algo", ((int)Algorithm).ToString(CultureInfo.InvariantCulture));
                Append(sb, "streak", ComboStreak.ToString(CultureInfo.InvariantCulture));
                Append(sb, "cstep", ComboStep.ToString(CultureInfo.InvariantCulture));
            }

            if (Revived)
                Append(sb, "rev", "1");

            var cells = new StringBuilder(Cells.Length);
            foreach (CellType c in Cells)
                cells.Append((char)('0' + (int)c));
            Append(sb, "cells", cells.ToString());
            return sb.ToString();
        }

        /// <summary>Kaydi okur. Bozuk, eksik veya bilinmeyen surumdeki kayitlarda false doner.</summary>
        public static bool TryParse(string data, out GameSnapshot snapshot)
        {
            snapshot = null;
            if (string.IsNullOrEmpty(data))
                return false;

            var values = new Dictionary<string, string>();
            foreach (string part in data.Split(';'))
            {
                int eq = part.IndexOf('=');
                if (eq > 0)
                    values[part.Substring(0, eq)] = part.Substring(eq + 1);
            }

            if (!TryInt(values, "v", out int version) || version != CurrentVersion)
                return false;

            var s = new GameSnapshot();
            if (!TryUInt(values, "seed", out s.Seed) || !TryUInt(values, "rng", out s.RngState))
                return false;
            if (!TryInt(values, "round", out s.Round) || !TryInt(values, "budget", out s.Budget)
                || !TryInt(values, "score", out s.Score) || !TryInt(values, "strokes", out s.Strokes)
                || !TryInt(values, "kind", out int kind) || !TryInt(values, "size", out s.BoardSize))
                return false;

            if (kind < 0 || kind > (int)RoundKind.Hard || s.BoardSize <= 0 || s.Round < 1 || s.Budget < 1 || s.Score < 0)
                return false;
            s.Kind = (RoundKind)kind;

            // Istege bagli V2 alanlari
            if (values.ContainsKey("algo"))
            {
                if (!TryInt(values, "algo", out int algo) || algo < 0 || algo > (int)AlgorithmVersion.V2)
                    return false;
                s.Algorithm = (AlgorithmVersion)algo;
            }
            if (values.ContainsKey("streak") && (!TryInt(values, "streak", out s.ComboStreak) || s.ComboStreak < 0))
                return false;
            if (values.ContainsKey("cstep") && (!TryInt(values, "cstep", out s.ComboStep) || s.ComboStep < 0))
                return false;

            if (values.TryGetValue("rev", out string rev))
                s.Revived = rev == "1";

            if (!values.TryGetValue("cells", out string cells) || cells.Length != s.BoardSize * s.BoardSize)
                return false;

            s.Cells = new CellType[cells.Length];
            for (int i = 0; i < cells.Length; i++)
            {
                int c = cells[i] - '0';
                if (c < 0 || c > (int)CellType.Rock)
                    return false;
                s.Cells[i] = (CellType)c;
            }

            snapshot = s;
            return true;
        }

        private static void Append(StringBuilder sb, string key, string value)
        {
            sb.Append(key).Append('=').Append(value).Append(';');
        }

        private static bool TryInt(Dictionary<string, string> values, string key, out int result)
        {
            result = 0;
            return values.TryGetValue(key, out string s)
                   && int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out result);
        }

        private static bool TryUInt(Dictionary<string, string> values, string key, out uint result)
        {
            result = 0;
            return values.TryGetValue(key, out string s)
                   && uint.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out result);
        }
    }

    /// <summary>Devam eden oyunun kaydedilecegi yer. Oyunda PlayerPrefs, testlerde bellek.</summary>
    public interface ISaveStorage
    {
        string Load();
        void Save(string data);
        void Clear();
    }

    public sealed class InMemorySaveStorage : ISaveStorage
    {
        public string Data { get; set; }

        public string Load() => Data;
        public void Save(string data) => Data = data;
        public void Clear() => Data = null;
    }
}
