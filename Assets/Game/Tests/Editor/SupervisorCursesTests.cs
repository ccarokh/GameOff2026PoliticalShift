using System.Collections.Generic;
using Gibberish;
using NUnit.Framework;
using PoliticalShift.Characters;
using PoliticalShift.Guard;
using PoliticalShift.Hud;
using UnityEditor.Localization;
using UnityEngine.Localization;
using UnityEngine.Localization.Tables;

/**
 * The supervisor curses while he cleans up the egg (#3614): now and then, never the same line
 * twice in a row, in a voice deeper than any voter's, harmless lines in English and German, a
 * subtitle only in earshot, and his sight's stern face goes first.
 */
public class SupervisorCursesTests
{
    private static readonly string[] s_Swears = { "schei", "verdammt", "arsch", "fuck", "shit", "damn", "hell", "bastard", "mist" };

    private static StringTable Table(string code)
    {
        StringTableCollection collection = LocalizationEditorSettings.GetStringTableCollection(HudTexts.TableName);
        Assert.That(collection, Is.Not.Null);
        return (StringTable)collection.GetTable(new LocaleIdentifier(code));
    }

    private static IEnumerable<string> Keys()
    {
        yield return SupervisorCurseRules.SpeakerKey;
        for (int i = 0; i < SupervisorCurseRules.LineCount; i++)
        {
            yield return SupervisorCurseRules.LineKey(i);
        }
    }

    [Test]
    public void EveryLine_IsThere_InEnglishAndGerman()
    {
        foreach (string code in new[] { "en", "de" })
        {
            StringTable table = Table(code);
            foreach (string key in Keys())
            {
                Assert.That(table.GetEntry(key)?.Value, Is.Not.Null.And.Not.Empty, $"{code}: {key}");
            }
        }
    }

    [Test]
    public void TheLines_AreHarmless()
    {
        foreach (string code in new[] { "en", "de" })
        {
            StringTable table = Table(code);
            for (int i = 0; i < SupervisorCurseRules.LineCount; i++)
            {
                string line = table.GetEntry(SupervisorCurseRules.LineKey(i)).Value.ToLowerInvariant();
                foreach (string swear in s_Swears)
                {
                    StringAssert.DoesNotContain(swear, line, $"{code}: line {i + 1}");
                }
            }
        }
    }

    [Test]
    public void TheKeys_CountFromOne()
    {
        Assert.AreEqual("supervisor_curse_01", SupervisorCurseRules.LineKey(0));
        Assert.AreEqual("supervisor_curse_07", SupervisorCurseRules.LineKey(SupervisorCurseRules.LineCount - 1));
    }

    [Test]
    public void TheCurses_ComeNowAndThen_NotInABeat()
    {
        Assert.AreEqual(SupervisorCurseRules.FirstDelayMin, SupervisorCurseRules.FirstDelay(0.0), 1e-5f);
        Assert.AreEqual(SupervisorCurseRules.FirstDelayMax, SupervisorCurseRules.FirstDelay(1.0), 1e-5f);
        Assert.AreEqual(SupervisorCurseRules.GapMin, SupervisorCurseRules.Gap(-1.0), 1e-5f);
        Assert.AreEqual(SupervisorCurseRules.GapMax, SupervisorCurseRules.Gap(2.0), 1e-5f);
        Assert.Greater(SupervisorCurseRules.GapMax - SupervisorCurseRules.GapMin, 2f, "the gaps vary by seconds");
        Assert.Greater(SupervisorCurseRules.GapMin, 2f, "a line has room to end before the next");
    }

    [Test]
    public void NeverTheSameLine_TwiceInARow_AndAllOfThemCome()
    {
        var random = new System.Random(3614);
        var seen = new HashSet<int>();
        int previous = -1;
        for (int i = 0; i < 200; i++)
        {
            int line = SupervisorCurseRules.NextLine(previous, random.NextDouble());
            Assert.That(line, Is.InRange(0, SupervisorCurseRules.LineCount - 1));
            Assert.AreNotEqual(previous, line, $"step {i}");
            seen.Add(line);
            previous = line;
        }

        Assert.AreEqual(SupervisorCurseRules.LineCount, seen.Count);
    }

    [Test]
    public void HisVoice_IsDeeperThanAnyVoters_AndGrumpy()
    {
        GibberishVoice voice = SupervisorCurseRules.Voice;
        Assert.Less(voice.Pitch, GibberishVoice.MinPitch);
        Assert.AreEqual(GibberishMood.Angry, SupervisorCurseRules.Mood);
        Assert.Less(GibberishMoodStyle.For(SupervisorCurseRules.Mood).Semitones, 0f, "angry is lower still");
    }

    [Test]
    public void TheSubtitle_OnlyInEarshot_AndShortlyAfterTheLine()
    {
        Assert.IsTrue(SupervisorCurseRules.ShowsSubtitle(true, 0f, 5f, 14f));
        Assert.IsFalse(SupervisorCurseRules.ShowsSubtitle(true, 0f, 20f, 14f), "too far to hear him");
        Assert.IsTrue(SupervisorCurseRules.ShowsSubtitle(false, SupervisorCurseRules.SubtitleLinger * 0.5f, 5f, 14f), "it lingers");
        Assert.IsFalse(SupervisorCurseRules.ShowsSubtitle(false, SupervisorCurseRules.SubtitleLinger + 0.1f, 5f, 14f));
    }

    [Test]
    public void HisSightsFace_GoesFirst()
    {
        Assert.IsTrue(SupervisorCurseRules.OwnsFace(false, false));
        Assert.IsFalse(SupervisorCurseRules.OwnsFace(true, false));
        Assert.IsFalse(SupervisorCurseRules.OwnsFace(false, true));
    }

    [Test]
    public void HeSteams_WhileHeCurses()
    {
        FaceEffects annoyed = FaceEffects.EyeRoll | FaceEffects.Vein;
        Assert.IsTrue((SupervisorCurseRules.EffectsFor(true, annoyed) & FaceEffects.Steam) != 0);
        Assert.AreEqual(annoyed, SupervisorCurseRules.EffectsFor(false, annoyed));
    }
}
