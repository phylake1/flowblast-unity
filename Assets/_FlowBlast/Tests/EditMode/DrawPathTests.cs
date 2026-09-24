using NUnit.Framework;

namespace FlowBlast.Core.Tests
{
    public class DrawPathTests
    {
        private GameState _state;
        private DrawPath _path;

        private static CellPos P(int x, int y) => new CellPos(x, y);

        [SetUp]
        public void SetUp()
        {
            _state = new GameState();
            _path = new DrawPath();
        }

        [Test]
        public void Start_OnEmptyCell_Succeeds()
        {
            Assert.IsTrue(_path.MoveTo(_state, P(2, 2)));
            Assert.AreEqual(1, _path.Length);
            Assert.AreEqual(P(2, 2), _path.Last);
        }

        [TestCase(CellType.Block)]
        [TestCase(CellType.Rock)]
        public void Start_OnOccupiedCell_Fails(CellType type)
        {
            _state.Board.Set(2, 2, type);

            Assert.IsFalse(_path.MoveTo(_state, P(2, 2)));
            Assert.IsTrue(_path.IsEmpty);
        }

        [Test]
        public void Start_WithZeroBudget_Fails()
        {
            _state.Budget = 0;

            Assert.IsFalse(_path.MoveTo(_state, P(0, 0)));
        }

        [Test]
        public void Start_OutsideBoard_Fails()
        {
            Assert.IsFalse(_path.MoveTo(_state, P(-1, 0)));
            Assert.IsFalse(_path.MoveTo(_state, P(0, 6)));
        }

        [Test]
        public void Extend_ToAdjacentEmptyCells_Succeeds()
        {
            _path.MoveTo(_state, P(0, 0));
            _path.MoveTo(_state, P(1, 0));
            _path.MoveTo(_state, P(1, 1));

            Assert.AreEqual(3, _path.Length);
            CollectionAssert.AreEqual(new[] { P(0, 0), P(1, 0), P(1, 1) }, _path.Cells);
        }

        [Test]
        public void Extend_ToNonAdjacentCell_IsIgnored()
        {
            _path.MoveTo(_state, P(0, 0));

            Assert.IsFalse(_path.MoveTo(_state, P(2, 0)));
            Assert.AreEqual(1, _path.Length);
        }

        [Test]
        public void Extend_IntoOccupiedCell_IsIgnored()
        {
            _state.Board.Set(1, 0, CellType.Block);
            _path.MoveTo(_state, P(0, 0));

            Assert.IsFalse(_path.MoveTo(_state, P(1, 0)));
            Assert.AreEqual(1, _path.Length);
        }

        [Test]
        public void SameCellTwice_IsIgnored()
        {
            _path.MoveTo(_state, P(0, 0));

            Assert.IsFalse(_path.MoveTo(_state, P(0, 0)));
            Assert.AreEqual(1, _path.Length);
        }

        [Test]
        public void MovingBackToPreviousCell_RemovesLastCell()
        {
            _path.MoveTo(_state, P(0, 0));
            _path.MoveTo(_state, P(1, 0));
            _path.MoveTo(_state, P(2, 0));

            Assert.IsTrue(_path.MoveTo(_state, P(1, 0)));
            Assert.AreEqual(2, _path.Length);
            Assert.AreEqual(P(1, 0), _path.Last);
        }

        [Test]
        public void Extend_IntoCellAlreadyInPath_IsIgnored()
        {
            _path.MoveTo(_state, P(0, 0));
            _path.MoveTo(_state, P(1, 0));
            _path.MoveTo(_state, P(1, 1));
            _path.MoveTo(_state, P(0, 1));

            // (0,0) komsu ama zaten yolda ve bir onceki hucre degil
            Assert.IsFalse(_path.MoveTo(_state, P(0, 0)));
            Assert.AreEqual(4, _path.Length);
        }

        [Test]
        public void Extend_BeyondBudget_IsIgnored()
        {
            _state.Budget = 3;
            _path.MoveTo(_state, P(0, 0));
            _path.MoveTo(_state, P(1, 0));
            _path.MoveTo(_state, P(2, 0));

            Assert.IsFalse(_path.MoveTo(_state, P(3, 0)));
            Assert.AreEqual(3, _path.Length);
        }

        [Test]
        public void DiagonalMove_GoesThroughFirstFreeCorner()
        {
            _path.MoveTo(_state, P(0, 0));

            Assert.IsTrue(_path.MoveTo(_state, P(1, 1)));
            CollectionAssert.AreEqual(new[] { P(0, 0), P(1, 0), P(1, 1) }, _path.Cells);
        }

        [Test]
        public void DiagonalMove_UsesSecondCorner_WhenFirstIsBlocked()
        {
            _state.Board.Set(1, 0, CellType.Block);
            _path.MoveTo(_state, P(0, 0));

            Assert.IsTrue(_path.MoveTo(_state, P(1, 1)));
            CollectionAssert.AreEqual(new[] { P(0, 0), P(0, 1), P(1, 1) }, _path.Cells);
        }

        [Test]
        public void DiagonalMove_WithBothCornersBlocked_IsIgnored()
        {
            _state.Board.Set(1, 0, CellType.Block);
            _state.Board.Set(0, 1, CellType.Rock);
            _path.MoveTo(_state, P(0, 0));

            Assert.IsFalse(_path.MoveTo(_state, P(1, 1)));
            Assert.AreEqual(1, _path.Length);
        }

        [Test]
        public void GameOver_PreventsDrawing()
        {
            _state.IsOver = true;

            Assert.IsFalse(_path.MoveTo(_state, P(0, 0)));
        }

        [Test]
        public void Clear_EmptiesPath()
        {
            _path.MoveTo(_state, P(0, 0));
            _path.MoveTo(_state, P(1, 0));

            _path.Clear();

            Assert.IsTrue(_path.IsEmpty);
        }
    }
}
