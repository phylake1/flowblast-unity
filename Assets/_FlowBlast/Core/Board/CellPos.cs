using System;

namespace FlowBlast.Core
{
    /// <summary>
    /// Tahtada bir hucrenin konumu. X = sutun (soldan saga), Y = satir (yukaridan asagi).
    /// Prototipteki {r, c} ile eslesme: X = c, Y = r.
    /// </summary>
    public readonly struct CellPos : IEquatable<CellPos>
    {
        public readonly int X;
        public readonly int Y;

        public CellPos(int x, int y)
        {
            X = x;
            Y = y;
        }

        /// <summary>Yatay veya dikey komsu mu? (capraz sayilmaz)</summary>
        public bool IsAdjacentTo(CellPos other)
        {
            return Math.Abs(X - other.X) + Math.Abs(Y - other.Y) == 1;
        }

        /// <summary>Capraz komsu mu?</summary>
        public bool IsDiagonalTo(CellPos other)
        {
            return Math.Abs(X - other.X) == 1 && Math.Abs(Y - other.Y) == 1;
        }

        public bool Equals(CellPos other)
        {
            return X == other.X && Y == other.Y;
        }

        public override bool Equals(object obj)
        {
            return obj is CellPos other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                return (X * 397) ^ Y;
            }
        }

        public static bool operator ==(CellPos a, CellPos b)
        {
            return a.Equals(b);
        }

        public static bool operator !=(CellPos a, CellPos b)
        {
            return !a.Equals(b);
        }

        public override string ToString()
        {
            return $"({X}, {Y})";
        }
    }
}
