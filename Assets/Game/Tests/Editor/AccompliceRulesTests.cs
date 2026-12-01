using NUnit.Framework;
using PoliticalShift.Automation;
using PoliticalShift.Counting;
using PoliticalShift.Shop;
using UnityEngine;

/// <summary>
/// The player's complices (#3504, AccompliceRules): that the shop's two ends really are the
/// 2-8 votes a day the ticket promises, that the checks are spread over the day instead of
/// landing on top of each other, and that ignoring them stays an allowed way to play.
/// </summary>
public class AccompliceRulesTests
{
    #region How many, and what they bring

    [Test]
    public void TheShopHiresOneManPerLevel()
    {
        // Unlike the bought counter of the night (#3505), where the level buys the same man more
        // nerve: a complice has nothing to be braver about, he votes and that is all.
        Assert.AreEqual(0, AccompliceRules.Count(0));
        Assert.AreEqual(1, AccompliceRules.Count(1));
        Assert.AreEqual(2, AccompliceRules.Count(2));
    }

    [Test]
    public void NeverMoreThanTwo()
    {
        Assert.AreEqual(AccompliceRules.MaxCount, AccompliceRules.Count(9));
        Assert.AreEqual(2, AccompliceRules.MaxCount);
    }

    [Test]
    public void HeVotesOncePerCostumeAndOnceInHisOwnClothes()
    {
        // The player's own rule (DisguiseState): with n costumes he can vote n + 1 times.
        Assert.AreEqual(2, AccompliceRules.RunsEach(1));
        Assert.AreEqual(4, AccompliceRules.RunsEach(3));
        Assert.AreEqual(1, AccompliceRules.RunsEach(0), "without a costume he gets the one visit");
    }

    [Test]
    public void TheShopsTwoEnds_AreExactlyTheTwoToEightOfTheTicket()
    {
        // The span was never a guess: one complice with the costume he starts with is the low
        // end, two complices with the spare costumes are the high one.
        int low = AccompliceRules.MaxVotes(1, AccompliceRules.Costumes(AccompliceRules.DefaultCostumes, 0));
        int high = AccompliceRules.MaxVotes(AccompliceRules.MaxCount,
            AccompliceRules.Costumes(AccompliceRules.DefaultCostumes, AccompliceRules.DefaultExtraCostumes));
        Assert.AreEqual(2, low, "one complice, one costume");
        Assert.AreEqual(8, high, "two complices, three costumes each");
    }

    [Test]
    public void WithoutAnybodyOnThePayroll_TheDayBringsNothing()
    {
        Assert.AreEqual(0, AccompliceRules.MaxVotes(0, 3));
    }

    [Test]
    public void TheSpareCostumesRaiseEverybody()
    {
        Assert.AreEqual(3, AccompliceRules.Costumes(1, 2));
        Assert.AreEqual(1, AccompliceRules.Costumes(1, 0));
        Assert.AreEqual(1, AccompliceRules.Costumes(1, -4), "a negative upgrade is none");
    }

    #endregion

    #region The checks

    // Half the rolls give one check, half give two - the range is split evenly, so over a
    // campaign a complice averages one and a half checks a day.
    [TestCase(0f, 1)]
    [TestCase(0.49f, 1)]
    [TestCase(0.5f, 2)]
    [TestCase(0.99f, 2)]
    public void OneOrTwoChecksADay(float roll, int expected)
    {
        Assert.AreEqual(expected, AccompliceRules.ControlsPerDay(roll,
            AccompliceRules.DefaultControlsMin, AccompliceRules.DefaultControlsMax));
    }

    [Test]
    public void TheCheckCountStaysInItsRange()
    {
        for (int i = 0; i <= 100; i++)
        {
            int count = AccompliceRules.ControlsPerDay(i / 100f, 1, 2);
            Assert.GreaterOrEqual(count, 1, $"roll {i / 100f}");
            Assert.LessOrEqual(count, 2, $"roll {i / 100f}");
        }
    }

    [Test]
    public void TwoChecks_NeverLandOnTopOfEachOther()
    {
        // Two checks in the same minute would be one event the player cannot answer twice.
        for (int i = 0; i <= 20; i++)
        {
            for (int j = 0; j <= 20; j++)
            {
                float first = AccompliceRules.ControlAt(0, 2, i / 20f);
                float second = AccompliceRules.ControlAt(1, 2, j / 20f);
                Assert.Less(first, second, $"rolls {i / 20f} and {j / 20f}");
            }
        }
    }

    [Test]
    public void EveryCheckStaysInsideTheDay_AndClearOfItsEdges()
    {
        // Nothing may be cut off by the opening or the closing.
        foreach (int count in new[] { 1, 2 })
        {
            for (int index = 0; index < count; index++)
            {
                foreach (float roll in new[] { 0f, 0.5f, 1f })
                {
                    float at = AccompliceRules.ControlAt(index, count, roll);
                    Assert.Greater(at, 0f, $"{index}/{count} roll {roll}");
                    Assert.Less(at, 1f, $"{index}/{count} roll {roll}");
                }
            }
        }
    }

    [Test]
    public void EachCheckFallsInsideItsOwnWindow()
    {
        const int count = 2;
        for (int index = 0; index < count; index++)
        {
            float window = 1f / count;
            foreach (float roll in new[] { 0f, 0.5f, 1f })
            {
                float at = AccompliceRules.ControlAt(index, count, roll);
                Assert.GreaterOrEqual(at, index * window);
                Assert.LessOrEqual(at, (index + 1) * window);
            }
        }
    }

    [Test]
    public void WithoutAnyChecks_ThereIsNoMomentAtAll()
    {
        Assert.AreEqual(0f, AccompliceRules.ControlAt(0, 0, 0.5f), 0.0001f);
    }

    #endregion

    #region The window and the warning

    [Test]
    public void TheWindowIsTheFirstFewSecondsOfTheCheck()
    {
        const float seconds = AccompliceRules.DefaultControlSeconds;
        Assert.IsTrue(AccompliceRules.InWindow(0f, seconds), "it is open the moment the guard looks");
        Assert.IsTrue(AccompliceRules.InWindow(seconds - 0.01f, seconds));
        Assert.IsFalse(AccompliceRules.InWindow(seconds, seconds), "and shut when the seconds are up");
        Assert.IsFalse(AccompliceRules.InWindow(-1f, seconds), "no check, no window");
    }

    [Test]
    public void FiveSecondsIsEnoughToCrossTheHall()
    {
        // The measured hall is about 20 m across and the player walks 4 m/s with the shoes.
        Assert.GreaterOrEqual(AccompliceRules.DefaultControlSeconds, 5f);
    }

    [Test]
    public void BeingCheckedAndUnwarned_CanBeWarned()
    {
        Assert.IsTrue(AccompliceRules.CanWarn(true, false, false));
    }

    [TestCase(false, false, false, "nobody is looking at him")]
    [TestCase(true, true, false, "already warned")]
    [TestCase(true, false, true, "his day is over anyway")]
    public void EverythingElse_WarnsNobody(bool checkRunning, bool warned, bool outForToday, string why)
    {
        Assert.IsFalse(AccompliceRules.CanWarn(checkRunning, warned, outForToday), why);
    }

    [Test]
    public void TheSignIsUpExactlyWhileTheWarningWouldWork()
    {
        // Otherwise there would be a sign that does nothing, or a save with nothing to see.
        foreach (bool running in new[] { true, false })
        {
            foreach (bool warned in new[] { true, false })
            {
                foreach (bool outForToday in new[] { true, false })
                {
                    Assert.AreEqual(AccompliceRules.CanWarn(running, warned, outForToday),
                        AccompliceRules.ShowsSign(running, warned, outForToday),
                        $"{running} {warned} {outForToday}");
                }
            }
        }
    }

    #endregion

    #region Missing it

    [Test]
    public void AWindowThatRanOutUnanswered_CostsHisDay()
    {
        Assert.IsTrue(AccompliceRules.IsMissed(true, false, false));
    }

    [Test]
    public void AWarnedOrAlreadyFinishedMan_IsNotMissed()
    {
        Assert.IsFalse(AccompliceRules.IsMissed(true, true, false));
        Assert.IsFalse(AccompliceRules.IsMissed(true, false, true));
        Assert.IsFalse(AccompliceRules.IsMissed(false, false, false));
    }

    [Test]
    public void WhatAMissCosts_IsTheVotesHeHadLeft()
    {
        Assert.AreEqual(4, AccompliceRules.VotesLeft(4));
        Assert.AreEqual(0, AccompliceRules.VotesLeft(0), "a man on his last visit costs nothing more");
        Assert.AreEqual(0, AccompliceRules.VotesLeft(-2));
    }

    [Test]
    public void IgnoringThemCompletely_StaysAnAllowedWayToPlay()
    {
        // The rule the user set for this (21.11.2026): no total loss, never the election. A
        // caught complice stops working, so he cannot be caught twice - one penalty each.
        int worst = AccompliceRules.WorstSuspicionPerDay(AccompliceRules.MaxCount, AccompliceRules.DefaultMissSuspicion);
        Assert.AreEqual(20, worst, "two complices, ten suspicion each");
        Assert.Less(worst, SuspicionState.Max, "a whole day of ignoring them may never be an arrest");

        CountingSettings settings = CountingSettings.CreateDefault();
        try
        {
            Assert.Less(worst, settings.SuspicionPerCatch, "and it has to stay cheaper than being caught once yourself");
        }
        finally
        {
            Object.DestroyImmediate(settings);
        }
    }

    #endregion

    #region The shop

    [Test]
    public void TheShopItems_AreTheOnesTheTicketPricedUp()
    {
        var one = UnityEditor.AssetDatabase.LoadAssetAtPath<ShopItem>("Assets/Config/Shop/Items/Accomplice.asset");
        var two = UnityEditor.AssetDatabase.LoadAssetAtPath<ShopItem>("Assets/Config/Shop/Items/Accomplice2.asset");
        var costumes = UnityEditor.AssetDatabase.LoadAssetAtPath<ShopItem>("Assets/Config/Shop/Items/SpareCostumes.asset");
        Assert.IsNotNull(one, "Accomplice.asset");
        Assert.IsNotNull(two, "Accomplice2.asset");
        Assert.IsNotNull(costumes, "SpareCostumes.asset");

        Assert.AreEqual(110, one.Price);
        Assert.AreEqual(3, one.AvailableFromElection, "one new piece per election: the complice is election 3");
        Assert.AreEqual(ShopEffect.Accomplices, one.EffectId);
        Assert.AreEqual(1f, one.EffectValue, 0.001f);
        Assert.AreEqual(ShopCategory.Employee, one.Category, "they belong in the Staff tab, which said Coming soon until now");

        Assert.AreEqual(170, two.Price);
        Assert.AreEqual(4, two.AvailableFromElection);
        Assert.AreEqual(2f, two.EffectValue, 0.001f);
        Assert.AreEqual(one, two.RequiredItem, "the second man needs the first");

        Assert.AreEqual(60, costumes.Price);
        Assert.AreEqual(4, costumes.AvailableFromElection);
        Assert.AreEqual(ShopEffect.AccompliceCostumes, costumes.EffectId);
        Assert.AreEqual(AccompliceRules.DefaultExtraCostumes, Mathf.RoundToInt(costumes.EffectValue));
        Assert.AreEqual(one, costumes.RequiredItem, "spare costumes without anybody to wear them buy nothing");

        Assert.IsFalse(one.ComingSoon);
        Assert.IsFalse(two.ComingSoon);
        Assert.IsFalse(costumes.ComingSoon);
    }

    [Test]
    public void TheCatalogListsThemAndNotThePlaceholderAnyMore()
    {
        var catalog = UnityEditor.AssetDatabase.LoadAssetAtPath<ShopCatalog>("Assets/Config/Shop/ShopCatalog.asset");
        Assert.IsNotNull(catalog);
        var names = new System.Collections.Generic.List<string>();
        foreach (ShopItem item in catalog.Items)
        {
            if (item != null)
            {
                names.Add(item.name);
            }
        }

        Assert.Contains("Accomplice", names);
        Assert.Contains("Accomplice2", names);
        Assert.Contains("SpareCostumes", names);
        Assert.IsFalse(names.Contains("HiredHelp"), "the Coming soon placeholder of #3489 has made way for them");
    }

    #endregion
}
