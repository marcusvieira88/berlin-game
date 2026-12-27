using UnityEngine;

namespace Stralau.Audio
{
    /// <summary>All sound is synthesised at startup – the repo ships no audio files.</summary>
    public static class Sfx
    {
        const int Rate = 44100;
        static AudioClip train, bell, alert, door, locked, pickup, beep, splash, siren, rumble, rain, engine, wave;
        static System.Random rng = new System.Random(4);

        public static AudioClip Door => door ??= Make("door", 0.45f, (t, i) => Noise() * Mathf.Exp(-t * 9) * 0.35f + Mathf.Sin(t * 2 * Mathf.PI * (180 - 90 * t)) * Mathf.Exp(-t * 5) * 0.25f);
        public static AudioClip Locked => locked ??= Make("locked", 0.25f, (t, i) => (Square(t * 140) * 0.2f + Noise() * 0.2f) * Mathf.Exp(-t * 25));
        public static AudioClip Pickup => pickup ??= Make("pickup", 0.5f, (t, i) => (Mathf.Sin(t * 2 * Mathf.PI * 880) * (t < 0.12f ? 1 : 0) + Mathf.Sin(t * 2 * Mathf.PI * 1320) * (t >= 0.12f ? 1 : 0)) * Mathf.Exp(-t * 6) * 0.3f);
        public static AudioClip Beep => beep ??= Make("beep", 0.09f, (t, i) => Mathf.Sin(t * 2 * Mathf.PI * 1200) * 0.25f);
        public static AudioClip Splash => splash ??= Make("splash", 0.8f, (t, i) => Noise() * Mathf.Exp(-t * 5) * 0.4f);
        public static AudioClip Siren => siren ??= Make("siren", 8f, (t, i) =>
        {
            float f = 420 + 260 * (0.5f + 0.5f * Mathf.Sin(t * 2 * Mathf.PI / 4f));
            return Mathf.Sin(Phase(ref sirenPhase, f)) * 0.35f;
        });
        public static AudioClip Rumble => rumble ??= Make("rumble", 6f, (t, i) => Brown(0.02f) * 1.6f);
        public static AudioClip Rain => rain ??= Make("rain", 5f, (t, i) => (Noise() * 0.5f + Brown(0.2f)) * 0.25f);
        public static AudioClip Engine => engine ??= Make("engine", 2f, (t, i) => (Saw(t * 55) * 0.5f + Saw(t * 110.5f) * 0.25f + Noise() * 0.1f) * 0.3f);
        /// <summary>Two-tone broadcast alert (853 + 960 Hz), like the emergency alert on the radio.</summary>
        public static AudioClip Alert => alert ??= Make("alert", 3f, (t, i) => (t % 1f < 0.85f ? (Mathf.Sin(t * 2 * Mathf.PI * 853) + Mathf.Sin(t * 2 * Mathf.PI * 960)) * 0.18f : 0f));
        /// <summary>Storm bell: six strokes of a bronze bell (hum, prime, tierce, quint, nominal), then a pause.</summary>
        public static AudioClip Bell => bell ??= Make("bell", 14f, (t, i) =>
        {
            float s = 0f;
            for (int k = 0; k < 6; k++)
            {
                float dt = t - k * 1.5f;
                if (dt < 0) continue;
                float f = 294f;
                s += (Mathf.Sin(dt * 2 * Mathf.PI * f * 0.5f) * 0.5f * Mathf.Exp(-dt * 0.6f) + Mathf.Sin(dt * 2 * Mathf.PI * f) * 0.6f * Mathf.Exp(-dt * 0.9f)
                    + Mathf.Sin(dt * 2 * Mathf.PI * f * 1.19f) * 0.35f * Mathf.Exp(-dt * 1.3f) + Mathf.Sin(dt * 2 * Mathf.PI * f * 1.5f) * 0.2f * Mathf.Exp(-dt * 1.8f)
                    + Mathf.Sin(dt * 2 * Mathf.PI * f * 2.0f) * 0.25f * Mathf.Exp(-dt * 2.4f)) * Mathf.Min(1f, dt * 400f);
            }
            return s * 0.22f;
        });
        /// <summary>An S-Bahn passing: rumble, wheel hiss and the double clack of the rail joints.</summary>
        public static AudioClip Train => train ??= Make("train", 4f, (t, i) =>
        {
            float clack = 0f;
            foreach (var j in new[] { 0.0f, 0.12f, 1.3f, 1.42f, 2.6f, 2.72f })
            {
                float dt = t - j;
                if (dt >= 0 && dt < 0.08f) clack += Noise() * Mathf.Exp(-dt * 60f) * 0.7f;
            }
            return Brown(0.03f) * 1.3f + Noise() * 0.06f + Mathf.Sin(t * 2 * Mathf.PI * 92f) * 0.05f + clack;
        });
        public static AudioClip Kick => kick ??= Make("kick", 0.18f, (t, i) => (Noise() * 0.5f + Mathf.Sin(t * 2 * Mathf.PI * (160 - 300 * t)) * 0.8f) * Mathf.Exp(-t * 30) * 0.5f);
        public static AudioClip Creak => creak ??= Make("creak", 0.6f, (t, i) => (Saw(t * (90 + 30 * Mathf.Sin(t * 20))) * 0.15f + Noise() * 0.04f) * Mathf.Sin(Mathf.PI * t / 0.6f));
        static AudioClip kick, creak;
        public static AudioClip WaveRoar => wave ??= Make("wave", 6f, (t, i) => (Brown(0.05f) * 1.2f + Noise() * 0.25f) * 0.8f);

        static float sirenPhase, brown;
        static float Noise() => (float)rng.NextDouble() * 2f - 1f;
        static float Brown(float k) { brown = Mathf.Clamp(brown + Noise() * k, -1f, 1f); brown *= 0.998f; return brown; }
        static float Square(float x) => (x % 1f) < 0.5f ? 1f : -1f;
        static float Saw(float x) => (x % 1f) * 2f - 1f;
        static float Phase(ref float p, float f) { p += 2 * Mathf.PI * f / Rate; return p; }

        static AudioClip Make(string name, float seconds, System.Func<float, int, float> gen)
        {
            int n = (int)(seconds * Rate);
            var data = new float[n];
            for (int i = 0; i < n; i++) data[i] = gen(i / (float)Rate, i);
            // short fades so loops and one-shots don't click
            int fade = Mathf.Min(400, n / 4);
            for (int i = 0; i < fade; i++) { float k = i / (float)fade; data[i] *= k; data[n - 1 - i] *= k; }
            var clip = AudioClip.Create(name, n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        public static void Play(AudioClip clip, Vector3 pos, float volume = 1f)
        {
            AudioSource.PlayClipAtPoint(clip, pos, volume);
        }

        public static AudioSource Loop(GameObject host, AudioClip clip, float volume, bool spatial)
        {
            var s = host.AddComponent<AudioSource>();
            s.clip = clip;
            s.loop = true;
            s.volume = volume;
            s.spatialBlend = spatial ? 1f : 0f;
            s.rolloffMode = AudioRolloffMode.Linear;
            s.maxDistance = 400f;
            s.Play();
            return s;
        }
    }
}
