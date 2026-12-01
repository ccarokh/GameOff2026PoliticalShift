using NUnit.Framework;
using PoliticalShift.Counting;
using PoliticalShift.Sounds;

/**
 * The player's footsteps and the warning tone of rising suspicion (#3594): a step every stride
 * walked upright on the ground, none sneaking crouched or standing; the tone whenever suspicion
 * goes up, but not for the arrest, which has its own sound.
 */
public class FootstepAndSuspicionSoundTests
{
    [Test]
    public void AStep_EveryStride_WalkingUprightOnTheGround()
    {
        Assert.IsTrue(FootstepRules.Steps(FootstepRules.Stride, 1.5f, true, false));
        Assert.IsFalse(FootstepRules.Steps(FootstepRules.Stride * 0.9f, 1.5f, true, false), "not yet a stride");
        Assert.IsFalse(FootstepRules.Steps(FootstepRules.Stride, 1.5f, true, true), "sneaking crouched is silent");
        Assert.IsFalse(FootstepRules.Steps(FootstepRules.Stride, 1.5f, false, false), "in the air");
        Assert.IsFalse(FootstepRules.Steps(FootstepRules.Stride, FootstepRules.MinSpeed * 0.5f, true, false), "standing still");
    }

    [Test]
    public void RisingSuspicion_IsHeard_ButNotTheArrest()
    {
        var suspicion = new SuspicionState();
        int risen = 0, maxed = 0;
        suspicion.Risen += () => risen++;
        suspicion.Maxed += () => maxed++;

        suspicion.Add(10);
        Assert.AreEqual(1, risen);
        suspicion.Add(SuspicionState.Max);
        Assert.AreEqual(1, risen, "the arrest has its own sound");
        Assert.AreEqual(1, maxed);
        suspicion.Add(10);
        Assert.AreEqual(1, risen, "maxed: nothing more");
    }
}
