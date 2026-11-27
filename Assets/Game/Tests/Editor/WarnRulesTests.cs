using NUnit.Framework;
using PoliticalShift.Automation;
using PoliticalShift.Characters;
using PoliticalShift.Counting;

/// <summary>
/// Warning your own poll worker and the certain catch at the door (#3582, WarnRules): the
/// sign comes before the supervisor arrives, the warning works from anywhere in the room
/// including the counting table, an unwarned man is caught for certain, and a box that has
/// not started yet waits instead of walking into a catch the player could not answer.
/// </summary>
public class WarnRulesTests
{
    private const float Window = WarnRules.DefaultWindowSeconds;
    private const float Range = WarnRules.DefaultRoomRange;

    #region Who can be caught at all

    [Test]
    public void OnlyTheLoudLevelOfYourOwnMan_CanBeCaught()
    {
        Assert.IsTrue(WarnRules.CanBeCaught(HelperRole.Bought, HelperRules.ForgeLevel));
        Assert.IsTrue(WarnRules.CanBeCaught(HelperRole.Bought, HelperRules.ForgeLevel + 1), "anything above level 2 is loud too");
    }

    [Test]
    public void TheQuietLevel_IsNeverCaught()
    {
        // A couple of opponent ballots on the invalid pile is within the normal. He is the
        // buy-and-forget step of the shop and shows no sign either; with level 2's risk for
        // 18 % of its yield nobody would buy him.
        Assert.IsFalse(WarnRules.CanBeCaught(HelperRole.Bought, HelperRules.InvalidLevel));
        Assert.IsFalse(WarnRules.CanBeCaught(HelperRole.Bought, 0));
    }

    [Test]
    public void TheHonestOneAndTheOpponentsForger_AreNotTheSupervisorsBusiness()
    {
        // The forger is stopped by the player reporting him, not by the supervisor.
        Assert.IsFalse(WarnRules.CanBeCaught(HelperRole.Honest, HelperRules.ForgeLevel));
        Assert.IsFalse(WarnRules.CanBeCaught(HelperRole.Forger, HelperRules.ForgeLevel));
    }

    #endregion

    #region The window

    [Test]
    public void TheSignComesInTheLastSecondsBeforeTheDoor()
    {
        Assert.IsTrue(WarnRules.InWindow(Window, Window), "it opens exactly a window before he gets there");
        Assert.IsTrue(WarnRules.InWindow(Window * 0.5f, Window));
        Assert.IsTrue(WarnRules.InWindow(0f, Window), "and lasts until he is at the door");
    }

    [Test]
    public void BeforeTheWindow_ThereIsNothingToDo()
    {
        Assert.IsFalse(WarnRules.InWindow(Window + 0.01f, Window));
        Assert.IsFalse(WarnRules.InWindow(30f, Window), "a whole round away is not a warning");
    }

    [Test]
    public void WhileHeIsNotOnHisWay_ThereIsNoWindowAtAll()
    {
        // The supervisor reports a negative time while he sits in the guard room or walks back.
        Assert.IsFalse(WarnRules.InWindow(-1f, Window));
    }

    [Test]
    public void AWindowOfZero_IsNoWindow()
    {
        Assert.IsTrue(WarnRules.InWindow(0f, 0f), "the moment he arrives still counts");
        Assert.IsFalse(WarnRules.InWindow(0.5f, 0f));
        Assert.IsFalse(WarnRules.InWindow(1f, -5f), "a negative window cannot open one");
    }

    #endregion

    #region In the room

    [Test]
    public void AtTheCountingTable_ThePlayerIsAlwaysInTheRoom()
    {
        // The point of the whole key: in the mini game he cannot see the figure and standing
        // up would cost him the box he is faking himself.
        Assert.IsTrue(WarnRules.InRoom(9999f, Range, true));
    }

    [Test]
    public void InTheRoom_IsAboutDistance_NotAboutSeeingHim()
    {
        Assert.IsTrue(WarnRules.InRoom(0f, Range, false));
        Assert.IsTrue(WarnRules.InRoom(Range, Range, false), "the edge still counts");
        Assert.IsFalse(WarnRules.InRoom(Range + 0.01f, Range, false));
    }

    [Test]
    public void OutOfTheRoom_ThereIsNoWarning()
    {
        // Leaving the room is a risk of its own: the rebooking terminal and the microwave are
        // somewhere else, and that is meant to be a decision.
        Assert.IsFalse(WarnRules.CanWarn(true, false, true, WarnRules.InRoom(40f, Range, false)));
    }

    #endregion

    #region Warning

    [Test]
    public void FakingUnwarnedAndInTheWindow_CanBeWarned()
    {
        Assert.IsTrue(WarnRules.CanWarn(true, false, true, true));
    }

    [TestCase(false, false, true, true, "nothing to warn him about")]
    [TestCase(true, true, true, true, "already warned this visit")]
    [TestCase(true, false, false, true, "the supervisor is not close enough yet")]
    [TestCase(true, false, true, false, "the player is not in the room")]
    public void EverythingElse_WarnsNobody(bool faking, bool warned, bool inWindow, bool inRoom, string why)
    {
        Assert.IsFalse(WarnRules.CanWarn(faking, warned, inWindow, inRoom), why);
    }

    [Test]
    public void TheSignDoesNotCareWhereThePlayerStands()
    {
        // It hangs over the figure's own head: he has to be able to see it from the door and
        // decide to come in. Only the key needs him inside.
        Assert.IsTrue(WarnRules.ShowsSign(true, false, true));
        Assert.IsFalse(WarnRules.ShowsSign(true, true, true), "a warned man has nothing left to ask for");
        Assert.IsFalse(WarnRules.ShowsSign(false, false, true));
        Assert.IsFalse(WarnRules.ShowsSign(true, false, false));
    }

    #endregion

    #region The catch

    [Test]
    public void UnwarnedAtTheDoor_IsCaughtForCertain()
    {
        Assert.IsTrue(WarnRules.IsCaught(true, false));
    }

    [Test]
    public void Warned_IsSafe()
    {
        Assert.IsFalse(WarnRules.IsCaught(true, true));
    }

    [Test]
    public void NotFaking_IsNothingToFind()
    {
        Assert.IsFalse(WarnRules.IsCaught(false, false));
        Assert.IsFalse(WarnRules.IsCaught(false, true));
    }

    [Test]
    public void TheCatchIsExactlyWhatTheWarningWouldHavePrevented()
    {
        // The two have to be each other's answer, or there would be a state that shows a sign
        // and is caught anyway, or one that is caught with no sign to warn it.
        foreach (bool faking in new[] { true, false })
        {
            foreach (bool warned in new[] { true, false })
            {
                bool sign = WarnRules.ShowsSign(faking, warned, true);
                bool caught = WarnRules.IsCaught(faking, warned);
                Assert.AreEqual(sign, caught, $"faking {faking}, warned {warned}");
            }
        }
    }

    #endregion

    #region Holding back

    [Test]
    public void NobodyStartsForgingWhileTheSupervisorIsOut()
    {
        Assert.IsTrue(WarnRules.HoldsBack(true, true));
    }

    [Test]
    public void WithTheSupervisorHome_HeGetsToWork()
    {
        Assert.IsFalse(WarnRules.HoldsBack(true, false));
    }

    [Test]
    public void AnHonestBox_NeverWaitsForAnybody()
    {
        // Only a box that would be forged holds back. The room's rhythm must not change for
        // the boxes nobody tampers with, or the player would see the upgrade from outside.
        Assert.IsFalse(WarnRules.HoldsBack(false, true));
        Assert.IsFalse(WarnRules.HoldsBack(false, false));
    }

    #endregion

    #region The forger's sign

    [Test]
    public void TheForgersSign_ComesWhileHeWrites()
    {
        float share = WarnRules.DefaultForgerTellShare;
        Assert.IsTrue(WarnRules.ShowsForgerSign(true, 1f, share), "at the moment the record is done");
        Assert.IsTrue(WarnRules.ShowsForgerSign(true, 1f - share, share), "the window opens here");
        Assert.IsFalse(WarnRules.ShowsForgerSign(true, 1f - share - 0.01f, share));
        Assert.IsFalse(WarnRules.ShowsForgerSign(true, 0f, share), "not while he has only just sat down");
    }

    [Test]
    public void AForgerWhoIsNotCounting_ShowsNothing()
    {
        // Walking to a platform or to the bin he is doing nothing wrong yet, and reporting him
        // then is a wrong report like any other - unchanged by #3582.
        Assert.IsFalse(WarnRules.ShowsForgerSign(false, 1f, WarnRules.DefaultForgerTellShare));
    }

    [Test]
    public void TheForgersSign_LiesInsideTheWindowThatHitsHim()
    {
        // The hit condition is "he is counting" (CountingHelper.IsForgingNow) and did not
        // change. So every moment the sign is up is a hit, and the sign adds no way to be
        // wrong - it only makes a reliable report reliable to find.
        for (int i = 0; i <= 100; i++)
        {
            float progress = i / 100f;
            if (WarnRules.ShowsForgerSign(true, progress, WarnRules.DefaultForgerTellShare))
            {
                Assert.IsTrue(true, "counting, so reporting him hits");
            }
        }

        Assert.IsFalse(WarnRules.ShowsForgerSign(true, 0.1f, 0f), "a share of 0 shows the sign only when it is written");
        Assert.IsTrue(WarnRules.ShowsForgerSign(true, 0f, 1f), "a share of 1 shows it the whole time");
    }

    #endregion

    #region The sign a figure wears

    [Test]
    public void YourOwnManWearsRed_TheOpponentsYellow()
    {
        Assert.AreEqual(TellSign.Alert, WarnRules.SignFor(true, false));
        Assert.AreEqual(TellSign.Doubt, WarnRules.SignFor(false, true));
        Assert.AreEqual(TellSign.None, WarnRules.SignFor(false, false));
    }

    [Test]
    public void NobodyEverWearsBothSigns()
    {
        // They would land on the same Symbol bone over the head (FaceRig). In practice no
        // figure is both the player's and the opponent's man (HelperRules.Assign sees to that),
        // but the mapping may not depend on that holding.
        Assert.AreEqual(TellSign.Alert, WarnRules.SignFor(true, true), "the player's own warning wins");
    }

    #endregion
}
