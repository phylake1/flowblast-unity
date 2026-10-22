namespace FlowBlast.Core
{
    /// <summary>
    /// Hangi oyun algoritmasi kullaniliyor. V1 = web prototipiyle birebir ayni eski kurallar
    /// (kolay/orta/zor dongusu, hak tavani). V2 = algoritma-v2 notlari (maliyet egrisi, kombo, bonus hak).
    /// Development Build'deki "Algoritma: Eski / Yeni" anahtari bunu degistirir.
    /// </summary>
    public enum AlgorithmVersion : byte
    {
        V1 = 0,
        V2 = 1
    }
}
