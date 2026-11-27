using NUnit.Framework;
using PoliticalShift.Voters;

public class VoterStateMachineTests
{
    [Test]
    public void StartsWalkingToBooth()
    {
        Assert.AreEqual(VoterState.WalkingToBooth, new VoterStateMachine().State);
    }

    [Test]
    public void TryChange_ToSameState_ReturnsFalseAndRaisesNothing()
    {
        var machine = new VoterStateMachine();
        bool raised = false;
        machine.Changed += (_, _) => raised = true;

        Assert.IsFalse(machine.TryChange(VoterState.WalkingToBooth));
        Assert.IsFalse(raised);
    }

    [Test]
    public void TryChange_RaisesChangedWithPreviousAndCurrent()
    {
        var machine = new VoterStateMachine();
        VoterState previous = default, current = default;
        machine.Changed += (p, c) =>
        {
            previous = p;
            current = c;
        };

        Assert.IsTrue(machine.TryChange(VoterState.Voting));
        Assert.AreEqual(VoterState.WalkingToBooth, previous);
        Assert.AreEqual(VoterState.Voting, current);
        Assert.AreEqual(VoterState.Voting, machine.State);
    }

    [TestCase(VoterState.WalkingToBooth, true)]
    [TestCase(VoterState.Leaving, false)]
    [TestCase(VoterState.Fleeing, false)]
    [TestCase(VoterState.KnockedOut, false)]
    [TestCase(VoterState.Fighting, false)]
    public void Voting_OnlyAfterWalkingToBooth(VoterState from, bool allowed)
    {
        Assert.AreEqual(allowed, VoterStateMachine.CanChange(from, VoterState.Voting));
    }

    [TestCase(VoterState.Leaving)]
    [TestCase(VoterState.Fleeing)]
    public void HeadingOut_NeverWalksBackToBooth(VoterState from)
    {
        var machine = new VoterStateMachine(from);

        Assert.IsFalse(machine.TryChange(VoterState.WalkingToBooth));
        Assert.IsFalse(machine.TryChange(VoterState.Voting));
        Assert.AreEqual(from, machine.State);
    }

    [Test]
    public void Waiting_CanGoToABooth_ButNotStraightToVoting()
    {
        var machine = new VoterStateMachine(VoterState.Waiting);

        Assert.IsFalse(VoterStateMachine.CanChange(VoterState.Waiting, VoterState.Voting));
        Assert.IsTrue(machine.TryChange(VoterState.WalkingToBooth));
    }

    [TestCase(VoterState.Leaving)]
    [TestCase(VoterState.Fleeing)]
    public void HeadingOut_NeverQueuesUpAgain(VoterState from)
    {
        Assert.IsFalse(VoterStateMachine.CanChange(from, VoterState.Waiting));
    }

    [Test]
    public void Leaving_CanTurnIntoFleeing()
    {
        var machine = new VoterStateMachine(VoterState.Leaving);

        Assert.IsTrue(machine.TryChange(VoterState.Fleeing));
    }

    [TestCase(VoterState.WalkingToBooth)]
    [TestCase(VoterState.Voting)]
    [TestCase(VoterState.Leaving)]
    [TestCase(VoterState.Fleeing)]
    [TestCase(VoterState.Fighting)]
    public void CanBeKnockedOutFromAnyOtherState(VoterState from)
    {
        Assert.IsTrue(VoterStateMachine.CanChange(from, VoterState.KnockedOut));
    }

    [TestCase(VoterState.WalkingToBooth, true)]
    [TestCase(VoterState.Voting, false)]
    [TestCase(VoterState.Leaving, true)]
    [TestCase(VoterState.Fleeing, true)]
    [TestCase(VoterState.KnockedOut, false)]
    [TestCase(VoterState.Fighting, false)]
    [TestCase(VoterState.Waiting, true)]
    public void IsMoving(VoterState state, bool moving)
    {
        Assert.AreEqual(moving, VoterStateMachine.IsMoving(state));
    }

    [TestCase(VoterState.Leaving, true)]
    [TestCase(VoterState.Fleeing, true)]
    [TestCase(VoterState.WalkingToBooth, false)]
    [TestCase(VoterState.Voting, false)]
    public void IsHeadingOut(VoterState state, bool headingOut)
    {
        Assert.AreEqual(headingOut, VoterStateMachine.IsHeadingOut(state));
    }

    [Test]
    public void SpeedFor_FleeSpeedOnlyWhileFleeing()
    {
        Assert.AreEqual(3.5f, VoterStateMachine.SpeedFor(VoterState.Fleeing, 1.4f, 3.5f));
        Assert.AreEqual(1.4f, VoterStateMachine.SpeedFor(VoterState.Leaving, 1.4f, 3.5f));
        Assert.AreEqual(1.4f, VoterStateMachine.SpeedFor(VoterState.WalkingToBooth, 1.4f, 3.5f));
    }

    [Test]
    public void HasArrived_WaitsForPathAndStoppingDistance()
    {
        Assert.IsFalse(VoterNpc.HasArrived(true, 0f, 0.1f), "path still pending");
        Assert.IsFalse(VoterNpc.HasArrived(false, 1f, 0.1f), "still 1 m away");
        Assert.IsFalse(VoterNpc.HasArrived(false, float.PositiveInfinity, 0.1f), "distance unknown");
        Assert.IsTrue(VoterNpc.HasArrived(false, 0.1f, 0.1f));
        Assert.IsTrue(VoterNpc.HasArrived(false, 0f, 0.1f));
    }
}
