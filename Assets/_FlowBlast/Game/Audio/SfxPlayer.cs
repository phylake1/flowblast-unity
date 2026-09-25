using UnityEngine;

namespace FlowBlast.Game
{
    /// <summary>
    /// Ses efektlerini calar. Ayni anda birden fazla ses calabilsin diye kucuk bir AudioSource havuzu kullanir.
    /// Alanlara ses dosyasi atanmazsa SfxSynth ile uretilen sesler kullanilir; dosya atanirsa o calar.
    /// Ses kapaliysa (GameSettings.SoundEnabled) hicbir sey calmaz.
    /// </summary>
    public sealed class SfxPlayer : MonoBehaviour
    {
        [SerializeField, Range(0f, 1f)] private float masterVolume = 0.8f;

        [Header("Ozel ses dosyalari (bos = kodla uretilen ses)")]
        [SerializeField] private AudioClip tickClip;
        [SerializeField] private AudioClip popClip;
        [SerializeField] private AudioClip sparkleClip;
        [SerializeField] private AudioClip thudClip;
        [SerializeField] private AudioClip chimeClip;
        [SerializeField] private AudioClip gameOverClip;
        [SerializeField] private AudioClip clickClip;

        [Header("Cizgi sesi")]
        [Tooltip("Cizgi uzadikca tik sesinin cikacagi notalar (Do'ya gore yarim ses). Pentatonik: her zaman kulaga hos gelir.")]
        [SerializeField] private int[] tickScale = { 0, 2, 4, 7, 9, 12, 14, 16, 19, 21, 24 };
        [SerializeField, Range(0f, 1f)] private float tickVolume = 0.55f;

        private const int Voices = 12;
        private AudioSource[] _sources;
        private int _next;

        private void Awake()
        {
            if (tickClip == null) tickClip = SfxSynth.Tick();
            if (popClip == null) popClip = SfxSynth.Pop();
            if (sparkleClip == null) sparkleClip = SfxSynth.Sparkle();
            if (thudClip == null) thudClip = SfxSynth.Thud();
            if (chimeClip == null) chimeClip = SfxSynth.Chime();
            if (gameOverClip == null) gameOverClip = SfxSynth.GameOver();
            if (clickClip == null) clickClip = SfxSynth.Click();

            _sources = new AudioSource[Voices];
            for (int i = 0; i < Voices; i++)
            {
                var src = gameObject.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.spatialBlend = 0f;
                _sources[i] = src;
            }
        }

        /// <summary>Cizgiye hucre eklendi/cikarildi. Uzunluk arttikca nota yukselir.</summary>
        public void Tick(int pathLength, bool backwards)
        {
            if (tickScale == null || tickScale.Length == 0)
                return;

            int step = Mathf.Clamp(pathLength - 1, 0, tickScale.Length - 1);
            float pitch = Semitones(tickScale[step]);
            Play(tickClip, backwards ? tickVolume * 0.6f : tickVolume, pitch);
        }

        /// <summary>Patlama: her hat icin sirayla, perdesi yukselen bir pop; kombo'da ustune parlama.</summary>
        public void Pop(int lines, bool combo)
        {
            lines = Mathf.Max(1, lines);
            for (int i = 0; i < lines; i++)
            {
                float pitch = Semitones(i * 3) * Random.Range(0.97f, 1.03f);
                Play(popClip, 0.9f, pitch, i * 0.07f);
            }

            if (combo)
                Play(sparkleClip, 0.7f, 1f, 0.06f + lines * 0.07f);
        }

        public void Thud()
        {
            Play(thudClip, 0.8f, Random.Range(0.95f, 1.05f));
        }

        public void Chime()
        {
            Play(chimeClip, 0.75f, 1f);
        }

        public void GameOver(float delay)
        {
            Play(gameOverClip, 0.8f, 1f, delay);
        }

        public void Click()
        {
            Play(clickClip, 0.6f, 1f);
        }

        private void Play(AudioClip clip, float volume, float pitch, float delay = 0f)
        {
            if (!GameSettings.SoundEnabled || clip == null || _sources == null)
                return;

            AudioSource src = _sources[_next];
            _next = (_next + 1) % _sources.Length;

            src.Stop();
            src.clip = clip;
            src.volume = volume * masterVolume;
            src.pitch = pitch;
            if (delay > 0f)
                src.PlayDelayed(delay);
            else
                src.Play();
        }

        private static float Semitones(int n)
        {
            return Mathf.Pow(2f, n / 12f);
        }
    }
}
