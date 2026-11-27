using NUnit.Framework;
using PoliticalShift.Shop;
using UnityEditor;
using UnityEngine;

/**
 * Buying at the upgrade computer (#3477): ShopState with a wallet and test items
 * made on the fly - nothing on the disk, no PlayerPrefs.
 */
public class ShopStateTests
{
    private ShopItem m_Once;
    private ShopItem m_Repeatable;
    private ShopItem m_Free;
    private ShopState m_Shop;
    private Wallet m_Wallet;

    [SetUp]
    public void SetUp()
    {
        m_Once = Item(price: 5, repeatable: false);
        m_Repeatable = Item(price: 2, repeatable: true);
        m_Free = Item(price: 0, repeatable: true);
        m_Shop = new ShopState();
        m_Wallet = new Wallet();
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(m_Once);
        Object.DestroyImmediate(m_Repeatable);
        Object.DestroyImmediate(m_Free);
    }

    [Test]
    public void EnoughMoney_PaysAndReportsThePurchase()
    {
        m_Wallet.Add(7);
        ShopItem bought = null;
        int count = 0;
        m_Shop.Purchased += (item, n) => { bought = item; count = n; };

        Assert.AreEqual(PurchaseResult.Bought, m_Shop.TryBuy(m_Once, m_Wallet));

        Assert.AreEqual(2, m_Wallet.Balance);
        Assert.AreSame(m_Once, bought);
        Assert.AreEqual(1, count);
        Assert.AreEqual(1, m_Shop.CountOf(m_Once));
    }

    [Test]
    public void TooLittleMoney_ChangesNothing()
    {
        m_Wallet.Add(4);
        bool reported = false;
        m_Shop.Purchased += (_, _) => reported = true;

        Assert.AreEqual(PurchaseResult.NotEnoughMoney, m_Shop.TryBuy(m_Once, m_Wallet));

        Assert.AreEqual(4, m_Wallet.Balance);
        Assert.AreEqual(0, m_Shop.CountOf(m_Once));
        Assert.IsFalse(reported);
    }

    [Test]
    public void InDebt_NothingCanBeBought_NotEvenFreeItems()
    {
        m_Wallet.Add(-3);

        Assert.AreEqual(PurchaseResult.NotEnoughMoney, m_Shop.TryBuy(m_Repeatable, m_Wallet));
        Assert.AreEqual(PurchaseResult.NotEnoughMoney, m_Shop.TryBuy(m_Free, m_Wallet));
        Assert.AreEqual(-3, m_Wallet.Balance);
    }

    [Test]
    public void FreeItem_CanBeTakenWithoutMoney()
    {
        Assert.AreEqual(PurchaseResult.Bought, m_Shop.TryBuy(m_Free, m_Wallet));
        Assert.AreEqual(0, m_Wallet.Balance);
        Assert.AreEqual(1, m_Shop.CountOf(m_Free));
    }

    [Test]
    public void OneTimeItem_CanOnlyBeBoughtOnce()
    {
        m_Wallet.Add(20);
        m_Shop.TryBuy(m_Once, m_Wallet);

        Assert.IsTrue(m_Shop.IsOwned(m_Once));
        Assert.AreEqual(PurchaseResult.AlreadyOwned, m_Shop.Check(m_Once, m_Wallet));
        Assert.AreEqual(PurchaseResult.AlreadyOwned, m_Shop.TryBuy(m_Once, m_Wallet));
        Assert.AreEqual(15, m_Wallet.Balance);
        Assert.AreEqual(1, m_Shop.CountOf(m_Once));
    }

    [Test]
    public void RepeatableItem_CountsUp()
    {
        m_Wallet.Add(5);
        int lastCount = 0;
        m_Shop.Purchased += (_, n) => lastCount = n;

        m_Shop.TryBuy(m_Repeatable, m_Wallet);
        m_Shop.TryBuy(m_Repeatable, m_Wallet);

        Assert.AreEqual(2, m_Shop.CountOf(m_Repeatable));
        Assert.AreEqual(2, lastCount);
        Assert.IsFalse(m_Shop.IsOwned(m_Repeatable));
        Assert.AreEqual(1, m_Wallet.Balance);
        Assert.AreEqual(PurchaseResult.NotEnoughMoney, m_Shop.TryBuy(m_Repeatable, m_Wallet));
    }

    [Test]
    public void Check_DoesNotBuy()
    {
        m_Wallet.Add(10);

        Assert.AreEqual(PurchaseResult.Bought, m_Shop.Check(m_Once, m_Wallet));
        Assert.AreEqual(10, m_Wallet.Balance);
        Assert.AreEqual(0, m_Shop.CountOf(m_Once));
    }

    [Test]
    public void NoItemOrWallet_IsInvalid()
    {
        Assert.AreEqual(PurchaseResult.Invalid, m_Shop.TryBuy(null, m_Wallet));
        Assert.AreEqual(PurchaseResult.Invalid, m_Shop.TryBuy(m_Once, null));
    }

    [Test]
    public void Reset_ForgetsThePurchases()
    {
        m_Wallet.Add(20);
        m_Shop.TryBuy(m_Once, m_Wallet);
        m_Shop.TryBuy(m_Repeatable, m_Wallet);
        int changes = 0;
        m_Shop.Changed += () => changes++;

        m_Shop.Reset();
        m_Shop.Reset();

        Assert.AreEqual(0, m_Shop.CountOf(m_Once));
        Assert.AreEqual(0, m_Shop.CountOf(m_Repeatable));
        Assert.AreEqual(PurchaseResult.Bought, m_Shop.Check(m_Once, m_Wallet));
        Assert.AreEqual(1, changes);
    }

    private static ShopItem Item(int price, bool repeatable)
    {
        var item = ScriptableObject.CreateInstance<ShopItem>();
        var serialized = new SerializedObject(item);
        serialized.FindProperty("m_Price").intValue = price;
        serialized.FindProperty("m_Repeatable").boolValue = repeatable;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        return item;
    }
}
