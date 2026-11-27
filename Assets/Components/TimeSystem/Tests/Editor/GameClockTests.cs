using System.Collections.Generic;
using NUnit.Framework;
using TimeSystem;
using UnityEngine;

public class GameClockTests
{
    private GameObject m_Object;
    private GameClock m_Clock;

    [SetUp]
    public void SetUp()
    {
        m_Object = new GameObject("GameClockTest");
        m_Clock = m_Object.AddComponent<GameClock>();
        m_Clock.Configure(new ClockConfig(30f, new ClockTime(8, 0)));
        m_Clock.Restart();
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(m_Object);
    }

    [Test]
    public void Config_ConvertsBetweenGameMinutesAndRealSeconds()
    {
        var config = new ClockConfig(30f, new ClockTime(8, 0));

        Assert.AreEqual(2f, config.GameMinutesPerRealSecond, 1e-5f);
        Assert.AreEqual(30f, config.ToRealSeconds(60f), 1e-4f);
        Assert.AreEqual(60f, config.ToGameMinutes(30f), 1e-4f);
    }

    [Test]
    public void Run_Of22GameHours_Takes660RealSeconds()
    {
        var config = new ClockConfig(30f, new ClockTime(8, 0));

        Assert.AreEqual(660f, config.ToRealSeconds(22 * 60), 1e-3f);
    }

    [Test]
    public void TimeOfDay_StartsAtStartTime_AndWrapsOverMidnight()
    {
        Assert.AreEqual(new ClockTime(8, 0), m_Clock.TimeOfDay);

        m_Clock.Advance(16 * 60 + 30);

        Assert.AreEqual(new ClockTime(0, 30), m_Clock.TimeOfDay);
        Assert.AreEqual(0.5f, m_Clock.TimeOfDayHours, 1e-4f);
    }

    [Test]
    public void Advance_RaisesEveryMinuteInOrder_EvenInOneLargeStep()
    {
        var minutes = new List<int>();
        m_Clock.MinuteChanged += minutes.Add;

        m_Clock.Advance(125.5f);

        Assert.AreEqual(125, minutes.Count);
        for (int i = 0; i < minutes.Count; i++)
        {
            Assert.AreEqual(i + 1, minutes[i]);
        }

        Assert.AreEqual(125.5f, m_Clock.ElapsedMinutes, 1e-4f);
    }

    [Test]
    public void Advance_RaisesHourChanged_WithTheHourOfDay()
    {
        var hours = new List<int>();
        m_Clock.HourChanged += hours.Add;

        m_Clock.Advance(17 * 60);

        CollectionAssert.AreEqual(new[] { 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23, 0, 1 }, hours);
    }

    [Test]
    public void Advance_InSmallSteps_RaisesEachMinuteOnce()
    {
        int count = 0;
        m_Clock.MinuteChanged += _ => count++;

        for (int i = 0; i < 100; i++)
        {
            m_Clock.Advance(0.25f);
        }

        Assert.AreEqual(25, count);
    }

    [Test]
    public void ReachingTheEnd_FinishesOnce_AndStopsThere()
    {
        int finished = 0;
        m_Clock.Finished += () => finished++;
        m_Clock.SetEnd(22 * 60);

        m_Clock.Advance(30 * 60);
        m_Clock.Advance(60);

        Assert.AreEqual(1, finished);
        Assert.IsTrue(m_Clock.IsFinished);
        Assert.IsFalse(m_Clock.IsRunning);
        Assert.AreEqual(22 * 60, m_Clock.ElapsedMinutes, 1e-4f);
        Assert.AreEqual(new ClockTime(6, 0), m_Clock.TimeOfDay);
    }

    [Test]
    public void SetEnd_BehindTheCurrentTime_FinishesAtOnce()
    {
        m_Clock.Advance(120);
        bool finished = false;
        m_Clock.Finished += () => finished = true;

        m_Clock.SetEnd(60);

        Assert.IsTrue(finished);
    }

    [Test]
    public void Restart_GoesBackToTheStart_AndRunsAgain()
    {
        m_Clock.SetEnd(60);
        m_Clock.Advance(90);
        bool restarted = false;
        m_Clock.Restarted += () => restarted = true;

        m_Clock.Restart();

        Assert.IsTrue(restarted);
        Assert.AreEqual(0f, m_Clock.ElapsedMinutes);
        Assert.IsFalse(m_Clock.IsFinished);
        Assert.IsTrue(m_Clock.IsRunning);
    }

    [Test]
    public void StopClock_HoldsTheClock_StartClockLetsItRunAgain()
    {
        m_Clock.StopClock();
        Assert.IsFalse(m_Clock.IsRunning);

        m_Clock.StartClock();
        Assert.IsTrue(m_Clock.IsRunning);
    }
}
