using NUnit.Framework;
using PoliticalShift.Savegame;

/**
 * The info cards show once per player (SeenCards): the pure rules - keys, saving and
 * reading broken data.
 */
public class SeenCardsTests
{
    [Test]
    public void ACardIsUnseen_UntilItWasAdded()
    {
        var data = new SeenCardsData();

        Assert.IsFalse(SeenCards.IsIn(data, SeenCards.Booth));
        Assert.IsTrue(SeenCards.Add(data, SeenCards.Booth));
        Assert.IsTrue(SeenCards.IsIn(data, SeenCards.Booth));
        Assert.IsFalse(SeenCards.IsIn(data, SeenCards.CountingNight), "other cards stay unseen");
    }

    [Test]
    public void AddingTwice_ChangesNothing()
    {
        var data = new SeenCardsData();
        SeenCards.Add(data, "card_x");

        Assert.IsFalse(SeenCards.Add(data, "card_x"));
        Assert.AreEqual(1, data.Keys.Count);
    }

    [TestCase(null)]
    [TestCase("")]
    public void EmptyKeys_AreNeverSeen(string key)
    {
        var data = new SeenCardsData();

        Assert.IsFalse(SeenCards.Add(data, key));
        Assert.IsFalse(SeenCards.IsIn(data, key));
    }

    [Test]
    public void TheCardsSurviveSavingAndReading()
    {
        var data = new SeenCardsData();
        SeenCards.Add(data, SeenCards.CountingTable);
        SeenCards.Add(data, "card_punch_clock");

        SeenCardsData back = SeenCards.Parse(SeenCards.ToJson(data));

        Assert.IsTrue(SeenCards.IsIn(back, SeenCards.CountingTable));
        Assert.IsTrue(SeenCards.IsIn(back, "card_punch_clock"));
        Assert.IsFalse(SeenCards.IsIn(back, SeenCards.Booth));
    }

    [Test]
    public void ClearingForgetsEveryCard_SoTheyAllShowAgain()
    {
        var data = new SeenCardsData();
        SeenCards.Add(data, SeenCards.Booth);
        SeenCards.Add(data, SeenCards.CountingTable);

        Assert.IsTrue(SeenCards.Clear(data));
        Assert.IsFalse(SeenCards.IsIn(data, SeenCards.Booth));
        Assert.IsFalse(SeenCards.IsIn(data, SeenCards.CountingTable));
        Assert.AreEqual(0, data.Keys.Count);
    }

    [Test]
    public void ClearingNothing_ChangesNothing()
    {
        var data = new SeenCardsData();

        Assert.IsFalse(SeenCards.Clear(data), "there was nothing to forget");
        Assert.IsFalse(SeenCards.Clear(null));
    }

    [Test]
    public void AfterClearing_ACardCanBeSeenAgain()
    {
        var data = new SeenCardsData();
        SeenCards.Add(data, SeenCards.Booth);
        SeenCards.Clear(data);

        Assert.IsTrue(SeenCards.Add(data, SeenCards.Booth), "the card counts as new again");
        Assert.IsTrue(SeenCards.IsIn(data, SeenCards.Booth));
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("not json at all")]
    [TestCase("{\"Version\":99,\"Keys\":[\"card_booth\"]}")]
    [TestCase("{\"Version\":0,\"Keys\":[\"card_booth\"]}")]
    public void BrokenOrUnknownData_MeansNothingSeen(string json)
    {
        SeenCardsData data = SeenCards.Parse(json);

        Assert.IsNotNull(data);
        Assert.IsFalse(SeenCards.IsIn(data, SeenCards.Booth));
    }
}
