using NUnit.Framework;
using PoliticalShift.Counting;

/**
 * The postal ballots coming in over the day (#3573): the pile stays the pile of the
 * election - the opponent ends up exactly the head start ahead and never a ballot more -
 * but it arrives piece by piece, so the projection in the HUD is a real statement all day.
 */
public class PostalDeliveryTests
{
    [TestCase(50, 0)]
    [TestCase(50, 10)]
    [TestCase(50, 22)]
    [TestCase(50, 52)]
    [TestCase(0, 7)]
    public void Delivery_BringsTheWholePileAndNothingMore(int total, int headStart)
    {
        var postal = new PostalDelivery();
        postal.Plan(total, headStart);
        int player = 0;
        int opponent = 0;

        // Every minute of a seven-hour day, the rate of the settings on top.
        for (int minute = 0; minute <= 420; minute++)
        {
            postal.Deliver(PostalDelivery.Progress(minute, 420f, 30f), out int forPlayer, out int forOpponent);
            player += forPlayer;
            opponent += forOpponent;
        }

        postal.Finish(out int restPlayer, out int restOpponent);
        player += restPlayer;
        opponent += restOpponent;

        Assert.AreEqual(postal.ForPlayer, player, "the player's share arrives exactly once");
        Assert.AreEqual(postal.ForOpponent, opponent, "the opponent's share arrives exactly once");
        Assert.AreEqual(headStart, opponent - player, "the net advantage is still the head start");
        Assert.IsTrue(postal.IsComplete);
    }

    [Test]
    public void Delivery_GrowsWithTheDayInSmallSteps()
    {
        var postal = new PostalDelivery();
        postal.Plan(50, 10);
        int inCount = 0;
        int biggest = 0;
        int deliveries = 0;

        for (int minute = 0; minute <= 420; minute++)
        {
            if (!postal.Deliver(PostalDelivery.Progress(minute, 420f, 30f), out int forPlayer, out int forOpponent))
            {
                continue;
            }

            deliveries++;
            int arrived = forPlayer + forOpponent;
            biggest = arrived > biggest ? arrived : biggest;
            inCount += arrived;

            // Never ahead of the day: what is in may not be more than the day has come to.
            Assert.LessOrEqual(inCount, (int)(postal.Total * (minute / 420f)) + 2, "at minute " + minute);
        }

        Assert.AreEqual(14, deliveries, "one delivery every 30 minutes of a seven-hour day");
        Assert.LessOrEqual(biggest, postal.Total / 8, "no delivery is a lump of the pile");
        Assert.AreEqual(postal.Total, inCount, "the whole pile is in by the end of the day");
    }

    [Test]
    public void Delivery_IsHalfwayAtMidday()
    {
        var postal = new PostalDelivery();
        postal.Plan(50, 10);

        postal.Deliver(PostalDelivery.Progress(210f, 420f, 30f), out _, out _);

        Assert.AreEqual(postal.Total / 2f, postal.Delivered, 1f, "half the day, half the pile");
        Assert.AreEqual(5, postal.DeliveredForOpponent - postal.DeliveredForPlayer,
            "the head start builds up with the day instead of hitting at once");
    }

    [Test]
    public void Delivery_AfterAClockJumpBringsOnlyWhatIsDue()
    {
        var postal = new PostalDelivery();
        postal.Plan(50, 10);

        postal.Deliver(PostalDelivery.Progress(60f, 420f, 30f), out _, out _);
        int afterAnHour = postal.Delivered;

        // A knockout costs an hour, the debug clock jumps whole hours (#3573).
        postal.Deliver(PostalDelivery.Progress(120f, 420f, 30f), out int forPlayer, out int forOpponent);

        var steady = new PostalDelivery();
        steady.Plan(50, 10);
        for (int minute = 0; minute <= 120; minute++)
        {
            steady.Deliver(PostalDelivery.Progress(minute, 420f, 30f), out _, out _);
        }

        Assert.AreEqual(steady.Delivered, postal.Delivered, "a jump lands where the day without it would be");
        Assert.AreEqual(postal.Delivered - afterAnHour, forPlayer + forOpponent, "and brings the hour it skipped");
        Assert.Greater(forPlayer + forOpponent, 0);
    }

    [Test]
    public void Delivery_NeverTakesBallotsBackOut()
    {
        var postal = new PostalDelivery();
        postal.Plan(50, 10);

        postal.Deliver(0.5f, out _, out _);
        int atMidday = postal.Delivered;

        Assert.IsFalse(postal.Deliver(0.2f, out int forPlayer, out int forOpponent), "nothing arrives backwards");
        Assert.AreEqual(0, forPlayer + forOpponent);
        Assert.AreEqual(atMidday, postal.Delivered);
    }

    [Test]
    public void Delivery_FinishesTheRestWhenTheNightBeginsEarly()
    {
        var postal = new PostalDelivery();
        postal.Plan(50, 10);
        postal.Deliver(PostalDelivery.Progress(120f, 420f, 30f), out _, out _);

        Assert.IsTrue(postal.Finish(out int forPlayer, out int forOpponent), "the night gets the rest");

        Assert.AreEqual(postal.ForPlayer, postal.DeliveredForPlayer);
        Assert.AreEqual(postal.ForOpponent, postal.DeliveredForOpponent);
        Assert.Greater(forPlayer + forOpponent, 0);
        Assert.IsTrue(postal.IsComplete);
        Assert.IsFalse(postal.Finish(out _, out _), "and nothing twice");
    }

    [Test]
    public void Plan_HoldsTheElectionItWasPlannedFor()
    {
        var postal = new PostalDelivery();
        postal.Plan(50, 10);
        int forOpponent = postal.ForOpponent;

        postal.Plan(200, 80);

        Assert.AreEqual(forOpponent, postal.ForOpponent, "the pile of a running election never changes");
    }

    [Test]
    public void Deliver_WithoutAPlanBringsNothing()
    {
        var postal = new PostalDelivery();

        Assert.IsFalse(postal.Deliver(1f, out int forPlayer, out int forOpponent));
        Assert.AreEqual(0, forPlayer + forOpponent);
        Assert.IsFalse(postal.IsComplete, "an unplanned pile is not a pile that is in");
    }

    [TestCase(-10f, 420f, 30f, 0f, TestName = "Progress_BeforeTheDay")]
    [TestCase(0f, 420f, 30f, 0f, TestName = "Progress_AtTheOpeningHour")]
    [TestCase(29f, 420f, 30f, 0f, TestName = "Progress_BeforeTheFirstDelivery")]
    [TestCase(30f, 420f, 30f, 30f / 420f, TestName = "Progress_FirstDelivery")]
    [TestCase(59f, 420f, 30f, 30f / 420f, TestName = "Progress_HoldsUntilTheNextIsDue")]
    [TestCase(420f, 420f, 30f, 1f, TestName = "Progress_WhenTheNightBegins")]
    [TestCase(600f, 420f, 30f, 1f, TestName = "Progress_IntoTheNight")]
    [TestCase(210f, 420f, 0f, 0.5f, TestName = "Progress_WithoutARateIsSmooth")]
    [TestCase(100f, 0f, 30f, 1f, TestName = "Progress_WithoutANightAhead")]
    public void Progress_FollowsTheDayInWholeDeliveries(float elapsed, float night, float every, float expected)
    {
        Assert.AreEqual(expected, PostalDelivery.Progress(elapsed, night, every), 0.0001f);
    }
}
