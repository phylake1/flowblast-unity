using System;

namespace FlowBlast.Core
{
    /// <summary>
    /// Oyun tahtasi: genislik x yukseklik boyutunda hucre izgarasi.
    /// Sadece veriyi tutar; oyun kurallari (cizgi, patlama, hak) ayri siniflarda.
    /// Koordinatlar: x = sutun (soldan saga), y = satir (yukaridan asagi), ikisi de 0'dan baslar.
    /// </summary>
    public sealed class Board
    {
        public const int DefaultSize = 6;

        private readonly CellType[] _cells;

        public int Width { get; }
        public int Height { get; }
        public int CellCount => _cells.Length;

        public Board(int width = DefaultSize, int height = DefaultSize)
        {
            if (width <= 0)
                throw new ArgumentOutOfRangeException(nameof(width), width, "Genislik 0'dan buyuk olmali.");
            if (height <= 0)
                throw new ArgumentOutOfRangeException(nameof(height), height, "Yukseklik 0'dan buyuk olmali.");

            Width = width;
            Height = height;
            _cells = new CellType[width * height]; // varsayilan deger: CellType.Empty
        }

        /// <summary>Tahtanin bagimsiz bir kopyasi. Kopyadaki degisiklik orijinali etkilemez.</summary>
        public Board Clone()
        {
            var copy = new Board(Width, Height);
            Array.Copy(_cells, copy._cells, _cells.Length);
            return copy;
        }

        /// <summary>Baska bir tahtanin icerigini bu tahtaya kopyalar (boyutlar ayni olmali).</summary>
        public void CopyFrom(Board other)
        {
            if (other == null) throw new ArgumentNullException(nameof(other));
            if (other.Width != Width || other.Height != Height)
                throw new ArgumentException($"Boyut uyusmuyor: {other.Width}x{other.Height} -> {Width}x{Height}.", nameof(other));

            Array.Copy(other._cells, _cells, _cells.Length);
        }

        /// <summary>Koordinat tahtanin icinde mi?</summary>
        public bool IsInside(int x, int y)
        {
            return x >= 0 && x < Width && y >= 0 && y < Height;
        }

        public bool IsInside(CellPos pos)
        {
            return IsInside(pos.X, pos.Y);
        }

        public CellType Get(int x, int y)
        {
            return _cells[IndexOf(x, y)];
        }

        public CellType Get(CellPos pos)
        {
            return Get(pos.X, pos.Y);
        }

        public void Set(int x, int y, CellType type)
        {
            _cells[IndexOf(x, y)] = type;
        }

        public void Set(CellPos pos, CellType type)
        {
            Set(pos.X, pos.Y, type);
        }

        public bool IsEmpty(int x, int y)
        {
            return Get(x, y) == CellType.Empty;
        }

        public bool IsEmpty(CellPos pos)
        {
            return IsEmpty(pos.X, pos.Y);
        }

        /// <summary>Tahtada verilen tipte kac hucre oldugunu sayar.</summary>
        public int Count(CellType type)
        {
            int count = 0;
            for (int i = 0; i < _cells.Length; i++)
            {
                if (_cells[i] == type)
                    count++;
            }
            return count;
        }

        /// <summary>Satirda hic bos hucre yoksa true.</summary>
        public bool IsRowFull(int y)
        {
            for (int x = 0; x < Width; x++)
            {
                if (IsEmpty(x, y))
                    return false;
            }
            return true;
        }

        /// <summary>Sutunda hic bos hucre yoksa true.</summary>
        public bool IsColumnFull(int x)
        {
            for (int y = 0; y < Height; y++)
            {
                if (IsEmpty(x, y))
                    return false;
            }
            return true;
        }

        /// <summary>Hucrenin duz dizideki sirasi (y * Width + x).</summary>
        public int IndexOf(CellPos pos)
        {
            return IndexOf(pos.X, pos.Y);
        }

        /// <summary>Tum hucreleri bosaltir.</summary>
        public void Clear()
        {
            Array.Clear(_cells, 0, _cells.Length);
        }

        private int IndexOf(int x, int y)
        {
            if (!IsInside(x, y))
                throw new ArgumentOutOfRangeException(
                    $"({x}, {y}) tahtanin disinda. Tahta boyutu: {Width}x{Height}.");

            return y * Width + x;
        }
    }
}
