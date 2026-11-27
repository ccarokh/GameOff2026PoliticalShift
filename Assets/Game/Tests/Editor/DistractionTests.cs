using NUnit.Framework;
using PoliticalShift.Guard;
using PoliticalShift.GuardRoom;
using PoliticalShift.Shop;
using UnityEditor;
using UnityEngine;

/**
 * #3567: the egg in the microwave. The pop draws only the election supervisor, for its game
 * minutes, if he is free for it; a second egg keeps him no longer; he catches the player at it
 * only with his own eyes. The eggs come in packs of 3, are used up one by one and can be bought
 * again.
 */
public class DistractionTests
{
    [Test]
    public void Follows_OnlyOnDayDuty_FreeForIt_AndNotTwice()
    {
        Assert.IsTrue(DistractionRules.Follows(true, false, false));
        Assert.IsFalse(DistractionRules.Follows(false, false, false), "at night, or before his day");
        Assert.IsFalse(DistractionRules.Follows(true, true, false), "after the player or on another errand");
        Assert.IsFalse(DistractionRules.Follows(true, false, true), "a second egg keeps him no longer");
    }

    [Test]
    public void DrawsOnlyWhomItNames()
    {
        Assert.IsTrue(DistractionRules.DrawsSupervisor(DistractedGuards.Supervisor));
        Assert.IsFalse(DistractionRules.DrawsPostGuards(DistractedGuards.Supervisor), "the post guard stays in the voting room");
        Assert.IsTrue(DistractionRules.DrawsPostGuards(DistractedGuards.Supervisor | DistractedGuards.PostGuards));
    }

    [Test]
    public void Busy_ForItsGameMinutes_FromWhenHeGotThere()
    {
        float end = DistractionRules.EndMinute(600f, 30f);
        Assert.AreEqual(630f, end);
        Assert.IsFalse(DistractionRules.IsOver(629.9f, end));
        Assert.IsTrue(DistractionRules.IsOver(630f, end));
    }

    [Test]
    public void CatchesPlayer_OnlyWithHisOwnEyes_Once()
    {
        Assert.IsTrue(DistractionRules.CatchesPlayer(true, true, true, false));
        Assert.IsFalse(DistractionRules.CatchesPlayer(false, true, true, false), "not watching");
        Assert.IsFalse(DistractionRules.CatchesPlayer(true, false, true, false), "not in his view");
        Assert.IsFalse(DistractionRules.CatchesPlayer(true, true, false, false), "behind something");
        Assert.IsFalse(DistractionRules.CatchesPlayer(true, true, true, true), "once per distraction");
    }

    [Test]
    public void Microwave_Block()
    {
        Assert.AreEqual(MicrowaveBlock.None, MicrowaveRules.BlockOf(3, MicrowaveState.Idle, true));
        Assert.AreEqual(MicrowaveBlock.NoEggs, MicrowaveRules.BlockOf(0, MicrowaveState.Idle, true));
        Assert.AreEqual(MicrowaveBlock.Busy, MicrowaveRules.BlockOf(2, MicrowaveState.Cooking, true));
        Assert.AreEqual(MicrowaveBlock.Busy, MicrowaveRules.BlockOf(2, MicrowaveState.Popped, true), "a second egg while the mess is there: no");
        Assert.AreEqual(MicrowaveBlock.NotNow, MicrowaveRules.BlockOf(2, MicrowaveState.Idle, false), "at night");
    }

    [Test]
    public void Microwave_CountdownAndCleanUp()
    {
        Assert.AreEqual(6, MicrowaveRules.Countdown(5.2f));
        Assert.AreEqual(0, MicrowaveRules.Countdown(-0.1f));
        Assert.IsTrue(MicrowaveRules.Cleaned(true, 601f, 600f, 30f), "the supervisor is done");
        Assert.IsFalse(MicrowaveRules.Cleaned(false, 620f, 600f, 30f), "nobody came yet");
        Assert.IsTrue(MicrowaveRules.Cleaned(false, 630f, 600f, 30f), "nobody came: clean anyway after its time");
    }

    [Test]
    public void Settings_Defaults()
    {
        DistractionSettings settings = DistractionSettings.CreateDefault();
        Assert.AreEqual(30f, settings.EggBusyGameMinutes, "30 game minutes, decided");
        Assert.Greater(settings.EggCountdownSeconds, 2f, "time to get out of the guard room");
        Object.DestroyImmediate(settings);
    }

    private static ShopItem EggPack(int units = 3)
    {
        var item = ScriptableObject.CreateInstance<ShopItem>();
        var so = new SerializedObject(item);
        so.FindProperty("m_Price").intValue = 40;
        so.FindProperty("m_EffectDefinition").objectReferenceValue = TestShopEffects.Of(ShopEffect.Eggs);
        so.FindProperty("m_Repeatable").boolValue = true;
        so.FindProperty("m_UnitsPerPurchase").intValue = units;
        so.ApplyModifiedPropertiesWithoutUndo();
        return item;
    }

    [Test]
    public void Eggs_APackOfThree_UsedUpOneByOne_BoughtAgain()
    {
        ShopItem pack = EggPack();
        var shop = new ShopState();
        var wallet = new Wallet();
        wallet.Add(100);
        Assert.AreEqual(PurchaseResult.Bought, shop.TryBuy(pack, wallet));
        Assert.AreEqual(3, UpgradeEffects.Eggs(shop));
        Assert.AreEqual(60, wallet.Balance);
        Assert.IsTrue(UpgradeEffects.TryUseEgg(shop));
        Assert.AreEqual(2, UpgradeEffects.Eggs(shop));
        Assert.AreEqual(PurchaseResult.Bought, shop.TryBuy(pack, wallet), "bought again while some are left");
        Assert.AreEqual(5, UpgradeEffects.Eggs(shop));
        for (int i = 0; i < 5; i++)
        {
            Assert.IsTrue(UpgradeEffects.TryUseEgg(shop));
        }

        Assert.AreEqual(0, UpgradeEffects.Eggs(shop));
        Assert.IsFalse(UpgradeEffects.TryUseEgg(shop), "none left");
        Assert.IsFalse(shop.IsOwned(pack));
        Object.DestroyImmediate(pack);
    }

    [Test]
    public void Eggs_ARepeatedDay_GivesBackWhatItUsed()
    {
        ShopItem pack = EggPack();
        var shop = new ShopState();
        var wallet = new Wallet();
        wallet.Add(40);
        shop.TryBuy(pack, wallet);
        var dayStart = shop.Snapshot();
        UpgradeEffects.TryUseEgg(shop);
        UpgradeEffects.TryUseEgg(shop);
        shop.Restore(dayStart);
        Assert.AreEqual(3, UpgradeEffects.Eggs(shop));
        Object.DestroyImmediate(pack);
    }

    [Test]
    public void APlainItem_StillCountsOnePerPurchase()
    {
        ShopItem item = EggPack(1);
        var shop = new ShopState();
        var wallet = new Wallet();
        wallet.Add(100);
        shop.TryBuy(item, wallet);
        Assert.AreEqual(1, shop.CountOf(item));
        Object.DestroyImmediate(item);
    }
}
