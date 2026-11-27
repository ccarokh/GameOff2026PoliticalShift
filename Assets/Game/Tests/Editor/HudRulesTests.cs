using NUnit.Framework;
using PoliticalShift.BallotMiniGame;
using PoliticalShift.Hud;

public class HudRulesTests
{
    private const int VotingEnd = 720; // 20:00 in a run that starts at 08:00
    private const float RunEnd = 1320f; // 06:00

    [TestCase(0, false)]
    [TestCase(60, false)]
    [TestCase(120, true)]
    [TestCase(121, false)]
    [TestCase(240, true)]
    [TestCase(720, false)]
    [TestCase(840, true)]
    [TestCase(1320, false)]
    public void Projection_EveryTwoGameHours(int minute, bool due)
    {
        Assert.AreEqual(due, HudRules.ProjectionDue(minute, 2, VotingEnd, RunEnd));
    }

    [Test]
    public void Projection_EveryHour_AlsoWorks()
    {
        Assert.IsTrue(HudRules.ProjectionDue(60, 1, VotingEnd, RunEnd));
        Assert.IsFalse(HudRules.ProjectionDue(60, 0, VotingEnd, RunEnd));
    }

    [TestCase(659, true, false)]
    [TestCase(660, true, true)]
    [TestCase(660, false, false)]
    [TestCase(661, true, false)]
    public void PreWarning_OneHourBeforeTheClosing(int minute, bool open, bool due)
    {
        Assert.AreEqual(due, HudRules.PreWarnDue(minute, open, VotingEnd, 60));
    }

    [Test]
    public void PreWarning_Off_WithZeroMinutes()
    {
        Assert.IsFalse(HudRules.PreWarnDue(720, true, VotingEnd, 0));
    }

    [TestCase(10f, BoothPhase.Safe)]
    [TestCase(5.01f, BoothPhase.Safe)]
    [TestCase(5f, BoothPhase.Warn)]
    [TestCase(3.01f, BoothPhase.Warn)]
    [TestCase(3f, BoothPhase.Danger)]
    [TestCase(0f, BoothPhase.Danger)]
    public void BoothPhase_WarnsAt5_ShoutsAt3(float left, BoothPhase phase)
    {
        Assert.AreEqual(phase, HudRules.Phase(left, 5f, 3f));
    }

    [TestCase(BallotState.OnStack, false, BallotStep.Take)]
    [TestCase(BallotState.Dragging, false, BallotStep.Take)]
    [TestCase(BallotState.OnTable, false, BallotStep.Mark)]
    [TestCase(BallotState.OnTable, true, BallotStep.Fold)]
    [TestCase(BallotState.Folding, true, BallotStep.Fold)]
    [TestCase(BallotState.Folded, true, BallotStep.Insert)]
    [TestCase(BallotState.DraggingFolded, true, BallotStep.Insert)]
    public void BallotStep_FollowsTheBallot(BallotState state, bool ink, BallotStep step)
    {
        Assert.AreEqual(step, HudRules.Step(state, ink));
    }

    [Test]
    public void BoothMoney_LikeThePayout()
    {
        // Only the votes for the opponent cost money - invalid ballots are neutral (#3529).
        Assert.AreEqual(4 * 1 - 1 * 2, HudRules.BoothMoney(4, 1, 1, 2));
        Assert.AreEqual(7, HudRules.BoothMoney(7, 0, 1, 2));
        Assert.AreEqual(-4, HudRules.BoothMoney(0, 2, 1, 2));
        Assert.AreEqual(6 - 2, HudRules.BoothMoney(4 * 1.5f, 1, 1, 2), "with the streak");
    }

    [TestCase("VotingBooth_09", 9)]
    [TestCase("VotingBooth_10", 10)]
    [TestCase("VotingBooth", 0)]
    [TestCase("", 0)]
    public void BoothNumber_FromTheName(string name, int number)
    {
        Assert.AreEqual(number, HudRules.BoothNumber(name));
    }

    [TestCase(true, true, true)]
    [TestCase(true, false, false)]
    [TestCase(false, true, false)]
    [TestCase(false, false, false)]
    public void ClickToPlay_OnlyInTheBrowserWhileWaitingForTheClick(bool inBrowser, bool waiting, bool visible)
    {
        Assert.AreEqual(visible, HudRules.ClickToPlayVisible(inBrowser, waiting));
    }
}
