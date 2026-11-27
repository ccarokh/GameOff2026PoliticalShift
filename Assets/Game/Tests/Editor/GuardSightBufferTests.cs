using NUnit.Framework;
using PoliticalShift.Guard;

/**
 * The sight buffer of the day catch (GuardCatchRules, GuardWatchSettings.SightBufferSeconds):
 * the supervisor needs a moment of looking at the player before a swing counts, so nobody is
 * convicted the instant he peeks round the corner. The buffer after his break (GraceSeconds)
 * is a different, independent one.
 *
 * The counting of the sight time itself is one line in ElectionSupervisor.UpdateDaySight;
 * Tick mirrors it, so the reset on a broken line is tested here as well.
 */
public class GuardSightBufferTests
{
    /// <summary>Stands in for "his last break / his last catch was ages ago".</summary>
    private const float LongAgo = 999f;

    [Test]
    public void OneSecond_IsTheDefault()
    {
        Assert.AreEqual(1f, new GuardWatchSettings().SightBufferSeconds, 1e-4f);
    }

    [TestCase(0f, false)]
    [TestCase(0.5f, false)]
    [TestCase(0.99f, false)]
    [TestCase(1f, true)]
    [TestCase(2.5f, true)]
    public void ASwing_OnlyCountsOnceHeHasBeenLooking(float sightSeconds, bool expected)
    {
        Assert.AreEqual(expected, Catch(new GuardWatchSettings(), GuardPhase.AtPost, sightSeconds));
    }

    [Test]
    public void TheBareView_DoesNotWaitForTheBuffer()
    {
        var settings = new GuardWatchSettings();

        // Notices is the view itself - it is what the supervisor counts the seconds with.
        Assert.IsTrue(GuardCatchRules.Notices(GuardPhase.AtPost, LongAgo, true, 5f, 0f, settings));
        Assert.IsFalse(GuardCatchRules.HasSightBuffer(0f, settings.SightBufferSeconds));
        Assert.IsTrue(GuardCatchRules.HasSightBuffer(1f, settings.SightBufferSeconds));
    }

    [Test]
    public void OnHisBreak_NothingCountsHoweverLongHeHasLooked()
    {
        var settings = new GuardWatchSettings();

        Assert.IsFalse(Catch(settings, GuardPhase.OnBreak, LongAgo));
        Assert.IsFalse(Catch(settings, GuardPhase.OnBreak, 0f));
        Assert.IsFalse(GuardCatchRules.Notices(GuardPhase.OnBreak, LongAgo, true, 1f, 0f, settings));
    }

    [Test]
    public void TheTimer_StartsOverWhenTheLineBreaks()
    {
        var settings = new GuardWatchSettings();
        float sight = Tick(0f, 0.5f, true);
        sight = Tick(sight, 0.4f, true);
        Assert.IsFalse(Catch(settings, GuardPhase.AtPost, sight), "0.9 s is still inside the buffer");

        sight = Tick(sight, 0.2f, false);
        Assert.AreEqual(0f, sight, "a broken line puts him back to zero");

        sight = Tick(sight, 0.9f, true);
        Assert.IsFalse(Catch(settings, GuardPhase.AtPost, sight), "the second look starts from the beginning");

        sight = Tick(sight, 0.2f, true);
        Assert.IsTrue(Catch(settings, GuardPhase.AtPost, sight));
    }

    [Test]
    public void TheBuffer_AndTheGraceAfterTheBreak_AreIndependent()
    {
        var settings = new GuardWatchSettings { GraceSeconds = 1f, SightBufferSeconds = 1f };

        // Just back from his coffee, however long he has been looking: the grace covers it.
        Assert.IsFalse(GuardCatchRules.IsCatch(GuardPhase.AtPost, 0.5f, true, 5f, 0f, LongAgo, settings, LongAgo));

        // Grace over, but he has only just come into view.
        Assert.IsFalse(GuardCatchRules.IsCatch(GuardPhase.AtPost, 2f, true, 5f, 0f, LongAgo, settings, 0.2f));

        // Both over.
        Assert.IsTrue(GuardCatchRules.IsCatch(GuardPhase.AtPost, 2f, true, 5f, 0f, LongAgo, settings, 1.5f));
    }

    [Test]
    public void TheOtherConditions_StillHold()
    {
        var settings = new GuardWatchSettings();

        // No line to it, too far away, behind his back while he walks - the buffer changes none of it.
        Assert.IsFalse(GuardCatchRules.IsCatch(GuardPhase.AtPost, LongAgo, false, 5f, 0f, LongAgo, settings, LongAgo));
        Assert.IsFalse(GuardCatchRules.IsCatch(GuardPhase.AtPost, LongAgo, true, settings.SightRange + 1f, 0f, LongAgo, settings, LongAgo));
        Assert.IsFalse(GuardCatchRules.IsCatch(GuardPhase.Walking, LongAgo, true, settings.Earshot + 1f, 179f, LongAgo, settings, LongAgo));

        // And the cooldown after a catch still blocks the next one.
        Assert.IsFalse(GuardCatchRules.IsCatch(GuardPhase.AtPost, LongAgo, true, 5f, 0f, 0f, settings, LongAgo));
    }

    [Test]
    public void WithoutASightTime_HeHasBeenLookingAllAlong()
    {
        // The parameter is optional, so the call sites that know nothing of it keep working.
        Assert.IsTrue(GuardCatchRules.IsCatch(GuardPhase.AtPost, LongAgo, true, 5f, 0f, LongAgo, new GuardWatchSettings()));
    }

    /// <summary>A swing 5 m in front of him, long after his break and his last catch.</summary>
    private static bool Catch(GuardWatchSettings settings, GuardPhase phase, float sightSeconds)
    {
        return GuardCatchRules.IsCatch(phase, LongAgo, true, 5f, 0f, LongAgo, settings, sightSeconds);
    }

    /// <summary>One frame of ElectionSupervisor.UpdateDaySight: the time runs, or starts over.</summary>
    private static float Tick(float sightSeconds, float dt, bool canSee)
    {
        return canSee ? sightSeconds + dt : 0f;
    }
}
