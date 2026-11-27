using NUnit.Framework;
using PoliticalShift;
using PoliticalShift.BallotMiniGame;
using PoliticalShift.Counting;

/**
 * The record of a ballot box (#3543). A box that nobody has opened has an EMPTY record, and an
 * empty record is not a forged one - it is no record at all.
 *
 * This cost a whole election once: an honest poll worker writes no record (CountingCentre
 * .CloseByHelper returns early for HelperRole.Honest), so his box kept its empty piles. The old
 * IsManipulated only compared the piles against the sealed truth, so "empty" read as "forged",
 * and the box was handed in as its record said - zero votes. A measured night had 115 ballots
 * cast and 27 counted; the other 88 were thrown away by that one comparison.
 */
public class UrnRecordTests
{
    private static Urn BoxOf(int red, int blue, int invalid)
    {
        var ballots = new System.Collections.Generic.List<int>();
        for (int i = 0; i < red; i++) { ballots.Add((int)Party.Red); }
        for (int i = 0; i < blue; i++) { ballots.Add((int)Party.Blue); }
        for (int i = 0; i < invalid; i++) { ballots.Add(CountingBatch.Invalid); }
        return new Urn(1, ballots);
    }

    private static void File(Urn urn, int option, int count)
    {
        for (int i = 0; i < count; i++)
        {
            urn.File(option);
        }
    }

    [Test]
    public void AnUnopenedBox_HasNoRecord_AndIsNotManipulated()
    {
        Urn urn = BoxOf(4, 5, 1);

        Assert.IsFalse(urn.HasRecord, "nobody put a single ballot on a pile");
        Assert.IsFalse(urn.IsManipulated, "an empty record is no record, not a forged one");
    }

    [Test]
    public void AnEmptyBox_IsNeverManipulated()
    {
        Urn urn = BoxOf(0, 0, 0);

        Assert.IsFalse(urn.HasRecord);
        Assert.IsFalse(urn.IsManipulated);
    }

    [Test]
    public void SortedTruthfully_IsARecord_ButNotManipulated()
    {
        Urn urn = BoxOf(4, 5, 1);
        File(urn, (int)Party.Red, 4);
        File(urn, (int)Party.Blue, 5);
        File(urn, CountingBatch.Invalid, 1);

        Assert.IsTrue(urn.HasRecord);
        Assert.IsFalse(urn.IsManipulated, "the record says exactly what the box held");
    }

    [Test]
    public void ARecordThatDisagreesWithTheBox_IsManipulated()
    {
        Urn urn = BoxOf(4, 5, 1);
        File(urn, (int)Party.Red, 7);
        File(urn, (int)Party.Blue, 2);
        File(urn, CountingBatch.Invalid, 1);

        Assert.IsTrue(urn.HasRecord);
        Assert.IsTrue(urn.IsManipulated);
    }
}
