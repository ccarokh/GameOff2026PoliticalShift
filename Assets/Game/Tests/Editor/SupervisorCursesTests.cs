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
    public void TheSubtitle_OnlyWhileHeSaysIt_AndShortlyAfter()
    {
        Assert.IsTrue(SupervisorCurseRules.ShowsSubtitle(true, 0f, true));
        Assert.IsFalse(SupervisorCurseRules.ShowsSubtitle(true, 0f, false), "not followed: out of earshot");
        Assert.IsTrue(SupervisorCurseRules.ShowsSubtitle(false, SupervisorCurseRules.SubtitleLinger * 0.5f, true), "it lingers");
        Assert.IsFalse(SupervisorCurseRules.ShowsSubtitle(false, SupervisorCurseRules.SubtitleLinger + 0.1f, true));
    }

    [Test]
    public void HeIsRead_OnlyClose_AndWithNoWallBetween()
    {
        // #3614: in the corridor in front of his room he was read word for word.
        float radius = SupervisorCurseRules.DefaultSubtitleRadius;
        Assert.That(radius, Is.InRange(8f, 10f), "a room, not the corridor");
        Assert.IsTrue(SupervisorCurseRules.InEarshot(3f, radius, false), "next to him");
        Assert.IsTrue(SupervisorCurseRules.InEarshot(radius, radius, false), "at the edge");
        Assert.IsFalse(SupervisorCurseRules.InEarshot(radius + 0.5f, radius, false), "out in the corridor");
        Assert.IsFalse(SupervisorCurseRules.InEarshot(4f, radius, true), "close, but a wall or a closed door between");
        Assert.AreEqual(radius, GuardDaySettings.CreateDefault().CurseSubtitleRadius, "the settings start with it");
    }

    [Test]
    public void WhoComesClose_ReadsTheNextLine_AndWhoLeaves_LosesThisOne()
    {
        // A line begins with the player in earshot: he follows it until he leaves.
        bool follows = SupervisorCurseRules.FollowsLine(true, true);
        Assert.IsTrue(SupervisorCurseRules.ShowsSubtitle(true, 0.5f, follows));
        follows = SupervisorCurseRules.FollowsLine(follows, false);
        Assert.IsFalse(SupervisorCurseRules.ShowsSubtitle(true, 0.8f, follows), "out of earshot: gone at once");
        follows = SupervisorCurseRules.FollowsLine(follows, true);
        Assert.IsFalse(SupervisorCurseRules.ShowsSubtitle(true, 1.1f, follows), "back in the middle of the line: not the rest of it");

        // The next line begins with him in earshot (Curse sets "follows" from InEarshot): it shows.
        follows = SupervisorCurseRules.FollowsLine(SupervisorCurseRules.InEarshot(5f, SupervisorCurseRules.DefaultSubtitleRadius, false), true);
        Assert.IsTrue(SupervisorCurseRules.ShowsSubtitle(true, 0f, follows));

        // A line that begins with him far away is never shown, even if he walks up during it.
        follows = SupervisorCurseRules.InEarshot(20f, SupervisorCurseRules.DefaultSubtitleRadius, false);
        Assert.IsFalse(SupervisorCurseRules.ShowsSubtitle(true, 0.5f, SupervisorCurseRules.FollowsLine(follows, true)));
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
