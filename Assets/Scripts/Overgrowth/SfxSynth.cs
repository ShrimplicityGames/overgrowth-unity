using System;
using UnityEngine;

namespace Overgrowth
{
    /// <summary>
    /// All 9 SFX synthesised procedurally as AudioClips, from the exact
    /// formulas in SPEC §16. No audio files, no music (empty PlayMusic hook
    /// only — Eli picks a track later). Master gain 0.5, persisted mute.
    /// </summary>
    public class SfxSynth : MonoBehaviour
    {
        public const int SampleRate = 44100;
        private AudioSource _source;
        private readonly System.Collections.Generic.Dictionary<string, AudioClip> _clips =
            new System.Collections.Generic.Dictionary<string, AudioClip>();

        public bool Muted { get; set; }

        void Awake()
        {
            _source = gameObject.AddComponent<AudioSource>();
            _source.volume = 0.5f; // master gain 0.5
            _source.playOnAwake = false;
            BuildAll();
        }

        public void Play(string name)
        {
            if (Muted) return;
            if (!_clips.TryGetValue(name, out var clip) || clip == null) return;
            _source.PlayOneShot(clip);
        }

        /// <summary>Music hook — intentionally empty (SPEC §16 stub).</summary>
        public void PlayMusic() { /* stub: Eli picks the music track after playing */ }

        private AudioClip Make(string name, float duration, Func<float, float> sample)
        {
            int n = Mathf.CeilToInt(duration * SampleRate);
            var data = new float[n];
            for (int i = 0; i < n; i++)
                data[i] = Mathf.Clamp(sample(i / (float)SampleRate), -1f, 1f);
            var clip = AudioClip.Create("sfx_" + name, n, 1, SampleRate, false);
            clip.SetData(data, 0);
            _clips[name] = clip;
            return clip;
        }

        private void BuildAll()
        {
            // tap: 0.06 s, sine sweep 660→440 Hz, amp 0.22 * (1-t/0.06)^2
            Make("tap", 0.06f, t =>
            {
                float f = Mathf.Lerp(660f, 440f, t / 0.06f);
                float ph = 2f * Mathf.PI * (660f * t + (440f - 660f) * t * t / (2f * 0.06f));
                return 0.22f * Mathf.Pow(1f - t / 0.06f, 2f) * Mathf.Sin(ph);
            });

            // trim: 0.18 s, white noise * (sin(2π·2600·t)·0.6+0.4), amp 0.22*(1-t/0.18)^1.5
            var rng = new System.Random(12345);
            Make("trim", 0.18f, t =>
            {
                float noise = (float)rng.NextDouble() * 2f - 1f;
                float mod = Mathf.Sin(2f * Mathf.PI * 2600f * t) * 0.6f + 0.4f;
                return 0.22f * Mathf.Pow(1f - t / 0.18f, 1.5f) * noise * mod;
            });

            // sell: 0.25 s, two sine pings 1320 Hz then 1760 Hz, envelope (1-(t%0.125)/0.125)^2, amp 0.22
            Make("sell", 0.25f, t =>
            {
                float f = t < 0.125f ? 1320f : 1760f;
                float lt = t % 0.125f;
                return 0.22f * Mathf.Pow(1f - lt / 0.125f, 2f) * Mathf.Sin(2f * Mathf.PI * f * t);
            });

            // cultivate: 0.5 s, arpeggio [523,659,784], sine + 0.25x 2nd harmonic, amp 0.18, per-note decay (1-lt/step)^1.2
            Make("cultivate", 0.5f, t => Arpeggio(t, 0.5f, new[] { 523f, 659f, 784f }, 0.18f));

            // achievement: 0.7 s, arpeggio [523,659,784,1046]
            Make("achievement", 0.7f, t => Arpeggio(t, 0.7f, new[] { 523f, 659f, 784f, 1046f }, 0.18f));

            // discovery: 0.3 s, 880 Hz + 0.3x 1760 Hz, amp 0.2*(1-t/0.3)^1.5
            Make("discovery", 0.3f, t =>
                0.2f * Mathf.Pow(1f - t / 0.3f, 1.5f) *
                (Mathf.Sin(2f * Mathf.PI * 880f * t) + 0.3f * Mathf.Sin(2f * Mathf.PI * 1760f * t)));

            // succession: 1.0 s, chord 220+277+330 Hz, amp 0.09, attack min(1,t/0.08), decay (1-t)^1.1
            Make("succession", 1.0f, t =>
            {
                float attack = Mathf.Min(1f, t / 0.08f);
                float decay = Mathf.Pow(1f - t, 1.1f);
                return 0.09f * attack * decay *
                    (Mathf.Sin(2f * Mathf.PI * 220f * t) + Mathf.Sin(2f * Mathf.PI * 277f * t) + Mathf.Sin(2f * Mathf.PI * 330f * t)) / 3f;
            });

            // denied: 0.12 s, 140 Hz sine, amp 0.24*(1-t/0.12)^2
            Make("denied", 0.12f, t =>
                0.24f * Mathf.Pow(1f - t / 0.12f, 2f) * Mathf.Sin(2f * Mathf.PI * 140f * t));

            // visitorPop: 0.2 s, sine sweep 300→600 Hz, amp 0.22*(1-t/0.2)^1.5
            Make("visitorPop", 0.2f, t =>
            {
                float ph = 2f * Mathf.PI * (300f * t + (600f - 300f) * t * t / (2f * 0.2f));
                return 0.22f * Mathf.Pow(1f - t / 0.2f, 1.5f) * Mathf.Sin(ph);
            });
        }

        private static float Arpeggio(float t, float total, float[] freqs, float amp)
        {
            float step = total / freqs.Length;
            int idx = Mathf.Min(freqs.Length - 1, (int)(t / step));
            float lt = t - idx * step;
            float f = freqs[idx];
            float decay = Mathf.Pow(1f - lt / step, 1.2f);
            return amp * decay * (Mathf.Sin(2f * Mathf.PI * f * t) + 0.25f * Mathf.Sin(2f * Mathf.PI * 2f * f * t));
        }
    }
}
