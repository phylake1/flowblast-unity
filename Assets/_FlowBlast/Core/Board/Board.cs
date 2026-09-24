using System;

namespace FlowBlast.Core
{
    /// <summary>
    /// Oyun tahtasi: genislik x yukseklik boyutunda hucre izgarasi.
    /// Sadece veriyi tutar; oyun kurallari (patlama, hak vb.) ayri siniflarda olacak.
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

        /// <summary>Koordinat tahtanin icinde mi?</summary>
        public bool IsInside(int x, int y)
        {
            return x >= 0 && x < Width && y >= 0 && y < Height;
        }

        public CellType Get(int x, int y)
        {
            return _cells[IndexOf(x, y)];
        }

        public void Set(int x, int y, CellType type)
        {
            _cells[IndexOf(x, y)] = type;
        }

        public bool IsEmpty(int x, int y)
        {
            return Get(x, y) == CellType.Empty;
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
