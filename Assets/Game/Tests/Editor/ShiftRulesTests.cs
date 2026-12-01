using NUnit.Framework;
using PoliticalShift.Shifts;

/**
 * The punch clock (#3521): which shift it is on, when punching out is sensible and what its
 * hint says - plus the states it walks through (waiting for the punch in, on shift, fast
 * forward) and the hold that starts the fast forward.
 */
public class ShiftRulesTests
{
    private const bool Open = true;
    private const bool Closed = false;

    #region Which shift

    [Test]
    public void TheDayLastsAsLongAsTheVotingIsOpen()
    {
        Assert.AreEqual(ShiftKind.Day, ShiftRules.Kind(Open));
        Assert.AreEqual(ShiftKind.Night, ShiftRules.Kind(Closed));
    }

    [Test]
    public void TheFastForwardRunsUntilTheWindowOfItsShiftCloses()
    {
        Assert.IsTrue(ShiftRules.ShiftWindowOpen(ShiftKind.Day, Open, Closed));
        Assert.IsFalse(ShiftRules.ShiftWindowOpen(ShiftKind.Day, Closed, Open), "voting over: the day shift ends");
        Assert.IsTrue(ShiftRules.ShiftWindowOpen(ShiftKind.Night, Closed, Open));
        Assert.IsFalse(ShiftRules.ShiftWindowOpen(ShiftKind.Night, Closed, Closed), "counting over: the night ends");
    }

    [Test]
    public void OutsideOfBothWindowsNoShiftRuns()
    {
        Assert.IsFalse(ShiftRules.IsShiftRunning(Closed, Closed));
        Assert.IsTrue(ShiftRules.IsShiftRunning(Open, Closed));
        Assert.IsTrue(ShiftRules.IsShiftRunning(Closed, Open));
    }

    #endregion

    #region Punching out

    [Test]
    public void ByDay_PunchingOutEarlyIsAllowed()
    {
        Assert.IsTrue(ShiftRules.CanPunchOut(Open, Closed, false, false, false, 0));
        Assert.IsTrue(ShiftRules.CanPunchOut(Open, Closed, false, false, false, 5),
            "boxes of a night that has not begun hold nobody back");
    }

    [Test]
    public void PunchingOutNeedsARunningShift_NoPause_NoEndScreen_AndFreeHands()
    {
        Assert.IsFalse(ShiftRules.CanPunchOut(Closed, Closed, false, false, false, 0), "no shift running");
        Assert.IsFalse(ShiftRules.CanPunchOut(Open, Closed, true, false, false, 0), "the election is over");
        Assert.IsFalse(ShiftRules.CanPunchOut(Open, Closed, false, true, false, 0), "paused");
        Assert.IsFalse(ShiftRules.CanPunchOut(Open, Closed, false, false, true, 0), "in a booth / at the table");
    }

    [Test]
    public void ByNight_TheClockRefuses_WhileABoxIsStillWaiting()
    {
        Assert.IsFalse(ShiftRules.CanPunchOut(Closed, Open, false, false, false, 4), "four boxes left");
        Assert.IsFalse(ShiftRules.CanPunchOut(Closed, Open, false, false, false, 1), "one box left");
        Assert.IsTrue(ShiftRules.CanPunchOut(Closed, Open, false, false, false, 0), "all counted");
    }

    [Test]
    public void WhileBothWindowsOverlap_TheBoxesStillBlock()
    {
        Assert.IsFalse(ShiftRules.CanPunchOut(Open, Open, false, false, false, 2));
        Assert.IsTrue(ShiftRules.CanPunchOut(Open, Open, false, false, false, 0));
    }

    [Test]
    public void TheRefusalNamesHowManyBoxesAreLeft()
    {
        PunchPrompt blocked = ShiftRules.BlockedPrompt(PunchState.OnShift, Open, 4);
        Assert.AreEqual("punch_out_boxes", blocked.Key);
        Assert.AreEqual(4, blocked.Count);

        Assert.AreEqual("punch_out_box_one", ShiftRules.BlockedPrompt(PunchState.OnShift, Open, 1).Key);
        Assert.AreEqual(string.Empty, ShiftRules.BlockedPrompt(PunchState.OnShift, Open, 0).Key, "nothing to refuse");
        Assert.AreEqual(string.Empty, ShiftRules.BlockedPrompt(PunchState.OnShift, Closed, 4).Key, "no counting window");
        Assert.AreEqual(string.Empty, ShiftRules.BlockedPrompt(PunchState.BeforeShift, Open, 4).Key, "not punched in yet");
        Assert.AreEqual(string.Empty, ShiftRules.BlockedPrompt(PunchState.FastForward, Open, 4).Key, "already running out");
    }

    #endregion

    #region Nothing left to do

    [Test]
    public void Day_NothingLeftToDo_WhenTheCostumesAreUsedUp()
    {
        Assert.IsFalse(ShiftRules.NothingLeftToDo(Open, Closed, false, 0, false), "he can still vote");
        Assert.IsTrue(ShiftRules.NothingLeftToDo(Open, Closed, true, 0, false));
    }

    [Test]
    public void Day_NotWhileHeIsInABooth()
    {
        Assert.IsFalse(ShiftRules.NothingLeftToDo(Open, Closed, true, 0, true));
    }

    [Test]
    public void Night_NothingLeftToDo_WhenNoBoxIsLeftForHim()
    {
        Assert.IsFalse(ShiftRules.NothingLeftToDo(Closed, Open, true, 2, false), "two boxes are waiting");
        Assert.IsFalse(ShiftRules.NothingLeftToDo(Closed, Open, true, 1, false), "one in his hands or on the table");
        Assert.IsTrue(ShiftRules.NothingLeftToDo(Closed, Open, true, 0, false));
    }

    [Test]
    public void Night_NotWhileHeSitsAtTheTable()
    {
        Assert.IsFalse(ShiftRules.NothingLeftToDo(Closed, Open, true, 0, true));
    }

    [Test]
    public void WhileBothWindowsOverlap_BothHaveToBeDone()
    {
        Assert.IsFalse(ShiftRules.NothingLeftToDo(Open, Open, false, 0, false), "costumes left");
        Assert.IsFalse(ShiftRules.NothingLeftToDo(Open, Open, true, 1, false), "a box left");
        Assert.IsTrue(ShiftRules.NothingLeftToDo(Open, Open, true, 0, false));
    }

    [Test]
    public void OutsideOfTheWindows_NothingIsSaid()
    {
        Assert.IsFalse(ShiftRules.NothingLeftToDo(Closed, Closed, true, 0, false));
    }

    #endregion

    #region The hint

    [Test]
    public void BeforeTheShift_TheClockSaysPunchIn()
    {
        PunchPrompt prompt = ShiftRules.PromptFor(PunchState.BeforeShift, Open, 3, true);
        Assert.AreEqual("punch_in", prompt.Key);
        Assert.AreEqual(0, prompt.Count);
    }

    [Test]
    public void Day_TheHintNamesTheCostumesLeft()
    {
        PunchPrompt prompt = ShiftRules.PromptFor(PunchState.OnShift, Open, 2, false);
        Assert.AreEqual("punch_out_costumes", prompt.Key);
        Assert.AreEqual(2, prompt.Count);
    }

    [Test]
    public void Day_OneCostumeHasItsOwnEntry()
    {
        Assert.AreEqual("punch_out_costume_one", ShiftRules.PromptFor(PunchState.OnShift, Open, 1, false).Key);
    }

    [Test]
    public void Day_WithoutCostumes_TheVoteHeCouldStillCastCounts()
    {
        Assert.AreEqual("punch_out_vote_left", ShiftRules.PromptFor(PunchState.OnShift, Open, 0, true).Key);
        Assert.AreEqual("punch_out", ShiftRules.PromptFor(PunchState.OnShift, Open, 0, false).Key);
    }

    [Test]
    public void Night_TheHintIsThePlainOne_TheBoxesRefuseInstead()
    {
        Assert.AreEqual("punch_out", ShiftRules.PromptFor(PunchState.OnShift, Closed, 0, false).Key);
    }

    [Test]
    public void TheHoldShowsBehindTheHint()
    {
        Assert.AreEqual("Punch out", ShiftRules.WithHoldBar("Punch out", 0f), "nothing before the player holds");
        Assert.AreEqual("Punch out  [===...]", ShiftRules.WithHoldBar("Punch out", 0.5f));
        Assert.AreEqual("Punch out  [======]", ShiftRules.WithHoldBar("Punch out", 1f));
        Assert.AreEqual(string.Empty, ShiftRules.WithHoldBar(null, 0f), "table not loaded yet");
    }

    [Test]
    public void TheFactorIsWrittenLikeTheClocksDebugSpeed()
    {
        Assert.AreEqual("×8", ShiftRules.FactorLabel(8f));
        Assert.AreEqual("×2.5", ShiftRules.FactorLabel(2.5f));
    }

    #endregion

    #region Holding and keys

    [Test]
    public void TheHoldTakesAFullSecond()
    {
        Assert.AreEqual(0f, ShiftRules.HoldProgress(0f, 1f));
        Assert.AreEqual(0.5f, ShiftRules.HoldProgress(0.5f, 1f), 0.0001f);
        Assert.AreEqual(1f, ShiftRules.HoldProgress(2f, 1f), "never past the end");
        Assert.IsFalse(ShiftRules.HoldDone(0.99f, 1f));
        Assert.IsTrue(ShiftRules.HoldDone(1f, 1f));
    }

    [Test]
    public void Cancelling_SpaceOrGamepadB_NotInThePause()
    {
        Assert.IsTrue(ShiftRules.CancelPressed(true, false, false));
        Assert.IsTrue(ShiftRules.CancelPressed(false, true, false));
        Assert.IsFalse(ShiftRules.CancelPressed(true, true, true), "Space and B belong to the menu in the pause");
        Assert.IsFalse(ShiftRules.CancelPressed(false, false, false));
    }

    #endregion

    #region States

    [Test]
    public void TheTimeStandsStillUntilThePlayerPunchesIn()
    {
        Assert.IsTrue(ShiftRules.TimeHeld(PunchState.BeforeShift));
        Assert.IsFalse(ShiftRules.TimeHeld(PunchState.OnShift));
        Assert.IsFalse(ShiftRules.TimeHeld(PunchState.FastForward));
    }

    [Test]
    public void OnlyTheFastForwardSpeedsTheGameUp()
    {
        Assert.AreEqual(1f, ShiftRules.FactorFor(PunchState.BeforeShift, 8f));
        Assert.AreEqual(1f, ShiftRules.FactorFor(PunchState.OnShift, 8f));
        Assert.AreEqual(8f, ShiftRules.FactorFor(PunchState.FastForward, 8f));
    }

    [Test]
    public void PunchIn_Then_PunchOut_Then_Stop()
    {
        PunchState state = PunchState.BeforeShift;

        state = ShiftRules.AfterPunchIn(state);
        Assert.AreEqual(PunchState.OnShift, state);

        state = ShiftRules.AfterPunchOut(state);
        Assert.AreEqual(PunchState.FastForward, state);

        state = ShiftRules.AfterStop(state);
        Assert.AreEqual(PunchState.OnShift, state, "the shift goes on at normal speed");
    }

    [Test]
    public void PunchingInTwice_AndStoppingWithoutAFastForward_ChangeNothing()
    {
        Assert.AreEqual(PunchState.OnShift, ShiftRules.AfterPunchIn(PunchState.OnShift));
        Assert.AreEqual(PunchState.FastForward, ShiftRules.AfterPunchIn(PunchState.FastForward));
        Assert.AreEqual(PunchState.OnShift, ShiftRules.AfterStop(PunchState.OnShift));
        Assert.AreEqual(PunchState.BeforeShift, ShiftRules.AfterStop(PunchState.BeforeShift));
    }

    [Test]
    public void PunchingOutBeforeTheShift_IsNotPossible()
    {
        Assert.AreEqual(PunchState.BeforeShift, ShiftRules.AfterPunchOut(PunchState.BeforeShift));
    }

    [Test]
    public void AWorkedShift_PaysAWageAtTheClock()
    {
        // #3488: a flat wage per shift is worth far more to somebody who earns little. The
        // campaign measurement of 19.11.2026 had a beginner taking home about 30 EUR a day
        // and a skilled player about 204 - and the beginner is the one the shop runs away
        // from. It is paid at the clock, so it also rewards using the punch clock at all.
        ShiftSettings settings = ShiftSettings.CreateDefault();
        try
        {
            Assert.AreEqual(ShiftSettings.DefaultShiftWage, settings.ShiftWage);
            Assert.Greater(settings.ShiftWage, 0);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(settings);
        }
    }

    [Test]
    public void TheHintOfTheClock_TakesTheBoxInsteadOfLyingOnIt()
    {
        // #3521: the yellow box at the bottom and the white hint of the overlay both sat at the
        // bottom centre (box at y = 200, hint at y = 220, 46 and 60 px tall), so looking at the
        // clock wrote the animated hint "[E] Punch in  [==....]" right across the box. There is
        // one box now and one text in it: the hint takes the place of the objective text.
        Assert.AreEqual(ShiftLine.Prompt, ShiftRules.LineKind(true, true, true, true));
        Assert.AreEqual(ShiftLine.Prompt, ShiftRules.LineKind(true, false, false, false));
        Assert.AreEqual(ShiftLine.PunchIn, ShiftRules.LineKind(false, true, false, true));
        Assert.AreEqual(ShiftLine.Objective, ShiftRules.LineKind(false, false, false, true));
        Assert.AreEqual(ShiftLine.None, ShiftRules.LineKind(false, false, false, false));
    }

    [Test]
    public void TheDayGuide_StandsBehindThePromptAndThePunchIn()
    {
        // #3692: what the player looks at still wins the box, the punch in before the shift too.
        Assert.AreEqual(ShiftLine.Prompt, ShiftRules.LineKind(true, false, true, false));
        Assert.AreEqual(ShiftLine.PunchIn, ShiftRules.LineKind(false, true, true, false));
        Assert.AreEqual(ShiftLine.Guide, ShiftRules.LineKind(false, false, true, false));
        Assert.AreEqual(ShiftLine.Guide, ShiftRules.LineKind(false, false, true, true));
    }

    [Test]
    public void TheHoldBar_OnlyGrowsOnceTheButtonIsHeld()
    {
        // What the box shows while punching out: the same line, with the bar behind it.
        Assert.AreEqual("Punch out", ShiftRules.WithHoldBar("Punch out", 0f));
        Assert.AreEqual("Punch out  [===...]", ShiftRules.WithHoldBar("Punch out", 0.5f));
        Assert.AreEqual("Punch out  [======]", ShiftRules.WithHoldBar("Punch out", 1f));
    }

    [Test]
    public void TheStartRoomDoor_IsLockedOnlyUntilThePunchIn()
    {
        // #3532: a door keeps the player in the start room instead of a frozen game.
        Assert.IsTrue(ShiftRules.DoorLocked(PunchState.BeforeShift));
        Assert.IsFalse(ShiftRules.DoorLocked(PunchState.OnShift));
        Assert.IsFalse(ShiftRules.DoorLocked(PunchState.FastForward));
        Assert.IsFalse(ShiftRules.DoorLocked(ShiftRules.AfterPunchIn(PunchState.BeforeShift)));
    }

    #endregion

    #region Time card (#3669)

    [Test]
    public void TimeCard_OnlyDayOne_UntilTaken()
    {
        Assert.IsTrue(ShiftRules.NeedsTimeCard(1, false), "day 1: the card still hangs on the whiteboard");
        Assert.IsFalse(ShiftRules.NeedsTimeCard(1, true), "taken - the clock takes the player");
        Assert.IsFalse(ShiftRules.NeedsTimeCard(2, false), "from day 2 on the step is gone");
        Assert.IsTrue(ShiftRules.NeedsTimeCard(0, false), "a level started on its own is day 1 too");
    }

    [Test]
    public void TimeCard_NewCampaignHangsItUp_RestartKeepsIt_SaveHasIt()
    {
        var campaign = new PoliticalShift.EndScreen.CampaignState();
        campaign.Begin();
        Assert.IsFalse(campaign.HasTimeCard);
        campaign.TakeTimeCard();
        Assert.IsTrue(campaign.HasTimeCard);
        campaign.RetryDay();
        Assert.IsTrue(campaign.HasTimeCard, "a restart of the day keeps the card");
        campaign.Begin();
        Assert.IsFalse(campaign.HasTimeCard, "a new campaign hangs it up again");
        campaign.Restore(new[] { PoliticalShift.EndScreen.ElectionOutcome.Won }, 2, 2, 0, false);
        Assert.IsTrue(campaign.HasTimeCard, "a saved campaign is past its first day");
    }

    #endregion

    #region Camera cuts of the fast forward (#3667)

    [Test]
    public void NextShot_NeverTheSameView_AndReachesEveryOther()
    {
        for (int count = 2; count <= 5; count++)
        {
            for (int current = 0; current < count; current++)
            {
                var seen = new System.Collections.Generic.HashSet<int>();
                for (float roll = 0f; roll <= 1f; roll += 0.01f)
                {
                    int next = ShiftRules.NextShot(current, count, roll);
                    Assert.AreNotEqual(current, next, $"{count} views, from {current}");
                    Assert.That(next, Is.InRange(0, count - 1));
                    seen.Add(next);
                }

                Assert.AreEqual(count - 1, seen.Count, "every other view comes up");
            }
        }

        Assert.AreEqual(0, ShiftRules.NextShot(0, 1, 0.5f), "one view: stays");
    }

    [Test]
    public void NextCut_EveryTwoToThreeHours()
    {
        Assert.AreEqual(120f, ShiftRules.NextCutIn(0f, 120f, 180f), 1e-4f);
        Assert.AreEqual(180f, ShiftRules.NextCutIn(1f, 120f, 180f), 1e-4f);
        Assert.AreEqual(150f, ShiftRules.NextCutIn(0.5f, 120f, 180f), 1e-4f);
    }

    [Test]
    public void CutCover_DownToBlack_ThenUpAgain()
    {
        const float fade = 0.3f;
        Assert.AreEqual(0f, ShiftRules.CutCover(0f, fade));
        Assert.AreEqual(0.5f, ShiftRules.CutCover(0.15f, fade), 1e-4f);
        Assert.AreEqual(1f, ShiftRules.CutCover(0.3f, fade), 1e-4f, "black where the view changes");
        Assert.AreEqual(0.5f, ShiftRules.CutCover(0.45f, fade), 1e-4f);
        Assert.AreEqual(0f, ShiftRules.CutCover(0.6f, fade));
        Assert.AreEqual(0f, ShiftRules.CutCover(5f, fade));
    }

    #endregion
}
