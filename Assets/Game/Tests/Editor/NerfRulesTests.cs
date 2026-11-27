using NUnit.Framework;
using PoliticalShift.Characters;
using PoliticalShift.Voters;

/**
 * A foam dart hit (#3550): a voter is nerfed and walks home - no KO -, a nerfed one doesn't
 * react again, one lying knocked out neither; one already on its way out just carries on.
 */
public class NerfRulesTests
{
    [TestCase(VoterState.Waiting)]
    [TestCase(VoterState.WalkingToBooth)]
    [TestCase(VoterState.Voting)]
    [TestCase(VoterState.Fighting)]
    [TestCase(VoterState.Leaving)]
    public void NotYetNerfed_IsNerfed_NeverKnockedOut(VoterState state)
    {
        HitReaction reaction = NerfRules.ReactionTo(false, state);

        Assert.AreEqual(HitReaction.Nerfed, reaction);
        Assert.AreNotEqual(HitReaction.KnockOut, reaction);
    }

    [TestCase(VoterState.Waiting)]
    [TestCase(VoterState.Leaving)]
    public void Nerfed_DoesNotReactAgain(VoterState state)
    {
        Assert.AreEqual(HitReaction.Ignored, NerfRules.ReactionTo(true, state));
    }

    [Test]
    public void KnockedOut_IsIgnored()
    {
        Assert.AreEqual(HitReaction.Ignored, NerfRules.ReactionTo(false, VoterState.KnockedOut));
    }

    [TestCase(VoterState.Waiting)]
    [TestCase(VoterState.WalkingToBooth)]
    [TestCase(VoterState.Voting)]
    [TestCase(VoterState.Fighting)]
    public void Hit_WalksHome(VoterState state)
    {
        Assert.IsTrue(NerfRules.GoesHome(state));
        Assert.IsTrue(VoterStateMachine.CanChange(state, VoterState.Leaving));
    }

    [TestCase(VoterState.Leaving)]
    [TestCase(VoterState.Fleeing)]
    [TestCase(VoterState.KnockedOut)]
    public void OnTheWayOutOrDown_StaysAsItIs(VoterState state)
    {
        Assert.IsFalse(NerfRules.GoesHome(state));
    }

    [Test]
    public void LeavingUnvoted_LooksAnnoyed()
    {
        // The face of a nerfed voter on its way home (VoterMood adds NerfedSeconds of annoyance on top).
        Assert.AreEqual(Expression.Annoyed, VoterMoodRules.ForState(VoterState.Leaving, false, 0f));
    }
}
