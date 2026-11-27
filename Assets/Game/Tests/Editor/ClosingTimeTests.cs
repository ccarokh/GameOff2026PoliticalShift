using NUnit.Framework;
using PoliticalShift.Voters;

/**
 * Closing time (#3515): when the voting window closes every voter still in the building
 * leaves at once - in the queue, on the way to a booth, in a booth, fighting. Knocked-out
 * voters run out once they are up again; voters on their way out go on as they are.
 */
public class ClosingTimeTests
{
    [TestCase(VoterState.Waiting)]
    [TestCase(VoterState.WalkingToBooth)]
    [TestCase(VoterState.Voting)]
    [TestCase(VoterState.Fighting)]
    public void EveryoneStillInside_IsSentOut(VoterState state)
    {
        Assert.IsTrue(ClosingTime.SendsOut(state));
    }

    [TestCase(VoterState.Leaving)]
    [TestCase(VoterState.Fleeing)]
    public void OnTheWayOutAlready_GoesOnAsBefore(VoterState state)
    {
        Assert.IsFalse(ClosingTime.SendsOut(state));
    }

    [Test]
    public void KnockedOut_StaysDown_AndRunsOutWhenUp()
    {
        // Sending a lying voter out would stand it up at once; it flees after the knock-out anyway.
        Assert.IsFalse(ClosingTime.SendsOut(VoterState.KnockedOut));
    }

    [Test]
    public void EveryStateIsDecided()
    {
        foreach (VoterState state in System.Enum.GetValues(typeof(VoterState)))
        {
            bool expected = state != VoterState.Leaving && state != VoterState.Fleeing && state != VoterState.KnockedOut;
            Assert.AreEqual(expected, ClosingTime.SendsOut(state), state.ToString());
        }
    }

    [Test]
    public void NoVoters_NothingHappens()
    {
        Assert.AreEqual(0, ClosingTime.SendAllOut(null));
        Assert.AreEqual(0, ClosingTime.SendAllOut(new VoterNpc[] { null }));
    }
}
