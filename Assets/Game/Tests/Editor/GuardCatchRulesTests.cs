using NUnit.Framework;
using PoliticalShift.Guard;

/**
 * The supervisor catching the player brawling in the corridor by day (#3526): when he
 * notices an attack and when he does not. Start values: he makes out a swing 18 m away,
 * while walking only within 80 degrees of his way (4 m behind his back), nothing at all
 * on his break, for 1 s after it, through a wall, or within 12 s of the last catch.
 */
public class GuardCatchRulesTests
{
    /// <summary>Seconds since his last break - at his post it is always ages.</summary>
    private const float AtWork = 60f;

    /// <summary>Seconds since his last catch - long enough for the cooldown to be over.</summary>
    private const float LongSince = 60f;

    private GuardWatchSettings m_Settings;

    [SetUp]
    public void SetUp()
    {
        m_Settings = new GuardWatchSettings();
    }

    [Test]
    public void OnBreak_NothingIsNoticed()
    {
        Assert.IsFalse(GuardCatchRules.IsWatching(GuardPhase.OnBreak, AtWork, m_Settings.GraceSeconds));
        Assert.IsFalse(Catch(GuardPhase.OnBreak, AtWork, true, 0.5f, 0f), "even right in front of him");
    }

    [Test]
    public void AtHisPost_HeWatchesTheWholeHall()
    {
        Assert.IsTrue(Catch(GuardPhase.AtPost, AtWork, true, 10f, 0f), "in front of him");
        Assert.IsTrue(Catch(GuardPhase.AtPost, AtWork, true, 10f, 175f), "and behind him: he stands and scans");
        Assert.AreEqual(GuardCatchRules.PostHalfAngle, GuardCatchRules.ScanHalfAngle(GuardPhase.AtPost, m_Settings.WalkHalfAngle));
    }

    [Test]
    public void FartherThanHeCanSee_NotNoticed()
    {
        Assert.IsTrue(Catch(GuardPhase.AtPost, AtWork, true, m_Settings.SightRange - 0.5f, 0f));
        Assert.IsFalse(Catch(GuardPhase.AtPost, AtWork, true, m_Settings.SightRange + 0.5f, 0f),
            "the far end of the corridor is out of his reach");
    }

    [Test]
    public void ThroughAWall_NeverNoticed()
    {
        Assert.IsFalse(Catch(GuardPhase.AtPost, AtWork, false, 1f, 0f), "a wall between them, however close");
        Assert.IsFalse(Catch(GuardPhase.Walking, AtWork, false, 1f, 0f));
    }

    [Test]
    public void Walking_OnlySeesWhereHeGoes()
    {
        Assert.IsTrue(Catch(GuardPhase.Walking, AtWork, true, 12f, m_Settings.WalkHalfAngle - 5f), "ahead of him");
        Assert.IsFalse(Catch(GuardPhase.Walking, AtWork, true, 12f, m_Settings.WalkHalfAngle + 5f), "off to the side");
    }

    [Test]
    public void Walking_BehindHisBack_OnlyWithinEarshot()
    {
        Assert.IsTrue(Catch(GuardPhase.Walking, AtWork, true, m_Settings.Earshot - 0.5f, 180f), "he hears it");
        Assert.IsFalse(Catch(GuardPhase.Walking, AtWork, true, m_Settings.Earshot + 0.5f, 180f));
    }

    [Test]
    public void RightAfterTheBreak_HeIsStillPuttingHisMugDown()
    {
        Assert.IsFalse(GuardCatchRules.IsWatching(GuardPhase.Walking, m_Settings.GraceSeconds - 0.1f, m_Settings.GraceSeconds));
        Assert.IsFalse(Catch(GuardPhase.Walking, m_Settings.GraceSeconds - 0.1f, true, 2f, 0f), "the beat to stop swinging");
        Assert.IsTrue(Catch(GuardPhase.Walking, m_Settings.GraceSeconds + 0.1f, true, 2f, 0f), "and then he is back on duty");
    }

    [Test]
    public void OneCatchPerBrawl()
    {
        Assert.IsTrue(Catch(GuardPhase.AtPost, AtWork, true, 5f, 0f, LongSince));
        Assert.IsFalse(Catch(GuardPhase.AtPost, AtWork, true, 5f, 0f, m_Settings.CatchCooldownSeconds - 1f),
            "the next hits of the same brawl are free");
        Assert.IsTrue(Catch(GuardPhase.AtPost, AtWork, true, 5f, 0f, m_Settings.CatchCooldownSeconds));
    }

    [Test]
    public void NoticesIgnoresTheCooldown()
    {
        Assert.IsTrue(GuardCatchRules.Notices(GuardPhase.AtPost, AtWork, true, 5f, 0f, m_Settings),
            "he sees it - whether it costs anything is the cooldown's business");
        Assert.IsFalse(Catch(GuardPhase.AtPost, AtWork, true, 5f, 0f, 0f));
    }

    [Test]
    public void WithoutSettings_NobodyIsCaught()
    {
        Assert.IsFalse(GuardCatchRules.Notices(GuardPhase.AtPost, AtWork, true, 1f, 0f, null));
        Assert.IsFalse(GuardCatchRules.IsCatch(GuardPhase.AtPost, AtWork, true, 1f, 0f, LongSince, null));
    }

    private bool Catch(GuardPhase phase, float sinceBreakEnded, bool clearLine, float distance, float angle,
        float sinceLastCatch = LongSince)
    {
        return GuardCatchRules.IsCatch(phase, sinceBreakEnded, clearLine, distance, angle, sinceLastCatch, m_Settings);
    }
}
