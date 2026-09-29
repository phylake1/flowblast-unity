using System;
using System.Collections.Generic;

namespace FlowBlast.Core
{
    /// <summary>
    /// Oyuncunun parmagiyla cizmekte oldugu yol.
    /// Kurallar prototipteki stepPath (state.ts) ve moveTo (controller.ts) ile birebir ayni:
    ///  - Bos bir hucreden ve hak varken baslar.
    ///  - Sadece yatay/dikey komsu, bos ve yolda olmayan hucrelere uzar.
    ///  - Bir onceki hucreye geri donmek son hucreyi siler (geri alma).
    ///  - Uzunluk kalan haktan fazla olamaz.
    ///  - Capraz harekette aradaki kose hucresi otomatik denenir.
    /// Istege bagli "allow" kurali (ornegin tutorial'da sadece hedef hucreler) yeni hucre eklemeyi kisitlar;
    /// geri almaya engel olmaz.
    /// </summary>
    public sealed class DrawPath
    {
        private readonly List<CellPos> _cells = new List<CellPos>(Board.DefaultSize * Board.DefaultSize);

        public IReadOnlyList<CellPos> Cells => _cells;
        public int Length => _cells.Count;
        public bool IsEmpty => _cells.Count == 0;

        public CellPos Last => _cells[_cells.Count - 1];

        public void Clear()
        {
            _cells.Clear();
        }

        public bool Contains(CellPos pos)
        {
            for (int i = 0; i < _cells.Count; i++)
            {
                if (_cells[i] == pos)
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Parmak <paramref name="pos"/> hucresine geldi. Capraz gecislerde ara hucreyi otomatik dener.
        /// Yol degistiyse true doner.
        /// </summary>
        public bool MoveTo(GameState state, CellPos pos, Predicate<CellPos> allow = null)
        {
            if (TryStep(state, pos, allow))
                return true;

            if (_cells.Count == 0)
                return false;

            CellPos last = Last;
            if (!last.IsDiagonalTo(pos))
                return false;

            // Prototipteki sira: once {r: last.r, c: p.c}, sonra {r: p.r, c: last.c}
            var cornerA = new CellPos(pos.X, last.Y);
            var cornerB = new CellPos(last.X, pos.Y);

            if (TryStep(state, cornerA, allow))
            {
                TryStep(state, pos, allow);
                return true;
            }

            if (TryStep(state, cornerB, allow))
            {
                TryStep(state, pos, allow);
                return true;
            }

            return false;
        }

        /// <summary>
        /// Tek adim: yolu baslatir, uzatir veya geri alir. Yol degistiyse true doner.
        /// </summary>
        public bool TryStep(GameState state, CellPos pos, Predicate<CellPos> allow = null)
        {
            Board board = state.Board;

            if (state.IsOver || !board.IsInside(pos))
                return false;

            int count = _cells.Count;

            // Baslat
            if (count == 0)
            {
                if (board.IsEmpty(pos) && state.Budget > 0 && (allow == null || allow(pos)))
                {
                    _cells.Add(pos);
                    return true;
                }
                return false;
            }

            CellPos last = _cells[count - 1];

            // Ayni hucre: degisiklik yok
            if (last == pos)
                return false;

            // Bir onceki hucreye donus: geri al
            if (count >= 2 && _cells[count - 2] == pos)
            {
                _cells.RemoveAt(count - 1);
                return true;
            }

            // Uzat
            if (!last.IsAdjacentTo(pos))
                return false;
            if (!board.IsEmpty(pos))
                return false;
            if (Contains(pos))
                return false;
            if (count >= state.Budget)
                return false;
            if (allow != null && !allow(pos))
                return false;

            _cells.Add(pos);
            return true;
        }
    }
}
