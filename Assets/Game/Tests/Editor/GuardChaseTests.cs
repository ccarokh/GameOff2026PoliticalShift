using NUnit.Framework;
using PoliticalShift.Guard;

/**
 * #3539: a guard who sees an attack calls out, runs after the player and only tasers them when
 * he grabs them. The player gets away by breaking the line of sight (corner, counter, booth),
 * by distance or by changing clothes; nothing during a truce.
 */
public class GuardChaseTests
{
    private static GuardChaseSettings Settings() => new()
    {
        ShoutSeconds = 0.7f,
        RunSpeed = 4.8f,
        GrabRange = 1.2f,
        LoseSightSeconds = 3f,
        GiveUpDistance = 15f,
        MaxSeconds = 25f,
    };

    /// <summary>One tick with the player in sight and grabbable, nothing special.</summary>
    private static ChaseEnd See(GuardChase chase, float seconds, float distance)
    {
        return chase.Tick(seconds, distance, true, true, false, false, false);
    }

    [Test]
    public void Shouts_First_NoGrabWhileCallingOut()
    {
        var chase = new GuardChase(Settings());
        Assert.AreEqual(ChasePhase.Shouting, chase.Phase);
        Assert.AreEqual(ChaseEnd.None, See(chase, 0.5f, 0.5f), "right next to him, but he is still calling out");
        Assert.IsFalse(chase.IsRunning);
        Assert.AreEqual(ChaseEnd.Caught, See(chase, 0.3f, 0.5f), "then he grabs");
    }

    [Test]
    public void Runs_AfterTheShout()
    {
        var chase = new GuardChase(Settings());
        See(chase, 0.8f, 6f);
        Assert.IsTrue(chase.IsRunning);
        Assert.IsFalse(chase.IsOver);
    }

    [Test]
    public void Caught_OnlyWithinGrabRange()
    {
        var chase = new GuardChase(Settings());
        See(chase, 0.8f, 6f);
        Assert.AreEqual(ChaseEnd.None, See(chase, 0.1f, 1.3f));
        Assert.AreEqual(ChaseEnd.Caught, See(chase, 0.1f, 1.1f));
        Assert.IsTrue(chase.IsOver);
        Assert.AreEqual(ChaseEnd.Caught, chase.End);
        Assert.AreEqual(ChaseEnd.None, See(chase, 0.1f, 0.5f), "over is over: no second catch");
    }

    [Test]
    public void NoGrab_InABooth_AndItCountsAsOutOfSight()
    {
        var chase = new GuardChase(Settings());
        See(chase, 0.8f, 6f);
        Assert.AreEqual(ChaseEnd.None, chase.Tick(1f, 0.5f, true, false, false, false, false), "can't be grabbed in a booth");
        Assert.AreEqual(1f, chase.OutOfSightFor, 1e-5f);
        Assert.AreEqual(ChaseEnd.LostSight, chase.Tick(2f, 0.5f, true, false, false, false, false), "he gives up waiting");
    }

    [Test]
    public void GivesUp_AfterLosingSight_ForLoseSightSeconds_InARow()
    {
        var chase = new GuardChase(Settings());
        See(chase, 0.8f, 6f);
        Assert.AreEqual(ChaseEnd.None, chase.Tick(2.5f, 6f, false, true, false, false, false));
        See(chase, 0.1f, 6f);
        Assert.AreEqual(0f, chase.OutOfSightFor, "seen again: the count starts over");
        Assert.AreEqual(ChaseEnd.None, chase.Tick(2.5f, 6f, false, true, false, false, false));
        Assert.AreEqual(ChaseEnd.LostSight, chase.Tick(0.6f, 6f, false, true, false, false, false));
    }

    [Test]
    public void GivesUp_WhenThePlayerIsFarAway()
    {
        var chase = new GuardChase(Settings());
        See(chase, 0.8f, 6f);
        Assert.AreEqual(ChaseEnd.TooFar, See(chase, 0.1f, 15.5f));
    }

    [Test]
    public void GivesUp_AfterMaxSeconds()
    {
        var chase = new GuardChase(Settings());
        for (int i = 0; i < 24; i++)
        {
            Assert.AreEqual(ChaseEnd.None, See(chase, 1f, 5f), $"second {i}");
        }

        Assert.AreEqual(ChaseEnd.TooLong, See(chase, 1f, 5f));
    }

    [Test]
    public void GivesUp_WhenThePlayerChangedClothes()
    {
        var chase = new GuardChase(Settings());
        See(chase, 0.8f, 6f);
        Assert.AreEqual(ChaseEnd.Disguised, chase.Tick(0.1f, 1f, true, true, true, false, false), "not even when he is close");
    }

    [Test]
    public void Ends_WithATruce()
    {
        var chase = new GuardChase(Settings());
        Assert.AreEqual(ChaseEnd.Truce, chase.Tick(0.1f, 1f, true, true, false, true, false));
    }

    [Test]
    public void Ends_WhenThePlayerIsDownAlready()
    {
        var chase = new GuardChase(Settings());
        See(chase, 0.8f, 6f);
        Assert.AreEqual(ChaseEnd.PlayerDown, chase.Tick(0.1f, 1f, true, true, false, false, true));
    }

    [Test]
    public void Stop_CallsItOff_Once()
    {
        var chase = new GuardChase(Settings());
        Assert.AreEqual(ChaseEnd.Stopped, chase.Stop());
        Assert.IsTrue(chase.IsOver);
        Assert.AreEqual(ChaseEnd.None, chase.Stop());
    }

    [Test]
    public void Speed_WalkingAwayIsCaught_SprintingAwayIsNot()
    {
        GuardChaseSettings settings = new();
        Assert.IsFalse(GuardChaseRules.Outruns(3.5f, settings), "the player's walk");
        Assert.IsTrue(GuardChaseRules.Outruns(6.5f, settings), "the player's sprint");
        Assert.Greater(settings.RunSpeed, GuardDaySettings.DefaultWalkSpeed, "faster than his own walk");
    }

    [Test]
    public void Target_ThePlayerInSight_ElseWhereHeSawThemLast()
    {
        var player = new UnityEngine.Vector3(5f, 0f, 2f);
        var lastSeen = new UnityEngine.Vector3(1f, 0f, 1f);
        Assert.AreEqual(player, GuardChaseRules.Target(true, player, lastSeen));
        Assert.AreEqual(lastSeen, GuardChaseRules.Target(false, player, lastSeen), "out of sight he doesn't know where they went");
    }

    [Test]
    public void CanStart_NotDuringATruce_OnlyWhileTheElectionRuns()
    {
        Assert.IsTrue(GuardChaseRules.CanStart(false, true, false, false));
        Assert.IsFalse(GuardChaseRules.CanStart(true, true, false, false), "truce");
        Assert.IsFalse(GuardChaseRules.CanStart(false, false, false, false), "election over");
        Assert.IsFalse(GuardChaseRules.CanStart(false, true, true, false), "player down");
        Assert.IsFalse(GuardChaseRules.CanStart(false, true, false, true), "arrested");
    }

    [Test]
    public void HudLine_TheChaseComesFirst()
    {
        Assert.AreEqual(GuardChaseRules.HudKey, GuardChaseRules.HudLine(1, 1, true));
        Assert.AreEqual(GuardChaseRules.HudKey, GuardChaseRules.HudLine(1, 0, true), "whatever is in the player's hands");
        Assert.AreEqual(GuardSeenRules.HudKey, GuardChaseRules.HudLine(0, 2, true));
        Assert.IsNull(GuardChaseRules.HudLine(0, 0, true));
        Assert.IsNull(GuardChaseRules.HudLine(1, 1, false), "hidden in a booth, knocked out, in a fade");
    }

    [Test]
    public void DaySettings_HaveTheChase()
    {
        GuardDaySettings settings = GuardDaySettings.CreateDefault();
        Assert.IsNotNull(settings.Chase);
        UnityEngine.Object.DestroyImmediate(settings);
    }
}
