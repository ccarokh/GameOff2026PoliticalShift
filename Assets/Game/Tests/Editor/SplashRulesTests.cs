using NUnit.Framework;
using PoliticalShift.Voters;

/**
 * A squirt of the water pistol (#3548): a dry voter gets soaked and walks home, a wet one
 * doesn't react again, one lying knocked out neither; one already on its way out just
 * gets wet.
 */
public class SplashRulesTests
{
    [TestCase(VoterState.Waiting)]
    [TestCase(VoterState.WalkingToBooth)]
    [TestCase(VoterState.Voting)]
    [TestCase(VoterState.Fighting)]
    [TestCase(VoterState.Leaving)]
    [TestCase(VoterState.Fleeing)]
    public void Dry_IsSoaked(VoterState state)
    {
        Assert.AreEqual(HitReaction.Soaked, SplashRules.ReactionTo(false, state));
    }

    [TestCase(VoterState.Waiting)]
    [TestCase(VoterState.Voting)]
    [TestCase(VoterState.Leaving)]
    public void Wet_DoesNotReactAgain(VoterState state)
    {
        Assert.AreEqual(HitReaction.Ignored, SplashRules.ReactionTo(true, state));
    }

    [Test]
    public void KnockedOut_IsIgnored()
    {
        Assert.AreEqual(HitReaction.Ignored, SplashRules.ReactionTo(false, VoterState.KnockedOut));
        Assert.IsFalse(SplashRules.GoesHome(VoterState.KnockedOut));
    }

    [TestCase(VoterState.Waiting)]
    [TestCase(VoterState.WalkingToBooth)]
    [TestCase(VoterState.Voting)]
    [TestCase(VoterState.Fighting)]
    public void Soaked_GoesHome_FromQueueBoothOrFight(VoterState state)
    {
        Assert.IsTrue(SplashRules.GoesHome(state));
    }

    [TestCase(VoterState.Leaving)]
    [TestCase(VoterState.Fleeing)]
    public void Soaked_OnTheWayOut_JustCarriesOn(VoterState state)
    {
        Assert.IsFalse(SplashRules.GoesHome(state));
    }

    [Test]
    public void GoingHome_IsAllowedByTheStateMachine()
    {
        foreach (VoterState state in new[] { VoterState.Waiting, VoterState.WalkingToBooth, VoterState.Voting, VoterState.Fighting })
        {
            Assert.IsTrue(VoterStateMachine.CanChange(state, VoterState.Leaving), state.ToString());
        }
    }
}
