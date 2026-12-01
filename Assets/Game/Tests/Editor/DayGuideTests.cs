using NUnit.Framework;
using PoliticalShift.Shifts;

/**
 * The day guide (#3692): between the punch in and the first night the yellow line and an arrow
 * say what comes next - vote in a booth, change clothes at the mirror, punch in or out at the
 * clock. The vote and the change are taught once per player; the clock's arrow hangs whenever
 * the line asks for the clock.
 */
public class DayGuideTests
{
    private const bool OnShift = true;
    private const bool Open = true;
    private const bool Free = false;
    private const bool Recognized = true;
    private const bool Learnt = true;
    private const bool New = false;

    [Test]
    public void AfterThePunchIn_TheNewPlayerIsSentToTheBooths()
    {
        Assert.AreEqual(DayGuideStep.Vote, DayGuide.Step(OnShift, Open, Free, false, 3, New, New));
    }

    [Test]
    public void SeenVoting_HeIsSentToTheMirror_WhileACostumeIsLeft()
    {
        Assert.AreEqual(DayGuideStep.Change, DayGuide.Step(OnShift, Open, Free, Recognized, 2, Learnt, New));

        // Without a costume there is nothing to change into - that is the clock's "nothing left to do".
        Assert.AreEqual(DayGuideStep.None, DayGuide.Step(OnShift, Open, Free, Recognized, 0, Learnt, New));
    }

    [Test]
    public void EachStep_IsShownUntilItWasDoneOnce()
    {
        // Booth visited once: no more vote line, even in fresh clothes on another day.
        Assert.AreEqual(DayGuideStep.None, DayGuide.Step(OnShift, Open, Free, false, 3, Learnt, New));

        // Changed once: no more mirror line.
        Assert.AreEqual(DayGuideStep.None, DayGuide.Step(OnShift, Open, Free, Recognized, 2, Learnt, Learnt));
    }

    [Test]
    public void NothingIsAsked_BeforeTheShift_AtNight_OrWhileThePlayerIsBusy()
    {
        Assert.AreEqual(DayGuideStep.None, DayGuide.Step(false, Open, Free, false, 3, New, New), "before the punch in / fast forward");
        Assert.AreEqual(DayGuideStep.None, DayGuide.Step(OnShift, false, Free, false, 3, New, New), "polling station closed");
        Assert.AreEqual(DayGuideStep.None, DayGuide.Step(OnShift, Open, true, false, 3, New, New), "in a booth");
        Assert.AreEqual(DayGuideStep.None, DayGuide.Step(OnShift, Open, true, Recognized, 2, Learnt, New), "at the mirror");
    }

    [Test]
    public void TheBoothArrows_HangOnlyOverBoothsThatWouldTakeThePlayer()
    {
        Assert.IsTrue(DayGuide.AtBooth(DayGuideStep.Vote, true));
        Assert.IsFalse(DayGuide.AtBooth(DayGuideStep.Vote, false), "a voter is in it");
        Assert.IsFalse(DayGuide.AtBooth(DayGuideStep.Change, true));
        Assert.IsFalse(DayGuide.AtBooth(DayGuideStep.None, true));
    }

    [Test]
    public void TheMirrorArrow_FollowsTheChangeStep()
    {
        Assert.IsTrue(DayGuide.AtMirror(DayGuideStep.Change));
        Assert.IsFalse(DayGuide.AtMirror(DayGuideStep.Vote));
        Assert.IsFalse(DayGuide.AtMirror(DayGuideStep.None));
    }

    [Test]
    public void TheClockArrow_HangsWhileTheLineAsksForTheClock()
    {
        // Before the shift: punch in.
        Assert.IsTrue(DayGuide.AtClock(true, false, false, false));

        // Nothing left to do: punch out, by day and by night.
        Assert.IsTrue(DayGuide.AtClock(false, false, false, true));

        // On shift with work to do: no arrow.
        Assert.IsFalse(DayGuide.AtClock(false, false, false, false));
    }

    [Test]
    public void TheClockArrow_WaitsWhileTheLineSendsThePlayerElsewhereFirst()
    {
        // The time card (#3669) and the first upgrade (#3691) have their own arrows - never two targets.
        Assert.IsFalse(DayGuide.AtClock(true, true, false, false));
        Assert.IsFalse(DayGuide.AtClock(true, false, true, false));
    }
}
