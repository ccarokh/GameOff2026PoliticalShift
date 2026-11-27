using System.Collections.Generic;
using NUnit.Framework;
using PoliticalShift;
using PoliticalShift.BallotMiniGame;
using PoliticalShift.Counting;
using PoliticalShift.EndScreen;
using PoliticalShift.Savegame;
using TimeSystem;
using UnityEngine;

/**
 * The campaign ladder (#3520): what a result does to the campaign (which election
 * comes next, the prize, the head start that adapts), the elections of the ladder
 * asset, the opening hours they bring and the savegame that keeps the place on the
 * ladder.
 */
public class CampaignRulesTests
{
    [TestCase(1, ElectionOutcome.Won, false, 2)]
    [TestCase(4, ElectionOutcome.Won, false, 5)]
    [TestCase(5, ElectionOutcome.Won, false, 5)]
    [TestCase(3, ElectionOutcome.Lost, false, 3)]
    [TestCase(3, ElectionOutcome.Tied, false, 3)]
    [TestCase(3, ElectionOutcome.Won, true, 3)]
    public void NextElection_OnlyAWinClimbs(int election, ElectionOutcome outcome, bool arrested, int expected)
    {
        Assert.AreEqual(expected, CampaignRules.NextElection(election, outcome, arrested, 5));
    }

    [Test]
    public void Completes_OnlyWithTheLastElectionWon()
    {
        Assert.IsTrue(CampaignRules.Completes(5, ElectionOutcome.Won, false, 5));
        Assert.IsFalse(CampaignRules.Completes(4, ElectionOutcome.Won, false, 5));
        Assert.IsFalse(CampaignRules.Completes(5, ElectionOutcome.Lost, false, 5));
        Assert.IsFalse(CampaignRules.Completes(5, ElectionOutcome.Won, true, 5), "arrested in the last election");
    }

    [TestCase(20, ElectionOutcome.Won, false, 20)]
    [TestCase(20, ElectionOutcome.Lost, false, 10)]
    [TestCase(70, ElectionOutcome.Tied, false, 35)]
    [TestCase(110, ElectionOutcome.Lost, false, 55)]
    [TestCase(160, ElectionOutcome.Won, true, 0)]
    [TestCase(40, ElectionOutcome.Lost, true, 0)]
    [TestCase(0, ElectionOutcome.Won, false, 0)]
    public void Prize_IsFullForAWin_HalfForALossOrTie_NothingAfterAnArrest(int prize, ElectionOutcome outcome, bool arrested, int expected)
    {
        Assert.AreEqual(expected, CampaignRules.Prize(prize, outcome, arrested));
    }

    [TestCase(0, 10, 10)]
    [TestCase(10, 10, 20)]
    [TestCase(-14, 22, 8)]
    [TestCase(-40, 22, 0, Description = "never below zero")]
    public void HeadStart_IsTheBasePlusTheAdjustment(int adjustment, int stageBase, int expected)
    {
        Assert.AreEqual(expected, CampaignRules.HeadStart(stageBase, adjustment));
    }

    private static int Adapt(int adjustment, ElectionOutcome outcome, bool arrested, int lead)
    {
        return CampaignRules.Adapt(adjustment, outcome, arrested, lead, ElectionLadder.DefaultWinFactor,
            ElectionLadder.DefaultWinLeadThreshold, ElectionLadder.DefaultLossFactor, ElectionLadder.DefaultLossStep);
    }

    [TestCase(3, 0, Description = "a win within the threshold changes nothing")]
    [TestCase(5, 0)]
    [TestCase(6, 1, Description = "1.4 * 1")]
    [TestCase(10, 7, Description = "1.4 * 5")]
    [TestCase(25, 28, Description = "1.4 * 20")]
    public void Adapt_AWinRaisesTheHeadStartByTheLeadBeyondTheThreshold(int lead, int expected)
    {
        Assert.AreEqual(expected, Adapt(0, ElectionOutcome.Won, false, lead));
    }

    [TestCase(-1, -4, Description = "0.7 * 1 rounds to 1, plus 3")]
    [TestCase(-10, -10, Description = "0.7 * 10 = 7, plus 3")]
    [TestCase(0, -3, Description = "a tie: the step alone")]
    public void Adapt_ALossOrTieLowersTheHeadStart(int lead, int expected)
    {
        ElectionOutcome outcome = lead < 0 ? ElectionOutcome.Lost : ElectionOutcome.Tied;

        Assert.AreEqual(expected, Adapt(0, outcome, false, lead));
    }

    [Test]
    public void Adapt_AnArrestChangesNothing()
    {
        Assert.AreEqual(12, Adapt(12, ElectionOutcome.Lost, true, -30));
    }

    [Test]
    public void Adapt_AddsUpOverTheCampaign()
    {
        int adjustment = Adapt(0, ElectionOutcome.Won, false, 15);
        adjustment = Adapt(adjustment, ElectionOutcome.Lost, false, -4);

        Assert.AreEqual(14 - 3 - 3, adjustment, "+1.4*10, then -0.7*4 -3");
    }

    [TestCase(50, 0)]
    [TestCase(50, 10)]
    [TestCase(50, 22)]
    [TestCase(50, 36)]
    [TestCase(50, 52)]
    [TestCase(50, 51)]
    [TestCase(0, 7)]
    [TestCase(9, 0)]
    public void SplitPostalVotes_PutsTheOpponentExactlyTheHeadStartAhead(int total, int headStart)
    {
        CampaignRules.SplitPostalVotes(total, headStart, out int forPlayer, out int forOpponent);

        Assert.AreEqual(headStart, forOpponent - forPlayer, "the net advantage is the head start");
        Assert.GreaterOrEqual(forPlayer, 0);
        Assert.GreaterOrEqual(forOpponent + forPlayer, total, "at least as many ballots as asked for");
        Assert.LessOrEqual(forOpponent + forPlayer, total + headStart + 1);
        Assert.GreaterOrEqual(forPlayer * 2, total - 1, "the player keeps his share of the pile");
    }
}

public class ElectionLadderAssetTests
{
    private ElectionLadder m_Ladder;

    [SetUp]
    public void SetUp()
    {
        m_Ladder = ElectionLadder.CreateDefault();
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(m_Ladder);
    }

    [Test]
    public void TheLadder_HasFiveElections()
    {
        Assert.AreEqual(5, m_Ladder.Count);
    }

    [TestCase(1, 13, 20, 2)]
    [TestCase(2, 12, 20, 3)]
    [TestCase(3, 10, 20, 4)]
    [TestCase(4, 9, 20, 5)]
    [TestCase(5, 8, 20, 6)]
    public void OpeningHours_GrowWithTheElection(int election, int open, int close, int countingEnd)
    {
        ElectionStage stage = m_Ladder.Stage(election);

        Assert.AreEqual(open, stage.OpenHour);
        Assert.AreEqual(close, stage.CloseHour);
        Assert.AreEqual(countingEnd, stage.CountingEndHour);
    }

    [TestCase(1, 0, 20)]
    [TestCase(2, 10, 40)]
    [TestCase(3, 22, 70)]
    [TestCase(4, 36, 110)]
    [TestCase(5, 52, 160)]
    public void HeadStartAndPrize_AreTheBalancedNumbers(int election, int headStart, int prize)
    {
        ElectionStage stage = m_Ladder.Stage(election);

        Assert.AreEqual(headStart, stage.OpponentHeadStart);
        Assert.AreEqual(prize, stage.Prize);
    }

    [TestCase(1, BallotDifficulty.Normal, false)]
    [TestCase(2, BallotDifficulty.Shuffled, false)]
    [TestCase(3, BallotDifficulty.ShuffledCopy, false)]
    [TestCase(4, BallotDifficulty.ShuffledCopy, true)]
    [TestCase(5, BallotDifficulty.ShuffledCopy, true)]
    public void Ballots_GetHarderWithTheElection(int election, BallotDifficulty ballots, bool misprint)
    {
        ElectionStage stage = m_Ladder.Stage(election);

        Assert.AreEqual(ballots, stage.Ballots);
        Assert.AreEqual(misprint, stage.Misprint);
    }

    [Test]
    public void Stage_IsClampedToTheLadder_AndNeverNull()
    {
        Assert.AreSame(m_Ladder.Stage(1), m_Ladder.Stage(0));
        Assert.AreSame(m_Ladder.Stage(1), m_Ladder.Stage(-7));
        Assert.AreSame(m_Ladder.Stage(5), m_Ladder.Stage(99));
        Assert.IsNotNull(m_Ladder.Stage(3));
    }

    [Test]
    public void EveryElection_HasAName()
    {
        for (int election = 1; election <= m_Ladder.Count; election++)
        {
            Assert.IsFalse(m_Ladder.Stage(election).Name.IsEmpty, "election " + election + " has no name");
        }
    }

    [Test]
    public void HeadStart_UsesTheAdjustmentOfTheCampaign()
    {
        Assert.AreEqual(22, m_Ladder.HeadStart(3, 0));
        Assert.AreEqual(29, m_Ladder.HeadStart(3, 7));
        Assert.AreEqual(0, m_Ladder.HeadStart(1, -5));
    }

    [Test]
    public void Adapt_UsesTheFactorsOfTheAsset()
    {
        Assert.AreEqual(7, m_Ladder.Adapt(0, ElectionOutcome.Won, false, 10));
        Assert.AreEqual(-10, m_Ladder.Adapt(0, ElectionOutcome.Lost, false, -10));
    }
}

public class CampaignLadderStateTests
{
    private ElectionLadder m_Ladder;

    [SetUp]
    public void SetUp()
    {
        m_Ladder = ElectionLadder.CreateDefault();
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(m_Ladder);
    }

    private static ElectionResult Result(ElectionOutcome outcome, int lead, bool arrested = false)
    {
        int opponent = 100;
        int player = outcome == ElectionOutcome.Tied ? opponent : opponent + lead;
        return new ElectionResult(Party.Red, player, opponent, 0, arrested);
    }

    [Test]
    public void Begin_StartsAtElectionOne()
    {
        var campaign = new CampaignState();
        campaign.Begin();

        Assert.AreEqual(1, campaign.Election);
        Assert.AreEqual(1, campaign.HighestElection);
        Assert.AreEqual(0, campaign.HeadStartAdjustment);
        Assert.IsFalse(campaign.Completed);
    }

    [Test]
    public void AWin_GoesToTheNextElection()
    {
        var campaign = new CampaignState();
        campaign.Begin();

        campaign.MoveOn(Result(ElectionOutcome.Won, 3), m_Ladder);

        Assert.AreEqual(2, campaign.Election);
        Assert.AreEqual(2, campaign.HighestElection);
        Assert.IsFalse(campaign.Completed);
    }

    [TestCase(ElectionOutcome.Lost, -6)]
    [TestCase(ElectionOutcome.Tied, 0)]
    public void ALossOrTie_PlaysTheSameElectionAgain(ElectionOutcome outcome, int lead)
    {
        var campaign = new CampaignState();
        campaign.Begin();
        campaign.MoveOn(Result(ElectionOutcome.Won, 1), m_Ladder);

        campaign.MoveOn(Result(outcome, lead), m_Ladder);

        Assert.AreEqual(2, campaign.Election);
        Assert.AreEqual(2, campaign.HighestElection);
    }

    [Test]
    public void AnArrest_ChangesNothingOnTheLadder()
    {
        var campaign = new CampaignState();
        campaign.Begin();
        campaign.MoveOn(Result(ElectionOutcome.Won, 20), m_Ladder);
        int adjustment = campaign.HeadStartAdjustment;

        campaign.MoveOn(Result(ElectionOutcome.Lost, -8, true), m_Ladder);

        Assert.AreEqual(2, campaign.Election);
        Assert.AreEqual(adjustment, campaign.HeadStartAdjustment);
    }

    [Test]
    public void WinningTheLastElection_CompletesTheCampaign()
    {
        var campaign = new CampaignState();
        campaign.Begin();
        for (int i = 0; i < m_Ladder.Count; i++)
        {
            campaign.MoveOn(Result(ElectionOutcome.Won, 2), m_Ladder);
        }

        Assert.IsTrue(campaign.Completed);
        Assert.AreEqual(m_Ladder.Count, campaign.Election);
        Assert.AreEqual(m_Ladder.Count, campaign.HighestElection, "the whole ladder was reached");
    }

    [Test]
    public void TheHeadStart_AdaptsOverTheCampaign()
    {
        var campaign = new CampaignState();
        campaign.Begin();

        campaign.MoveOn(Result(ElectionOutcome.Won, 15), m_Ladder);
        Assert.AreEqual(14, campaign.HeadStartAdjustment, "1.4 * (15 - 5)");

        campaign.MoveOn(Result(ElectionOutcome.Lost, -4), m_Ladder);
        Assert.AreEqual(8, campaign.HeadStartAdjustment, "-0.7 * 4 - 3");
        Assert.AreEqual(10 + 8, m_Ladder.HeadStart(campaign.Election, campaign.HeadStartAdjustment));
    }

    [Test]
    public void TheElectionSelect_NeverGoesPastWhatWasReached()
    {
        var campaign = new CampaignState();
        campaign.Begin();
        campaign.MoveOn(Result(ElectionOutcome.Won, 1), m_Ladder);
        campaign.MoveOn(Result(ElectionOutcome.Won, 1), m_Ladder);

        campaign.SelectElection(2);
        Assert.AreEqual(2, campaign.Election);

        campaign.SelectElection(5);
        Assert.AreEqual(3, campaign.Election, "election 4 was never reached");
        Assert.AreEqual(3, campaign.HighestElection);

        campaign.SelectElection(0);
        Assert.AreEqual(1, campaign.Election);
    }

    [Test]
    public void MoveOn_WithoutALadder_UsesTheBuiltInDefaults()
    {
        var campaign = new CampaignState();
        campaign.Begin();

        campaign.MoveOn(Result(ElectionOutcome.Won, 10), null);

        Assert.AreEqual(2, campaign.Election);
        Assert.AreEqual(7, campaign.HeadStartAdjustment);
    }
}

public class CampaignLadderSaveTests
{
    private static string Json(int election, int highest, int adjustment, bool completed)
    {
        var campaign = new CampaignState();
        campaign.Restore(new[] { ElectionOutcome.Won, ElectionOutcome.Lost }, election, highest, adjustment, completed);
        return CampaignSave.ToJson(CampaignSave.Create(Party.Red, campaign, 42, null));
    }

    [Test]
    public void ThePlaceOnTheLadder_ComesBack()
    {
        Assert.IsTrue(CampaignSave.TryParse(Json(4, 4, -9, false), out CampaignSaveData data, out Party party, out List<ElectionOutcome> results));

        Assert.AreEqual(Party.Red, party);
        Assert.AreEqual(2, results.Count);
        Assert.AreEqual(4, data.NextElection);
        Assert.AreEqual(4, data.HighestOrNext);
        Assert.AreEqual(-9, data.HeadStartAdjustment);
        Assert.IsFalse(data.Completed);
        Assert.AreEqual(42, data.Money);
    }

    [Test]
    public void AFinishedCampaign_IsSavedAsFinished()
    {
        Assert.IsTrue(CampaignSave.TryParse(Json(5, 5, 13, true), out CampaignSaveData data, out _, out _));

        Assert.IsTrue(data.Completed);
        Assert.AreEqual(5, data.HighestOrNext);
        Assert.AreEqual(13, data.HeadStartAdjustment);
    }

    [Test]
    public void ASavegameFromBeforeTheLadder_ContinuesAtElectionOne()
    {
        // The old savegame has no election at all - the fields are simply missing.
        string json = "{\"Version\":" + CampaignSave.CurrentVersion + ",\"Party\":\"Blue\",\"Results\":[\"Won\"],\"Money\":7,\"Items\":[]}";

        Assert.IsTrue(CampaignSave.TryParse(json, out CampaignSaveData data, out Party party, out _));

        Assert.AreEqual(Party.Blue, party);
        Assert.AreEqual(1, data.NextElection);
        Assert.AreEqual(1, data.HighestOrNext);
        Assert.AreEqual(0, data.HeadStartAdjustment);
        Assert.IsFalse(data.Completed);
        Assert.AreEqual(7, data.Money);
    }

    [Test]
    public void ARestoredCampaign_StandsWhereItStopped()
    {
        CampaignSave.TryParse(Json(3, 4, 6, true), out CampaignSaveData data, out _, out List<ElectionOutcome> results);

        var campaign = new CampaignState();
        campaign.Restore(results, data.NextElection, data.HighestOrNext, data.HeadStartAdjustment, data.Completed);

        Assert.AreEqual(2, campaign.Day);
        Assert.AreEqual(3, campaign.Election);
        Assert.AreEqual(4, campaign.HighestElection);
        Assert.AreEqual(6, campaign.HeadStartAdjustment);
        Assert.IsTrue(campaign.Completed);
    }
}

public class ElectionLadderScheduleTests
{
    private TimeSettings m_Settings;
    private ElectionLadder m_Ladder;
    private GameObject m_Object;
    private GameClock m_Clock;
    private ElectionSchedule m_Schedule;

    [SetUp]
    public void SetUp()
    {
        m_Settings = TimeSettings.CreateDefault();
        m_Ladder = ElectionLadder.CreateDefault();
        m_Object = new GameObject("ElectionLadderScheduleTests");
        m_Clock = m_Object.AddComponent<GameClock>();
        m_Schedule = new ElectionSchedule();
    }

    [TearDown]
    public void TearDown()
    {
        m_Schedule.Voting.Detach();
        m_Schedule.Counting.Detach();
        Object.DestroyImmediate(m_Object);
        Object.DestroyImmediate(m_Ladder);
        Object.DestroyImmediate(m_Settings);
    }

    private void StartElection(int election)
    {
        ElectionStage stage = m_Ladder.Stage(election);
        m_Clock.Configure(m_Settings.ClockAt(stage.OpenHour));
        m_Clock.Restart();
        m_Schedule.Reset(m_Settings, m_Clock, stage);
    }

    [TestCase(1, 13, 2)]
    [TestCase(3, 10, 4)]
    [TestCase(5, 8, 6)]
    public void TheDay_StartsWhenThePollingStationOpens_AndEndsWithTheCounting(int election, int openHour, int countingEndHour)
    {
        StartElection(election);

        Assert.AreEqual(new ClockTime(openHour, 0), m_Clock.Config.StartTime);
        Assert.AreEqual(new ClockTime(openHour, 0), m_Clock.TimeOfDay);
        Assert.IsTrue(m_Schedule.IsPollingStationOpen, "the station is open from the first minute");
        Assert.IsFalse(m_Schedule.IsCountingOpen);
        Assert.AreEqual(TimeWindow.FromHours(openHour, 20), m_Schedule.Voting.Window);
        Assert.AreEqual(TimeWindow.FromHours(20, countingEndHour), m_Schedule.Counting.Window);
        Assert.AreEqual(ClockTime.MinutesBetween(new ClockTime(openHour, 0), new ClockTime(countingEndHour, 0)), m_Schedule.EndMinute);
    }

    [Test]
    public void TheFirstElection_IsAShortDay_TheLastOneTheLongest()
    {
        StartElection(1);
        int first = m_Schedule.EndMinute;
        StartElection(5);
        int last = m_Schedule.EndMinute;

        Assert.AreEqual(13 * ClockTime.MinutesPerHour, first, "13:00 to 02:00");
        Assert.AreEqual(22 * ClockTime.MinutesPerHour, last, "08:00 to 06:00");
        Assert.Less(first, last);
    }

    [Test]
    public void TheCountingOpens_WhenThePollingStationCloses()
    {
        StartElection(2);

        m_Schedule.Evaluate(ClockTime.MinutesBetween(new ClockTime(12, 0), new ClockTime(20, 0)));

        Assert.IsFalse(m_Schedule.IsPollingStationOpen);
        Assert.IsTrue(m_Schedule.IsCountingOpen);
    }

    [Test]
    public void WithoutAStage_TheBaseWindowsOfTheSettingsAreUsed()
    {
        m_Clock.Configure(m_Settings.Clock);
        m_Clock.Restart();
        m_Schedule.Reset(m_Settings, m_Clock);

        Assert.AreEqual(m_Settings.Voting, m_Schedule.Voting.Window);
        Assert.AreEqual(m_Settings.Counting, m_Schedule.Counting.Window);
    }

    #region The supervisor up the ladder (#3488)

    [Test]
    public void TheSupervisorsRounds_GetShorterUpTheLadder()
    {
        // The pressure of a later election sits here, NOT in a shorter day: every election
        // up the ladder opens the polling station earlier, and taking that back would undo
        // the one thing the player climbs for. So the room gets busier instead.
        const float perElection = CountingSettings.DefaultPatrolPerElection;

        Assert.AreEqual(1f, CampaignRules.PatrolFactor(1, perElection), 0.0001f, "the first election is the quiet one");
        Assert.AreEqual(0.9f, CampaignRules.PatrolFactor(2, perElection), 0.0001f);
        Assert.AreEqual(0.6f, CampaignRules.PatrolFactor(5, perElection), 0.0001f);

        float last = 2f;
        for (int election = 1; election <= 5; election++)
        {
            float factor = CampaignRules.PatrolFactor(election, perElection);
            Assert.Less(factor, last, $"election {election} has to be busier than the one before");
            last = factor;
        }
    }

    [Test]
    public void TheSupervisorsRounds_NeverCollapse()
    {
        // Half the interval is the end of it, whatever the ladder or the number says - at some
        // point the room would be nothing but the supervisor, and the night would stop being
        // a night of work.
        Assert.AreEqual(0.5f, CampaignRules.PatrolFactor(99, 0.1f), 0.0001f);
        Assert.AreEqual(0.5f, CampaignRules.PatrolFactor(3, 5f), 0.0001f);

        // Switched off, and out of range, nothing happens.
        Assert.AreEqual(1f, CampaignRules.PatrolFactor(5, 0f), 0.0001f);
        Assert.AreEqual(1f, CampaignRules.PatrolFactor(0, 0.1f), 0.0001f);
        Assert.AreEqual(1f, CampaignRules.PatrolFactor(-3, 0.1f), 0.0001f);
        Assert.AreEqual(1f, CampaignRules.PatrolFactor(5, -1f), 0.0001f);
    }

    #endregion
}
