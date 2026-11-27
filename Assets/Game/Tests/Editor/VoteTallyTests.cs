using NUnit.Framework;

public class VoteTallyTests
{
    private const int Threshold = 25;

    [Test]
    public void Zero_IsWrittenAsZero()
    {
        Assert.AreEqual("0", VoteTally.Format(0, Threshold));
        Assert.AreEqual("0", VoteTally.Format(-3, Threshold));
    }

    [Test]
    public void Four_IsOneOpenBlock()
    {
        Assert.AreEqual("||||", VoteTally.Format(4, Threshold));
    }

    [Test]
    public void Five_IsOneFullBlock()
    {
        Assert.AreEqual("|||||", VoteTally.Format(5, Threshold));
    }

    [Test]
    public void Thirteen_IsTwoBlocksAndThree()
    {
        Assert.AreEqual("||||| ||||| |||", VoteTally.Format(13, Threshold));
    }

    [Test]
    public void BelowThreshold_IsStillATally()
    {
        Assert.AreEqual("||||| ||||| ||||| ||||| ||||", VoteTally.Format(24, Threshold));
    }

    [Test]
    public void FromThreshold_IsTheNumber()
    {
        Assert.AreEqual("25", VoteTally.Format(25, Threshold));
        Assert.AreEqual("137", VoteTally.Format(137, Threshold));
    }

    [Test]
    public void NoThreshold_IsAlwaysATally()
    {
        Assert.AreEqual(30 + 5, VoteTally.Format(30, 0).Length);
    }
}
