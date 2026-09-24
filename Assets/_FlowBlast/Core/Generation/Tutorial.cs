using System.Collections.Generic;

namespace FlowBlast.Core
{
    /// <summary>
    /// Elle hazirlanmis egitim turu. Prototipteki tutorial.ts ile ayni (hak 6):
    ///  1) Satir 4: 2 blok var, 4 hucre ciz   -> hak 6 - 4 + 2 = 4
    ///  2) Satir 1: 4 blok var, 2 hucre ciz   -> hak 4 - 2 + 4 = 6
    ///  3) Satir 2: 2 blok var, 4 hucre ciz   -> hak 6 - 4 + 2 = 4
    /// </summary>
    public static class Tutorial
    {
        public static RoundPlan CreatePlan()
        {
            var blocks = new List<CellPos>
            {
                new CellPos(0, 4), new CellPos(1, 4),
                new CellPos(0, 1), new CellPos(1, 1), new CellPos(2, 1), new CellPos(3, 1),
                new CellPos(0, 2), new CellPos(5, 2)
            };

            var strokes = new List<IReadOnlyList<CellPos>>
            {
                new List<CellPos> { new CellPos(2, 4), new CellPos(3, 4), new CellPos(4, 4), new CellPos(5, 4) },
                new List<CellPos> { new CellPos(4, 1), new CellPos(5, 1) },
                new List<CellPos> { new CellPos(1, 2), new CellPos(2, 2), new CellPos(3, 2), new CellPos(4, 2) }
            };

            return new RoundPlan(RoundKind.Easy, blocks, strokes) { ClearRocks = true };
        }

        /// <summary>Hayalet parmagin gosterecegi ilk cizgi.</summary>
        public static IReadOnlyList<CellPos> GhostPath()
        {
            return CreatePlan().Strokes[0];
        }
    }
}
