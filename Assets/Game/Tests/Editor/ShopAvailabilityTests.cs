using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PoliticalShift.Shop;
using UnityEditor;
using UnityEngine;

/**
 * The shop unlocks per election (#3524): which items are locked and why, that a locked
 * item can't be bought, and the order of the list. Test items are made on the fly.
 */
public class ShopAvailabilityTests
{
    private readonly List<ShopItem> m_Created = new();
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
        foreach (ShopItem item in m_Created)
        {
            Object.DestroyImmediate(item);
        }

        m_Created.Clear();
    }

    [Test]
    public void NewItem_IsAvailableFromTheFirstElection()
    {
        ShopItem item = Item();

        Assert.AreEqual(1, item.AvailableFromElection);
        Assert.AreEqual(ShopLock.None, ShopAvailability.LockOf(item, m_Shop, 1));
    }

    [Test]
    public void ItemOfALaterElection_IsLockedUntilItIsReached()
    {
        ShopItem item = Item(election: 3);

        Assert.AreEqual(ShopLock.Election, ShopAvailability.LockOf(item, m_Shop, 1));
        Assert.AreEqual(ShopLock.Election, ShopAvailability.LockOf(item, m_Shop, 2));
        Assert.AreEqual(ShopLock.None, ShopAvailability.LockOf(item, m_Shop, 3));
        Assert.AreEqual(ShopLock.None, ShopAvailability.LockOf(item, m_Shop, 5));
    }

    [Test]
    public void FinishedCampaign_UnlocksEverything()
    {
        ShopItem item = Item(election: 5);

        Assert.AreEqual(ShopLock.None, ShopAvailability.LockOf(item, m_Shop, ShopAvailability.AllElections));
    }

    [Test]
    public void LockedItem_CanNotBeBought_AndCostsNothing()
    {
        ShopItem item = Item(election: 2, price: 20);

        Assert.AreEqual(PurchaseResult.Locked, m_Shop.Check(item, m_Wallet, 1));
        Assert.AreEqual(PurchaseResult.Locked, m_Shop.TryBuy(item, m_Wallet, 1));

        Assert.AreEqual(1000, m_Wallet.Balance);
        Assert.AreEqual(0, m_Shop.CountOf(item));
    }

    [Test]
    public void UnlockedItem_CanBeBought()
    {
        ShopItem item = Item(election: 2, price: 20);

        Assert.AreEqual(PurchaseResult.Bought, m_Shop.TryBuy(item, m_Wallet, 2));

        Assert.AreEqual(980, m_Wallet.Balance);
    }

    [Test]
    public void ComingSoon_WinsOverLocked()
    {
        ShopItem item = Item(election: 4, comingSoon: true);

        Assert.AreEqual(PurchaseResult.ComingSoon, m_Shop.Check(item, m_Wallet, 1));
    }

    [Test]
    public void LockedBeatsTooLittleMoney()
    {
        ShopItem item = Item(election: 2, price: 5000);

        Assert.AreEqual(PurchaseResult.Locked, m_Shop.Check(item, m_Wallet, 1));
        Assert.AreEqual(PurchaseResult.NotEnoughMoney, m_Shop.Check(item, m_Wallet, 2));
    }

    [Test]
    public void RequiredItem_LocksUntilItIsOwned()
    {
        ShopItem first = Item(price: 10);
        ShopItem second = Item(price: 10, required: first);

        Assert.AreEqual(ShopLock.RequiredItem, ShopAvailability.LockOf(second, m_Shop, 1));
        Assert.AreEqual(PurchaseResult.Locked, m_Shop.TryBuy(second, m_Wallet, 1));

        m_Shop.TryBuy(first, m_Wallet, 1);

        Assert.AreEqual(ShopLock.None, ShopAvailability.LockOf(second, m_Shop, 1));
        Assert.AreEqual(PurchaseResult.Bought, m_Shop.TryBuy(second, m_Wallet, 1));
    }

    [Test]
    public void RequiredItem_DoesNotHideTheElectionLock()
    {
        ShopItem first = Item();
        ShopItem second = Item(election: 3, required: first);
        m_Shop.TryBuy(first, m_Wallet, 1);

        Assert.AreEqual(ShopLock.Election, ShopAvailability.LockOf(second, m_Shop, 2));
    }

    [Test]
    public void OwnedItem_StaysOwnedEvenIfItsElectionWasNotReached()
    {
        ShopItem item = Item(election: 2);
        m_Shop.TryBuy(item, m_Wallet);

        Assert.AreEqual(PurchaseResult.AlreadyOwned, m_Shop.Check(item, m_Wallet, 1));
    }

    [Test]
    public void Sorted_BuyableFirst_ThenOwned_ThenLockedByElection_ThenComingSoon()
    {
        ShopItem soon = Item(comingSoon: true);
        ShopItem lockedFour = Item(election: 4);
        ShopItem open1 = Item();
        ShopItem lockedThree = Item(election: 3);
        ShopItem owned = Item();
        ShopItem open2 = Item(election: 2);
        ShopItem lockedThreeB = Item(election: 3);
        m_Shop.TryBuy(owned, m_Wallet);

        List<ShopItem> sorted = ShopAvailability.Sorted(
            new[] { soon, lockedFour, open1, null, lockedThree, owned, open2, lockedThreeB }, m_Shop, 2);

        CollectionAssert.AreEqual(
            new[] { open1, open2, owned, lockedThree, lockedThreeB, lockedFour, soon },
            sorted);
    }

    [Test]
    public void Sorted_WithoutAShop_StillOrdersByElection()
    {
        ShopItem late = Item(election: 5);
        ShopItem early = Item(election: 2);

        List<ShopItem> sorted = ShopAvailability.Sorted(new[] { late, early }, null, 1);

        Assert.AreEqual(early, sorted.First());
    }

    private ShopItem Item(int election = 1, int price = 1, bool comingSoon = false, ShopItem required = null)
    {
        var item = ScriptableObject.CreateInstance<ShopItem>();
        var serialized = new SerializedObject(item);
        serialized.FindProperty("m_Price").intValue = price;
        serialized.FindProperty("m_AvailableFromElection").intValue = election;
        serialized.FindProperty("m_ComingSoon").boolValue = comingSoon;
        serialized.FindProperty("m_RequiredItem").objectReferenceValue = required;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        m_Created.Add(item);
        return item;
    }

    [Test]
    public void TheWindowOfALongList_StaysInsideTheList()
    {
        Assert.AreEqual(0, ShopAvailability.ClampFirstRow(-3, 14, 6));
        Assert.AreEqual(4, ShopAvailability.ClampFirstRow(4, 14, 6));
        Assert.AreEqual(8, ShopAvailability.ClampFirstRow(12, 14, 6), "the last full window");
        Assert.AreEqual(0, ShopAvailability.ClampFirstRow(2, 5, 6), "a short list does not scroll");
    }
}
