using System.Collections.Generic;
using NUnit.Framework;
using PoliticalShift.BallotMiniGame;
using PoliticalShift.Shop;
using UnityEditor;
using UnityEngine;

/**
 * What the upgrade computer changes at the counting table (#3543) - the three pieces that can be
 * measured without a table:
 *
 * - the sorter (CountingMiniGameController.AutoSorts): which ballot it files by itself at which
 *   level. The one rule it must never break is the correction of #3543: it used to file invalid
 *   ballots as well as long as the invalid pile had room, and those are the two best ballots of the
 *   night - an invalid one can be rubbed out, a blank one is a single cross away from a vote for the
 *   player. It takes away only what is already decided;
 * - the eraser's level (UpgradeEffects.EraserRadiusFactor / EraserSpeedFactor) and that both factors
 *   actually arrive at the radius and the smear threshold the mini game rubs with. Target times for
 *   one cleanly erased cross: ~2.4 s at level 0, ~1.6 s with the big one, ~1.0 s with the premium;
 * - the ready-made ballots from the pocket (#3631/#3632): when [W] may swap one in
 *   (CountingMiniGameController.CanSwap) - what the player carries is the only limit - and when
 *   the leave key signs instead of getting up (SpaceSigns).
 *
 * Shop items are made on the fly - nothing on the disk.
 */
public class CountingUpgradeTests
{
    /// <summary>The player's option (his pile) and the opponent's, as the mini game counts them.</summary>
    private const int Own = 0;
    private const int Opponent = 1;

    /// <summary>What an invalid ballot - and a blank one, which is just as invalid - arrives as.</summary>
    private const int Spoiled = CountingBatch.Invalid;

    private readonly List<ShopItem> m_Items = new();
    private ShopState m_Shop;
    private Wallet m_Wallet;

    [SetUp]
    public void SetUp()
    {
        m_Shop = new ShopState();
        m_Wallet = new Wallet();
        m_Wallet.Add(1000);
    }

    [TearDown]
    public void TearDown()
    {
        foreach (ShopItem item in m_Items)
        {
            Object.DestroyImmediate(item);
        }

        m_Items.Clear();
    }

    #region The sorter

    [Test]
    public void WithoutTheSorter_NothingFilesItself()
    {
        Assert.AreEqual(0, UpgradeEffects.SortLevel(m_Shop));
        Assert.IsFalse(CountingMiniGameController.AutoSorts(0, Own, Own));
        Assert.IsFalse(CountingMiniGameController.AutoSorts(0, Opponent, Own));
        Assert.IsFalse(CountingMiniGameController.AutoSorts(0, Spoiled, Own));
    }

    [Test]
    public void SorterLevel1_FilesOnlyWhatIsAlreadyAVoteForYou()
    {
        Buy(ShopEffect.AutoSort, 1f);

        Assert.AreEqual(1, UpgradeEffects.SortLevel(m_Shop));
        Assert.IsTrue(CountingMiniGameController.AutoSorts(1, Own, Own), "nothing to gain on your own votes");
        Assert.IsFalse(CountingMiniGameController.AutoSorts(1, Opponent, Own), "the opponent's are the ones worth faking");
    }

    [Test]
    public void SorterLevel2_AlsoFilesTheOpponentsBallots()
    {
        Buy(ShopEffect.AutoSort, 2f);

        Assert.AreEqual(2, UpgradeEffects.SortLevel(m_Shop));
        Assert.IsTrue(CountingMiniGameController.AutoSorts(2, Own, Own));
        Assert.IsTrue(CountingMiniGameController.AutoSorts(2, Opponent, Own));
    }

    [Test]
    public void TheSorterGivesTheOpponentsBallotsTimeToBeTakenOff()
    {
        // #3572: level 2 is allowed to file the opponent's ballots, and those are exactly the
        // ones worth faking. With the 0.55 s of autoSortDelay alone it took them off the table
        // before the player could reach them - measured 19.11.2026, the night's yield fell by
        // 97 % the day the item was bought. The grace period for a ballot that is not the
        // player's own vote has to be long enough to decide and reach for it.
        var go = new GameObject("CountingMiniGame");
        try
        {
            CountingMiniGameController game = go.AddComponent<CountingMiniGameController>();

            Assert.Greater(game.autoSortOpponentDelay, game.autoSortDelay,
                "a ballot worth faking has to lie there longer than one that is already decided");
            Assert.GreaterOrEqual(game.autoSortDelay + game.autoSortOpponentDelay, 2f,
                "two seconds is about what it takes to see the ballot and start working on it");
        }
        finally
        {
            Object.DestroyImmediate(go);
        }
    }

    [Test]
    public void TheSorterNeverFilesAnInvalidOrBlankBallot()
    {
        // The core correction of #3543: both are still loot, at every level.
        for (int level = 0; level <= 3; level++)
        {
            Assert.IsFalse(CountingMiniGameController.AutoSorts(level, Spoiled, Own), "level " + level);
        }
    }

    [Test]
    public void WithoutAnOwnOption_TheSorterCannotTellAndFilesNothing()
    {
        Assert.IsFalse(CountingMiniGameController.AutoSorts(2, Own, -1));
        Assert.IsFalse(CountingMiniGameController.AutoSorts(2, Opponent, -1));
    }

    [Test]
    public void TheSorterIsItsOwnUpgrade_NotTheOrigamiHandbook()
    {
        // It used to ride on AutoFold, which now only folds, in the booth.
        Buy(ShopEffect.AutoFold, 0f);

        Assert.AreEqual(0, UpgradeEffects.SortLevel(m_Shop));
    }

    #endregion

    #region The eraser

    [Test]
    public void TheStartingEraser_IsTheClumsyOne()
    {
        Assert.AreEqual(0, UpgradeEffects.EraserLevel(m_Shop));
        Assert.AreEqual(1f, UpgradeEffects.EraserRadiusFactor(m_Shop), 1e-5f);
        Assert.AreEqual(1f, UpgradeEffects.EraserSpeedFactor(m_Shop), 1e-5f);
    }

    [Test]
    public void TheBigEraser_RubsWiderButNotFaster()
    {
        Buy(ShopEffect.Eraser, 1f);

        Assert.AreEqual(1, UpgradeEffects.EraserLevel(m_Shop));
        Assert.AreEqual(UpgradeEffects.BigEraserRadius, UpgradeEffects.EraserRadiusFactor(m_Shop), 1e-5f);
        Assert.AreEqual(1f, UpgradeEffects.EraserSpeedFactor(m_Shop), 1e-5f, "a careless stroke still smears");
    }

    [Test]
    public void ThePremiumEraser_RubsWiderAndTakesMoreSpeed()
    {
        Buy(ShopEffect.Eraser, 2f);

        Assert.AreEqual(2, UpgradeEffects.EraserLevel(m_Shop));
        Assert.AreEqual(UpgradeEffects.BigEraserRadius, UpgradeEffects.EraserRadiusFactor(m_Shop), 1e-5f);
        Assert.AreEqual(UpgradeEffects.PremiumEraserSpeed, UpgradeEffects.EraserSpeedFactor(m_Shop), 1e-5f);
    }

    [Test]
    public void BuyingBothErasers_LeavesYouWithThePremiumOne()
    {
        Buy(ShopEffect.Eraser, 1f);
        Buy(ShopEffect.Eraser, 2f);

        Assert.AreEqual(2, UpgradeEffects.EraserLevel(m_Shop));
    }

    [Test]
    public void TheFactorsArriveAtTheRadiusAndTheSmearThreshold()
    {
        Buy(ShopEffect.Eraser, 2f);
        var go = new GameObject("Counting Table Test");
        try
        {
            CountingMiniGameController game = go.AddComponent<CountingMiniGameController>();
            float radius = game.eraserRadiusPx;
            float safe = game.safeEraseSpeed;

            game.eraserRadiusFactor = UpgradeEffects.EraserRadiusFactor(m_Shop);
            game.eraserSpeedFactor = UpgradeEffects.EraserSpeedFactor(m_Shop);

            Assert.AreEqual(radius * UpgradeEffects.BigEraserRadius, game.EraserRadius, 1e-4f, "more area per stroke");
            Assert.AreEqual(safe * UpgradeEffects.PremiumEraserSpeed, game.SafeEraseSpeed, 1e-3f, "and it may be moved faster");
            Assert.Greater(game.SmearEraseSpeed, game.SafeEraseSpeed);
        }
        finally
        {
            Object.DestroyImmediate(go);
        }
    }

    #endregion

    #region The ballots from the pocket

    [Test]
    public void WithAnEmptyPocket_ThereIsNothingToSwap()
    {
        Assert.AreEqual(0, UpgradeEffects.PrinterLevel(m_Shop));
        Assert.IsFalse(CountingMiniGameController.CanSwap(0, Opponent, Own));
    }

    [Test]
    public void TheSwapKeyIsW_RightAboveS()
    {
        Assert.AreEqual(UnityEngine.InputSystem.Key.W, CountingMiniGameController.SwapKey);
        Assert.AreEqual(UnityEngine.InputSystem.Key.Space, CountingMiniGameController.LeaveKey);
    }

    [Test]
    public void Space_SignsAFinishedBox()
    {
        Assert.IsTrue(CountingMiniGameController.SpaceSigns(false, true), "everything filed: sign, then the table gets you up");
    }

    [Test]
    public void Space_GetsYouUpWhileTheBoxIsNotDone()
    {
        Assert.IsFalse(CountingMiniGameController.SpaceSigns(true, true), "a ballot still lies on the table");
        Assert.IsFalse(CountingMiniGameController.SpaceSigns(false, false), "ballots are still in the box");
    }

    [Test]
    public void ASheetGoesOnAnythingThatIsNotYourVoteYet()
    {
        Assert.IsTrue(CountingMiniGameController.CanSwap(1, Opponent, Own), "worth +2, like a cleanly erased one");
        Assert.IsTrue(CountingMiniGameController.CanSwap(1, Spoiled, Own), "an invalid or blank one too");
    }

    [Test]
    public void NoSwapOnABallotThatIsYoursAlready()
    {
        Assert.IsFalse(CountingMiniGameController.CanSwap(4, Own, Own), "that sheet would buy nothing");
    }

    [Test]
    public void WithoutAnOwnOption_NothingIsPrinted()
    {
        Assert.IsFalse(CountingMiniGameController.CanSwap(4, Opponent, -1));
    }

    [Test]
    public void TheBallotsAreSpentUntilThePocketIsEmpty()
    {
        int left = 4;
        for (int i = 0; i < 4; i++)
        {
            Assert.IsTrue(CountingMiniGameController.CanSwap(left, Opponent, Own), "ballot " + (i + 1));
            left--;
        }

        Assert.AreEqual(0, left);
        Assert.IsFalse(CountingMiniGameController.CanSwap(left, Opponent, Own), "empty: more only at the printer");
    }

    #endregion

    private void Buy(string effect, float value)
    {
        ShopItem item = ScriptableObject.CreateInstance<ShopItem>();
        var serialized = new SerializedObject(item);
        serialized.FindProperty("m_Price").intValue = 1;
        serialized.FindProperty("m_EffectDefinition").objectReferenceValue = TestShopEffects.Of(effect);
        serialized.FindProperty("m_EffectValue").floatValue = value;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        m_Items.Add(item);
        Assert.AreEqual(PurchaseResult.Bought, m_Shop.TryBuy(item, m_Wallet));
    }
}
