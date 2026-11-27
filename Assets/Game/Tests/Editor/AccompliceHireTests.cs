using NUnit.Framework;
using PoliticalShift.Automation;

/**
 * Complices bought while the station is open (#3608): they are hired the same day, and the
 * queue holds places only for men who really are still to come - never for a payroll of zero.
 * Played frame by frame with the rules AccompliceCrew asks every frame.
 */
public class AccompliceHireTests
{
    [Test]
    public void BoughtInTheMiddleOfTheDay_TheyAreHiredAndTheReserveEmptiesAgain()
    {
        // The station opens with nobody on the payroll: nothing to hire, no place held.
        int payroll = AccompliceRules.Count(0);
        int hired = 0;
        Assert.AreEqual(0, AccompliceRules.StillToHire(payroll, hired), "opening, payroll 0");
        Assert.AreEqual(0, AccompliceRules.QueueReserve(payroll, hired, 0), "opening, payroll 0");

        // The player buys two at noon: the next frame they are still to hire, and the queue
        // holds their places until they come in.
        payroll = AccompliceRules.Count(2);
        Assert.AreEqual(2, AccompliceRules.StillToHire(payroll, hired), "after the purchase");
        Assert.AreEqual(2, AccompliceRules.QueueReserve(payroll, hired, 0), "after the purchase");

        // One gets a place, then the other: each one in frees his held place.
        hired++;
        Assert.AreEqual(1, AccompliceRules.StillToHire(payroll, hired));
        Assert.AreEqual(1, AccompliceRules.QueueReserve(payroll, hired, 0));
        hired++;
        Assert.AreEqual(0, AccompliceRules.StillToHire(payroll, hired), "both hired");
        Assert.AreEqual(0, AccompliceRules.QueueReserve(payroll, hired, 0), "both standing in the queue");
    }

    [Test]
    public void ABiggerPayrollLaterInTheDay_HiresOnlyTheNewMan()
    {
        Assert.AreEqual(0, AccompliceRules.StillToHire(AccompliceRules.Count(1), 1), "the first one came at the opening");
        Assert.AreEqual(1, AccompliceRules.StillToHire(AccompliceRules.Count(2), 1), "the second one is bought");
    }

    [TestCase(0, 0)]
    [TestCase(0, 2)]
    [TestCase(2, 0)]
    [TestCase(3, 5)]
    public void APayrollOfZero_HoldsNoPlace(int hired, int comingBack)
    {
        Assert.AreEqual(0, AccompliceRules.QueueReserve(0, hired, comingBack));
        Assert.AreEqual(0, AccompliceRules.StillToHire(0, hired));
    }

    [TestCase(2, -1, 2)]
    [TestCase(-2, 0, 0)]
    [TestCase(1, 3, 0)]
    public void StillToHire_NeverBelowZero_NeverMoreThanThePayroll(int payroll, int hired, int expected)
    {
        Assert.AreEqual(expected, AccompliceRules.StillToHire(payroll, hired));
    }

    [Test]
    public void ChecksOfAManHiredAtTheOpening_AreTheWholeDayAsBefore()
    {
        for (int count = 1; count <= 2; count++)
        {
            for (int i = 0; i < count; i++)
            {
                Assert.AreEqual(AccompliceRules.ControlAt(i, count, 0.37f),
                    AccompliceRules.ControlAt(i, count, 0.37f, 0f), 1e-6f, $"check {i} of {count}");
            }
        }
    }

    [TestCase(0.6f)]
    [TestCase(0.95f)]
    public void ChecksOfAManHiredLate_FallAfterHeCameIn_InTheirOwnWindows(float from)
    {
        float first = AccompliceRules.ControlAt(0, 2, 0.99f, from);
        float second = AccompliceRules.ControlAt(1, 2, 0f, from);
        Assert.Greater(AccompliceRules.ControlAt(0, 2, 0f, from), from, "not at the door");
        Assert.Less(first, second, "two checks, two moments");
        Assert.Less(AccompliceRules.ControlAt(1, 2, 1f, from), 1f, "before the closing");
    }
}
