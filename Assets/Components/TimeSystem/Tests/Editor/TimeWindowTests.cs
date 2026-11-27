using System.Collections.Generic;
using NUnit.Framework;
using TimeSystem;
using UnityEngine;

public class TimeWindowTests
{
    private static readonly ClockTime RunStart = new(8, 0);

    /// <summary>Game minutes from the 08:00 start to <paramref name="hour"/>:<paramref name="minute"/> (the next day if earlier).</summary>
    private static int At(int hour, int minute = 0)
    {
        return ClockTime.MinutesBetween(RunStart, new ClockTime(hour, minute));
    }

    [Test]
    public void ClockTime_WrapsAndFormats()
    {
        Assert.AreEqual(new ClockTime(1, 0), new ClockTime(25, 0));
        Assert.AreEqual(new ClockTime(23, 59), ClockTime.FromMinutes(-1));
        Assert.AreEqual("06:05", new ClockTime(6, 5).ToString());
        Assert.AreEqual(10 * 60, ClockTime.MinutesBetween(new ClockTime(20, 0), new ClockTime(6, 0)));
    }

    [TestCase(7, 59, false)]
    [TestCase(8, 0, true)]
    [TestCase(19, 59, true)]
    [TestCase(20, 0, false)]
    public void VotingWindow_OpenFrom8To20(int hour, int minute, bool open)
    {
        TimeWindow voting = TimeWindow.FromHours(8, 20);
        Assert.AreEqual(open, voting.IsOpenAt(RunStart, At(hour, minute)));
    }

    [TestCase(19, 59, false)]
    [TestCase(20, 0, true)]
    [TestCase(23, 59, true)]
    [TestCase(0, 0, true)]
    [TestCase(5, 59, true)]
    [TestCase(6, 0, false)]
    public void CountingWindow_RunsOverMidnight(int hour, int minute, bool open)
    {
        TimeWindow counting = TimeWindow.FromHours(20, 6);

        Assert.AreEqual(open, counting.IsOpenAt(RunStart, At(hour, minute)));
    }

    [Test]
    public void Window_IsResolvedOntoTheRun()
    {
        TimeWindow counting = TimeWindow.FromHours(20, 6);

        Assert.AreEqual(12 * 60, counting.StartOnRun(RunStart));
        Assert.AreEqual(22 * 60, counting.EndOnRun(RunStart));
    }

    [Test]
    public void Window_DoesNotOpenAgainTheNextDay()
    {
        TimeWindow voting = TimeWindow.FromHours(8, 20);

        // 08:30 the next morning, 24.5 game hours into the run.
        Assert.IsFalse(voting.IsOpenAt(RunStart, 24 * 60 + 30));
    }

    [Test]
    public void EmptyWindow_IsNeverOpen()
    {
        TimeWindow empty = TimeWindow.FromHours(9, 9);

        Assert.IsTrue(empty.IsEmpty);
        Assert.IsFalse(empty.IsOpenAt(RunStart, 60));
    }

    [Test]
    public void ScheduledWindow_RaisesOpenedAndClosed_AtTheBoundaries()
    {
        var window = new ScheduledWindow("Voting", TimeWindow.FromHours(9, 10), RunStart);
        var log = new List<string>();
        window.Opened += w => log.Add("opened " + w.Name);
        window.Closed += w => log.Add("closed " + w.Name);

        window.Evaluate(59);
        window.Evaluate(60);
        window.Evaluate(61);
        window.Evaluate(120);

        CollectionAssert.AreEqual(new[] { "opened Voting", "closed Voting" }, log);
    }

    [Test]
    public void ScheduledWindows_MayOverlap()
    {
        var voting = new ScheduledWindow("Voting", TimeWindow.FromHours(8, 20), RunStart);
        var counting = new ScheduledWindow("Counting", TimeWindow.FromHours(18, 6), RunStart);

        voting.Evaluate(At(19));
        counting.Evaluate(At(19));

        Assert.IsTrue(voting.IsOpen);
        Assert.IsTrue(counting.IsOpen);
    }

    [Test]
    public void SetWindow_ClosesAtOnce_WhenTheNewWindowIsOver()
    {
        var voting = new ScheduledWindow("Voting", TimeWindow.FromHours(8, 20), RunStart);
        voting.Evaluate(At(18));
        bool closed = false;
        voting.Closed += _ => closed = true;

        voting.SetWindow(TimeWindow.FromHours(8, 17));

        Assert.IsTrue(closed);
        Assert.IsFalse(voting.IsOpen);
    }

    [Test]
    public void SetWindow_KeepsItOpenLonger()
    {
        var voting = new ScheduledWindow("Voting", TimeWindow.FromHours(8, 20), RunStart);
        voting.Evaluate(At(19));

        voting.SetWindow(TimeWindow.FromHours(8, 22));
        voting.Evaluate(At(21));

        Assert.IsTrue(voting.IsOpen);
        Assert.AreEqual(At(22), voting.EndMinute);
    }

    [Test]
    public void IsUpcoming_UntilTheWindowOpens()
    {
        var counting = new ScheduledWindow("Counting", TimeWindow.FromHours(20, 6), RunStart);

        counting.Evaluate(At(12));
        Assert.IsTrue(counting.IsUpcoming);

        counting.Evaluate(At(21));
        Assert.IsFalse(counting.IsUpcoming);

        counting.Evaluate(At(7));
        Assert.IsFalse(counting.IsUpcoming);
        Assert.IsFalse(counting.IsOpen);
    }

    [Test]
    public void AttachedWindow_FollowsTheClock_AndRestart()
    {
        var go = new GameObject("ClockForWindow");
        try
        {
            var clock = go.AddComponent<GameClock>();
            clock.Configure(new ClockConfig(30f, RunStart));
            clock.Restart();
            var voting = new ScheduledWindow("Voting", TimeWindow.FromHours(8, 20), RunStart);
            voting.Attach(clock);
            Assert.IsTrue(voting.IsOpen);

            clock.Advance(12 * 60);
            Assert.IsFalse(voting.IsOpen);

            clock.Restart();
            Assert.IsTrue(voting.IsOpen);

            voting.Detach();
        }
        finally
        {
            Object.DestroyImmediate(go);
        }
    }
}
