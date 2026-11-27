using NUnit.Framework;
using PoliticalShift.Shifts;
using TimeSystem;
using UnityEngine;

/**
 * #3532: before the punch in the punch clock holds the game clock, not the game - the time
 * of day stands while the player walks (Time.timeScale untouched) - and lets it run again on
 * the punch in, but never against the pause or after the end of the run.
 */
public class ShiftTimeTests
{
    private GameObject m_Object;
    private GameClock m_Clock;
    private float m_TimeScaleBefore;

    [SetUp]
    public void SetUp()
    {
        m_TimeScaleBefore = Time.timeScale;
        Time.timeScale = 1f;
        m_Object = new GameObject("ShiftTimeTest");
        m_Clock = m_Object.AddComponent<GameClock>();
        m_Clock.Restart();
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(m_Object);
        Time.timeScale = m_TimeScaleBefore;
    }

    [Test]
    public void BeforeThePunchIn_TheClockStands_ThePlayerMoves()
    {
        bool held = ShiftTime.Apply(m_Clock, true, false, false);

        Assert.IsTrue(held);
        Assert.IsFalse(m_Clock.IsRunning);
        Assert.AreEqual(1f, Time.timeScale, "the game itself runs on - the player can walk");
    }

    [Test]
    public void HoldingAgain_StopsAClockThatWasStartedInBetween()
    {
        ShiftTime.Apply(m_Clock, true, false, false);
        m_Clock.StartClock();

        ShiftTime.Apply(m_Clock, true, true, false);

        Assert.IsFalse(m_Clock.IsRunning);
    }

    [Test]
    public void ThePunchIn_LetsTheClockRun()
    {
        bool held = ShiftTime.Apply(m_Clock, true, false, false);

        held = ShiftTime.Apply(m_Clock, false, held, false);

        Assert.IsFalse(held);
        Assert.IsTrue(m_Clock.IsRunning);
    }

    [Test]
    public void LettingGo_InThePause_LeavesTheClockToThePause()
    {
        ShiftTime.Apply(m_Clock, true, false, false);

        ShiftTime.Apply(m_Clock, false, true, true);

        Assert.IsFalse(m_Clock.IsRunning);
    }

    [Test]
    public void NotHeldBefore_DoesNotStartAClockSomebodyElseStopped()
    {
        m_Clock.StopClock();

        ShiftTime.Apply(m_Clock, false, false, false);

        Assert.IsFalse(m_Clock.IsRunning);
    }

    [Test]
    public void AFinishedRun_IsNotStartedAgain()
    {
        m_Clock.SetEnd(10f);
        ShiftTime.Apply(m_Clock, true, false, false);
        m_Clock.Advance(20f);

        ShiftTime.Apply(m_Clock, false, true, false);

        Assert.IsTrue(m_Clock.IsFinished);
        Assert.IsFalse(m_Clock.IsRunning);
    }

    [TestCase(false, false, true)]
    [TestCase(true, false, false)]
    [TestCase(false, true, false)]
    public void TheClockIsHeld_WhenStopped_ButNotOver(bool running, bool finished, bool held)
    {
        // What the voters, the supervisor's patrol and the desk phone wait for (GameManager.IsClockHeld).
        Assert.AreEqual(held, GameManager.IsClockHeldFor(running, finished));
    }
}
