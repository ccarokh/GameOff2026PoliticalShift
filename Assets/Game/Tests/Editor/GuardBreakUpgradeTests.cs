using System.Collections.Generic;
using NUnit.Framework;
using PoliticalShift.Guard;
using PoliticalShift.Shop;
using UnityEditor;
using UnityEngine;

/**
 * The shop's break upgrade (ShopEffect.GuardBreaks) and the rule it feeds: how long one
 * spell of the supervisor's day patrol lasts (GuardDaySettings, region Phase Durations).
 * His breaks stay exactly as short as they are rolled - only his spells at the check-in
 * post are divided by the factor, so the breaks come more often and stay a surprise.
 * Items and settings are made on the fly - nothing on the disk.
 */
public class GuardBreakUpgradeTests
{
    /// <summary>A voting day: 12 game hours at 30 real seconds an hour.</summary>
    private const float Day = 360f;

    /// <summary>Roughly the seconds of one cycle he spends walking, there and back.</summary>
    private const float Walking = 8f;

    private readonly List<Object> m_Made = new();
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
        foreach (Object made in m_Made)
        {
            Object.DestroyImmediate(made);
        }

        m_Made.Clear();
    }

    #region The upgrade

    [Test]
    public void NothingBought_NoExtraBreaks()
    {
        Assert.AreEqual(1f, UpgradeEffects.GuardBreakFactor(m_Shop));
        Assert.AreEqual(1f, UpgradeEffects.GuardBreakFactor(null));
    }

    [Test]
    public void CoffeeMachine_TwiceAsManyBreaks()
    {
        Buy(2f);

        Assert.AreEqual(2f, UpgradeEffects.GuardBreakFactor(m_Shop), 1e-5f);
    }

    [Test]
    public void BreakFactor_HighestWins()
    {
        Buy(2f);
        Buy(1.5f);

        Assert.AreEqual(2f, UpgradeEffects.GuardBreakFactor(m_Shop), 1e-5f);
    }

    [Test]
    public void BreakFactor_NeverBelowOne()
    {
        Buy(0.5f);

        Assert.AreEqual(1f, UpgradeEffects.GuardBreakFactor(m_Shop));
    }

    [Test]
    public void Reset_TakesTheBreaksAway()
    {
        Buy(2f);
        m_Shop.Reset();

        Assert.AreEqual(1f, UpgradeEffects.GuardBreakFactor(m_Shop));
    }

    [Test]
    public void DescriptionValues_AreHowManyPercentMoreBreaks()
    {
        Assert.AreEqual(new object[] { 100 }, UpgradeEffects.DescriptionValues(Item(2f), 3, 15f));
        Assert.AreEqual(new object[] { 50 }, UpgradeEffects.DescriptionValues(Item(1.5f), 3, 15f));
        Assert.AreEqual(new object[] { 0 }, UpgradeEffects.DescriptionValues(Item(0.5f), 3, 15f));
        Assert.AreEqual("The supervisor takes 100 % more breaks.",
            string.Format("The supervisor takes {0} % more breaks.", UpgradeEffects.DescriptionValues(Item(2f), 3, 15f)));
    }

    #endregion

    #region How long a spell lasts

    [TestCase(0f, 20f)]
    [TestCase(0.5f, 25f)]
    [TestCase(1f, 30f)]
    [TestCase(-1f, 20f)]
    [TestCase(2f, 30f)]
    public void Roll_PicksOutOfTheRange(float roll, float expected)
    {
        Assert.AreEqual(expected, GuardDaySettings.Roll(new Vector2(20f, 30f), roll), 1e-4f);
    }

    [Test]
    public void Roll_TakesTheRangeEitherWayRound()
    {
        Assert.AreEqual(20f, GuardDaySettings.Roll(new Vector2(30f, 20f), 0f), 1e-4f);
        Assert.AreEqual(30f, GuardDaySettings.Roll(new Vector2(30f, 20f), 1f), 1e-4f);
    }

    [Test]
    public void FactorOne_IsExactlyTheRanges()
    {
        var breaks = new Vector2(20f, 30f);
        var post = new Vector2(36f, 48f);

        Assert.AreEqual(20f, GuardDaySettings.BreakSpell(breaks, 0f), 1e-4f);
        Assert.AreEqual(30f, GuardDaySettings.BreakSpell(breaks, 1f), 1e-4f);
        Assert.AreEqual(36f, GuardDaySettings.PostSpell(post, 1f, 0f), 1e-4f);
        Assert.AreEqual(48f, GuardDaySettings.PostSpell(post, 1f, 1f), 1e-4f);
    }

    [Test]
    public void AFactorBelowOne_ChangesNothing()
    {
        Assert.AreEqual(42f, GuardDaySettings.PostSpell(new Vector2(36f, 48f), 0.5f, 0.5f), 1e-4f);
        Assert.AreEqual(42f, GuardDaySettings.PostSpell(new Vector2(36f, 48f), 0f, 0.5f), 1e-4f);
    }

    [Test]
    public void TheFactor_LeavesTheBreakAsItIs()
    {
        GuardDaySettings settings = Settings();
        float before = settings.BreakSecondsOf(0.5f);
        Buy(2f);

        // The break has no factor to read at all - buying cannot make it longer.
        Assert.AreEqual(25f, before, 1e-4f);
        Assert.AreEqual(before, settings.BreakSecondsOf(0.5f), 1e-4f);
        Assert.AreEqual(GuardDaySettings.Roll(settings.BreakSeconds, 0.5f), settings.BreakSecondsOf(0.5f), 1e-4f);
    }

    [Test]
    public void TheFactor_ShortensTheSpellAtThePost()
    {
        Assert.AreEqual(21f, GuardDaySettings.PostSpell(new Vector2(36f, 48f), 2f, 0.5f), 1e-4f);
        Assert.AreEqual(28f, GuardDaySettings.PostSpell(new Vector2(36f, 48f), 1.5f, 0.5f), 1e-4f);
        Assert.AreEqual(18f, GuardDaySettings.PostSpell(new Vector2(36f, 48f), 2f, 0f), 1e-4f);
    }

    [Test]
    public void TheSpellAtThePost_NeverFallsBelowTheMinimum()
    {
        Assert.AreEqual(GuardDaySettings.MinPostSeconds,
            GuardDaySettings.PostSpell(new Vector2(36f, 48f), 10f, 0.5f), 1e-4f);
    }

    [Test]
    public void AShortRange_IsNeverStretchedByTheMinimum()
    {
        // A scene that wants 8 s at the post keeps them - the floor only stops the shortening.
        Assert.AreEqual(8f, GuardDaySettings.PostSpell(new Vector2(8f, 8f), 4f, 0.5f), 1e-4f);
    }

    [Test]
    public void TheSettings_RollTheirOwnRanges()
    {
        GuardDaySettings settings = Settings();

        Assert.AreEqual(settings.BreakSeconds.y, settings.BreakSecondsOf(1f), 1e-4f);
        Assert.AreEqual(settings.PostSeconds.x, settings.PostSecondsOf(1f, 0f, false), 1e-4f);
        Assert.AreEqual(settings.FirstPostSeconds.x, settings.PostSecondsOf(1f, 0f, true), 1e-4f);
        Assert.Greater(settings.PostSecondsOf(1f, 0.5f, true), settings.PostSecondsOf(1f, 0.5f, false),
            "the first spell of the day is the longest");
    }

    [Test]
    public void BoughtBreaks_ComeMoreOftenAndStayAsShort()
    {
        GuardDaySettings settings = Settings();
        float today = Cycle(settings, 1f);
        float shortBreak = settings.BreakSecondsOf(0.5f);

        Buy(2f);
        float factor = UpgradeEffects.GuardBreakFactor(m_Shop);
        float bought = Cycle(settings, factor);

        Assert.AreEqual(2f, factor, 1e-5f);
        Assert.AreEqual(shortBreak, settings.BreakSecondsOf(0.5f), 1e-4f, "every break stays as short as it was");
        Assert.AreEqual(4.8f, Day / today, 0.1f, "four to five breaks a day today");
        Assert.AreEqual(6.7f, Day / bought, 0.1f, "close to seven with the upgrade");
        Assert.Greater(Day / bought, Day / today + 1.5f, "clearly more breaks a day");
        Assert.Less(bought, today, "the cycle itself gets shorter");
    }

    [TestCase(1f, 0.333f)]
    [TestCase(1.5f, 0.410f)]
    [TestCase(2f, 0.463f)]
    public void SafeShareOfADay_GrowsWithTheFactor(float factor, float expected)
    {
        GuardDaySettings settings = Settings();

        Assert.AreEqual(expected, settings.BreakSecondsOf(0.5f) / Cycle(settings, factor), 0.01f);
    }

    #endregion

    /// <summary>One post - walk - break - walk cycle in real seconds, rolled in the middle of its ranges.</summary>
    private static float Cycle(GuardDaySettings settings, float breakFactor)
    {
        return settings.PostSecondsOf(breakFactor, 0.5f, false) + settings.BreakSecondsOf(0.5f) + Walking;
    }

    private void Buy(float factor)
    {
        Assert.AreEqual(PurchaseResult.Bought, m_Shop.TryBuy(Item(factor), m_Wallet));
    }

    private ShopItem Item(float factor)
    {
        var item = ScriptableObject.CreateInstance<ShopItem>();
        var serialized = new SerializedObject(item);
        serialized.FindProperty("m_Price").intValue = 1;
        serialized.FindProperty("m_EffectDefinition").objectReferenceValue = TestShopEffects.Of(ShopEffect.GuardBreaks);
        serialized.FindProperty("m_EffectValue").floatValue = factor;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        m_Made.Add(item);
        return item;
    }

    private GuardDaySettings Settings()
    {
        GuardDaySettings settings = GuardDaySettings.CreateDefault();
        m_Made.Add(settings);
        return settings;
    }
}
