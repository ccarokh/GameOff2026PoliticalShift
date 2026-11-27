using NUnit.Framework;
using PoliticalShift.Health;

/**
 * The player's hits and knock-out (#3469): counting hits, knocked out at the last one,
 * the count reset after a quiet while, the short knock-out sequence (fall, black - the
 * moment the player is moved to their room - and waking up).
 */
public class PlayerHealthStateTests
{
    private static PlayerHealthState Default()
    {
        return new PlayerHealthState(3, 10f, 0.8f, 0.9f);
    }

    [Test]
    public void StartsStandingWithoutHits()
    {
        var state = Default();

        Assert.AreEqual(0, state.Hits);
        Assert.IsFalse(state.IsKnockedOut);
        Assert.AreEqual(0f, state.Severity);
    }

    [Test]
    public void Hits_AreCounted_TheThirdKnocksOut()
    {
        var state = Default();
        int knockOuts = 0;
        state.KnockedOut += () => knockOuts++;

        Assert.IsTrue(state.TakeHit());
        Assert.IsTrue(state.TakeHit());
        Assert.AreEqual(2, state.Hits);
        Assert.IsFalse(state.IsKnockedOut);
        Assert.AreEqual(0, knockOuts);

        Assert.IsTrue(state.TakeHit());
        Assert.IsTrue(state.IsKnockedOut);
        Assert.AreEqual(1, knockOuts);
    }

    [Test]
    public void KnockedOut_TakesNoMoreHits()
    {
        var state = Default();
        state.TakeHit();
        state.TakeHit();
        state.TakeHit();

        Assert.IsFalse(state.TakeHit());
        Assert.AreEqual(3, state.Hits);
    }

    [Test]
    public void Severity_GrowsClearlyFromTheFirstToTheSecondHit()
    {
        var state = Default();
        state.TakeHit();
        float first = state.Severity;
        state.TakeHit();
        float second = state.Severity;

        Assert.Greater(first, 0f);
        Assert.AreEqual(1f, second, 1e-5f, "the last hit before the knock-out is the strongest");
        Assert.GreaterOrEqual(second - first, 0.4f, "a clear difference");
    }

    [Test]
    public void SeverityFor_WorksForOtherHitCounts()
    {
        Assert.AreEqual(0f, PlayerHealthState.SeverityFor(0, 5));
        Assert.AreEqual(0.25f, PlayerHealthState.SeverityFor(1, 5), 1e-5f);
        Assert.AreEqual(1f, PlayerHealthState.SeverityFor(4, 5), 1e-5f);
        Assert.AreEqual(1f, PlayerHealthState.SeverityFor(1, 1), 1e-5f, "one hit knocks out: no warning");
    }

    [Test]
    public void TenQuietSeconds_ResetTheCount()
    {
        var state = Default();
        bool recovered = false;
        state.Recovered += () => recovered = true;
        state.TakeHit();
        state.TakeHit();

        state.Tick(9.9f);
        Assert.AreEqual(2, state.Hits, "not yet");

        state.Tick(0.2f);
        Assert.AreEqual(0, state.Hits);
        Assert.AreEqual(0f, state.Severity);
        Assert.IsTrue(recovered);
    }

    [Test]
    public void EveryHit_StartsTheTenSecondsOver()
    {
        var state = Default();
        state.TakeHit();
        state.Tick(8f);
        state.TakeHit();
        state.Tick(8f);

        Assert.AreEqual(2, state.Hits, "16 s since the first hit, but only 8 since the second");

        state.Tick(2.1f);
        Assert.AreEqual(0, state.Hits);
    }

    [Test]
    public void AfterTheReset_TheNextHitIsTheFirstAgain()
    {
        var state = Default();
        state.TakeHit();
        state.TakeHit();
        state.Tick(10f);

        state.TakeHit();
        Assert.AreEqual(1, state.Hits);
        Assert.IsFalse(state.IsKnockedOut);
    }

    private static PlayerHealthState KnockedOut()
    {
        var state = Default();
        state.TakeHit();
        state.TakeHit();
        state.TakeHit();
        return state;
    }

    [Test]
    public void KnockedOut_BlacksOutAfterTheFall_ThenStandsUpWithoutHits()
    {
        var state = KnockedOut();
        int blackouts = 0;
        bool stoodUp = false;
        state.BlackedOut += () => blackouts++;
        state.StoodUp += () => stoodUp = true;

        state.Tick(0.79f);
        Assert.IsFalse(state.IsWaking, "still falling");
        Assert.AreEqual(1f, state.Severity, "full vignette while falling");
        Assert.AreEqual(0, blackouts);

        state.Tick(0.02f);
        Assert.IsTrue(state.IsWaking);
        Assert.AreEqual(1, blackouts, "the black moment: move the player now");
        Assert.AreEqual(0f, state.Severity, "no vignette in the room");
        Assert.IsTrue(state.IsKnockedOut, "still no control while waking");

        state.Tick(0.8f);
        Assert.IsTrue(state.IsKnockedOut);
        Assert.AreEqual(1, blackouts, "only once");

        state.Tick(0.1f);
        Assert.IsFalse(state.IsKnockedOut);
        Assert.IsTrue(stoodUp);
        Assert.AreEqual(0, state.Hits);
        Assert.AreEqual(0f, state.Severity);
    }

    [Test]
    public void KnockOut_IsShort()
    {
        Assert.AreEqual(1.7f, Default().KnockOutSeconds, 1e-5f, "fall + wake, a second or two - no lying around");
    }

    [Test]
    public void OneLongStep_StillBlacksOutBeforeStandingUp()
    {
        var state = KnockedOut();
        var order = new System.Collections.Generic.List<string>();
        state.BlackedOut += () => order.Add("black");
        state.StoodUp += () => order.Add("up");

        state.Tick(5f);

        CollectionAssert.AreEqual(new[] { "black", "up" }, order);
    }

    [Test]
    public void WhileWaking_NoHitsLand()
    {
        var state = KnockedOut();
        state.Tick(1f);

        Assert.IsTrue(state.IsWaking);
        Assert.IsFalse(state.TakeHit());
    }

    [Test]
    public void TheResetTime_DoesNotEndAKnockOut()
    {
        var state = new PlayerHealthState(3, 0.5f, 0.8f, 0.9f);
        state.TakeHit();
        state.TakeHit();
        state.TakeHit();

        state.Tick(0.6f);

        Assert.IsTrue(state.IsKnockedOut);
        Assert.AreEqual(3, state.Hits);
    }

    [Test]
    public void AfterStandingUp_ThreeHitsAreNeededAgain()
    {
        var state = Default();
        for (int i = 0; i < 3; i++)
        {
            state.TakeHit();
        }

        state.Tick(2f);
        state.TakeHit();
        state.TakeHit();

        Assert.IsFalse(state.IsKnockedOut);
    }

    [Test]
    public void NoTime_ChangesNothing()
    {
        var state = Default();
        state.TakeHit();
        state.Tick(0f);
        state.Tick(-5f);

        Assert.AreEqual(1, state.Hits);
        Assert.AreEqual(0f, state.SinceLastHit);
    }

    [Test]
    public void CanBeHit_NotKnockedOut_NotInABooth_NotPaused()
    {
        Assert.IsTrue(PlayerHealthState.CanBeHit(false, false, false));
        Assert.IsFalse(PlayerHealthState.CanBeHit(true, false, false), "knocked out");
        Assert.IsFalse(PlayerHealthState.CanBeHit(false, true, false), "in a booth");
        Assert.IsFalse(PlayerHealthState.CanBeHit(false, false, true), "paused");
    }

    [Test]
    public void OtherSettings_AreUsed()
    {
        var state = new PlayerHealthState(1, 3f, 2f, 3f);

        state.TakeHit();
        Assert.IsTrue(state.IsKnockedOut, "one hit is enough");

        state.Tick(5f);
        Assert.IsFalse(state.IsKnockedOut);
    }

    [Test]
    public void InvalidSettings_AreClamped()
    {
        var state = new PlayerHealthState(0, -1f, -1f, -1f);

        Assert.AreEqual(1, state.HitsToKnockOut);
        Assert.AreEqual(0f, state.ResetSeconds);
        Assert.AreEqual(0f, state.FallSeconds);
        Assert.AreEqual(0f, state.WakeSeconds);
    }
}
