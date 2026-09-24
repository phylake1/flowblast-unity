using FlowBlast.Core;
using UnityEngine;

namespace FlowBlast.Game
{
    /// <summary>
    /// Oyunun baslangic noktasi. Sahnede tek bir nesneye takilir ve oyunu kurar.
    /// Simdilik sadece Core'un Unity tarafindan kullanilabildigini dogruluyor.
    /// </summary>
    public sealed class GameBootstrap : MonoBehaviour
    {
        private Board _board;

        private void Awake()
        {
            _board = new Board();
            Debug.Log($"[FlowBlast] Tahta olusturuldu: {_board.Width}x{_board.Height}, bos hucre: {_board.Count(CellType.Empty)}");
        }
    }
}
