using NUnit.Framework;

public class VoteCounterTests
{
    [Test]
    public void StartsAtZero()
    {
        var votes = new VoteCounter();

        Assert.AreEqual(0, votes.Get(Party.Red));
        Assert.AreEqual(0, votes.Get(Party.Blue));
    }

    [Test]
    public void Add_CountsPerParty()
    {
        var votes = new VoteCounter();

        votes.Add(Party.Red, 3);
        votes.Add(Party.Blue, 5);
        votes.Add(Party.Red, 2);

        Assert.AreEqual(5, votes.Get(Party.Red));
        Assert.AreEqual(5, votes.Get(Party.Blue));
    }

    [Test]
    public void Add_Negative_TakesVotesAway()
    {
        var votes = new VoteCounter();
        votes.Add(Party.Blue, 5);

        votes.Add(Party.Blue, -2);

        Assert.AreEqual(3, votes.Get(Party.Blue));
    }

    [Test]
    public void Add_Negative_NeverBelowZero()
    {
        var votes = new VoteCounter();
        votes.Add(Party.Red, 2);

        votes.Add(Party.Red, -5);
        votes.Add(Party.Blue, -1);

        Assert.AreEqual(0, votes.Get(Party.Red));
        Assert.AreEqual(0, votes.Get(Party.Blue));
    }

    [Test]
    public void LeadOf_OpponentAhead_IsPositive()
    {
        var votes = new VoteCounter();
        votes.Add(Party.Blue, 7);
        votes.Add(Party.Red, 3);

        Assert.AreEqual(4, votes.LeadOf(Party.Blue));
    }

    [Test]
    public void LeadOf_PlayerAhead_IsNegative()
    {
        var votes = new VoteCounter();
        votes.Add(Party.Blue, 2);
        votes.Add(Party.Red, 6);

        Assert.AreEqual(-4, votes.LeadOf(Party.Blue));
        Assert.AreEqual(4, votes.LeadOf(Party.Red));
    }

    [Test]
    public void LeadOf_Tie_IsZero()
    {
        var votes = new VoteCounter();
        Assert.AreEqual(0, votes.LeadOf(Party.Red));

        votes.Add(Party.Red, 4);
        votes.Add(Party.Blue, 4);
        Assert.AreEqual(0, votes.LeadOf(Party.Red));
    }

    [Test]
    public void Reset_SetsBothToZero()
    {
        var votes = new VoteCounter();
        votes.Add(Party.Red, 4);
        votes.Add(Party.Blue, 9);

        votes.Reset();

        Assert.AreEqual(0, votes.Get(Party.Red));
        Assert.AreEqual(0, votes.Get(Party.Blue));
    }

    [Test]
    public void Changed_FiresOnEveryChange()
    {
        var votes = new VoteCounter();
        int count = 0;
        votes.Changed += () => count++;

        votes.Add(Party.Red, 2);
        Assert.AreEqual(1, count);

        votes.Add(Party.Red, -1);
        Assert.AreEqual(2, count);

        votes.Reset();
        Assert.AreEqual(3, count);
    }

    [Test]
    public void Changed_DoesNotFireWithoutChange()
    {
        var votes = new VoteCounter();
        int count = 0;
        votes.Changed += () => count++;

        votes.Add(Party.Red, 0);
        votes.Add(Party.Blue, -3);
        votes.Reset();

        Assert.AreEqual(0, count);
    }

    [Test]
    public void Invalid_StartsAtZero_AndCountsOnItsOwn()
    {
        var votes = new VoteCounter();
        Assert.AreEqual(0, votes.Invalid);

        votes.AddInvalid(3);

        Assert.AreEqual(3, votes.Invalid);
        Assert.AreEqual(0, votes.Get(Party.Red));
        Assert.AreEqual(0, votes.Get(Party.Blue));
        Assert.AreEqual(0, votes.LeadOf(Party.Red));
    }

    [Test]
    public void Invalid_NeverBelowZero_AndFiresChangedOnlyOnChange()
    {
        var votes = new VoteCounter();
        int count = 0;
        votes.Changed += () => count++;

        votes.AddInvalid(-2);
        votes.AddInvalid(0);
        Assert.AreEqual(0, count);

        votes.AddInvalid(2);
        votes.AddInvalid(-5);
        Assert.AreEqual(0, votes.Invalid);
        Assert.AreEqual(2, count);
    }

    [Test]
    public void Reset_ClearsInvalidToo()
    {
        var votes = new VoteCounter();
        votes.AddInvalid(4);
        int count = 0;
        votes.Changed += () => count++;

        votes.Reset();

        Assert.AreEqual(0, votes.Invalid);
        Assert.AreEqual(1, count);
    }
}
