using System;

namespace FlowBlast.Core
{
    /// <summary>
    /// V2 zorluk egrisi (algoritma-v2, kural 4-6 ve 9):
    ///  - Zorluk = turun net hak maliyeti (cizgi uzunluklari - patlayan blok). Negatif = oyuncu hak kazanir.
    ///  - Yukselen testere disi: egilim her turda artar; her dongunun ilk turu nefes turudur ama
    ///    her nefes turu bir oncekinden pahalidir. Nefes disi turlara kucuk rastgele dalgalanma eklenir.
    ///  - Egri tur sirasina ve seed'e baglidir; uretici sonucu oyuncunun hakiyla sinirlar (hak - 1),
    ///    boylece tur hicbir zaman cozumsuz dogmaz. Hak azaldi diye egrinin kendisi ucuzlamaz.
    ///  - Altin kural: gec turlarda maliyet, bir turda kazanilabilecek en yuksek bonus haktan buyuktur.
    /// </summary>
    public static class CostCurve
    {
        /// <summary>Rastgelelik olmadan egilim + testere disi (test ve grafik icin).</summary>
        public static double BaseCost(int round, GameConfig config)
        {
            int n = Math.Max(1, round) - 1;
            int period = Math.Max(1, config.V2SawPeriod);
            int pos = n % period;
            return config.V2CostStart + config.V2CostSlope * n + config.V2SawStep * pos;
        }

        /// <summary>Dongunun ilk turu mu (nefes turu)?</summary>
        public static bool IsBreath(int round, GameConfig config)
        {
            int n = Math.Max(1, round) - 1;
            return n % Math.Max(1, config.V2SawPeriod) == 0;
        }

        /// <summary>Altin kural icin maliyetin inemeyecegi alt sinir (kuralin gecerli oldugu turlarda).</summary>
        public static int GoldenFloor(GameConfig config)
        {
            return ComboTracker.MaxBonusPerRound(config, MaxStrokes(config)) + 1;
        }

        /// <summary>
        /// Turun hedef net maliyeti. Her cagri rng'den tam olarak 1 sayi ceker (seed'e gore tekrarlanabilir).
        /// </summary>
        public static int TargetCost(int round, GameConfig config, SeededRandom rng)
        {
            if (config == null) throw new ArgumentNullException(nameof(config));
            if (rng == null) throw new ArgumentNullException(nameof(rng));

            double noise = (rng.NextDouble() * 2.0 - 1.0) * config.V2CostJitter;
            double cost = BaseCost(round, config);
            if (!IsBreath(round, config))
                cost += noise;

            int target = (int)Math.Round(cost, MidpointRounding.AwayFromZero);
            if (round >= config.V2GoldenRuleFromRound)
                target = Math.Max(target, GoldenFloor(config));
            return target;
        }

        /// <summary>
        /// Turun cizgi sayisi: ilk turlar tek cizgi, sonra 2, gec turlarda 2 veya 3.
        /// Her cagri rng'den tam olarak 1 sayi ceker.
        /// </summary>
        public static int StrokesFor(int round, GameConfig config, SeededRandom rng)
        {
            if (config == null) throw new ArgumentNullException(nameof(config));
            if (rng == null) throw new ArgumentNullException(nameof(rng));

            double roll = rng.NextDouble();
            if (round < config.V2TwoStrokesFromRound)
                return 1;
            if (round < config.V2ThreeStrokesFromRound)
                return 2;
            return roll < config.V2ThreeStrokeChance ? 3 : 2;
        }

        /// <summary>Bir turdaki en fazla cizgi sayisi.</summary>
        public static int MaxStrokes(GameConfig config)
        {
            return 3;
        }

        /// <summary>Gorsel katman ve kayit icin maliyetten kaba zorluk etiketi. V2 zorlugu bu etiketle secilmez.</summary>
        public static RoundKind KindFor(int netCost)
        {
            if (netCost <= 0)
                return RoundKind.Easy;
            if (netCost <= 3)
                return RoundKind.Medium;
            return RoundKind.Hard;
        }
    }
}
