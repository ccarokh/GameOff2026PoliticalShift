using NUnit.Framework;
using PoliticalShift.Guard;
using PoliticalShift.Tools;

/**
 * A guard attacked himself (#3612) does not grab the player who hit him on the spot: the
 * player stands within grabbing range after a punch or a blow. He stumbles, is startled for
 * a moment (GuardChaseSettings.ScareSeconds) and only then runs after them as in #3539 - who
 * runs gets away, who stays is grabbed.
 */
public class GuardAttackChaseTests
{
    private const float Step = 0.05f;

    [TestCase(PlayerAttack.Punch, GuardHitRules.StaggerSeconds)]
    [TestCase(PlayerAttack.Hammer, GuardHitRules.StaggerSeconds)]
    [TestCase(PlayerAttack.Dart, GuardHitRules.FlinchSeconds)]
    [TestCase(PlayerAttack.Water, 0f)]
    public void HoldAfterAttack_HisStumble_AndTheFright(PlayerAttack attack, float stumble)
    {
        var settings = new GuardChaseSettings { ScareSeconds = 1f };
        Assert.AreEqual(stumble + 1f, GuardChaseRules.HoldAfterAttack(attack, settings), 1e-5f);
    }

    [Test]
    public void HoldAfterAttack_WithoutSettings_TheDefaults()
    {
        Assert.AreEqual(GuardHitRules.StaggerSeconds + new GuardChaseSettings().ScareSeconds,
            GuardChaseRules.HoldAfterAttack(PlayerAttack.Punch, null), 1e-5f);
    }

    /// <summary>The one who hit him and stays next to him is grabbed - after the stumble and the fright, not before.</summary>
    [Test]
    public void HitAndStay_GrabbedOnlyAfterTheHold()
    {
        var settings = new GuardChaseSettings();
        var chase = new GuardChase(settings);
        float hold = GuardChaseRules.HoldAfterAttack(PlayerAttack.Punch, settings);
        chase.HoldFor(hold);

        float t = 0f;
        ChaseEnd end = ChaseEnd.None;
        while (end == ChaseEnd.None && t < 10f)
        {
            end = chase.Tick(Step, 0.9f, true, true, false, false, false);
            t += Step;
        }

        Assert.AreEqual(ChaseEnd.Caught, end);
        Assert.GreaterOrEqual(t, hold - 1e-4f, "not before the stumble and the fright are over");
        Assert.Less(t, hold + 2f * Step, "but right after them");
        Assert.Greater(hold, settings.ShoutSeconds, "longer than a call alone");
    }

    /// <summary>The one who hits him and sprints off gets away: he only runs once the hold is over, and slower.</summary>
    [Test]
    public void HitAndRun_GetsAway()
    {
        var settings = new GuardChaseSettings();
        var chase = new GuardChase(settings);
        chase.HoldFor(GuardChaseRules.HoldAfterAttack(PlayerAttack.Hammer, settings));

        const float sprint = 6.5f;
        float player = 0.9f;
        float guard = 0f;
        ChaseEnd end = ChaseEnd.None;
        for (float t = 0f; end == ChaseEnd.None && t < settings.MaxSeconds + 1f; t += Step)
        {
            player += sprint * Step;
            if (chase.IsRunning)
            {
                guard += settings.RunSpeed * Step;
            }

            end = chase.Tick(Step, player - guard, true, true, false, false, false);
        }

        Assert.AreNotEqual(ChaseEnd.Caught, end, "a sprint gets away");
        Assert.AreEqual(ChaseEnd.TooFar, end);
    }

    /// <summary>Without a hold - he only saw an attack on somebody else - the chase is as before (#3539).</summary>
    [Test]
    public void WitnessedAttack_AsBefore()
    {
        var settings = new GuardChaseSettings();
        var chase = new GuardChase(settings);
        float t = 0f;
        ChaseEnd end = ChaseEnd.None;
        while (end == ChaseEnd.None && t < 10f)
        {
            end = chase.Tick(Step, 0.9f, true, true, false, false, false);
            t += Step;
        }

        Assert.AreEqual(ChaseEnd.Caught, end);
        Assert.Less(t, settings.ShoutSeconds + 2f * Step, "his call, then the grab");
    }

    [Test]
    public void HoldFor_OnceHeRuns_ChangesNothing()
    {
        var settings = new GuardChaseSettings();
        var chase = new GuardChase(settings);
        chase.Tick(settings.ShoutSeconds + Step, 5f, true, true, false, false, false);
        Assert.IsTrue(chase.IsRunning);

        chase.HoldFor(5f);
        Assert.AreEqual(0f, chase.HoldSeconds, "too late for a hold");
        Assert.AreEqual(ChaseEnd.Caught, chase.Tick(Step, 0.9f, true, true, false, false, false));
    }
}
