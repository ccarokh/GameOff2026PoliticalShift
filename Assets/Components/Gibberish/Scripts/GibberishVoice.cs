using System;
using UnityEngine;

namespace Gibberish
{
    /**
     * How one speaker sounds: the base pitch (a factor on the synthesized letter sounds,
     * 1 = about 180 Hz), how many letters it says per second, how far each letter
     * strays from the base pitch at random (semitones) and how loud it is.
     *
     * FromSeed derives a fixed voice from a seed, so a character that keeps its seed
     * keeps its voice, and two seeds almost always sound different.
     */
    [Serializable]
    public struct GibberishVoice
    {
        public const float MinPitch = 0.75f;
        public const float MaxPitch = 1.55f;
        public const float MinLettersPerSecond = 13f;
        public const float MaxLettersPerSecond = 19f;
        public const float MinJitter = 0.6f;
        public const float MaxJitter = 1.6f;

        [Tooltip("Factor on the pitch of every letter (1 = about 180 Hz).")]
        [Range(0.3f, 3f)]
        public float Pitch;

        [Tooltip("Letters per second.")]
        [Min(1f)]
        public float LettersPerSecond;

        [Tooltip("How far (semitones) each letter strays from the base pitch at random.")]
        [Range(0f, 4f)]
        public float Jitter;

        [Range(0f, 1f)]
        public float Volume;

        public static GibberishVoice Default => new() { Pitch = 1f, LettersPerSecond = 16f, Jitter = 1f, Volume = 1f };

        /// <summary>The same seed always gives the same voice.</summary>
        public static GibberishVoice FromSeed(int seed)
        {
            var random = new System.Random(seed);
            return new GibberishVoice
            {
                Pitch = Mathf.Lerp(MinPitch, MaxPitch, (float)random.NextDouble()),
                LettersPerSecond = Mathf.Lerp(MinLettersPerSecond, MaxLettersPerSecond, (float)random.NextDouble()),
                Jitter = Mathf.Lerp(MinJitter, MaxJitter, (float)random.NextDouble()),
                Volume = 1f,
            };
        }
    }

    /// <summary>The mood a line is said in; it shifts pitch, tempo and volume of the voice (GibberishMoodStyle).</summary>
    public enum GibberishMood
    {
        Neutral,

        /// <summary>Quiet, a little lower and slower: talking to oneself.</summary>
        Murmur,

        /// <summary>Higher and a little faster: "Hey!".</summary>
        Indignant,

        /// <summary>Much higher and fast: running away.</summary>
        Panicked,

        /// <summary>Lower, fast and loud.</summary>
        Angry,

        /// <summary>Low, slow, falling: knocked out.</summary>
        Groan,
    }

    /// <summary>What a mood does to a voice.</summary>
    public readonly struct GibberishMoodStyle
    {
        /// <summary>Semitones on top of the voice's pitch.</summary>
        public readonly float Semitones;

        /// <summary>Factor on the letters per second.</summary>
        public readonly float Speed;

        /// <summary>Factor on the volume.</summary>
        public readonly float Volume;

        /// <summary>Factor on the random stray of each letter.</summary>
        public readonly float Jitter;

        /// <summary>Semitones the pitch glides by from the first to the last letter (negative = falling).</summary>
        public readonly float Glide;

        public GibberishMoodStyle(float semitones, float speed, float volume, float jitter, float glide)
        {
            Semitones = semitones;
            Speed = speed;
            Volume = volume;
            Jitter = jitter;
            Glide = glide;
        }

        public static GibberishMoodStyle For(GibberishMood mood)
        {
            return mood switch
            {
                GibberishMood.Murmur => new GibberishMoodStyle(-2f, 0.85f, 0.45f, 0.6f, 0f),
                GibberishMood.Indignant => new GibberishMoodStyle(3f, 1.15f, 1f, 1.3f, 0f),
                GibberishMood.Panicked => new GibberishMoodStyle(6f, 1.4f, 1f, 1.6f, 0f),
                GibberishMood.Angry => new GibberishMoodStyle(-1f, 1.2f, 1f, 1.2f, 0f),
                GibberishMood.Groan => new GibberishMoodStyle(-5f, 0.6f, 0.8f, 0.4f, -3f),
                _ => new GibberishMoodStyle(0f, 1f, 1f, 1f, 0f),
            };
        }
    }
}
