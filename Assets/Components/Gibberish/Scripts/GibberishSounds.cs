using UnityEngine;

namespace Gibberish
{
    /**
     * The 26 letter sounds (a - z), synthesized in code instead of recorded - no audio
     * files. Each is a short syllable of about 0.1 s at 180 Hz: an optional consonant
     * onset followed by a vowel. The GibberishSpeaker plays them faster or slower
     * (AudioSource.pitch) for higher and lower voices, which is what gives Animalese its
     * chipmunk character.
     *
     * The vowel is additive formant synthesis: the harmonics of the pitch, each as loud
     * as the vowel's three formants (resonances of the mouth) let it be. Onsets:
     * - Burst (b d g k p t q): a short puff of noise, then the vowel.
     * - Hiss (c f h s v x z): noise that fades into the vowel; bright for s, dull for h.
     * The noise always goes through a band pass and fades in, and its level follows the
     * vowel (AddNoise) - raw white noise at full level made every consonant scratch.
     * - Hum (m n): a voiced nasal murmur.
     * - Glide (j l r w y): the formants slide from the consonant's shape into the vowel.
     *
     * The clips are built once, on first use (AudioClip.Create with the samples set
     * right away - no streaming and no OnAudioFilterRead, so it works in WebGL). The noise
     * comes from a fixed seed per letter, so a letter sounds the same in every run.
     * Recorded sounds can replace these later without touching the speaker.
     */
    public static class GibberishSounds
    {
        public const int Count = 26;
        public const int SampleRate = 22050;
        public const float Seconds = 0.1f;

        /// <summary>Pitch of the synthesized voice (Hz) at AudioSource.pitch 1.</summary>
        public const float BaseFrequency = 180f;

        /// <summary>Highest harmonic (Hz) of the voiced part.</summary>
        private const float HighestHarmonic = 5000f;

        private const float AttackSeconds = 0.006f;
        private const float ReleaseSeconds = 0.03f;

        /// <summary>Center (Hz) of the consonant noise band for brightness 0 and 1.</summary>
        private const float DullNoise = 900f;

        private const float BrightNoise = 5000f;

        /// <summary>Width of the noise band (higher = narrower).</summary>
        private const float NoiseQ = 1.4f;

        /// <summary>Fade in of the consonant noise; a burst that starts at full level clicks.</summary>
        private const float NoiseAttackSeconds = 0.002f;

        /// <summary>Level of the consonant noise, relative to the RMS of the voiced part.</summary>
        private const float BurstLevel = 0.8f;

        private const float HissLevel = 0.45f;

        /// <summary>Loudest sample of every clip.</summary>
        public const float Peak = 0.7f;

        private enum Onset
        {
            None,
            Burst,
            Hiss,
            Hum,
            Glide,
        }

        private readonly struct Formants
        {
            public readonly float F1, F2, F3;

            public Formants(float f1, float f2, float f3)
            {
                F1 = f1;
                F2 = f2;
                F3 = f3;
            }
        }

        private readonly struct Letter
        {
            public readonly Onset Onset;
            public readonly float OnsetSeconds;

            /// <summary>Burst and hiss: 0 = dull, 1 = bright. Hiss also: true = voiced underneath.</summary>
            public readonly float Brightness;

            public readonly bool Voiced;
            public readonly char Vowel;

            /// <summary>Hum and glide: the formants of the consonant.</summary>
            public readonly Formants From;

            public Letter(Onset onset, float onsetSeconds, float brightness, bool voiced, char vowel, Formants from = default)
            {
                Onset = onset;
                OnsetSeconds = onsetSeconds;
                Brightness = brightness;
                Voiced = voiced;
                Vowel = vowel;
                From = from;
            }
        }

        private static readonly Formants Nasal = new(250f, 1100f, 2500f);

        // a - z. The vowel after a consonant is fixed per letter and spread over all five,
        // so a line of consonants still sounds like syllables.
        private static readonly Letter[] Letters =
        {
            new(Onset.None, 0f, 0f, true, 'a'), // a
            new(Onset.Burst, 0.012f, 0.15f, true, 'a'), // b
            new(Onset.Hiss, 0.03f, 0.75f, false, 'i'), // c
            new(Onset.Burst, 0.012f, 0.35f, true, 'o'), // d
            new(Onset.None, 0f, 0f, true, 'e'), // e
            new(Onset.Hiss, 0.03f, 0.45f, false, 'u'), // f
            new(Onset.Burst, 0.014f, 0.3f, true, 'a'), // g
            new(Onset.Hiss, 0.025f, 0.1f, false, 'a'), // h
            new(Onset.None, 0f, 0f, true, 'i'), // i
            new(Onset.Glide, 0.03f, 0f, true, 'o', new Formants(300f, 2200f, 2900f)), // j
            new(Onset.Burst, 0.016f, 0.6f, false, 'i'), // k
            new(Onset.Glide, 0.03f, 0f, true, 'e', new Formants(360f, 1300f, 2700f)), // l
            new(Onset.Hum, 0.03f, 0f, true, 'a', Nasal), // m
            new(Onset.Hum, 0.025f, 0f, true, 'o', new Formants(280f, 1500f, 2600f)), // n
            new(Onset.None, 0f, 0f, true, 'o'), // o
            new(Onset.Burst, 0.012f, 0.25f, false, 'e'), // p
            new(Onset.Burst, 0.016f, 0.5f, false, 'u'), // q
            new(Onset.Glide, 0.035f, 0f, true, 'o', new Formants(420f, 1300f, 1700f)), // r
            new(Onset.Hiss, 0.035f, 1f, false, 'i'), // s
            new(Onset.Burst, 0.012f, 0.85f, false, 'e'), // t
            new(Onset.None, 0f, 0f, true, 'u'), // u
            new(Onset.Hiss, 0.025f, 0.4f, true, 'i'), // v
            new(Onset.Glide, 0.035f, 0f, true, 'a', new Formants(320f, 700f, 2400f)), // w
            new(Onset.Hiss, 0.03f, 0.9f, false, 'e'), // x
            new(Onset.Glide, 0.03f, 0f, true, 'u', new Formants(300f, 2200f, 2900f)), // y
            new(Onset.Hiss, 0.03f, 0.95f, true, 'a'), // z
        };

        private static AudioClip[] s_Clips;

        /// <summary>The clip of letter sound <paramref name="sound"/> (0 = a ... 25 = z), null if out of range.</summary>
        public static AudioClip Clip(int sound)
        {
            if (sound < 0 || sound >= Count)
            {
                return null;
            }

            if (s_Clips == null)
            {
                s_Clips = new AudioClip[Count];
            }

            if (s_Clips[sound] == null)
            {
                float[] samples = Synthesize(sound, SampleRate);
                AudioClip clip = AudioClip.Create($"Gibberish {(char)('a' + sound)}", samples.Length, 1, SampleRate, false);
                clip.SetData(samples, 0);
                s_Clips[sound] = clip;
            }

            return s_Clips[sound];
        }

        /// <summary>The samples (mono, -Peak to Peak) of letter sound <paramref name="sound"/>.</summary>
        public static float[] Synthesize(int sound, int sampleRate)
        {
            Letter letter = Letters[Mathf.Clamp(sound, 0, Count - 1)];
            int length = Mathf.Max(1, Mathf.RoundToInt(Seconds * sampleRate));
            var samples = new float[length];

            int harmonics = Mathf.Max(1, Mathf.FloorToInt(Mathf.Min(HighestHarmonic, sampleRate * 0.45f) / BaseFrequency));
            float[] vowel = HarmonicAmplitudes(VowelFormants(letter.Vowel), harmonics);
            float[] from = letter.Onset is Onset.Hum or Onset.Glide ? HarmonicAmplitudes(letter.From, harmonics) : vowel;

            int onsetEnd = Mathf.RoundToInt(letter.OnsetSeconds * sampleRate);
            float phase = 0f;
            var mix = new float[harmonics];

            for (int n = 0; n < length; n++)
            {
                // A slight fall of the pitch over the syllable keeps it from sounding like a beep.
                float frequency = BaseFrequency * (1f - 0.06f * n / length);
                phase += 2f * Mathf.PI * frequency / sampleRate;
                if (phase > 2f * Mathf.PI * 1000f)
                {
                    phase -= 2f * Mathf.PI * 1000f;
                }

                // How far the onset is through: 0 = only consonant, 1 = only vowel.
                float into = onsetEnd > 0 ? Mathf.Clamp01((float)n / onsetEnd) : 1f;

                float voicedGain = letter.Onset switch
                {
                    Onset.Burst => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.5f, 1f, into)),
                    Onset.Hiss => letter.Voiced ? Mathf.Lerp(0.35f, 1f, into) : Mathf.SmoothStep(0f, 1f, into),
                    Onset.Hum => Mathf.Lerp(0.55f, 1f, into),
                    _ => 1f,
                };

                for (int h = 0; h < harmonics; h++)
                {
                    mix[h] = Mathf.Lerp(from[h], vowel[h], Mathf.SmoothStep(0f, 1f, into));
                }

                float voiced = 0f;
                for (int h = 0; h < harmonics; h++)
                {
                    voiced += mix[h] * Mathf.Sin(phase * (h + 1));
                }

                samples[n] = voiced * voicedGain;
            }

            if (letter.Onset is Onset.Burst or Onset.Hiss)
            {
                AddNoise(samples, letter, sound, onsetEnd, sampleRate);
            }

            ApplyEnvelope(samples, sampleRate);
            Normalize(samples);
            return samples;
        }

        /// <summary>
        /// Mixes the consonant noise of a burst or hiss into the voiced samples. The noise
        /// goes through a band pass around a center between DullNoise and BrightNoise Hz (by
        /// the letter's brightness), so it is never raw white noise - that is what scratched.
        /// It fades in (NoiseAttackSeconds, no click) and its level follows the voiced part
        /// (BurstLevel, HissLevel times its RMS), so a consonant never drowns its vowel.
        /// </summary>
        private static void AddNoise(float[] samples, Letter letter, int sound, int onsetEnd, int sampleRate)
        {
            int end = Mathf.Min(samples.Length, Mathf.CeilToInt(Mathf.Max(1, onsetEnd) * 1.2f));
            var noise = new float[end];
            var random = new System.Random(1000 + sound);

            // Band pass: a state variable filter in the stable (trapezoidal) form.
            float center = Mathf.Lerp(DullNoise, BrightNoise, letter.Brightness);
            float g = Mathf.Tan(Mathf.PI * Mathf.Min(center, sampleRate * 0.4f) / sampleRate);
            float k = 1f / NoiseQ;
            float a1 = 1f / (1f + g * (g + k));
            float a2 = g * a1;
            float a3 = g * a2;
            float ic1 = 0f, ic2 = 0f;
            for (int n = 0; n < end; n++)
            {
                float white = (float)random.NextDouble() * 2f - 1f;
                float v3 = white - ic2;
                float v1 = a1 * ic1 + a2 * v3;
                float v2 = ic2 + a2 * ic1 + a3 * v3;
                ic1 = 2f * v1 - ic1;
                ic2 = 2f * v2 - ic2;
                noise[n] = v1;
            }

            float noiseRms = Rms(noise, 0, end);
            float voicedRms = Rms(samples, 0, samples.Length);
            if (noiseRms <= 1e-6f || voicedRms <= 1e-6f)
            {
                return;
            }

            bool burst = letter.Onset == Onset.Burst;
            float level = (burst ? BurstLevel : HissLevel) * voicedRms / noiseRms;
            int attack = Mathf.Max(1, Mathf.RoundToInt(NoiseAttackSeconds * sampleRate));
            float decay = Mathf.Max(0.001f, letter.OnsetSeconds * 0.4f) * sampleRate;
            for (int n = 0; n < end; n++)
            {
                float fadeIn = n < attack ? 0.5f - 0.5f * Mathf.Cos(Mathf.PI * n / attack) : 1f;
                float shape = burst
                    ? Mathf.Exp(-Mathf.Max(0, n - attack) / decay)
                    : 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.6f, 1.2f, (float)n / Mathf.Max(1, onsetEnd)));
                samples[n] += noise[n] * level * fadeIn * shape;
            }
        }

        private static float Rms(float[] samples, int from, int end)
        {
            double sum = 0;
            for (int n = from; n < end; n++)
            {
                sum += samples[n] * samples[n];
            }

            return end > from ? (float)System.Math.Sqrt(sum / (end - from)) : 0f;
        }

        private static Formants VowelFormants(char vowel)
        {
            return vowel switch
            {
                'a' => new Formants(800f, 1200f, 2500f),
                'e' => new Formants(450f, 1900f, 2550f),
                'i' => new Formants(300f, 2250f, 2900f),
                'o' => new Formants(480f, 850f, 2600f),
                _ => new Formants(330f, 750f, 2400f), // u
            };
        }

        /// <summary>
        /// How loud each harmonic of BaseFrequency is for a mouth shape: the sum of three
        /// resonance curves, tilted down towards the high harmonics like a real voice.
        /// </summary>
        private static float[] HarmonicAmplitudes(Formants formants, int harmonics)
        {
            var amplitudes = new float[harmonics];
            for (int h = 0; h < harmonics; h++)
            {
                float f = BaseFrequency * (h + 1);
                float resonance = Resonance(f, formants.F1, 90f, 1f)
                                  + Resonance(f, formants.F2, 110f, 0.5f)
                                  + Resonance(f, formants.F3, 170f, 0.25f);
                amplitudes[h] = resonance / Mathf.Sqrt(h + 1);
            }

            return amplitudes;
        }

        private static float Resonance(float frequency, float center, float bandwidth, float gain)
        {
            float x = (frequency - center) / (bandwidth * 0.5f);
            return gain / (1f + x * x);
        }

        /// <summary>A short fade in and a smooth fade out, so no clip starts or ends with a click.</summary>
        private static void ApplyEnvelope(float[] samples, int sampleRate)
        {
            int attack = Mathf.Max(1, Mathf.RoundToInt(AttackSeconds * sampleRate));
            int release = Mathf.Max(1, Mathf.RoundToInt(ReleaseSeconds * sampleRate));
            for (int n = 0; n < samples.Length; n++)
            {
                float gain = 1f;
                if (n < attack)
                {
                    gain = 0.5f - 0.5f * Mathf.Cos(Mathf.PI * n / attack);
                }

                int fromEnd = samples.Length - 1 - n;
                if (fromEnd < release)
                {
                    gain *= 0.5f - 0.5f * Mathf.Cos(Mathf.PI * fromEnd / release);
                }

                samples[n] *= gain;
            }
        }

        private static void Normalize(float[] samples)
        {
            float max = 0f;
            foreach (float sample in samples)
            {
                max = Mathf.Max(max, Mathf.Abs(sample));
            }

            if (max <= 1e-6f)
            {
                return;
            }

            float scale = Peak / max;
            for (int n = 0; n < samples.Length; n++)
            {
                samples[n] *= scale;
            }
        }
    }
}
