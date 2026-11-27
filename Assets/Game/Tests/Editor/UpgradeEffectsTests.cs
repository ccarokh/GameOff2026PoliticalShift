using System.Collections.Generic;
using NUnit.Framework;
using PoliticalShift.BallotMiniGame;
using PoliticalShift.Shop;
using UnityEditor;
using UnityEngine;

/**
 * The upgrades of the upgrade computer: what owning items does (UpgradeEffects), coming
 * soon items, the variable costume count and the marks the mini game helpers paint.
 * Items are made on the fly - nothing on the disk.
 */
public class UpgradeEffectsTests
{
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

    [Test]
    public void NothingBought_BaseValues()
    {
        Assert.AreEqual(1f, UpgradeEffects.MoveSpeedMultiplier(m_Shop));
        Assert.AreEqual(3, UpgradeEffects.CostumeCount(m_Shop, 3));
        Assert.AreEqual(15f, UpgradeEffects.BoothSeconds(m_Shop, 15f));
        Assert.AreEqual(3, UpgradeEffects.PocketSize(m_Shop, 3));
        Assert.AreEqual(0, UpgradeEffects.PrinterLevel(m_Shop));
        Assert.AreEqual(5, UpgradeEffects.BallotStack(m_Shop, 5));
        Assert.AreEqual(2f, UpgradeEffects.StreakMax(m_Shop, 2f));
        Assert.IsFalse(UpgradeEffects.Has(m_Shop, ShopEffect.VotingStamp));
        Assert.IsFalse(UpgradeEffects.Has(m_Shop, ShopEffect.Bat));
    }

    [Test]
    public void RunnerShoes_15PercentFaster()
    {
        Buy(ShopEffect.MoveSpeed, 0.15f);

        Assert.AreEqual(1.15f, UpgradeEffects.MoveSpeedMultiplier(m_Shop), 1e-5f);
    }

    [Test]
    public void SpeedBonuses_AddUp()
    {
        Buy(ShopEffect.MoveSpeed, 0.15f);
        Buy(ShopEffect.MoveSpeed, 0.1f);

        Assert.AreEqual(1.25f, UpgradeEffects.MoveSpeedMultiplier(m_Shop), 1e-5f);
    }

    [Test]
    public void MoreCostumes_Five()
    {
        Buy(ShopEffect.CostumeCount, 5f);

        Assert.AreEqual(5, UpgradeEffects.CostumeCount(m_Shop, 3));
    }

    [Test]
    public void CostumeCount_NeverBelowTheBase()
    {
        Buy(ShopEffect.CostumeCount, 2f);

        Assert.AreEqual(3, UpgradeEffects.CostumeCount(m_Shop, 3));
    }

    [Test]
    public void LazyPollWorker_30Seconds()
    {
        Buy(ShopEffect.BoothTime, 30f);

        Assert.AreEqual(30f, UpgradeEffects.BoothSeconds(m_Shop, 15f));
    }

    [Test]
    public void DeepPockets_TheBiggestPocketWins_NeverBelowTheBase()
    {
        Buy(ShopEffect.Pockets, 6f);
        Assert.AreEqual(6, UpgradeEffects.PocketSize(m_Shop, 3));

        Buy(ShopEffect.Pockets, 10f);
        Assert.AreEqual(10, UpgradeEffects.PocketSize(m_Shop, 3), "level II replaces level I, they do not add up");
        Assert.AreEqual(12, UpgradeEffects.PocketSize(m_Shop, 12), "a bigger base is never cut down");
    }

    [Test]
    public void ThePrinter_TheHighestLevelWins()
    {
        Buy(ShopEffect.Printer, 1f);
        Assert.AreEqual(1, UpgradeEffects.PrinterLevel(m_Shop));

        Buy(ShopEffect.Printer, 2f);
        Assert.AreEqual(2, UpgradeEffects.PrinterLevel(m_Shop), "the second item upgrades the same machine");
    }

    [Test]
    public void BiggerStack_MoreBallotsPerVisit_HighestWins()
    {
        Buy(ShopEffect.BallotStack, 8f);
        Buy(ShopEffect.BallotStack, 12f);

        Assert.AreEqual(12, UpgradeEffects.BallotStack(m_Shop, 5));
    }

    [Test]
    public void BallotStack_NeverBelowTheBase()
    {
        Buy(ShopEffect.BallotStack, 3f);

        Assert.AreEqual(5, UpgradeEffects.BallotStack(m_Shop, 5));
    }

    [Test]
    public void StreakMax_RaisesTheCap_HighestWins()
    {
        Buy(ShopEffect.StreakMax, 2.5f);
        Buy(ShopEffect.StreakMax, 3f);

        Assert.AreEqual(3f, UpgradeEffects.StreakMax(m_Shop, 2f), 1e-5f);
    }

    [Test]
    public void StreakMax_NeverBelowTheBase()
    {
        Buy(ShopEffect.StreakMax, 1.5f);

        Assert.AreEqual(2f, UpgradeEffects.StreakMax(m_Shop, 2f), 1e-5f);
    }

    [Test]
    public void Switches_OwnedOrNot()
    {
        Buy(ShopEffect.VotingStamp, 0f);
        Buy(ShopEffect.Bat, 0f);

        Assert.IsTrue(UpgradeEffects.Has(m_Shop, ShopEffect.VotingStamp));
        Assert.IsTrue(UpgradeEffects.Has(m_Shop, ShopEffect.Bat));
        Assert.IsFalse(UpgradeEffects.Has(m_Shop, ShopEffect.AutoFold));
    }

    [Test]
    public void WaterGun_OnlyOnceBought()
    {
        // The water pistol (#3548) is in its slot only after the purchase, independent of the hammer.
        Buy(ShopEffect.Bat, 0f);
        Assert.IsFalse(UpgradeEffects.Has(m_Shop, ShopEffect.WaterGun));

        Buy(ShopEffect.WaterGun, 0f);
        Assert.IsTrue(UpgradeEffects.Has(m_Shop, ShopEffect.WaterGun));
    }

    [Test]
    public void DartBlaster_OnlyOnceBought()
    {
        // The dart blaster (#3550) is in slot 4 only after the purchase, independent of the other weapons.
        Buy(ShopEffect.WaterGun, 0f);
        Assert.IsFalse(UpgradeEffects.Has(m_Shop, ShopEffect.DartBlaster));

        Buy(ShopEffect.DartBlaster, 0f);
        Assert.IsTrue(UpgradeEffects.Has(m_Shop, ShopEffect.DartBlaster));
    }

    [Test]
    public void Reset_TakesTheEffectsAway()
    {
        Buy(ShopEffect.BoothTime, 30f);
        m_Shop.Reset();

        Assert.AreEqual(15f, UpgradeEffects.BoothSeconds(m_Shop, 15f));
    }

    [Test]
    public void ComingSoon_CanNotBeBought()
    {
        ShopItem soon = Item(0, null, 0f, comingSoon: true);

        Assert.AreEqual(PurchaseResult.ComingSoon, m_Shop.Check(soon, m_Wallet));
        Assert.AreEqual(PurchaseResult.ComingSoon, m_Shop.TryBuy(soon, m_Wallet));
        Assert.AreEqual(0, m_Shop.CountOf(soon));
        Assert.AreEqual(1000, m_Wallet.Balance);
    }

    [Test]
    public void Disguise_MoreCostumesMidElection_AddsToWhatIsLeft()
    {
        var disguise = new DisguiseState(3);
        disguise.MarkRecognized();
        disguise.TryWearNext();
        int changes = 0;
        disguise.Changed += () => changes++;

        disguise.SetCostumeCount(5);

        Assert.AreEqual(5, disguise.CostumeCount);
        Assert.AreEqual(4, disguise.CostumesLeft);
        Assert.AreEqual(1, changes);
    }

    [Test]
    public void Disguise_FewerCostumes_NeverBelowTheWornOnes()
    {
        var disguise = new DisguiseState(5);
        for (int i = 0; i < 4; i++)
        {
            disguise.MarkRecognized();
            disguise.TryWearNext();
        }

        disguise.SetCostumeCount(3);

        Assert.AreEqual(4, disguise.CostumeCount);
        Assert.AreEqual(0, disguise.CostumesLeft);
    }

    [Test]
    public void Disguise_ResetKeepsTheCount()
    {
        var disguise = new DisguiseState(3);
        disguise.SetCostumeCount(5);
        disguise.Reset();

        Assert.AreEqual(5, disguise.CostumeCount);
        Assert.AreEqual(5, disguise.CostumesLeft);
    }

    [TestCase(0)]
    [TestCase(1)]
    public void StampedCross_IsAValidVoteForItsOption(int option)
    {
        var paint = new BallotPaintSurface();
        try
        {
            BallotMarks.PaintCross(paint, option, new BallotFeelSettings().brushRadiusPx);
            BallotResult result = BallotValidator.Evaluate(paint, new BallotValidationSettings());

            Assert.AreEqual(BallotVerdict.Valid, result.verdict);
            Assert.AreEqual(option, result.option);
            Assert.GreaterOrEqual(paint.InkPixels, new BallotFeelSettings().minInkPixels);
        }
        finally
        {
            Object.DestroyImmediate(paint.Texture);
        }
    }

    [Test]
    public void NearestOption_PicksTheRowThatWasClicked()
    {
        for (int option = 0; option < BallotLayout.OptionCount; option++)
        {
            float v = BallotLayout.CircleCenterPx(option).y / BallotLayout.TexHeight;
            Assert.AreEqual(option, BallotMarks.NearestOption(v));
            Assert.AreEqual(option, BallotMarks.NearestOption(v + 0.05f));
        }
    }

    [Test]
    public void DescriptionValues_ComeFromTheBalancingData()
    {
        ShopItem shoes = Item(1, ShopEffect.MoveSpeed, 0.15f);
        ShopItem costumes = Item(1, ShopEffect.CostumeCount, 5f);
        ShopItem lazy = Item(1, ShopEffect.BoothTime, 30f);
        ShopItem pockets = Item(1, ShopEffect.Pockets, 6f);
        ShopItem stamp = Item(1, ShopEffect.VotingStamp, 0f);

        Assert.AreEqual(new object[] { 15 }, UpgradeEffects.DescriptionValues(shoes, 3, 15f));
        Assert.AreEqual(new object[] { 5, 3 }, UpgradeEffects.DescriptionValues(costumes, 3, 15f));
        Assert.AreEqual(new object[] { 30, 15 }, UpgradeEffects.DescriptionValues(lazy, 3, 15f));
        Assert.AreEqual(new object[] { 6, 3 }, UpgradeEffects.DescriptionValues(pockets, 3, 15f));
        Assert.AreEqual(new object[] { 2, 5 }, UpgradeEffects.DescriptionValues(Item(1, ShopEffect.Printer, 1f), 3, 15f), "level I: 2 an hour, a tray of 5");
        Assert.AreEqual(new object[] { 4, 10 }, UpgradeEffects.DescriptionValues(Item(1, ShopEffect.Printer, 2f), 3, 15f), "level II: twice as fast, a tray of 10");
        Assert.IsEmpty(UpgradeEffects.DescriptionValues(stamp, 3, 15f));
        Assert.AreEqual(new object[] { 8 }, UpgradeEffects.DescriptionValues(Item(1, ShopEffect.BallotStack, 8f), 3, 15f));
        Assert.AreEqual(new object[] { 2.5f }, UpgradeEffects.DescriptionValues(Item(1, ShopEffect.StreakMax, 2.5f), 3, 15f));
        Assert.AreEqual("6 costumes per election instead of 4.",
            string.Format("{0} costumes per election instead of {1}.", UpgradeEffects.DescriptionValues(Item(1, ShopEffect.CostumeCount, 6f), 4, 15f)));
    }

    private void Buy(string effect, float value)
    {
        ShopItem item = Item(1, effect, value);
        Assert.AreEqual(PurchaseResult.Bought, m_Shop.TryBuy(item, m_Wallet));
    }

    private ShopItem Item(int price, string effect, float value, bool comingSoon = false)
    {
        var item = ScriptableObject.CreateInstance<ShopItem>();
        var serialized = new SerializedObject(item);
        serialized.FindProperty("m_Price").intValue = price;
        serialized.FindProperty("m_EffectDefinition").objectReferenceValue = TestShopEffects.Of(effect);
        serialized.FindProperty("m_EffectValue").floatValue = value;
        serialized.FindProperty("m_ComingSoon").boolValue = comingSoon;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        m_Items.Add(item);
        return item;
    }
}
