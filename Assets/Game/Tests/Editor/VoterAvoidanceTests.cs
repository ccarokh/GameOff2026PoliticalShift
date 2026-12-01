using NUnit.Framework;
using PoliticalShift.Voters;

/**
 * Voters keep out of each other's way (#3587): a voter standing - in the queue, at a booth, held,
 * flinching - is the most important for avoidance, so voters walking past steer round it instead
 * of shoving it out of its place; walking, each keeps a priority of its own, so two meeting still
 * settle who steps aside.
 */
public class VoterAvoidanceTests
{
    [Test]
    public void AStandingVoter_IsTheMostImportant_NobodyWalksThroughIt()
    {
        Assert.AreEqual(0, VoterAvoidance.StandingPriority, "0 is Unity's most important");
        for (int own = 0; own < 100; own += 7)
        {
            Assert.AreEqual(VoterAvoidance.StandingPriority, VoterAvoidance.PriorityFor(true, own));
            Assert.Greater(VoterAvoidance.PriorityFor(false, own), VoterAvoidance.StandingPriority, "walking, it gives way to the ones standing");
        }
    }

    [Test]
    public void Walking_EachHasItsOwnPriority_SoTwoMeetingSettleWhoStepsAside()
    {
        int low = VoterAvoidance.RollWalkingPriority(0f);
        int high = VoterAvoidance.RollWalkingPriority(0.999f);
        Assert.AreEqual(VoterAvoidance.WalkingPriorities.x, low);
        Assert.AreEqual(VoterAvoidance.WalkingPriorities.y - 1, high);
        Assert.AreNotEqual(VoterAvoidance.RollWalkingPriority(0.2f), VoterAvoidance.RollWalkingPriority(0.8f), "not all the same: equal priorities ran into deadlocks");
        Assert.AreEqual(VoterAvoidance.RollWalkingPriority(0.5f), VoterAvoidance.PriorityFor(false, VoterAvoidance.RollWalkingPriority(0.5f)));
    }

    [TestCase(false, false, true)]
    [TestCase(false, true, true)]
    [TestCase(true, true, true)]
    [TestCase(true, false, false)]
    public void ItStands_WithNowhereToGo_OrHeldWhereItIs(bool hasDestination, bool stopped, bool standing)
    {
        Assert.AreEqual(standing, VoterAvoidance.IsStanding(hasDestination, stopped));
    }

    [Test]
    public void ItKeepsSomeRoom_ButNotSoMuchTheQueueComesApart()
    {
        Assert.Greater(VoterAvoidance.Margin, 0.05f, "more room than before");
        // The widest voters (0.7 m) with the margin still fit the queue's places 1.2 m apart.
        Assert.Less(VoterBodySize.Default.Width.y + 2f * VoterAvoidance.Margin, 1.2f);
    }
}
