using System.Collections.Generic;
using NUnit.Framework;
using TimeSystem;
using UnityEngine;

public class ElectionScheduleTests
{
    private TimeSettings m_Settings;
    private GameObject m_Object;
    private GameClock m_Clock;
    private ElectionSchedule m_Schedule;

    /// <summary>Game minutes from the 08:00 start to <paramref name="hour"/>:<paramref name="minute"/> (the next day if earlier).</summary>
    private static int At(int hour, int minute = 0)
    {
        return ClockTime.MinutesBetween(new ClockTime(8, 0), new ClockTime(hour, minute));
    }

    [SetUp]
    public void SetUp()
    {
        m_Settings = TimeSettings.CreateDefault();
        m_Object = new GameObject("ElectionScheduleTest");
        m_Clock = m_Object.AddComponent<GameClock>();
        m_Clock.Configure(m_Settings.Clock);
        m_Clock.Restart();
        m_Schedule = new ElectionSchedule();
        m_Schedule.Reset(m_Settings, m_Clock);
    }

    [TearDown]
    public void TearDown()
    {
        m_Schedule.Voting.Detach();
        m_Schedule.Counting.Detach();
        Object.DestroyImmediate(m_Object);
        Object.DestroyImmediate(m_Settings);
    }

    [Test]
    public void Defaults_AreTheElectionDayOfTicket3448()
    {
        Assert.AreEqual(30f, m_Settings.Clock.RealSecondsPerGameHour);
        Assert.AreEqual(new ClockTime(8, 0), m_Settings.Clock.StartTime);
        Assert.AreEqual(TimeWindow.FromHours(8, 20), m_Settings.Voting);
        Assert.AreEqual(TimeWindow.FromHours(20, 6), m_Settings.Counting);
    }

    [Test]
    public void PollingStation_IsOpenAtTheStart()
    {
        Assert.IsTrue(m_Schedule.IsPollingStationOpen);
        Assert.IsFalse(m_Schedule.IsCountingOpen);
    }

    [TestCase(19, 59, true, false)]
    [TestCase(20, 0, false, true)]
    [TestCase(5, 59, false, true)]
    public void Windows_FollowTheClock(int hour, int minute, bool voting, bool counting)
    {
        m_Clock.Advance(At(hour, minute));

        Assert.AreEqual(voting, m_Schedule.IsPollingStationOpen);
        Assert.AreEqual(counting, m_Schedule.IsCountingOpen);
    }

    [Test]
    public void Run_EndsAt6_After22GameHours_Or660RealSeconds()
    {
        bool finished = false;
        m_Clock.Finished += () => finished = true;

        m_Clock.Advance(At(5, 59));
        Assert.IsFalse(finished);

        m_Clock.Advance(1);
        Assert.IsTrue(finished);
        Assert.IsFalse(m_Schedule.IsCountingOpen);
        Assert.AreEqual(22 * 60, m_Schedule.EndMinute);
        Assert.AreEqual(660f, m_Settings.Clock.ToRealSeconds(m_Schedule.EndMinute), 1e-3f);
    }

    [Test]
    public void LongerCounting_MovesTheEndOfTheRun()
    {
        m_Clock.Advance(At(22));

        m_Schedule.Counting.SetWindow(TimeWindow.FromHours(20, 7));

        Assert.AreEqual(At(7), m_Schedule.EndMinute);
        Assert.AreEqual(At(7), m_Clock.EndMinute, 1e-4f);
    }

    [Test]
    public void LongerVoting_KeepsThePollingStationOpen_AndOverlapsCounting()
    {
        m_Schedule.Voting.SetWindow(TimeWindow.FromHours(8, 21));

        m_Clock.Advance(At(20, 30));

        Assert.IsTrue(m_Schedule.IsPollingStationOpen);
        Assert.IsTrue(m_Schedule.IsCountingOpen);
    }

    [Test]
    public void EveryWindowEvent_ComesOnce_AndInOrder()
    {
        var log = new List<string>();
        m_Schedule.Voting.Closed += _ => log.Add("voting closed");
        m_Schedule.Counting.Opened += _ => log.Add("counting opened");
        m_Schedule.Counting.Closed += _ => log.Add("counting closed");

        m_Clock.Advance(30 * 60);

        CollectionAssert.AreEqual(new[] { "voting closed", "counting opened", "counting closed" }, log);
    }

    /// <summary>
    /// #3531: a jump over 20:00 (knock-out: 60 minutes, debug F6) opens the counting in the
    /// middle of the jump, with the clock on the opening minute - the counting centre puts
    /// its ballot boxes out right then, not only when the jump has ended.
    /// </summary>
    [TestCase(19, 50, 60f)]
    [TestCase(19, 1, 60f)]
    [TestCase(19, 59, 1f)]
    public void CountingOpens_AtEight_InTheMiddleOfAJump(int hour, int minute, float jump)
    {
        m_Clock.Advance(At(hour, minute));
        var openedAt = new List<float>();
        m_Schedule.Counting.Opened += _ => openedAt.Add(m_Clock.ElapsedMinutes);

        m_Clock.Advance(jump);

        CollectionAssert.AreEqual(new[] { (float)At(20) }, openedAt);
        Assert.AreEqual(At(hour, minute) + jump, m_Clock.ElapsedMinutes, 0.001f);
    }

    [Test]
    public void Reset_UndoesTheUpgradesOfTheLastRun()
    {
        m_Schedule.Voting.SetWindow(TimeWindow.FromHours(8, 22));

        m_Clock.Restart();
        m_Schedule.Reset(m_Settings, m_Clock);

        Assert.AreEqual(TimeWindow.FromHours(8, 20), m_Schedule.Voting.Window);
        Assert.IsTrue(m_Schedule.IsPollingStationOpen);
    }
}
