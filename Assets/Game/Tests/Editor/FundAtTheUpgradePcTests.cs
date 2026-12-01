using Hud;
using NUnit.Framework;
using PoliticalShift.Hud;
using UnityEngine;

/**
 * The campaign fund at the top right counts a purchase at the upgrade PC right away (#3640): it
 * counts wherever the score bug shows it, also with the camera focused on the monitor, and has
 * nothing left to count once the player steps back.
 */
public class FundAtTheUpgradePcTests
{
    private const float Frame = 1f / 60f;

    [TestCase(true, true, true)]
    [TestCase(true, false, true)]
    [TestCase(false, true, false)]
    [TestCase(false, false, false)]
    public void TheFund_CountsWhereverTheScoreBugShows(bool scoreShown, bool cameraFocused, bool ticks)
    {
        Assert.AreEqual(ticks, HudRules.FundTicks(scoreShown, cameraFocused));
    }

    /// <summary>One frame of the HUD as ElectionHud drives the fund.</summary>
    private static void Step(CountingBalance fund, bool scoreShown, bool cameraFocused)
    {
        if (HudRules.FundTicks(scoreShown, cameraFocused))
        {
            fund.Tick(Frame);
        }
    }

    private static CountingBalance Fund(HudSettings settings, int balance)
    {
        var fund = new CountingBalance
        {
            HoldBefore = settings.IncomeHoldSeconds,
            CountDuration = settings.CountSeconds,
            HoldAfter = settings.ExpenseHoldSeconds,
        };
        fund.SetImmediate(balance);
        return fund;
    }

    [Test]
    public void APurchaseAtThePc_CountsDownAtOnce_AndEndsAtTheShopsBalance()
    {
        var settings = ScriptableObject.CreateInstance<HudSettings>();
        try
        {
            CountingBalance fund = Fund(settings, 1000);
            fund.Add(-300);

            Step(fund, true, true);
            Step(fund, true, true);
            Assert.Less(fund.Shown, 1000f, "it starts counting in the first frames at the monitor");
            Assert.IsTrue(fund.DeltaVisible, "the red amount shows while counting");

            float visit = settings.CountSeconds + settings.ExpenseHoldSeconds + 0.5f;
            for (float t = 0f; t < visit; t += Frame)
            {
                Step(fund, true, true);
            }

            Assert.AreEqual(700, fund.ShownRounded, "the same as the shop's balance, still at the monitor");
            Assert.IsFalse(fund.IsBusy);

            // Stepping back: nothing left to count.
            for (int i = 0; i < 120; i++)
            {
                Step(fund, true, false);
                Assert.AreEqual(700f, fund.Shown, $"frame {i} after leaving");
            }
        }
        finally
        {
            Object.DestroyImmediate(settings);
        }
    }

    [Test]
    public void SeveralPurchases_CountOneAfterTheOther_AtTheMonitor()
    {
        var settings = ScriptableObject.CreateInstance<HudSettings>();
        try
        {
            CountingBalance fund = Fund(settings, 1000);
            fund.Add(-200);
            fund.Add(-150);

            float visit = 2f * (settings.CountSeconds + settings.ExpenseHoldSeconds) + 0.5f;
            for (float t = 0f; t < visit; t += Frame)
            {
                Step(fund, true, true);
            }

            Assert.AreEqual(650, fund.ShownRounded);
            Assert.IsFalse(fund.IsBusy);
        }
        finally
        {
            Object.DestroyImmediate(settings);
        }
    }

    [Test]
    public void BehindTheEndScreenOrThePause_TheFundWaits()
    {
        var settings = ScriptableObject.CreateInstance<HudSettings>();
        try
        {
            CountingBalance fund = Fund(settings, 1000);
            fund.Add(-300);
            for (int i = 0; i < 300; i++)
            {
                Step(fund, false, false);
            }

            Assert.AreEqual(1000f, fund.Shown);
            Assert.IsTrue(fund.IsBusy, "the change waits until the score bug is back");
        }
        finally
        {
            Object.DestroyImmediate(settings);
        }
    }
}
