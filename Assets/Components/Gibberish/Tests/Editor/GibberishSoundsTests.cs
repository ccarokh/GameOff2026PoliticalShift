using Gibberish;
using NUnit.Framework;
using UnityEngine;

public class GibberishSoundsTests
{
    [Test]
    public void EveryLetter_IsAudible_WithinPeak_AndClickFree()
    {
        int length = Mathf.RoundToInt(GibberishSounds.Seconds * GibberishSounds.SampleRate);
        for (int sound = 0; sound < GibberishSounds.Count; sound++)
        {
            float[] samples = GibberishSounds.Synthesize(sound, GibberishSounds.SampleRate);
            char letter = (char)('a' + sound);

            Assert.AreEqual(length, samples.Length, $"{letter}: length");

            float peak = 0f;
            foreach (float sample in samples)
            {
                Assert.IsFalse(float.IsNaN(sample), $"{letter}: NaN");
                peak = Mathf.Max(peak, Mathf.Abs(sample));
            }

            Assert.AreEqual(GibberishSounds.Peak, peak, 1e-4f, $"{letter}: peak");
            Assert.Less(Mathf.Abs(samples[0]), 0.01f, $"{letter}: starts at zero");
            Assert.Less(Mathf.Abs(samples[^1]), 0.01f, $"{letter}: ends at zero");
        }
    }

    /// <summary>
    /// Raw white noise at full level made the consonants scratch: sample-to-sample jumps
    /// of up to 1.1. Vowels stay below 0.35; a consonant may hiss, but not jump much more.
    /// </summary>
    [Test]
    public void Consonants_DontScratch()
    {
        for (int sound = 0; sound < GibberishSounds.Count; sound++)
        {
            float[] samples = GibberishSounds.Synthesize(sound, GibberishSounds.SampleRate);
            float jump = 0f;
            for (int n = 1; n < samples.Length; n++)
            {
                jump = Mathf.Max(jump, Mathf.Abs(samples[n] - samples[n - 1]));
            }

            Assert.Less(jump, 0.6f, $"{(char)('a' + sound)}: jump");
        }
    }

    [Test]
    public void Synthesize_IsTheSameEveryTime()
    {
        CollectionAssert.AreEqual(GibberishSounds.Synthesize(18, 22050), GibberishSounds.Synthesize(18, 22050));
    }

    [Test]
    public void Letters_SoundDifferent()
    {
        float[] a = GibberishSounds.Synthesize(0, 22050);
        float[] i = GibberishSounds.Synthesize(8, 22050);
        float difference = 0f;
        for (int n = 0; n < a.Length; n++)
        {
            difference += Mathf.Abs(a[n] - i[n]);
        }

        Assert.Greater(difference / a.Length, 0.05f);
    }

    [Test]
    public void Clip_IsBuiltOnce_OutOfRangeIsNull()
    {
        AudioClip clip = GibberishSounds.Clip(3);

        Assert.IsNotNull(clip);
        Assert.AreSame(clip, GibberishSounds.Clip(3));
        Assert.AreEqual(GibberishSounds.SampleRate, clip.frequency);
        Assert.AreEqual(1, clip.channels);
        Assert.IsNull(GibberishSounds.Clip(-1));
        Assert.IsNull(GibberishSounds.Clip(GibberishSounds.Count));
    }
}
