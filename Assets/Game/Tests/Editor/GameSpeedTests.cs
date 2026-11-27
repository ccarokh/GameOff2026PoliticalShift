using NUnit.Framework;
using PoliticalShift;
using PoliticalShift.Seating;

/**
 * The one rule for Time.timeScale (#3503): a factor speeds the game up (since #3521 the
 * punch clock's fast forward, the chair no longer), the pause and the cards hold the time,
 * and none of them may overwrite another - a pause never loses the factor and never leaves
 * one behind after it is reset; the debug x10 of the clock wins instead of adding up.
 * Plus the keys of the chair (SeatRules), which only sits now.
 */
public class GameSpeedTests
{
    private const float NormalClock = 1f;
    private const float DebugClock = 10f;

    private GameSpeed m_Speed;
    private readonly object m_Pause = new();
    private readonly object m_NightCard = new();

    [SetUp]
    public void SetUp()
    {
        m_Speed = new GameSpeed();
    }

    [Test]
    public void Normally_TheTimeRunsAtOne()
    {
        Assert.AreEqual(1f, m_Speed.TimeScale(NormalClock));
    }

    [Test]
    public void Sitting_SpeedsUp_StandingUp_BackToOne()
    {
        m_Speed.SetFactor(3f);
        Assert.AreEqual(3f, m_Speed.TimeScale(NormalClock));

        m_Speed.ResetFactor();
        Assert.AreEqual(1f, m_Speed.TimeScale(NormalClock));
    }

    [Test]
    public void PauseWhileSitting_Stops_AndResumesSitting()
    {
        m_Speed.SetFactor(3f);
        m_Speed.Hold(m_Pause);
        Assert.AreEqual(0f, m_Speed.TimeScale(NormalClock), "the pause stops everything");

        m_Speed.Release(m_Pause);
        Assert.AreEqual(3f, m_Speed.TimeScale(NormalClock), "still sitting after the pause");
    }

    [Test]
    public void StandingUpDuringThePause_LeavesNoFactorBehind()
    {
        m_Speed.SetFactor(3f);
        m_Speed.Hold(m_Pause);
        m_Speed.ResetFactor();
        m_Speed.Release(m_Pause);

        Assert.AreEqual(1f, m_Speed.TimeScale(NormalClock));
    }

    [Test]
    public void TwoHolds_TheTimeRunsOnlyWhenBothLetGo()
    {
        m_Speed.Hold(m_NightCard);
        m_Speed.Hold(m_Pause);
        m_Speed.Release(m_Pause);
        Assert.AreEqual(0f, m_Speed.TimeScale(NormalClock), "the card still holds it");

        m_Speed.Release(m_NightCard);
        Assert.AreEqual(1f, m_Speed.TimeScale(NormalClock));
    }

    [Test]
    public void HoldingTwiceOrReleasingTwice_ChangesNothing()
    {
        m_Speed.Hold(m_Pause);
        m_Speed.Hold(m_Pause);
        m_Speed.Release(m_Pause);
        Assert.IsFalse(m_Speed.IsHeld);

        m_Speed.Release(m_Pause);
        Assert.IsFalse(m_Speed.IsHeld);
        Assert.AreEqual(1f, m_Speed.TimeScale(NormalClock));
    }

    [Test]
    public void DebugTimesTen_WinsOverSitting_NoTimesThirty()
    {
        m_Speed.SetFactor(3f);

        Assert.AreEqual(1f, m_Speed.TimeScale(DebugClock), "the clock runs x10 on its own; the time scale stays 1");
        Assert.AreEqual(3f, m_Speed.TimeScale(NormalClock), "x10 off: sitting counts again");
    }

    [Test]
    public void TheFactor_NeverSlowsDown()
    {
        m_Speed.SetFactor(0.5f);
        Assert.AreEqual(1f, m_Speed.Factor);
    }

    [Test]
    public void Reset_ForgetsHoldsAndFactor()
    {
        m_Speed.SetFactor(3f);
        m_Speed.Hold(m_NightCard);

        m_Speed.Reset();

        Assert.IsFalse(m_Speed.IsHeld);
        Assert.AreEqual(1f, m_Speed.TimeScale(NormalClock));
    }

    [Test]
    public void Changed_IsRaisedOnlyOnRealChanges()
    {
        int changes = 0;
        m_Speed.Changed += () => changes++;

        m_Speed.SetFactor(3f);
        m_Speed.SetFactor(3f);
        m_Speed.Hold(m_Pause);
        m_Speed.Hold(m_Pause);
        m_Speed.Release(m_Pause);
        m_Speed.ResetFactor();
        m_Speed.Reset();

        Assert.AreEqual(4, changes);
    }

    [Test]
    public void StandingUp_SpaceOrGamepadB_NotInThePause()
    {
        Assert.IsTrue(SeatRules.StandUpPressed(true, false, false));
        Assert.IsTrue(SeatRules.StandUpPressed(false, true, false));
        Assert.IsFalse(SeatRules.StandUpPressed(true, true, true), "Space and B belong to the menu in the pause");
        Assert.IsFalse(SeatRules.StandUpPressed(false, false, false));
    }

    [Test]
    public void SittingDown_OnlyOneSeat_NotKnockedOut_NotPaused_WithInput()
    {
        Assert.IsTrue(SeatRules.CanSitDown(false, false, false, true));
        Assert.IsFalse(SeatRules.CanSitDown(true, false, false, true), "already sitting");
        Assert.IsFalse(SeatRules.CanSitDown(false, true, false, true), "knocked out");
        Assert.IsFalse(SeatRules.CanSitDown(false, false, true, true), "paused");
        Assert.IsFalse(SeatRules.CanSitDown(false, false, false, false), "no control (end screen, fade)");
    }

    [Test]
    public void TheHint_OnlySaysHowToStandUp_AlsoWithAnOldEntry()
    {
        Assert.AreEqual("[Space] Stand up", SeatRules.HintText("[Space] Stand up"));
        Assert.AreEqual("[Leertaste] Aufstehen", SeatRules.HintText("×{0} – [Leertaste] Aufstehen"), "the factor is gone (#3521)");
        Assert.AreEqual("[B] Stand up", SeatRules.HintText("×{0} - [B] Stand up"));
        Assert.AreEqual(string.Empty, SeatRules.HintText(null), "table not loaded yet");
    }
}
