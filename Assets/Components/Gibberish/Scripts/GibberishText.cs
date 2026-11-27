using System.Collections.Generic;
using UnityEngine;

namespace Gibberish
{
    /// <summary>One step of a spoken line: a letter sound (or a pause), how high, how loud and how long.</summary>
    public readonly struct GibberishSyllable
    {
        /// <summary>Index of the letter sound (GibberishSounds), Pause for silence.</summary>
        public readonly int Sound;

        /// <summary>Playback pitch (factor, as AudioSource.pitch).</summary>
        public readonly float Pitch;

        public readonly float Volume;

        /// <summary>Seconds until the next step starts.</summary>
        public readonly float Duration;

        public const int Pause = -1;

        public GibberishSyllable(int sound, float pitch, float volume, float duration)
        {
            Sound = sound;
            Pitch = pitch;
            Volume = volume;
            Duration = duration;
        }

        public bool IsPause => Sound == Pause;
    }

    /**
     * Turns a line of text into the steps a GibberishSpeaker plays, the way Animalese
     * does it: every letter becomes its own short sound, said very fast, a - z only
     * (case doesn't matter, umlauts count as their vowel, ß as s). The text is never
     * shown - it only decides the rhythm and the melody.
     *
     * Rhythm: a letter lasts 1 / letters per second; a space is a short pause (several
     * in a row count once), a comma a longer one, the end of a sentence (. ! ?) the
     * longest. Everything else (digits, quotes, ...) is skipped.
     *
     * Melody: every letter strays from the voice's pitch at random (Jitter). The last word
     * of a question rises, the last word of a statement falls a little, a whole
     * exclamation is a bit higher. The mood shifts all of it (GibberishMoodStyle) and may
     * let the pitch glide over the whole line.
     */
    public static class GibberishText
    {
        /// <summary>Pause of a space, in letters.</summary>
        public const float SpacePause = 0.6f;

        /// <summary>Pause of a comma, semicolon, colon or dash, in letters.</summary>
        public const float CommaPause = 2f;

        /// <summary>Pause at the end of a sentence, in letters.</summary>
        public const float SentencePause = 3f;

        /// <summary>Semitones the last word of a question rises by.</summary>
        public const float QuestionRise = 4f;

        /// <summary>Semitones the last word of a statement falls by.</summary>
        public const float StatementFall = 1.5f;

        /// <summary>Semitones an exclamation is higher.</summary>
        public const float ExclamationLift = 2f;

        public const float MinPitch = 0.3f;
        public const float MaxPitch = 3f;

        /// <summary>The letter sound for a character, -1 if it has none.</summary>
        public static int SoundFor(char c)
        {
            c = char.ToLowerInvariant(c);
            switch (c)
            {
                case 'ä': return 'a' - 'a';
                case 'ö': return 'o' - 'a';
                case 'ü': return 'u' - 'a';
                case 'ß': return 's' - 'a';
            }

            return c is >= 'a' and <= 'z' ? c - 'a' : -1;
        }

        /// <summary>
        /// The steps of <paramref name="text"/> in <paramref name="voice"/> and <paramref name="mood"/>.
        /// <paramref name="random"/> decides the stray of each letter; null = no stray.
        /// </summary>
        public static List<GibberishSyllable> ToSyllables(string text, GibberishVoice voice, GibberishMood mood,
            System.Random random)
        {
            var result = new List<GibberishSyllable>();
            if (string.IsNullOrEmpty(text))
            {
                return result;
            }

            GibberishMoodStyle style = GibberishMoodStyle.For(mood);
            float letter = 1f / Mathf.Max(1f, voice.LettersPerSecond * style.Speed);
            float volume = Mathf.Clamp01(voice.Volume * style.Volume);
            float jitter = voice.Jitter * style.Jitter;
            int letterCount = CountLetters(text);
            int letterIndex = 0;

            int i = 0;
            while (i < text.Length)
            {
                // One sentence at a time: its end decides the melody of its last word.
                int end = SentenceEnd(text, i);
                char terminator = end < text.Length ? text[end] : '.';
                int lastWordStart = LastWordStart(text, i, end);
                int lastWordLetters = CountLetters(text, lastWordStart, end);
                int inLastWord = 0;

                for (int k = i; k < end; k++)
                {
                    char c = text[k];
                    int sound = SoundFor(c);
                    if (sound < 0)
                    {
                        if (c == ' ')
                        {
                            AddPause(result, letter * SpacePause);
                        }
                        else if (c is ',' or ';' or ':' or '-')
                        {
                            AddPause(result, letter * CommaPause);
                        }

                        continue;
                    }

                    float semitones = style.Semitones;
                    if (random != null && jitter > 0f)
                    {
                        semitones += ((float)random.NextDouble() * 2f - 1f) * jitter;
                    }

                    if (letterCount > 1)
                    {
                        semitones += style.Glide * letterIndex / (letterCount - 1);
                    }

                    if (k >= lastWordStart)
                    {
                        float progress = lastWordLetters > 1 ? (float)inLastWord / (lastWordLetters - 1) : 1f;
                        semitones += terminator switch
                        {
                            '?' => QuestionRise * progress,
                            '!' => 0f,
                            _ => -StatementFall * progress,
                        };
                        inLastWord++;
                    }

                    if (terminator == '!')
                    {
                        semitones += ExclamationLift;
                    }

                    float pitch = Mathf.Clamp(voice.Pitch * Mathf.Pow(2f, semitones / 12f), MinPitch, MaxPitch);
                    result.Add(new GibberishSyllable(sound, pitch, volume, letter));
                    letterIndex++;
                }

                // Skip the terminator and any more of them ("?!", "...").
                i = end;
                bool hadTerminator = false;
                while (i < text.Length && IsTerminator(text[i]))
                {
                    i++;
                    hadTerminator = true;
                }

                if (hadTerminator)
                {
                    AddPause(result, letter * SentencePause);
                }
            }

            // Silence after the last sound adds nothing.
            while (result.Count > 0 && result[^1].IsPause)
            {
                result.RemoveAt(result.Count - 1);
            }

            return result;
        }

        /// <summary>Seconds the steps take.</summary>
        public static float Duration(IReadOnlyList<GibberishSyllable> syllables)
        {
            float seconds = 0f;
            foreach (GibberishSyllable syllable in syllables)
            {
                seconds += syllable.Duration;
            }

            return seconds;
        }

        private static bool IsTerminator(char c) => c is '.' or '!' or '?';

        private static int SentenceEnd(string text, int from)
        {
            for (int k = from; k < text.Length; k++)
            {
                if (IsTerminator(text[k]))
                {
                    return k;
                }
            }

            return text.Length;
        }

        private static int LastWordStart(string text, int from, int end)
        {
            int k = end - 1;
            while (k >= from && SoundFor(text[k]) < 0)
            {
                k--;
            }

            while (k >= from && SoundFor(text[k]) >= 0)
            {
                k--;
            }

            return k + 1;
        }

        private static int CountLetters(string text, int from = 0, int end = -1)
        {
            if (end < 0)
            {
                end = text.Length;
            }

            int count = 0;
            for (int k = from; k < end; k++)
            {
                if (SoundFor(text[k]) >= 0)
                {
                    count++;
                }
            }

            return count;
        }

        /// <summary>Adds a pause, or lengthens the previous one to the longer of both (no pause at the start).</summary>
        private static void AddPause(List<GibberishSyllable> result, float seconds)
        {
            if (result.Count == 0)
            {
                return;
            }

            GibberishSyllable last = result[^1];
            if (last.IsPause)
            {
                if (seconds > last.Duration)
                {
                    result[^1] = new GibberishSyllable(GibberishSyllable.Pause, 1f, 0f, seconds);
                }

                return;
            }

            result.Add(new GibberishSyllable(GibberishSyllable.Pause, 1f, 0f, seconds));
        }
    }
}
