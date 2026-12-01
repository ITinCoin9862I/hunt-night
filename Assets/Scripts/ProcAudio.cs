using UnityEngine;

namespace HuntNight
{
    /// <summary>Placeholder sound effects generated in code. No music, only footsteps, creaks, breathing, etc.</summary>
    public static class ProcAudio
    {
        const int SR = 44100;
        public static AudioClip Breath, Gunshot, Snap, Ping, Thud, PowerDown, PowerUp;
        public static AudioClip Air, Wind, Rumble, Drip;       // ambience
        static AudioClip genCreak;
        static AudioClip[] steps, creaks, doorOpens, doorCloses;
        static bool built;

        static AudioClip Pick(AudioClip[] set, AudioClip fallback)
        {
            return set != null && set.Length > 0 ? set[Random.Range(0, set.Length)] : fallback;
        }

        /// <summary>Wood creak (recorded if available, otherwise generated). Used e.g. when hiding in a wardrobe.</summary>
        public static AudioClip Creak { get { return Pick(creaks, genCreak); } }
        public static AudioClip DoorOpen { get { return Pick(doorOpens, Creak); } }
        public static AudioClip DoorClose { get { return Pick(doorCloses, Creak); } }

        /// <summary>A random one of several footstep variations, so steps don't sound identical.</summary>
        public static AudioClip Footstep { get { return steps[Random.Range(0, steps.Length)]; } }

        static AudioClip Make(string name, float seconds, System.Func<float, float> gen)
        {
            int n = (int)(seconds * SR);
            var data = new float[n];
            float peak = 0f;
            for (int i = 0; i < n; i++) { data[i] = gen(i / (float)SR); peak = Mathf.Max(peak, Mathf.Abs(data[i])); }
            // scale down instead of clipping, which sounds harsh and distorted
            float k = peak > 0.9f ? 0.9f / peak : 1f;
            for (int i = 0; i < n; i++) data[i] *= k;
            var c = AudioClip.Create(name, n, 1, SR, false);
            c.SetData(data, 0);
            return c;
        }

        static float Rnd(System.Random r) { return (float)(r.NextDouble() * 2.0 - 1.0); }

        /// <summary>Seamlessly looping clip: the tail is cross-faded into the start.</summary>
        static AudioClip MakeLoop(string name, float seconds, float fadeSeconds, System.Func<float, float> gen)
        {
            int n = (int)(seconds * SR), f = (int)(fadeSeconds * SR);
            var raw = new float[n + f];
            float peak = 0f;
            for (int i = 0; i < raw.Length; i++) { raw[i] = gen(i / (float)SR); peak = Mathf.Max(peak, Mathf.Abs(raw[i])); }
            var data = new float[n];
            for (int i = 0; i < n; i++) data[i] = raw[i];
            for (int i = 0; i < f; i++) { float k = i / (float)f; data[i] = raw[i] * k + raw[n + i] * (1f - k); }
            float scale = peak > 0f ? 0.9f / peak : 1f;
            for (int i = 0; i < n; i++) data[i] *= scale;
            var c = AudioClip.Create(name, n, 1, SR, false);
            c.SetData(data, 0);
            return c;
        }

        public static void Build()
        {
            if (built) return;
            built = true;
            var r = new System.Random(11);
            const float TAU = 6.2831853f;

            // Footsteps: a short heel "click" + a quick mid-frequency thud + a little dull body, over in ~0.15 s.
            // (The first version was a long, low-pass noise burst under a 65 Hz tone, which sounded like a low "brrp".)
            // Pure noise, no pitched sine at all (the sine "thud" made it sound like a retro game "boop").
            steps = new AudioClip[4];
            for (int v = 0; v < steps.Length; v++)
            {
                int variant = v;
                float lpA = 0f, lpB = 0f;
                steps[v] = Make("step" + v, 0.15f, t =>
                {
                    float x = Rnd(r);
                    float click = x * Mathf.Exp(-t * 300f) * 0.6f;                      // sharp heel contact
                    lpA += (0.38f - 0.04f * variant) * (x - lpA);                       // up to ~1.5 kHz
                    lpB += 0.05f * (x - lpB);                                           // below ~350 Hz
                    float body = (lpA - lpB) * Mathf.Exp(-t * 60f) * 1.6f;              // mid "scuff"
                    float thump = lpB * Mathf.Exp(-t * 35f) * 1.2f;                     // short low tap
                    return (click + body + thump) * 0.5f;
                });
            }

            // Door creak: stick-slip. Irregular little scrapes ring through two wooden-sounding resonances.
            // There is no sustained, pitched tone (earlier versions were wobbling synth tones, which sounded like 8-bit moaning).
            float a1x = 0f, a2x = 0f, b1x = 0f, b2x = 0f, nextSlip = 0f;
            genCreak = Make("creak", 1.2f, t =>
            {
                float x = 0f;
                if (t >= nextSlip)
                {
                    x = (0.5f + 0.5f * (float)r.NextDouble()) * ((r.NextDouble() < 0.5) ? -1f : 1f);
                    float rate = 38f + 40f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 1.2f));      // scrapes speed up, then slow down
                    nextSlip = t + (1f / rate) * (0.4f + 1.2f * (float)r.NextDouble());          // irregular spacing
                }
                float fa = 520f + 180f * (t / 1.2f), fb = 1250f + 300f * Mathf.Sin(t * 4f);
                float ra = 0.992f, rb = 0.985f;
                float ya = 2f * ra * Mathf.Cos(TAU * fa / SR) * a1x - ra * ra * a2x + x;
                float yb = 2f * rb * Mathf.Cos(TAU * fb / SR) * b1x - rb * rb * b2x + x * 0.6f;
                a2x = a1x; a1x = ya; b2x = b1x; b1x = yb;
                float env = Mathf.Pow(Mathf.Sin(Mathf.PI * t / 1.2f), 0.8f);
                return (ya * 0.09f + yb * 0.09f) * env;
            });

            float a1 = 0f, a2 = 0f;
            Breath = Make("breath", 4.6f, t =>
            {
                float x = Rnd(r);
                a1 += 0.35f * (x - a1);
                a2 += 0.04f * (a1 - a2);
                float band = a1 - a2;
                float env = 0f;
                if (t < 1.6f) env = Mathf.Pow(Mathf.Sin(Mathf.PI * t / 1.6f), 2f) * 0.7f;
                else if (t > 2.2f && t < 4.4f) env = Mathf.Pow(Mathf.Sin(Mathf.PI * (t - 2.2f) / 2.2f), 2f);
                return band * env * 1.6f;
            });

            float g = 0f;
            Gunshot = Make("shot", 0.8f, t =>
            {
                float x = Rnd(r);
                g += 0.45f * (x - g);
                float crack = x * Mathf.Exp(-t * 60f) * 0.9f;
                float body = g * Mathf.Exp(-t * 12f) * 1.4f;
                float boom = Mathf.Sin(TAU * 55f * t) * Mathf.Exp(-t * 9f) * 0.9f;
                return crack + body + boom;
            });

            Snap = Make("snap", 0.3f, t => Rnd(r) * Mathf.Exp(-t * 45f) * 0.9f + Mathf.Sin(TAU * 700f * t) * Mathf.Exp(-t * 30f) * 0.5f);

            Ping = Make("ping", 0.7f, t => (Mathf.Sin(TAU * 1318f * t) * 0.35f + Mathf.Sin(TAU * 1976f * t) * 0.18f) * Mathf.Exp(-t * 6f));

            float th = 0f;
            Thud = Make("thud", 0.35f, t =>
            {
                th += 0.2f * (Rnd(r) - th);
                return Mathf.Sin(TAU * 75f * t) * Mathf.Exp(-t * 14f) * 0.9f + th * Mathf.Exp(-t * 25f);
            });

            float pd = 0f;
            PowerDown = Make("powerdown", 1.0f, t =>
            {
                pd += Mathf.Lerp(180f, 25f, t) / SR;
                return Mathf.Sin(TAU * pd) * Mathf.Exp(-t * 2.5f) * 0.7f;
            });

            float pu = 0f;
            PowerUp = Make("powerup", 0.7f, t =>
            {
                pu += Mathf.Lerp(40f, 200f, t / 0.7f) / SR;
                return Mathf.Sin(TAU * pu) * Mathf.Exp(-t * 4f) * 0.6f;
            });

            // ---- ambience (all unpitched noise, no tones)
            float aA = 0f, aB = 0f;
            Air = MakeLoop("air", 8f, 1f, t =>
            {
                float x = Rnd(r);
                aA += 0.03f * (x - aA);          // soft air
                aB += 0.004f * (x - aB);         // low body
                return aA + aB * 3f;
            });

            float wA = 0f, wB = 0f;
            Wind = Make("wind", 3.2f, t =>
            {
                float x = Rnd(r);
                wA += 0.12f * (x - wA);
                wB += 0.012f * (x - wB);
                float env = Mathf.Pow(Mathf.Sin(Mathf.PI * t / 3.2f), 2f) * (0.7f + 0.3f * Mathf.Sin(t * 7f));
                return (wA - wB) * env;
            });

            float rA = 0f, rB = 0f;
            Rumble = Make("rumble", 4.5f, t =>
            {
                float x = Rnd(r);
                rA += 0.012f * (x - rA);
                rB += 0.03f * (rA - rB);
                float env = Mathf.Pow(Mathf.Sin(Mathf.PI * t / 4.5f), 1.5f) * (0.6f + 0.4f * Mathf.Sin(t * 3.3f));
                return rB * env;
            });

            // water drip: a brief, quickly decaying and falling resonance
            float d1 = 0f, d2 = 0f;
            Drip = Make("drip", 0.3f, t =>
            {
                float f = Mathf.Lerp(2100f, 1100f, Mathf.Clamp01(t / 0.08f));
                float rr = 0.993f;
                float x = t < 0.0005f ? 1f : 0f;
                float y = 2f * rr * Mathf.Cos(TAU * f / SR) * d1 - rr * rr * d2 + x;
                d2 = d1; d1 = y;
                return y * Mathf.Exp(-t * 30f) * 0.5f;
            });

            // real audio files in Resources/Audio/Sfx replace the generated placeholders
            genCreak = AudioLibrary.Sfx("creak", genCreak);
            creaks = AudioLibrary.SfxSet("creak");
            doorOpens = AudioLibrary.SfxSet("dooropen");
            doorCloses = AudioLibrary.SfxSet("doorclose");
            var footsteps = AudioLibrary.SfxSet("footstep");
            if (footsteps.Length > 0) steps = footsteps;
            Breath = AudioLibrary.Sfx("breath", Breath);
            Gunshot = AudioLibrary.Sfx("shot", Gunshot);
            Snap = AudioLibrary.Sfx("snap", Snap);
            Ping = AudioLibrary.Sfx("ping", Ping);
            Thud = AudioLibrary.Sfx("thud", Thud);
            PowerDown = AudioLibrary.Sfx("powerdown", PowerDown);
            PowerUp = AudioLibrary.Sfx("powerup", PowerUp);
            var step = AudioLibrary.Sfx("footstep", null);
            if (step != null) steps = new[] { step };
        }
    }

    public static class Sfx
    {
        static float master = -1f, music = -1f;

        /// <summary>Master volume for sound effects and ambience (0..1). Saved between sessions.</summary>
        public static float Master
        {
            get { if (master < 0f) master = PlayerPrefs.GetFloat("hn_sfx", 0.5f); return master; }
            set { master = Mathf.Clamp01(value); PlayerPrefs.SetFloat("hn_sfx", master); }
        }

        /// <summary>Music volume (0..1). Saved between sessions.</summary>
        public static float Music
        {
            get { if (music < 0f) music = PlayerPrefs.GetFloat("hn_music", 0.8f); return music; }
            set { music = Mathf.Clamp01(value); PlayerPrefs.SetFloat("hn_music", music); }
        }

        public static void Play(AudioClip c, Vector3 pos, float vol = 1f, float pitch = 1f, bool spatial = true, float maxDist = 40f)
        {
            if (c == null) return;
            var go = new GameObject("sfx");
            go.transform.position = pos;
            var a = go.AddComponent<AudioSource>();
            a.clip = c;
            a.volume = vol * Master;
            a.pitch = pitch;
            a.spatialBlend = spatial ? 1f : 0f;
            a.minDistance = 3f;
            a.maxDistance = maxDist;
            // logarithmic: full volume within 3 m, then quickly quieter (the old linear falloff kept far sounds loud)
            a.rolloffMode = AudioRolloffMode.Logarithmic;
            a.dopplerLevel = 0f;
            a.Play();
            Object.Destroy(go, c.length / Mathf.Max(0.1f, pitch) + 0.2f);
        }
    }
}
