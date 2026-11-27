using System.Collections.Generic;
using System.Linq;
using Gibberish;
using NUnit.Framework;

public class GibberishTextTests
{
    /// <summary>A voice without random stray, so the melody can be checked exactly.</summary>
    private static readonly GibberishVoice Plain = new() { Pitch = 1f, LettersPerSecond = 10f, Jitter = 0f, Volume = 1f };

    private static List<GibberishSyllable> Say(string text, GibberishMood mood = GibberishMood.Neutral)
    {
        return GibberishText.ToSyllables(text, Plain, mood, null);
    }

    private static List<GibberishSyllable> Letters(List<GibberishSyllable> line) => line.Where(s => !s.IsPause).ToList();

    [TestCase('a', 0)]
    [TestCase('A', 0)]
    [TestCase('z', 25)]
    [TestCase('Z', 25)]
    [TestCase('ä', 0)]
    [TestCase('Ö', 14)]
    [TestCase('ü', 20)]
    [TestCase('ß', 18)]
    [TestCase('1', -1)]
    [TestCase(' ', -1)]
    [TestCase('?', -1)]
    public void SoundFor_LettersOnly_CaseDoesNotMatter(char c, int expected)
    {
        Assert.AreEqual(expected, GibberishText.SoundFor(c));
    }

    [Test]
    public void EmptyOrNull_SaysNothing()
    {
        Assert.IsEmpty(Say(null));
        Assert.IsEmpty(Say(""));
        Assert.IsEmpty(Say("  ...!? 123"));
    }

    [Test]
    public void EveryLetterIsASound_InOrder()
    {
        List<GibberishSyllable> line = Letters(Say("Abc"));

        CollectionAssert.AreEqual(new[] { 0, 1, 2 }, line.Select(s => s.Sound));
    }

    [Test]
    public void LetterLasts_OneOverLettersPerSecond()
    {
        foreach (GibberishSyllable syllable in Letters(Say("hello")))
        {
            Assert.AreEqual(0.1f, syllable.Duration, 1e-5f);
        }
    }

    [Test]
    public void Spaces_ArePauses_SeveralCountOnce()
    {
        List<GibberishSyllable> line = Say("ab    cd");

        Assert.AreEqual(5, line.Count);
        Assert.IsTrue(line[2].IsPause);
        Assert.AreEqual(0.1f * GibberishText.SpacePause, line[2].Duration, 1e-5f);
    }

    [Test]
    public void Punctuation_PausesLongerThanSpace_NoPauseAtTheEdges()
    {
        List<GibberishSyllable> line = Say(" ab, cd. ef! ");

        Assert.IsFalse(line[0].IsPause, "no pause at the start");
        Assert.IsFalse(line[^1].IsPause, "no pause at the end");
        Assert.AreEqual(0.1f * GibberishText.CommaPause, line[2].Duration, 1e-5f);
        Assert.AreEqual(0.1f * GibberishText.SentencePause, line[5].Duration, 1e-5f);
    }

    [Test]
    public void Question_LastWordRises()
    {
        List<GibberishSyllable> line = Letters(Say("you there?"));

        // "there": rising from the first to the last letter, up to QuestionRise semitones.
        Assert.Less(line[3].Pitch, line[^1].Pitch);
        Assert.AreEqual(UnityEngine.Mathf.Pow(2f, GibberishText.QuestionRise / 12f), line[^1].Pitch, 1e-4f);
        Assert.AreEqual(1f, line[0].Pitch, 1e-5f, "words before the last stay put");
    }

    [Test]
    public void Statement_LastWordFalls()
    {
        List<GibberishSyllable> line = Letters(Say("you there"));

        Assert.Greater(line[3].Pitch, line[^1].Pitch);
        Assert.Less(line[^1].Pitch, 1f);
    }

    [Test]
    public void Exclamation_IsHigher_AllOver()
    {
        List<GibberishSyllable> line = Letters(Say("you there!"));
        float lift = UnityEngine.Mathf.Pow(2f, GibberishText.ExclamationLift / 12f);

        foreach (GibberishSyllable syllable in line)
        {
            Assert.AreEqual(lift, syllable.Pitch, 1e-4f);
        }
    }

    [Test]
    public void EverySentence_HasItsOwnMelody()
    {
        List<GibberishSyllable> line = Letters(Say("ok? ok!"));

        Assert.Greater(line[1].Pitch, line[0].Pitch, "first sentence rises");
        Assert.AreEqual(line[2].Pitch, line[3].Pitch, 1e-5f, "second is lifted evenly");
    }

    [Test]
    public void Mood_ChangesSpeedVolumeAndPitch()
    {
        GibberishSyllable neutral = Letters(Say("hey!"))[0];
        GibberishSyllable panicked = Letters(Say("hey!", GibberishMood.Panicked))[0];
        GibberishSyllable murmur = Letters(Say("hey!", GibberishMood.Murmur))[0];

        Assert.Less(panicked.Duration, neutral.Duration);
        Assert.Greater(panicked.Pitch, neutral.Pitch);
        Assert.Less(murmur.Volume, neutral.Volume);
        Assert.Less(murmur.Pitch, neutral.Pitch);
    }

    [Test]
    public void Groan_FallsOverTheLine()
    {
        List<GibberishSyllable> line = Letters(Say("ugh ugh ugh!", GibberishMood.Groan));

        Assert.Greater(line[0].Pitch, line[^1].Pitch);
    }

    [Test]
    public void Jitter_StraysWithinRange_AndRepeatsWithTheSameRandom()
    {
        var voice = new GibberishVoice { Pitch = 1f, LettersPerSecond = 10f, Jitter = 2f, Volume = 1f };
        List<GibberishSyllable> a = GibberishText.ToSyllables("aaaaaaaaaa aaaaaaaaaa!", voice, GibberishMood.Neutral, new System.Random(7));
        List<GibberishSyllable> b = GibberishText.ToSyllables("aaaaaaaaaa aaaaaaaaaa!", voice, GibberishMood.Neutral, new System.Random(7));

        CollectionAssert.AreEqual(a.Select(s => s.Pitch), b.Select(s => s.Pitch));
        float lift = GibberishText.ExclamationLift;
        foreach (GibberishSyllable syllable in Letters(a))
        {
            float semitones = 12f * UnityEngine.Mathf.Log(syllable.Pitch, 2f) - lift;
            Assert.LessOrEqual(UnityEngine.Mathf.Abs(semitones), 2f + 1e-4f);
        }

        Assert.Greater(Letters(a).Select(s => s.Pitch).Distinct().Count(), 1, "letters stray");
    }

    [Test]
    public void Pitch_StaysInTheRangeOfAnAudioSource()
    {
        var high = new GibberishVoice { Pitch = 2.9f, LettersPerSecond = 10f, Jitter = 4f, Volume = 1f };
        foreach (GibberishSyllable syllable in GibberishText.ToSyllables("why why why?!", high, GibberishMood.Panicked, new System.Random(1)))
        {
            Assert.LessOrEqual(syllable.Pitch, GibberishText.MaxPitch);
            Assert.GreaterOrEqual(syllable.Pitch, GibberishText.MinPitch);
        }
    }

    [Test]
    public void Duration_IsTheSumOfTheSteps()
    {
        List<GibberishSyllable> line = Say("ab cd");

        Assert.AreEqual(4 * 0.1f + 0.1f * GibberishText.SpacePause, GibberishText.Duration(line), 1e-5f);
    }

    [Test]
    public void FromSeed_SameSeedSameVoice_InRange()
    {
        Assert.AreEqual(GibberishVoice.FromSeed(48213), GibberishVoice.FromSeed(48213));

        var pitches = new HashSet<float>();
        for (int seed = 1; seed <= 50; seed++)
        {
            GibberishVoice voice = GibberishVoice.FromSeed(seed);
            Assert.That(voice.Pitch, Is.InRange(GibberishVoice.MinPitch, GibberishVoice.MaxPitch));
            Assert.That(voice.LettersPerSecond, Is.InRange(GibberishVoice.MinLettersPerSecond, GibberishVoice.MaxLettersPerSecond));
            Assert.That(voice.Jitter, Is.InRange(GibberishVoice.MinJitter, GibberishVoice.MaxJitter));
            pitches.Add(voice.Pitch);
        }

        Assert.AreEqual(50, pitches.Count, "different seeds, different voices");
    }
}
