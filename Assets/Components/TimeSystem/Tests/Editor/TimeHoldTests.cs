using NUnit.Framework;
using TimeSystem;
using UnityEngine;

/**
 * Stopping the game time while a card is open (TimeHold): held by anybody the time stands
 * still, and the time scale comes back once the last one lets go.
 */
public class TimeHoldTests
{
    private float m_Before;

    [SetUp]
    public void SetUp()
    {
        m_Before = Time.timeScale;
        TimeHold.ReleaseAll();
        Time.timeScale = 1f;
    }

    [TearDown]
    public void TearDown()
    {
        TimeHold.ReleaseAll();
        Time.timeScale = m_Before;
    }

    [Test]
    public void Hold_StopsTheTime_ReleaseBringsItBack()
    {
        var card = new object();

        TimeHold.Set(card, true);
        Assert.AreEqual(0f, Time.timeScale);
        Assert.IsTrue(TimeHold.IsHeld);

        TimeHold.Set(card, false);
        Assert.AreEqual(1f, Time.timeScale);
        Assert.IsFalse(TimeHold.IsHeld);
    }

    [Test]
    public void TwoHolders_TimeRunsOnlyWhenBothLetGo()
    {
        object a = new object(), b = new object();
        TimeHold.Set(a, true);
        TimeHold.Set(b, true);

        TimeHold.Set(a, false);
        Assert.AreEqual(0f, Time.timeScale);

        TimeHold.Set(b, false);
        Assert.AreEqual(1f, Time.timeScale);
    }

    [Test]
    public void StillHeld_PutsTheTimeBackToZero()
    {
        // E.g. the pause menu closed and set the time scale to 1 while a card is still open.
        var card = new object();
        TimeHold.Set(card, true);
        Time.timeScale = 1f;

        TimeHold.Set(card, true);

        Assert.AreEqual(0f, Time.timeScale);
    }

    [Test]
    public void Release_WithoutHold_ChangesNothing()
    {
        Time.timeScale = 0.5f;

        TimeHold.Set(new object(), false);

        Assert.AreEqual(0.5f, Time.timeScale);
    }
}
