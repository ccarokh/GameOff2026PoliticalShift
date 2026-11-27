using NUnit.Framework;

public class WalletTests
{
    [Test]
    public void StartsAtZero()
    {
        Assert.AreEqual(0, new Wallet().Balance);
    }

    [Test]
    public void Add_EarnsAndTakesAway()
    {
        var wallet = new Wallet();

        wallet.Add(5);
        wallet.Add(-2);

        Assert.AreEqual(3, wallet.Balance);
    }

    [Test]
    public void Add_CanGoIntoDebt()
    {
        var wallet = new Wallet();
        wallet.Add(1);

        wallet.Add(-4);

        Assert.AreEqual(-3, wallet.Balance);
    }

    [Test]
    public void TrySpend_EnoughMoney_PaysAndSaysSo()
    {
        var wallet = new Wallet();
        wallet.Add(10);

        Assert.IsTrue(wallet.TrySpend(4));
        Assert.AreEqual(6, wallet.Balance);

        Assert.IsTrue(wallet.TrySpend(6));
        Assert.AreEqual(0, wallet.Balance);
    }

    [Test]
    public void TrySpend_NotEnoughMoney_PaysNothing()
    {
        var wallet = new Wallet();
        wallet.Add(3);

        Assert.IsFalse(wallet.TrySpend(4));
        Assert.AreEqual(3, wallet.Balance);
    }

    [Test]
    public void TrySpend_InDebt_PaysNothing()
    {
        var wallet = new Wallet();
        wallet.Add(-2);

        Assert.IsFalse(wallet.TrySpend(1));
        Assert.AreEqual(-2, wallet.Balance);
    }

    [Test]
    public void TrySpend_NothingOrNegative_IsRefused()
    {
        var wallet = new Wallet();
        wallet.Add(5);

        Assert.IsFalse(wallet.TrySpend(0));
        Assert.IsFalse(wallet.TrySpend(-3));
        Assert.AreEqual(5, wallet.Balance);
    }

    [Test]
    public void Changed_FiresOnEveryChange_AndOnlyThen()
    {
        var wallet = new Wallet();
        int count = 0;
        wallet.Changed += () => count++;

        wallet.Add(0);
        wallet.TrySpend(1);
        Assert.AreEqual(0, count);

        wallet.Add(3);
        wallet.Add(-5);
        wallet.TrySpend(0);
        Assert.AreEqual(2, count);

        wallet.Add(10);
        wallet.TrySpend(2);
        Assert.AreEqual(4, count);
    }

    [Test]
    public void Reset_SetsTheStartingMoney()
    {
        var wallet = new Wallet();
        wallet.Add(-7);
        int count = 0;
        wallet.Changed += () => count++;

        wallet.Reset(5);
        Assert.AreEqual(5, wallet.Balance);

        wallet.Reset(5);
        Assert.AreEqual(1, count);
    }
}
