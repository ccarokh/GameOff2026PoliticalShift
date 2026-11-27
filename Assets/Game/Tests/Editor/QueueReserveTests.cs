using NUnit.Framework;
using PoliticalShift.Automation;
using PoliticalShift.Voters;

/**
 * The places the queue inside holds for the player's complices (#3588): only for men who
 * really come back to it, never the whole queue - and the line outside comes in as soon as
 * there is room for it. Played with the rules and the queue as VoterSpawner and AccompliceCrew
 * use them: five places inside, nine outside, a payroll of two.
 */
public class QueueReserveTests
{
    private const int Places = 5;
    private const int OutsidePlaces = 9;
    private const int Payroll = 2;

    [TestCase(5, 2, 2)]
    [TestCase(5, 0, 0)]
    [TestCase(5, -3, 0)]
    [TestCase(5, 9, 4)]
    [TestCase(1, 1, 0)]
    [TestCase(0, 2, 0)]
    public void HeldPlaces_NeverTheWholeQueue(int capacity, int reserve, int expected)
    {
        Assert.AreEqual(expected, VoterRules.HeldPlaces(capacity, reserve));
    }

    [TestCase(3, 5, 2, true)]
    [TestCase(2, 5, 2, false)]
    [TestCase(4, 5, 0, false)]
    [TestCase(5, 5, 0, true)]
    [TestCase(3, 5, 99, true)]
    [TestCase(0, 5, 99, false)]
    public void QueueFullForVoters_PlacesMinusTheHeldOnes(int count, int capacity, int reserve, bool full)
    {
        Assert.AreEqual(full, VoterRules.QueueFullForVoters(count, capacity, reserve));
    }

    [Test]
    public void APlaceIsHeld_OnlyForAManComingBack()
    {
        Assert.IsTrue(AccompliceRules.NeedsQueuePlace(false, true, false, 1), "at the mirror with a visit left");
        Assert.IsFalse(AccompliceRules.NeedsQueuePlace(true, false, false, 2), "standing in the queue already");
        Assert.IsFalse(AccompliceRules.NeedsQueuePlace(false, false, false, 2), "on his way to a booth or voting in it");
        Assert.IsFalse(AccompliceRules.NeedsQueuePlace(false, true, false, 0), "costumes used up: he goes home");
        Assert.IsFalse(AccompliceRules.NeedsQueuePlace(false, true, true, 2), "caught at a check: out for today");
    }

    [TestCase(2, 0, 0, 2)]
    [TestCase(2, 1, 0, 1)]
    [TestCase(2, 2, 0, 0)]
    [TestCase(2, 2, 1, 1)]
    [TestCase(2, 1, 2, 2)]
    [TestCase(0, 0, 0, 0)]
    [TestCase(1, 3, 0, 0)]
    public void QueueReserve_ComingBackPlusNotHiredYet_NeverMoreThanThePayroll(int payroll, int hired, int comingBack, int expected)
    {
        Assert.AreEqual(expected, AccompliceRules.QueueReserve(payroll, hired, comingBack));
    }

    /// <summary>
    /// The case of the bug: both complices are in the booths, the corridor is nearly empty and
    /// the line outside stands at the door. Before, both of their places stayed held while they
    /// voted; now nobody is held for them and the line comes in until the queue is full.
    /// </summary>
    [Test]
    public void ComplicesInTheBooths_TheLineOutsideComesIn_UntilTheQueueIsFull()
    {
        var inside = new VoterQueue<string>(Places);
        var outside = new VoterQueue<string>(OutsidePlaces);
        inside.Enqueue("ordinary");
        for (int i = 0; i < OutsidePlaces; i++)
        {
            outside.Enqueue("outside " + i);
        }

        // Hired both, both voting: nobody comes back to the queue right now.
        int reserve = AccompliceRules.QueueReserve(Payroll, Payroll, ComingBack(
            (inQueue: false, comingBack: false, runsLeft: 2),
            (inQueue: false, comingBack: false, runsLeft: 1)));
        Assert.AreEqual(0, reserve, "no place held for men in the booths");

        int cameIn = LetIn(inside, outside, reserve);

        Assert.AreEqual(4, cameIn, "the line outside fills the empty places");
        Assert.AreEqual(Places, inside.Count);
        Assert.AreEqual(OutsidePlaces - 4, outside.Count);
    }

    /// <summary>Whatever the crew asks for, one place inside always stays for the line outside.</summary>
    [Test]
    public void EmptyQueueInside_EvenAWrongReserve_NeverStopsTheLineOutside()
    {
        var inside = new VoterQueue<string>(Places);
        var outside = new VoterQueue<string>(OutsidePlaces);
        outside.Enqueue("outside");

        Assert.AreEqual(1, LetIn(inside, outside, 99));
        Assert.AreEqual(1, inside.Count);
        Assert.IsTrue(outside.IsEmpty);
    }

    /// <summary>
    /// The goal of the reserve stays (#3504): the queue starts full at the opening, and still
    /// both complices get in - the ordinary voters leave their places to them as the front goes
    /// to the booths.
    /// </summary>
    [Test]
    public void AtTheOpening_BothComplicesFindAPlace_TheLineOutsideWaitsForThem()
    {
        var inside = new VoterQueue<string>(Places);
        var outside = new VoterQueue<string>(OutsidePlaces);
        for (int i = 0; i < Places; i++)
        {
            inside.Enqueue("ordinary " + i);
        }

        for (int i = 0; i < 4; i++)
        {
            outside.Enqueue("outside " + i);
        }

        int hired = 0;
        for (int step = 0; step < 10 && hired < Payroll; step++)
        {
            inside.Dequeue(); // the front goes to a booth
            int reserve = AccompliceRules.QueueReserve(Payroll, hired, 0);
            LetIn(inside, outside, reserve);
            if (!inside.IsFull) // AccompliceCrew.Hire -> VoterSpawner.SpawnAccomplice
            {
                inside.Enqueue("complice " + hired);
                hired++;
            }
        }

        Assert.AreEqual(Payroll, hired, "both are hired within the first booth visits");
        Assert.IsTrue(inside.Contains("complice 0") && inside.Contains("complice 1"));
    }

    /// <summary>A complice back from the mirror finds the place held for him, not taken by the line outside.</summary>
    [Test]
    public void BackFromTheMirror_HisPlaceIsHeld()
    {
        var inside = new VoterQueue<string>(Places);
        var outside = new VoterQueue<string>(OutsidePlaces);
        for (int i = 0; i < Places; i++)
        {
            inside.Enqueue("ordinary " + i);
        }

        for (int i = 0; i < 6; i++)
        {
            outside.Enqueue("outside " + i);
        }

        // One complice at the mirror with a visit left, the other one voting.
        int reserve = AccompliceRules.QueueReserve(Payroll, Payroll, ComingBack(
            (inQueue: false, comingBack: true, runsLeft: 1),
            (inQueue: false, comingBack: false, runsLeft: 1)));
        Assert.AreEqual(1, reserve);

        inside.Dequeue(); // the front goes to a booth
        Assert.AreEqual(0, LetIn(inside, outside, reserve), "the line outside leaves his place to him");
        Assert.IsFalse(inside.IsFull, "VoterSpawner.TryRejoinQueue has a place for him");
    }

    private static int ComingBack(params (bool inQueue, bool comingBack, int runsLeft)[] crew)
    {
        int count = 0;
        foreach ((bool inQueue, bool comingBack, int runsLeft) in crew)
        {
            if (AccompliceRules.NeedsQueuePlace(inQueue, comingBack, false, runsLeft))
            {
                count++;
            }
        }

        return count;
    }

    /// <summary>VoterSpawner.LetOneIn, as often as it lets somebody in: the front outside into the queue.</summary>
    private static int LetIn(VoterQueue<string> inside, VoterQueue<string> outside, int reserve)
    {
        int count = 0;
        while (!outside.IsEmpty && !VoterRules.QueueFullForVoters(inside.Count, inside.Capacity, reserve))
        {
            inside.Enqueue(outside.Dequeue());
            count++;
        }

        return count;
    }
}
