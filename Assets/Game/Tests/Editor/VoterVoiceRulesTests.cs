using Gibberish;
using NUnit.Framework;
using PoliticalShift.Voters;
using UnityEngine;

public class VoterVoiceRulesTests
{
    [TestCase(HitReaction.CarryOn, GibberishMood.Indignant)]
    [TestCase(HitReaction.Flee, GibberishMood.Panicked)]
    [TestCase(HitReaction.FightBack, GibberishMood.Angry)]
    [TestCase(HitReaction.KnockOut, GibberishMood.Groan)]
    public void EveryHit_IsAnswered_InItsMood(HitReaction reaction, GibberishMood mood)
    {
        Assert.AreEqual(mood, VoterVoiceRules.MoodFor(reaction));
        Assert.IsNotEmpty(VoterVoiceRules.LinesFor(reaction));
    }

    [Test]
    public void IgnoredHit_IsNotAnswered()
    {
        Assert.IsNull(VoterVoiceRules.MoodFor(HitReaction.Ignored));
        Assert.IsEmpty(VoterVoiceRules.LinesFor(HitReaction.Ignored));
    }

    [Test]
    public void Pick_CoversAllLines_RollOneIsTheLast()
    {
        string[] lines = { "a", "b", "c" };

        Assert.AreEqual("a", VoterVoiceRules.Pick(lines, 0f));
        Assert.AreEqual("b", VoterVoiceRules.Pick(lines, 0.5f));
        Assert.AreEqual("c", VoterVoiceRules.Pick(lines, 0.99f));
        Assert.AreEqual("c", VoterVoiceRules.Pick(lines, 1f));
        Assert.IsNull(VoterVoiceRules.Pick(new string[0], 0.5f));
        Assert.IsNull(VoterVoiceRules.Pick(null, 0.5f));
    }

    [Test]
    public void IsLookedAt_CloseInFront()
    {
        Assert.IsTrue(VoterVoiceRules.IsLookedAt(Vector3.zero, Vector3.forward, new Vector3(0f, 0f, 2f)));
        Assert.IsTrue(VoterVoiceRules.IsLookedAt(Vector3.zero, Vector3.forward, new Vector3(0.3f, 0f, 2f)), "a little off");
    }

    [Test]
    public void IsLookedAt_NotBehind_NotAside_NotFar()
    {
        Assert.IsFalse(VoterVoiceRules.IsLookedAt(Vector3.zero, Vector3.forward, new Vector3(0f, 0f, -2f)), "behind");
        Assert.IsFalse(VoterVoiceRules.IsLookedAt(Vector3.zero, Vector3.forward, new Vector3(1.5f, 0f, 2f)), "aside");
        Assert.IsFalse(VoterVoiceRules.IsLookedAt(Vector3.zero, Vector3.forward,
            new Vector3(0f, 0f, VoterVoiceRules.LookDistance + 0.1f)), "too far");
        Assert.IsFalse(VoterVoiceRules.IsLookedAt(Vector3.zero, Vector3.zero, Vector3.forward), "no view direction");
    }

    [TestCase(VoterState.Waiting, true)]
    [TestCase(VoterState.WalkingToBooth, true)]
    [TestCase(VoterState.Voting, true)]
    [TestCase(VoterState.Leaving, true)]
    [TestCase(VoterState.Fleeing, false)]
    [TestCase(VoterState.KnockedOut, false)]
    [TestCase(VoterState.Fighting, false)]
    public void CanChat_NotWhileDownFightingOrFleeing(VoterState state, bool expected)
    {
        Assert.AreEqual(expected, VoterVoiceRules.CanChat(state));
    }

    [Test]
    public void MurmurDelay_StaysInItsRange()
    {
        Assert.AreEqual(VoterVoiceRules.MinMurmurSeconds, VoterVoiceRules.MurmurDelay(0f), 1e-5f);
        Assert.AreEqual(VoterVoiceRules.MaxMurmurSeconds, VoterVoiceRules.MurmurDelay(1f), 1e-5f);
        Assert.AreEqual(VoterVoiceRules.MaxMurmurSeconds, VoterVoiceRules.MurmurDelay(7f), 1e-5f);
    }

    [Test]
    public void AllLines_HaveSomethingToSay()
    {
        foreach (string line in VoterVoiceRules.Greetings)
        {
            Assert.IsNotEmpty(GibberishText.ToSyllables(line, GibberishVoice.Default, GibberishMood.Neutral, null), line);
        }

        foreach (string line in VoterVoiceRules.Murmurs)
        {
            Assert.IsNotEmpty(GibberishText.ToSyllables(line, GibberishVoice.Default, GibberishMood.Murmur, null), line);
        }
    }
}
