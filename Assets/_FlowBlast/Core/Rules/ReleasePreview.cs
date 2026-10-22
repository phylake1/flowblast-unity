using System;
using System.Collections.Generic;

namespace FlowBlast.Core
{
    /// <summary>
    /// "Parmak simdi birakilsa ne olur?" sorusunun cevabi. Gercek durumu degistirmez;
    /// tahtanin kopyasi uzerinde cozumler. Arayuz bununla +N rozetini ve patlayacak hatlari gosterir.
    /// </summary>
    public static class ReleasePreview
    {
        /// <param name="combo">V2: verilirse kombo/bonus da onizlemeye katilir (kopyasi uzerinde; asil seri degismez).</param>
        public static ReleaseResult Compute(GameState state, IReadOnlyList<CellPos> path, ComboTracker combo = null)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            if (path == null) throw new ArgumentNullException(nameof(path));

            var copy = new GameState(state.Config, state.Board.Clone(), state.Budget) { Score = state.Score };
            ReleaseResult result = ReleaseResolver.Resolve(copy, path);
            combo?.Clone().Apply(copy, result);
            return result;
        }
    }
}
