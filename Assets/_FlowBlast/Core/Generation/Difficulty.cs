using System;

namespace FlowBlast.Core
{
    /// <summary>
    /// Zorluk ve hak ekonomisi kurallari. Prototipteki generator.ts fonksiyonlariyla birebir ayni:
    /// kindForRound, budgetCeiling, minFinal, tightnessOk, applyCeiling.
    /// </summary>
    public static class Difficulty
    {
        /// <summary>Turun zorlugu: sira sabittir, oyuncunun hakkina bakilmaz.</summary>
        public static RoundKind KindForRound(int round, GameConfig config)
        {
            int i = Math.Max(1, round) - 1;
            RoundKind[] ladder = config.RoundLadder;
            if (i < ladder.Length)
                return ladder[i];

            RoundKind[] late = config.LateCycle;
            return late[(i - ladder.Length) % late.Length];
        }

        /// <summary>Tur basinda kalmasina izin verilen en yuksek hak; tur ilerledikce duser.</summary>
        public static int BudgetCeiling(int round, GameConfig config)
        {
            int steps = Math.Max(0, round - 1) / config.CeilingEvery;
            return Math.Max(config.CeilingMin, config.CeilingStart - steps);
        }

        /// <summary>
        /// Cozumun sonunda kalmasi istenen en az hak. Kolay turda oyuncuya nefes aldirir;
        /// diger turlarda 1 (hak birikimini tur basindaki tavan engeller).
        /// </summary>
        public static int MinFinal(RoundKind kind, int budget, int round, GameConfig config)
        {
            if (kind == RoundKind.Easy)
            {
                int target = Math.Min(config.EasyRecoverTo, BudgetCeiling(round, config)) - 1;
                return Math.Min(budget, Math.Max(2, target));
            }
            return 1;
        }

        /// <summary>
        /// Sikisiklik: kolay turda her cizgiden sonra pay kalir; zor turda cozum hakkin
        /// neredeyse tamamini gerektirir.
        /// </summary>
        public static bool TightnessOk(RoundKind kind, int minAfterPay, int budget)
        {
            switch (kind)
            {
                case RoundKind.Easy:
                    return minAfterPay >= Math.Min(1, budget - 1);
                case RoundKind.Hard:
                    return minAfterPay <= Math.Max(1, budget - 5);
                default:
                    return minAfterPay <= Math.Max(2, budget - 4);
            }
        }

        /// <summary>
        /// Yeni tur baslarken hakki tavana ceker; fazlasi puana doner.
        /// Hak biriktirip oyunu sonsuza uzatmayi engeller. Kirpilan hak miktarini dondurur.
        /// </summary>
        public static int ApplyCeiling(GameState state, int round)
        {
            int ceiling = BudgetCeiling(round, state.Config);
            if (state.Budget <= ceiling)
                return 0;

            int excess = state.Budget - ceiling;
            state.Budget = ceiling;
            state.Score += excess * state.Config.ExcessBonus;
            return excess;
        }
    }
}
