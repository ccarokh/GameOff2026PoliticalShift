using NUnit.Framework;
using PoliticalShift.Tools;
using PoliticalShift.Voters;
using UnityEngine;

/**
 * The fists (#3552): left and right by turns, with a cooldown in between, and slot 1 from day
 * 1 (the hammer moves to slot 2). What a punch does to a voter is damage on the scale of
 * every weapon since #3678 (VoterDamageTests).
 */
public class FistRulesTests
{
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
