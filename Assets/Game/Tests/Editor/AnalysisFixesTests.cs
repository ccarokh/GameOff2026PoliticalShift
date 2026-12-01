using NUnit.Framework;
using PoliticalShift.Duels;
using PoliticalShift.EndScreen;
using PoliticalShift.Hud;
using PoliticalShift.ShiftScreens;
using UnityEngine;

/**
 * The rules behind the fixes of the analysis of 2026-11-28: the votes are spoiled when they are
 * cast so the lead on screen is exact (#3620), the number "needed to win" (#3620), one card at a
 * time (#3621), the day's money adds up (#3622), the first duel (#3624) and lines that shrink to
 * fit (#3626).
 */
public class SpoiledBallotsTests
{
    private static System.Func<double> Rolls(params double[] values)
    {
        int next = 0;
        return () => values[next++ % values.Length];
    }

    [Test]
    public void Cast_RollsEveryBallot_ValidOnesGoToTheParty()
    {
        var votes = new VoteCounter();

        int spoiled = votes.Cast(Party.Red, 4, 0.25f, Rolls(0.9, 0.1, 0.5, 0.2));

        Assert.AreEqual(2, spoiled, "0.1 and 0.2 are under the share");
        Assert.AreEqual(2, votes.Get(Party.Red));
        Assert.AreEqual(2, votes.Spoiled);
        Assert.AreEqual(0, votes.Invalid, "the player's invalid ballots stay apart");
        Assert.AreEqual(2, votes.AllInvalid);
    }

    [Test]
    public void Cast_WithoutAShare_SpoilsNothing()
    {
        var votes = new VoteCounter();

        votes.Cast(Party.Blue, 5, 0f, Rolls(0.0));

        Assert.AreEqual(5, votes.Get(Party.Blue));
        Assert.AreEqual(0, votes.Spoiled);
    }

    [Test]
    public void Reset_ForgetsTheSpoiledBallots()
    {
        var votes = new VoteCounter();
        votes.Cast(Party.Blue, 3, 1f, Rolls(0.0));

        votes.Reset();

        Assert.AreEqual(0, votes.Spoiled);
    }

    [Test]
    public void SpoiledOf_NoBallots_None()
    {
        Assert.AreEqual(0, VoteCounter.SpoiledOf(0, 0.5f, Rolls(0.0)));
        Assert.AreEqual(0, VoteCounter.SpoiledOf(-3, 0.5f, Rolls(0.0)));
    }
}

public class NeededVotesTests
{
    [TestCase(-5, true, 6)]
    [TestCase(0, true, 1)]
    [TestCase(1, false, 1)]
    [TestCase(12, false, 12)]
    public void TheFirstRowSaysWhatIsMissing_OrTheLead(int lead, bool need, int value)
    {
        Assert.AreEqual(need, HudRules.ShowsNeed(lead));
        Assert.AreEqual(value, HudRules.ScoreValue(lead));
    }
}

public class CardSlotTests
{
    private GameObject m_A;
    private GameObject m_B;
    private GameObject m_Cover;

    [SetUp]
    public void SetUp()
    {
        m_A = new GameObject("A");
        m_B = new GameObject("B");
        m_Cover = new GameObject("Cover");
    }

    [TearDown]
    public void TearDown()
    {
        foreach (GameObject go in new[] { m_A, m_B, m_Cover })
        {
            if (go != null)
            {
                Object.DestroyImmediate(go);
            }
        }
    }

    [Test]
    public void OnlyOneCardAtATime()
    {
        var slot = new CardSlotState();

        Assert.IsTrue(slot.TryTake(m_A, "night", 1, false));
        Assert.IsFalse(slot.TryTake(m_B, "smuggler", 1, false));
        Assert.IsFalse(slot.TryTake(m_A, "table", 2, false), "another card of the same HUD waits as well");
        Assert.IsTrue(slot.TryTake(m_A, "night", 2, false), "the holder keeps it");
    }

    [Test]
    public void TheNextCardWaitsAFrame_SoOnePressClosesOneCard()
    {
        var slot = new CardSlotState();
        slot.TryTake(m_A, "night", 1, false);

        slot.Release(m_A, "night", 5);

        Assert.IsFalse(slot.TryTake(m_B, "smuggler", 5, false), "not in the frame the last one closed");
        Assert.IsTrue(slot.TryTake(m_B, "smuggler", 6, false));
        Assert.IsFalse(slot.CanConfirm(m_B, "smuggler", 6, false), "not the frame it opened");
        Assert.IsTrue(slot.CanConfirm(m_B, "smuggler", 7, false));
    }

    [Test]
    public void NothingOpensOrIsConfirmedUnderACover()
    {
        var slot = new CardSlotState();
        slot.TryTake(m_A, "night", 1, false);
        slot.Cover(m_Cover, 2);

        Assert.IsFalse(slot.CanConfirm(m_A, "night", 3, false), "the shift screen's press is its own");
        slot.Uncover(m_Cover, 4);
        Assert.IsFalse(slot.CanConfirm(m_A, "night", 4, false), "nor the press that closed it");
        Assert.IsTrue(slot.CanConfirm(m_A, "night", 5, false));
        Assert.IsFalse(slot.CanConfirm(m_A, "night", 6, true), "the pause covers the cards too");
    }

    [Test]
    public void ADestroyedHolderLetsGo()
    {
        var slot = new CardSlotState();
        slot.TryTake(m_A, "night", 1, false);

        Object.DestroyImmediate(m_A);

        Assert.IsTrue(slot.IsFree);
        Assert.IsTrue(slot.TryTake(m_B, "smuggler", 2, false));
    }
}

public class DayMoneyTests
{
    [Test]
    public void WageRewardsAndTheMachine_AreInTheAccount()
    {
        var stats = new ElectionStats();
        stats.Reset(10);

        stats.RecordWage(15);
        stats.RecordSmugglerReport(10);
        stats.RecordBounty(25);
        stats.RecordMachinePurchase(2);

        Assert.AreEqual(15, stats.Wages);
        Assert.AreEqual(35, stats.Bounties);
        Assert.AreEqual(2, stats.MachineSpent);
        Assert.AreEqual(10 + 15 + 35 - 2, stats.EndMoney);
    }

    [Test]
    public void SmugglersAreCounted_NotWorkedOutFromTheMoney()
    {
        var stats = new ElectionStats();
        stats.Reset(0);

        stats.RecordWage(15);
        stats.RecordBounty(25);

        Assert.AreEqual(0, stats.SmugglersReported, "a punched-out shift is no smuggler turned in");
        stats.RecordSmugglerReport(10);
        Assert.AreEqual(1, stats.SmugglersReported);
    }
}

public class FirstDuelTests
{
    private static System.Func<float> Rolls(params float[] values)
    {
        int next = 0;
        return () => values[next++ % values.Length];
    }

    [TestCase(0)]
    [TestCase(3)]
    [TestCase(6)]
    public void ANewCampaign_OpensWithTheGivenDuel(int first)
    {
        var rotation = new DuelRotation();

        rotation.Begin(7, Rolls(0.3f, 0.9f, 0.1f, 0.6f, 0.8f, 0.2f), first);

        Assert.AreEqual(first, rotation.Duel);
        Assert.AreEqual(7, rotation.Order.Count);
        CollectionAssert.AllItemsAreUnique(rotation.Order, "every duel still comes once");
    }

    [Test]
    public void WithoutAFirstDuel_TheOrderIsDrawnAsBefore()
    {
        var a = new DuelRotation();
        var b = new DuelRotation();

        a.Begin(5, Rolls(0.4f, 0.7f, 0.2f));
        b.Begin(5, Rolls(0.4f, 0.7f, 0.2f), -1);

        CollectionAssert.AreEqual(a.Order, b.Order);
    }
}

public class FitToWidthTests
{
    [Test]
    public void ALineThatFits_KeepsItsSize()
    {
        Assert.AreEqual(1f, ShiftScreen.FitFactor(500f, 800f));
    }

    [Test]
    public void ATooLongLine_Shrinks_ButNotBelowTheFloor()
    {
        Assert.AreEqual(0.8f, ShiftScreen.FitFactor(1000f, 800f), 1e-4f);
        Assert.AreEqual(0.55f, ShiftScreen.FitFactor(4000f, 800f), 1e-4f);
    }
}

/// <summary>The shift screen's room covers every shape of screen (#3695).</summary>
public class ShiftStageCoverTests
{
    private static readonly Vector2 Design = new(1920f, 1080f);

    [Test]
    public void At16To9_TheRoomKeepsItsSize()
    {
        Assert.AreEqual(1f, ShiftScreen.CoverScale(new Vector2(1920f, 1080f), Design), 1e-4f);
    }

    [Test]
    public void AWideScreen_ScalesByItsWidth_SoNoStripStaysDark()
    {
        // 1280 x 633 in the browser: the Expand canvas is 2184 x 1080.
        float scale = ShiftScreen.CoverScale(new Vector2(2184f, 1080f), Design);
        Assert.AreEqual(2184f / 1920f, scale, 1e-4f);
        Assert.GreaterOrEqual(Design.x * scale, 2184f - 1e-3f);
        Assert.GreaterOrEqual(Design.y * scale, 1080f - 1e-3f);
    }

    [Test]
    public void ANarrowScreen_ScalesByItsHeight()
    {
        Assert.AreEqual(1440f / 1080f, ShiftScreen.CoverScale(new Vector2(1920f, 1440f), Design), 1e-4f);
    }

    [Test]
    public void AnUnknownSize_LeavesTheRoomAlone()
    {
        Assert.AreEqual(1f, ShiftScreen.CoverScale(Vector2.zero, Design));
    }
}
