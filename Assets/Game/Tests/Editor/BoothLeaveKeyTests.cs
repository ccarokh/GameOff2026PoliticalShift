using NUnit.Framework;
using PoliticalShift.BallotMiniGame;

/**
 * Leaving the voting booth (#3491): Space or gamepad B, never while the first-visit
 * intro holds the timer. Esc is not a leave key at all - in the editor and the browser
 * it frees the cursor, and the game did not capture it again after the booth.
 */
public class BoothLeaveKeyTests
{
    [Test]
    public void Space_LeavesTheBooth()
    {
        Assert.IsTrue(BallotMiniGameController.LeavePressed(spacePressed: true, gamepadBackPressed: false, timerHeld: false));
    }

    [Test]
    public void GamepadB_LeavesTheBooth()
    {
        Assert.IsTrue(BallotMiniGameController.LeavePressed(spacePressed: false, gamepadBackPressed: true, timerHeld: false));
    }

    [Test]
    public void NothingPressed_StaysInTheBooth()
    {
        Assert.IsFalse(BallotMiniGameController.LeavePressed(spacePressed: false, gamepadBackPressed: false, timerHeld: false));
    }

    [Test]
    public void WhileTheIntroHoldsTheTimer_NothingLeaves()
    {
        Assert.IsFalse(BallotMiniGameController.LeavePressed(spacePressed: true, gamepadBackPressed: false, timerHeld: true));
        Assert.IsFalse(BallotMiniGameController.LeavePressed(spacePressed: false, gamepadBackPressed: true, timerHeld: true));
    }
}
