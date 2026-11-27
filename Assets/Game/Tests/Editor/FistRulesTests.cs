using NUnit.Framework;
using PoliticalShift.Tools;
using PoliticalShift.Voters;
using UnityEngine;

/**
 * The fists (#3552): weaker than the hammer - a punch does no damage at all, it shoves and
 * staggers, never a KO and never home; only the short-tempered hit back (since #3484 those
 * are the stayers). Left and right by turns, with a cooldown in between, and slot 1 from day
 * 1 (the hammer moves to slot 2).
 */
public class FistRulesTests
{
    [TestCase(VoterType.Normal, true)]
    [TestCase(VoterType.Normal, false)]
    [TestCase(VoterType.Fearful, true)]
    [TestCase(VoterType.Fearful, false)]
    public void Punch_NeverKnocksOut_NeverSendsHome(VoterType type, bool stayer)
    {
        foreach (VoterState state in new[] { VoterState.Waiting, VoterState.WalkingToBooth, VoterState.Voting, VoterState.Fighting, VoterState.Leaving })
        {
            HitReaction reaction = FistRules.ReactionTo(type, stayer, state, true);
            Assert.AreNotEqual(HitReaction.KnockOut, reaction, $"{type} {state}");
            Assert.AreNotEqual(HitReaction.Flee, reaction, $"{type} {state}");
            Assert.AreNotEqual(HitReaction.Push, reaction, $"{type} {state}", "a fist does no damage, so nobody is pushed back by one");
            Assert.AreNotEqual(HitReaction.Nerfed, reaction, $"{type} {state}");
            Assert.AreNotEqual(HitReaction.Soaked, reaction, $"{type} {state}");
        }
    }

    [Test]
    public void AShortTemperedVoter_HitsBack_UnlessAlreadyFightingOrOnTheWayOut()
    {
        Assert.AreEqual(HitReaction.FightBack, FistRules.ReactionTo(VoterType.Normal, true, VoterState.Waiting, true));
        Assert.AreEqual(HitReaction.FightBack, FistRules.ReactionTo(VoterType.Normal, true, VoterState.WalkingToBooth, true));
        Assert.AreEqual(HitReaction.CarryOn, FistRules.ReactionTo(VoterType.Normal, true, VoterState.Fighting, true));
        Assert.AreEqual(HitReaction.CarryOn, FistRules.ReactionTo(VoterType.Normal, true, VoterState.Leaving, true));
        Assert.AreEqual(HitReaction.CarryOn, FistRules.ReactionTo(VoterType.Normal, true, VoterState.Waiting, false), "setting off");
    }

    [Test]
    public void OthersCarryOn()
    {
        Assert.AreEqual(HitReaction.CarryOn, FistRules.ReactionTo(VoterType.Normal, false, VoterState.Waiting, true),
            "an even-tempered voter takes a punch");
        Assert.AreEqual(HitReaction.CarryOn, FistRules.ReactionTo(VoterType.Fearful, true, VoterState.Waiting, true),
            "a fearful voter never picks a fight, however short its fuse");
    }

    [Test]
    public void KnockedOut_IsIgnored()
    {
        Assert.AreEqual(HitReaction.Ignored, FistRules.ReactionTo(VoterType.Normal, true, VoterState.KnockedOut, true));
    }

    [Test]
    public void LeftAndRight_ByTurns()
    {
        bool left = false;
        bool[] hands = new bool[4];
        for (int i = 0; i < hands.Length; i++)
        {
            left = FistRules.NextIsLeft(left);
            hands[i] = left;
        }

        Assert.AreEqual(new[] { true, false, true, false }, hands);
    }

    [Test]
    public void Punch_GoesOutFastAndComesBack()
    {
        Assert.AreEqual(0f, FistRules.Extension(0f), 1e-5f);
        Assert.AreEqual(1f, FistRules.Extension(0.35f), 1e-5f);
        Assert.AreEqual(0f, FistRules.Extension(1f), 1e-5f);
        Assert.That(FistRules.Extension(0.2f), Is.GreaterThan(FistRules.Extension(0.7f)));
    }

    [Test]
    public void Cooldown_NoEndlessHammering()
    {
        var settings = new FistSettings();
        Assert.That(settings.Cooldown, Is.GreaterThan(0f));

        Assert.IsFalse(BonkRules.CanSwing(true, true, false, false, false, false, settings.Cooldown * 0.5f, settings.Cooldown));
        Assert.IsTrue(BonkRules.CanSwing(true, true, false, false, false, false, settings.Cooldown, settings.Cooldown));
    }

    [Test]
    public void Settings_WeakerThanTheHammer()
    {
        var settings = new FistSettings();

        Assert.That(settings.Range, Is.LessThan(2f), "the hammer reaches 2 m");
        Assert.That(settings.StaggerSeconds, Is.LessThanOrEqualTo(VoterNpc.StaggerSeconds));
        Assert.That(settings.ShoveDistance, Is.GreaterThan(0f));
    }

    [Test]
    public void Slots_FistsHammerPistolBlaster()
    {
        Assert.AreEqual(0, PlayerTools.FistsSlot);
        Assert.AreEqual(1, PlayerTools.BatSlot);
        Assert.AreEqual(2, PlayerTools.WaterGunSlot);
        Assert.AreEqual(3, PlayerTools.DartBlasterSlot);
        Assert.That(PlayerTools.SlotCount, Is.EqualTo(4));
    }
}
