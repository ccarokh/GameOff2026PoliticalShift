using NUnit.Framework;
using PoliticalShift.Characters;
using PoliticalShift.Counting;
using PoliticalShift.Guard;
using UnityEngine;

/**
 * Telling the player that a guard sees them (#3530): the "!" over his head, the red view
 * and the HUD line come with the player in a watching guard's view with the bat drawn,
 * and go with either.
 */
public class GuardSeenRulesTests
{
    [TestCase(true, true, true, true)]
    [TestCase(true, true, false, false)]
    [TestCase(true, false, true, false)]
    [TestCase(true, false, false, false)]
    [TestCase(false, true, true, false)]
    [TestCase(false, true, false, false)]
    [TestCase(false, false, true, false)]
    [TestCase(false, false, false, false)]
    public void IsSeen_OnlyWhileWatching_InView_AndWithTheBatDrawn(bool watching, bool inView, bool batDrawn, bool expected)
    {
        Assert.AreEqual(expected, GuardSeenRules.IsSeen(watching, inView, batDrawn));
    }

    [Test]
    public void IsSeen_EmptyHandedInHisView_IsNotSeen()
    {
        // The user (#3530): he should only be angry while the player has drawn a weapon.
        Assert.IsFalse(GuardSeenRules.IsSeen(watching: true, playerInView: true, batDrawn: false));
    }

    [TestCase(0, true, false)]
    [TestCase(1, true, true)]
    [TestCase(2, true, true)]
    [TestCase(1, false, false)]
    public void ShowsLine_WhileAnyGuardSees_AndTheHudMayShow(int guards, bool hudMayShow, bool expected)
    {
        Assert.AreEqual(expected, GuardSeenRules.ShowsLine(guards, hudMayShow));
    }

    [Test]
    public void EffectsFor_Seen_IsTheExclamationMark_OnlyThen()
    {
        Assert.AreEqual(FaceEffects.Exclaim, GuardSeenRules.EffectsFor(true));
        Assert.AreEqual(FaceEffects.None, GuardSeenRules.EffectsFor(false));
    }

    #region What being seen costs (#3539)

    [Test]
    public void BeingSeenWithAWeapon_CostsSuspicion()
    {
        const float cooldown = CountingSettings.DefaultSeenCooldownSeconds;

        // Walking into his view with the hammer out: that costs, at once.
        Assert.IsTrue(GuardSeenRules.ChargesSuspicion(true, float.PositiveInfinity, cooldown));

        // And then not again until the cooldown is over - standing there keeps costing, slowly.
        Assert.IsFalse(GuardSeenRules.ChargesSuspicion(true, 0f, cooldown));
        Assert.IsFalse(GuardSeenRules.ChargesSuspicion(true, cooldown - 0.01f, cooldown));
        Assert.IsTrue(GuardSeenRules.ChargesSuspicion(true, cooldown, cooldown));
    }

    [Test]
    public void NotBeingSeen_CostsNothing()
    {
        Assert.IsFalse(GuardSeenRules.ChargesSuspicion(false, float.PositiveInfinity, 10f),
            "empty-handed, or out of his view, the player is nobody to him");
        Assert.IsFalse(GuardSeenRules.ChargesSuspicion(false, 0f, 10f));
    }

    [Test]
    public void ACooldownOfNothing_ChargesEveryTimeHeLooks()
    {
        Assert.IsTrue(GuardSeenRules.ChargesSuspicion(true, 0f, 0f));
        Assert.IsTrue(GuardSeenRules.ChargesSuspicion(true, 0f, -5f), "a cooldown out of range is clamped");
    }

    [Test]
    public void TheStartingValues_MakeALadder()
    {
        CountingSettings settings = CountingSettings.CreateDefault();
        try
        {
            // Being seen is the cheap rung, being caught swinging the expensive one, and the
            // arrest at full suspicion is the end of the ladder (#3539). Measured 19.11.2026,
            // a skilled player ended his days at a suspicion of 0 to 20 out of 100 - that is
            // the room these numbers have to fill.
            Assert.AreEqual(10, settings.SeenSuspicion);
            Assert.AreEqual(35, settings.SuspicionPerCatch);
            Assert.Less(settings.SeenSuspicion, settings.SuspicionPerCatch,
                "being seen has to be cheaper than being caught");

            // Two catches are survivable, the third is the arrest - that is the whole ladder.
            Assert.Less(settings.SuspicionPerCatch * 2, SuspicionState.Max, "two have to be survivable");
            Assert.GreaterOrEqual(settings.SuspicionPerCatch * 3, SuspicionState.Max, "the third ends it");

            Assert.AreEqual(CountingSettings.DefaultSeenCooldownSeconds, settings.SeenCooldownSeconds, 0.0001f);
            Assert.Greater(settings.SeenCooldownSeconds, 0f, "without a cooldown one walk past would be an arrest");
        }
        finally
        {
            Object.DestroyImmediate(settings);
        }
    }

    #endregion

    [Test]
    public void FaceFor_NotSeen_IsTheNeutralFace()
    {
        Assert.AreEqual(FaceParams.Neutral.BrowY, GuardSeenRules.FaceFor(false).BrowY);
        Assert.AreEqual(FaceParams.Neutral.MouthCurve, GuardSeenRules.FaceFor(false).MouthCurve);
    }

    [Test]
    public void FaceFor_Seen_FrownsWithLoweredBrows()
    {
        FaceParams seen = GuardSeenRules.FaceFor(true);
        Assert.Greater(seen.BrowAngle, FaceParams.Neutral.BrowAngle);
        Assert.Less(seen.MouthCurve, FaceParams.Neutral.MouthCurve);
    }
}
