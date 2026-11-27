using System.Linq;
using NUnit.Framework;
using PoliticalShift.BallotMiniGame;
using PoliticalShift.Counting;
using PoliticalShift.EndScreen;

/**
 * The rules of the counting night (#3428): counting a ballot box (CountingBatch, Urn),
 * packing the votes into boxes with spoiled ballots (UrnPacker), the invalid limit and the
 * recount (Urn), the suspicion of an election (SuspicionState) and losing the election when
 * arrested (ElectionResult).
 */
public class CountingNightTests
{
    private const int Red = (int)Party.Red;
    private const int Blue = (int)Party.Blue;

    private static void CountAll(CountingBatch batch)
    {
        while (batch.TryTakeNext(out int ballot))
        {
            batch.File(ballot);
        }
    }

    [Test]
    public void HonestCount_MatchesTarget_AndCloses()
    {
        var batch = new CountingBatch(new[] { Red, Blue, Blue, CountingBatch.Invalid });
        CountAll(batch);

        Assert.AreEqual(4, batch.Target);
        Assert.AreEqual(4, batch.Counted);
        Assert.AreEqual(1, batch.Pile(Red));
        Assert.AreEqual(2, batch.Pile(Blue));
        Assert.AreEqual(1, batch.InvalidPile);
        Assert.IsTrue(batch.TryClose());
        Assert.IsTrue(batch.IsClosed);
    }

    [Test]
    public void CannotSign_WhileBallotsAreLeft()
    {
        var batch = new CountingBatch(new[] { Red, Blue });
        batch.TryTakeNext(out int ballot);
        batch.File(ballot);

        Assert.IsFalse(batch.CanClose);
        Assert.IsFalse(batch.TryClose());
    }

    [Test]
    public void PutBack_ComesNextAgain()
    {
        var batch = new CountingBatch(new[] { Blue, Red });
        batch.TryTakeNext(out int ballot);
        batch.PutBack(ballot);
        batch.TryTakeNext(out int again);

        Assert.AreEqual(ballot, again);
        Assert.AreEqual(1, batch.Remaining);
    }

    [Test]
    public void ClosedBatch_TakesNothingMore()
    {
        var batch = new CountingBatch(new[] { Red });
        CountAll(batch);
        batch.TryClose();
        batch.File(Red);

        Assert.AreEqual(1, batch.Counted);
        Assert.IsFalse(batch.TryTakeNext(out _));
    }

    [Test]
    public void CountNow_AddsWhatIsStillInTheBox()
    {
        var batch = new CountingBatch(new[] { Red, Red, Blue });
        batch.TryTakeNext(out int ballot);
        batch.File(ballot);

        Assert.AreEqual(2, batch.CountNow(Red));
        Assert.AreEqual(1, batch.CountNow(Blue));
    }

    [Test]
    public void UnknownOption_CountsAsInvalid()
    {
        var batch = new CountingBatch(new[] { 7 });
        CountAll(batch);

        Assert.AreEqual(1, batch.InvalidPile);
    }

    [Test]
    public void Pack_FewestBoxes_FilledEvenly()
    {
        var urns = UrnPacker.Pack(12, 9, 2, 10, new System.Random(3), 5);

        CollectionAssert.AreEqual(new[] { 8, 8, 7 }, urns.Select(u => u.Target).ToArray());
        CollectionAssert.AreEqual(new[] { 5, 6, 7 }, urns.Select(u => u.Id).ToArray());
        Assert.AreEqual(12, urns.Sum(u => u.TrueRed));
        Assert.AreEqual(9, urns.Sum(u => u.TrueBlue));
        Assert.AreEqual(2, urns.Sum(u => u.TrueInvalid));
    }

    [Test]
    public void Pack_Nothing_NoBoxes()
    {
        Assert.IsEmpty(UrnPacker.Pack(0, 0, 0, 10, new System.Random(1)));
    }

    [Test]
    public void Swing_CountsGainedAndRemovedVotes()
    {
        var urn = new Urn(1, new[] { Red, Blue, Blue });
        // One blue ballot struck through (invalid), one blue re-crossed for red.
        urn.TryTakeNext(out int first);
        urn.File(CountingBatch.Invalid, first);
        urn.TryTakeNext(out int second);
        urn.File(Red, second);
        urn.TryTakeNext(out int last);
        urn.File(last, last);

        Assert.IsTrue(urn.CanClose);
        Assert.AreEqual(3, urn.Swing(Party.Red), "red +1, blue -2");
        Assert.AreEqual(-3, urn.Swing(Party.Blue), "blue -2, red +1");
        Assert.AreEqual(2, urn.Changed);
        Assert.IsTrue(urn.IsManipulated);
    }

    [Test]
    public void HonestCount_IsNotManipulated_NothingChanged()
    {
        var urn = new Urn(1, new[] { Red, Blue, CountingBatch.Invalid, CountingBatch.Invalid, CountingBatch.Invalid });
        while (urn.TryTakeNext(out int ballot))
        {
            urn.File(ballot, ballot);
        }

        Assert.IsFalse(urn.IsManipulated);
        Assert.AreEqual(0, urn.Changed);
    }

    [Test]
    public void EveryBallotStruckInvalid_IsOneVoteOfLeadEach_AndNothingCapsIt()
    {
        // #3574: the table has no ceiling of invalid ballots any more. A whole box of the
        // opponent's can go onto the invalid pile; what it costs is the time, not a recount.
        var urn = new Urn(1, new[] { Blue, Blue, Blue, Blue });
        while (urn.TryTakeNext(out int ballot))
        {
            urn.File(CountingBatch.Invalid, ballot);
        }

        Assert.IsTrue(urn.CanClose, "a box of nothing but invalid ballots can be signed");
        Assert.AreEqual(4, urn.InvalidPile);
        Assert.AreEqual(4, urn.Swing(Party.Red), "four votes taken off blue");
        Assert.IsTrue(urn.IsManipulated, "a recount would still find it - only nobody recounts it");
    }

    [Test]
    public void ChangedBack_SwingZero_ButPilesMatchAgain()
    {
        // Red re-crossed for blue and blue re-crossed for red: the piles add up, nothing to find.
        var urn = new Urn(1, new[] { Red, Blue });
        urn.TryTakeNext(out int first);
        urn.File(first == Red ? Blue : Red, first);
        urn.TryTakeNext(out int second);
        urn.File(second == Red ? Blue : Red, second);

        Assert.AreEqual(0, urn.Swing(Party.Red));
        Assert.IsFalse(urn.IsManipulated);
        Assert.AreEqual(2, urn.Changed);
    }

    [Test]
    public void Pack_SpoilsAboutTheShare_AndKeepsTheTotal()
    {
        var urns = UrnPacker.Pack(600, 400, 0, 10, new System.Random(7), 1, 0.08f);

        int invalid = urns.Sum(u => u.TrueInvalid);
        Assert.AreEqual(1000, urns.Sum(u => u.Target));
        Assert.AreEqual(1000, urns.Sum(u => u.TrueRed + u.TrueBlue + u.TrueInvalid));
        Assert.That(invalid, Is.InRange(50, 110), "about 8 % of 1000");
    }

    [Test]
    public void Pack_WithoutSpoiling_KeepsEveryVote()
    {
        var urns = UrnPacker.Pack(30, 20, 1, 10, new System.Random(2), 1, 0f);

        Assert.AreEqual(30, urns.Sum(u => u.TrueRed));
        Assert.AreEqual(20, urns.Sum(u => u.TrueBlue));
        Assert.AreEqual(1, urns.Sum(u => u.TrueInvalid));
    }

    [Test]
    public void HonestCount_HasNoSwing()
    {
        var urn = new Urn(1, new[] { Red, Blue, CountingBatch.Invalid });
        CountAll(urn);

        Assert.AreEqual(0, urn.Swing(Party.Red));
    }

    [TestCase(0f)]
    [TestCase(0.5f)]
    [TestCase(1f)]
    public void SpoiledBallot_CrossWithScribble_IsInvalid(float variation)
    {
        var paint = new BallotPaintSurface();
        var settings = new BallotValidationSettings();
        float brush = new BallotFeelSettings().brushRadiusPx;
        BallotMarks.PaintCross(paint, 0, brush);
        Assert.IsTrue(BallotValidator.Evaluate(paint, settings).IsValid, "the cross alone counts");

        BallotMarks.PaintScribble(paint, brush, variation);
        BallotResult result = BallotValidator.Evaluate(paint, settings);
        paint.Dispose();

        Assert.IsFalse(result.IsValid);
        Assert.AreEqual(BallotVerdict.Scribble, result.verdict);
    }

    [Test]
    public void Suspicion_MaxesOnce_AtHundred()
    {
        var suspicion = new SuspicionState();
        int maxed = 0;
        suspicion.Maxed += () => maxed++;

        suspicion.Add(35);
        suspicion.Add(35);
        Assert.IsFalse(suspicion.IsMaxed);
        suspicion.Add(35);
        suspicion.Add(35);

        Assert.AreEqual(SuspicionState.Max, suspicion.Value);
        Assert.AreEqual(1, maxed);
    }

    [Test]
    public void Suspicion_Reset_StartsAtZero()
    {
        var suspicion = new SuspicionState();
        suspicion.Add(70);
        suspicion.Reset();

        Assert.AreEqual(0, suspicion.Value);
        Assert.AreEqual(0f, suspicion.Fraction);
    }

    [Test]
    public void NightVotes_PayLikeBoothVotes_OnlyGains()
    {
        var stats = new ElectionStats();
        stats.Reset(10);
        stats.RecordNightVotes(4, 2);
        stats.RecordNightVotes(-3, 2);

        Assert.AreEqual(4, stats.NightVotes);
        Assert.AreEqual(8, stats.Earned);
        Assert.AreEqual(18, stats.EndMoney);
    }

    [Test]
    public void Arrested_LosesEvenWithMoreVotes_WithoutBonus()
    {
        ElectionResult result = ElectionResult.Evaluate(300, 100, Party.Red, 40, 50, true);

        Assert.AreEqual(ElectionOutcome.Lost, result.Outcome);
        Assert.IsTrue(result.Arrested);
        Assert.AreEqual(0, result.Bonus);
    }
}
