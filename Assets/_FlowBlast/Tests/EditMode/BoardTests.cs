using System;
using NUnit.Framework;

namespace FlowBlast.Core.Tests
{
    public class BoardTests
    {
        [Test]
        public void NewBoard_HasDefaultSize_AndIsEmpty()
        {
            var board = new Board();

            Assert.AreEqual(6, board.Width);
            Assert.AreEqual(6, board.Height);
            Assert.AreEqual(36, board.CellCount);
            Assert.AreEqual(36, board.Count(CellType.Empty));
        }

        [TestCase(1, 1)]
        [TestCase(8, 8)]
        [TestCase(4, 7)]
        public void NewBoard_SupportsCustomSizes(int width, int height)
        {
            var board = new Board(width, height);

            Assert.AreEqual(width, board.Width);
            Assert.AreEqual(height, board.Height);
            Assert.AreEqual(width * height, board.Count(CellType.Empty));
        }

        [TestCase(0, 6)]
        [TestCase(6, 0)]
        [TestCase(-1, 6)]
        public void Constructor_InvalidSize_Throws(int width, int height)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new Board(width, height));
        }

        [Test]
        public void Set_ThenGet_ReturnsSameType()
        {
            var board = new Board();

            board.Set(2, 3, CellType.Block);
            board.Set(new CellPos(5, 5), CellType.Rock);

            Assert.AreEqual(CellType.Block, board.Get(2, 3));
            Assert.AreEqual(CellType.Block, board.Get(new CellPos(2, 3)));
            Assert.AreEqual(CellType.Rock, board.Get(5, 5));
            Assert.IsTrue(board.IsEmpty(1, 1));
        }

        [Test]
        public void Set_DoesNotAffectOtherCells()
        {
            var board = new Board();

            board.Set(3, 2, CellType.Block);

            Assert.AreEqual(1, board.Count(CellType.Block));
            Assert.AreEqual(35, board.Count(CellType.Empty));
            Assert.IsTrue(board.IsEmpty(2, 3)); // x ve y yer degistirince farkli hucre
        }

        [TestCase(0, 0, true)]
        [TestCase(5, 5, true)]
        [TestCase(5, 0, true)]
        [TestCase(-1, 0, false)]
        [TestCase(0, -1, false)]
        [TestCase(6, 0, false)]
        [TestCase(0, 6, false)]
        public void IsInside_ChecksBounds(int x, int y, bool expected)
        {
            var board = new Board();

            Assert.AreEqual(expected, board.IsInside(x, y));
            Assert.AreEqual(expected, board.IsInside(new CellPos(x, y)));
        }

        [Test]
        public void GetOrSet_OutsideBoard_Throws()
        {
            var board = new Board();

            Assert.Throws<ArgumentOutOfRangeException>(() => board.Get(6, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => board.Set(0, -1, CellType.Block));
        }

        [Test]
        public void IsRowFull_And_IsColumnFull_IgnoreCellType()
        {
            var board = new Board();
            for (int x = 0; x < 6; x++)
                board.Set(x, 2, x % 2 == 0 ? CellType.Block : CellType.Rock);

            Assert.IsTrue(board.IsRowFull(2));
            Assert.IsFalse(board.IsRowFull(1));
            Assert.IsFalse(board.IsColumnFull(0));
        }

        [Test]
        public void Clear_ResetsAllCellsToEmpty()
        {
            var board = new Board();
            board.Set(0, 0, CellType.Block);
            board.Set(1, 1, CellType.Rock);

            board.Clear();

            Assert.AreEqual(36, board.Count(CellType.Empty));
        }
    }
}
