using NUnit.Framework;
using PoliticalShift.Voters;

public class DoorScheduleTests
{
    [TestCase(true, true, false)]
    [TestCase(true, false, false)]
    [TestCase(false, true, false)]
    [TestCase(false, false, true)]
    public void LocksOnlyAfterTheClosing_OnceNoVoterNeedsTheRoom(bool windowOpen, bool votersNeedRoom, bool locked)
    {
        Assert.AreEqual(locked, DoorSchedule.ShouldLock(windowOpen, votersNeedRoom));
    }

    [TestCase(VoterState.Waiting, false, true)]
    [TestCase(VoterState.WalkingToBooth, false, true)]
    [TestCase(VoterState.Voting, true, true)]
    [TestCase(VoterState.Leaving, true, true)]
    [TestCase(VoterState.Leaving, false, false)]
    [TestCase(VoterState.Fleeing, false, false)]
    [TestCase(VoterState.KnockedOut, true, false)]
    public void VoterNeedsTheRoom_UntilOutOfIt(VoterState state, bool inside, bool needs)
    {
        Assert.AreEqual(needs, DoorSchedule.NeedsRoom(state, inside));
    }
}
