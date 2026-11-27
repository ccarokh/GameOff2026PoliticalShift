using NUnit.Framework;
using PoliticalShift.DebugTools;
using TimeSystem;

/**
 * The clock debug keys (#3452): where F6 jumps to (the next opening or closing of a
 * window of the election day, or the end of the day) and the x10 toggle of F7.
 */
public class ClockDebugRulesTests
{
    // A run from 08:00: voting 08-20 (minutes 0-720), counting 20-06 (720-1320), the day ends at 1320.
    private static readonly ClockTime RunStart = new(8, 0);

    private static ScheduledWindow[] Day()
    {
        return new[]
        {
            new ScheduledWindow("Voting", TimeWindow.FromHours(8, 20), RunStart),
            new ScheduledWindow("Counting", TimeWindow.FromHours(20, 6), RunStart),
        };
    }

    [TestCase(0f, 720f)]
    [TestCase(90f, 720f)]
    [TestCase(719.5f, 720f)]
    public void DuringVoting_JumpsTo20(float now, float expected)
    {
        Assert.AreEqual(expected, ClockDebugRules.NextWindowChange(now, Day(), 1320f));
    }

    [Test]
    public void At20_JumpsToTheEndOfTheDay_NotTo20Again()
    {
        Assert.AreEqual(1320f, ClockDebugRules.NextWindowChange(720f, Day(), 1320f));
    }

    [Test]
    public void AtTheEnd_NothingLeft()
    {
        Assert.IsNaN(ClockDebugRules.NextWindowChange(1320f, Day(), 1320f));
    }

    [Test]
    public void AWindowStillAhead_IsTheNextStop()
    {
        // Voting only from 10:00 (minute 120): from 08:30 the next change is its opening.
        var windows = new[]
        {
            new ScheduledWindow("Voting", TimeWindow.FromHours(10, 20), RunStart),
            new ScheduledWindow("Counting", TimeWindow.FromHours(20, 6), RunStart),
        };

        Assert.AreEqual(120f, ClockDebugRules.NextWindowChange(30f, windows, 1320f));
    }

    [Test]
    public void EmptyWindows_DontCount()
    {
        var windows = new[]
        {
            new ScheduledWindow("Voting", TimeWindow.FromHours(8, 20), RunStart),
            new ScheduledWindow("Nothing", TimeWindow.FromHours(12, 12), RunStart),
        };

        Assert.AreEqual(720f, ClockDebugRules.NextWindowChange(60f, windows, 720f));
    }

    [Test]
    public void TheEndOfTheRun_CountsEvenWithoutAWindowEndingThere()
    {
        var windows = new[] { new ScheduledWindow("Voting", TimeWindow.FromHours(8, 20), RunStart) };

        Assert.AreEqual(600f, ClockDebugRules.NextWindowChange(100f, windows, 600f), "the run ends before the window");
    }

    [Test]
    public void NoEnd_OnlyTheWindows()
    {
        Assert.AreEqual(720f, ClockDebugRules.NextWindowChange(10f, Day(), float.PositiveInfinity));
        Assert.AreEqual(1320f, ClockDebugRules.NextWindowChange(720f, Day(), float.PositiveInfinity));
        Assert.IsNaN(ClockDebugRules.NextWindowChange(1320f, Day(), float.PositiveInfinity));
    }

    [Test]
    public void NextEdge_TakesTheSmallestAhead()
    {
        Assert.AreEqual(5f, ClockDebugRules.NextEdge(2f, new[] { 9f, 5f, 1f, 2f }));
        Assert.IsNaN(ClockDebugRules.NextEdge(10f, new[] { 9f, 5f }));
        Assert.IsNaN(ClockDebugRules.NextEdge(0f, null));
    }

    [Test]
    public void ToggleSpeed_x10AndBack()
    {
        Assert.AreEqual(10f, ClockDebugRules.ToggleSpeed(1f));
        Assert.AreEqual(1f, ClockDebugRules.ToggleSpeed(10f));
        Assert.AreEqual(1f, ClockDebugRules.ToggleSpeed(3f), "any other fast speed goes back to normal");
    }

    [Test]
    public void CanUse_OnlyInARunningLevel()
    {
        Assert.IsTrue(ClockDebugRules.CanUse(true, false, false));
        Assert.IsFalse(ClockDebugRules.CanUse(false, false, false), "main menu");
        Assert.IsFalse(ClockDebugRules.CanUse(true, true, false), "paused");
        Assert.IsFalse(ClockDebugRules.CanUse(true, false, true), "the day is over");
    }
}
