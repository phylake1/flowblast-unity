using System;
using UnityEngine;

namespace FlowBlast.Game
{
    /// <summary>
    /// Oyun seslerini kodla uretir (dosya gerekmez). Her ses kisa bir dalga formu + zarf (envelope):
    /// sesin ne kadar hizli basladigi ve nasil sondugu. Hepsi oyun acilisinda bir kez uretilir.
    /// Daha dogal sesler istenirse SfxPlayer'daki alanlara ses dosyasi surukleyip bunlarin yerine kullanilabilir.
    /// </summary>
    public static class SfxSynth
    {
        public const int SampleRate = 44100;
        private const float TwoPi = Mathf.PI * 2f;

        /// <summary>Cizgiye hucre eklenince: yumusak, kisa "tik" (Do notasi; perde AudioSource.pitch ile degisir).</summary>
        public static AudioClip Tick()
        {
            float phase = 0f;
            return Build("sfx_tick", 0.09f, t =>
            {
                phase += TwoPi * 523.25f / SampleRate;
                float env = Attack(t, 0.002f) * Mathf.Exp(-t / 0.024f);
                return env * (Mathf.Sin(phase) + 0.3f * Mathf.Sin(2f * phase) + 0.08f * Mathf.Sin(3f * phase)) * 0.65f;
            });
        }

        /// <summary>Satir/sutun patlamasi: yukari kayan "baloncuk" tonu + kisa carpma sesi.</summary>
        public static AudioClip Pop()
        {
            float phase = 0f;
            var rnd = new System.Random(7);
            float lp = 0f;
            return Build("sfx_pop", 0.24f, t =>
            {
                float f = Mathf.Lerp(240f, 880f, Mathf.Clamp01(t / 0.05f));
                phase += TwoPi * f / SampleRate;
                float env = Attack(t, 0.001f) * Mathf.Exp(-t / 0.065f);
                float body = (Mathf.Sin(phase) + 0.2f * Mathf.Sin(2f * phase)) * env;

                float noise = (float)(rnd.NextDouble() * 2.0 - 1.0);
                lp += 0.35f * (noise - lp);
                float click = lp * Mathf.Exp(-t / 0.008f);

                return (body * 0.8f + click * 0.7f) * 0.85f;
            });
        }

        /// <summary>Kombo parlamasi: tiz, can gibi kisa ses.</summary>
        public static AudioClip Sparkle()
        {
            return Build("sfx_sparkle", 0.5f, t =>
            {
                float s = 0f;
                s += Bell(t, 1567.98f, 0.18f);
                s += Bell(t - 0.06f, 2093.0f, 0.16f) * 0.8f;
                s += Bell(t - 0.12f, 2637.0f, 0.14f) * 0.6f;
                return s * 0.35f;
            });
        }

        /// <summary>Birakildi ama patlama yok: tok, yumusak "yerlesme".</summary>
        public static AudioClip Thud()
        {
            float phase = 0f;
            var rnd = new System.Random(11);
            float lp = 0f;
            return Build("sfx_thud", 0.16f, t =>
            {
                float f = 160f * Mathf.Exp(-t * 10f) + 70f;
                phase += TwoPi * f / SampleRate;
                float env = Attack(t, 0.002f) * Mathf.Exp(-t / 0.045f);

                float noise = (float)(rnd.NextDouble() * 2.0 - 1.0);
                lp += 0.06f * (noise - lp);

                return (Mathf.Sin(phase) * 0.9f + lp * 1.5f) * env * 0.7f;
            });
        }

        /// <summary>Tur tamamlandi: yukselen dort notali can arpeji.</summary>
        public static AudioClip Chime()
        {
            float[] notes = { 1046.5f, 1318.51f, 1567.98f, 2093.0f };
            return Build("sfx_chime", 1.0f, t =>
            {
                float s = 0f;
                for (int i = 0; i < notes.Length; i++)
                    s += Bell(t - i * 0.075f, notes[i], 0.3f);
                return s * 0.28f;
            });
        }

        /// <summary>Oyun bitti: alcalan uc nota, yumusak ucgen dalga.</summary>
        public static AudioClip GameOver()
        {
            float[] notes = { 392.0f, 329.63f, 261.63f };
            return Build("sfx_gameover", 0.95f, t =>
            {
                float s = 0f;
                for (int i = 0; i < notes.Length; i++)
                {
                    float tt = t - i * 0.17f;
                    if (tt < 0f)
                        continue;
                    float env = Attack(tt, 0.01f) * Mathf.Exp(-tt / 0.2f);
                    s += Triangle(TwoPi * notes[i] * tt) * env;
                }
                return s * 0.4f;
            });
        }

        /// <summary>Arayuz butonu: cok kisa klik.</summary>
        public static AudioClip Click()
        {
            return Build("sfx_click", 0.04f, t =>
            {
                float env = Attack(t, 0.001f) * Mathf.Exp(-t / 0.008f);
                return Mathf.Sin(TwoPi * 1600f * t) * env * 0.5f;
            });
        }

        // ------------------------------------------------------------------

        private static AudioClip Build(string name, float seconds, Func<float, float> sampleAt)
        {
            int count = Mathf.CeilToInt(seconds * SampleRate);
            var data = new float[count];
            for (int i = 0; i < count; i++)
                data[i] = Mathf.Clamp(sampleAt(i / (float)SampleRate), -1f, 1f);

            // Sonda "cit" sesi olmasin diye son 5 ms'yi sifira indir
            int fade = Mathf.Min(count, SampleRate / 200);
            for (int i = 0; i < fade; i++)
                data[count - 1 - i] *= i / (float)fade;

            AudioClip clip = AudioClip.Create(name, count, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static float Attack(float t, float attack)
        {
            return t < attack ? t / attack : 1f;
        }

        /// <summary>Can sesi: ana ton + metalik (uyumsuz) ust ton, ustel sonme.</summary>
        private static float Bell(float t, float freq, float decay)
        {
            if (t < 0f)
                return 0f;
            float env = Attack(t, 0.003f) * Mathf.Exp(-t / decay);
            return (Mathf.Sin(TwoPi * freq * t) + 0.25f * Mathf.Sin(TwoPi * freq * 2.76f * t)) * env;
        }

        private static float Triangle(float x)
        {
            return 2f / Mathf.PI * Mathf.Asin(Mathf.Sin(x));
        }
    }
}
