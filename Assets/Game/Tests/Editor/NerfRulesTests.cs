using NUnit.Framework;
using PoliticalShift.Characters;
using PoliticalShift.Voters;

/**
 * A foam dart hit (#3550): the face of a nerfed voter. What the dart does to it is damage on
 * the scale of every weapon since #3678 (VoterDamageTests) - it no longer walks home at once.
 */
public class NerfRulesTests
{
    [Test]
    public void LeavingUnvoted_LooksAnnoyed()
    {
        // The face of a nerfed voter on its way home (VoterMood adds NerfedSeconds of annoyance on top).
        Assert.AreEqual(Expression.Annoyed, VoterMoodRules.ForState(VoterState.Leaving, false, 0f));
    }
}
