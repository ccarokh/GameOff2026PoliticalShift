using NUnit.Framework;
using PoliticalShift.BallotMiniGame;
using PoliticalShift.Savegame;

/**
 * The booth's streak and record: quick votes in a row raise the multiplier (BallotStreak),
 * and at the end of the visit the best multiplier pays for ALL own votes
 * (VotingBooth.Payout). The record counts only the correct votes of a counted visit
 * (BoothRecord) - worth nothing extra.
 */
public class BoothStreakTests
{
    private const int Red = (int)Party.Red;
    private const int Blue = (int)Party.Blue;

    [Test]
    public void Streak_GrowsInTime_UpToTwice()
    {
        var streak = new BallotStreak(4f, 0.25f, 2f);

        Assert.AreEqual(1f, streak.Hit());
        streak.Tick(3f);
        Assert.AreEqual(1.25f, streak.Hit());
        streak.Tick(2f);
        Assert.AreEqual(1.5f, streak.Hit());
        streak.Hit();
        Assert.AreEqual(2f, streak.Hit());
        Assert.AreEqual(2f, streak.Hit(), "never more than twice");
        Assert.AreEqual(6, streak.Best);
    }

    [TestCase(true, Red, Red, BallotStreak.Effect.Hit)]
    [TestCase(true, Blue, Red, BallotStreak.Effect.Break)]
    [TestCase(false, Red, Red, BallotStreak.Effect.None)]
    [TestCase(false, -1, Red, BallotStreak.Effect.None)]
    [TestCase(true, Blue, -1, BallotStreak.Effect.Hit)]
    public void Ballot_EffectOnTheStreak(bool valid, int option, int own, BallotStreak.Effect effect)
    {
        // #3529: an invalid ballot is neutral, only a vote for the opponent tears the streak.
        Assert.AreEqual(effect, BallotStreak.EffectOf(valid, option, own));
    }

    [TestCase(true, Red, Red, true)]
    [TestCase(true, Blue, Blue, true)]
    [TestCase(true, Blue, Red, false)]
    [TestCase(true, Red, Blue, false)]
    [TestCase(false, Red, Red, false)]
    [TestCase(false, -1, Red, false)]
    [TestCase(true, Blue, -1, true)]
    public void TheUrn_FlashesGreen_OnlyForAnOwnVote(bool valid, int option, int own, bool green)
    {
        // A clean cross for the opponent is valid, but it is a vote against the player: red.
        UnityEngine.Color expected = green ? BallotMiniGameController.UrnGood : BallotMiniGameController.UrnBad;
        Assert.AreEqual(expected, BallotMiniGameController.UrnFlash(valid, option, own));
    }

    [Test]
    public void Streak_GoesOnOverAnInvalidBallot_WhileTheWindowLasts()
    {
        var streak = new BallotStreak(4f, 0.25f, 2f);
        streak.Hit();
        streak.Hit();

        // An invalid ballot in between: nothing happens to the streak, the window keeps running.
        Assert.AreEqual(BallotStreak.Effect.None, BallotStreak.EffectOf(false, Red, Red));
        streak.Tick(3f);

        Assert.AreEqual(1.5f, streak.Hit(), "the third own vote in a row");
        Assert.AreEqual(3, streak.Best);
    }

    [Test]
    public void Streak_TornByTime()
    {
        var streak = new BallotStreak(4f, 0.25f, 2f);
        streak.Hit();
        streak.Hit();

        streak.Tick(4.01f);

        Assert.AreEqual(0, streak.Count);
        Assert.AreEqual(1f, streak.Hit(), "too slow: it starts over");
    }

    [Test]
    public void Streak_TornByAWrongBallot_KeepsItsBestMultiplier()
    {
        var streak = new BallotStreak(4f, 0.25f, 2f);
        streak.Hit();
        streak.Hit();

        streak.Break();

        Assert.AreEqual(1f, streak.Hit(), "the streak starts over");
        Assert.AreEqual(1.25f, streak.BestMultiplier, 1e-4f, "the best multiplier stays");
        // Paid at the end: every own vote with the best multiplier.
        Assert.AreEqual(3 * 1.25f, streak.RewardUnits, 1e-4f);
        Assert.AreEqual(3, streak.OwnVotes);
        Assert.AreEqual(2, streak.Best);
    }

    [Test]
    public void Streak_AllVotesPaidWithTheBestMultiplier()
    {
        var streak = new BallotStreak(4f, 0.25f, 2f);
        Assert.AreEqual(1f, streak.BestMultiplier, "no vote yet: ×1");

        for (int i = 0; i < 8; i++)
        {
            streak.Hit();
        }

        Assert.AreEqual(2f, streak.BestMultiplier, 1e-4f, "the cap");
        Assert.AreEqual(8 * 2f, streak.RewardUnits, 1e-4f, "8 × 2 = 16");
    }

    [Test]
    public void Streak_ARaisedCap_PaysMore()
    {
        var streak = new BallotStreak(4f, 0.25f, 3f);
        for (int i = 0; i < 9; i++)
        {
            streak.Hit();
        }

        Assert.AreEqual(3f, streak.BestMultiplier, 1e-4f, "1 + 8 × 0.25 = 3");
        Assert.AreEqual(9 * 3f, streak.RewardUnits, 1e-4f);
    }

    [Test]
    public void Streak_Remaining_DrainsWithTheWindow()
    {
        var streak = new BallotStreak(4f, 0.25f, 2f);
        Assert.AreEqual(0f, streak.Remaining01);

        streak.Hit();
        streak.Tick(1f);

        Assert.AreEqual(0.75f, streak.Remaining01, 1e-4f);
    }

    [Test]
    public void Payout_PaysEveryOwnVoteWithTheBestMultiplier()
    {
        // 4 votes for red, the streak reached ×1.5: all four are paid with it (4 × 1.5 = 6).
        var summary = new BallotSessionSummary(4, 1, BallotSessionResult.Left, new[] { 4, 0 }, 4 * 1.5f, 3, 1.5f);

        Assert.AreEqual(6, VotingBooth.VoteMoney(summary, Party.Red, 1));
        Assert.AreEqual(6, VotingBooth.Payout(summary, Party.Red, 1, 2), "the invalid ballot costs nothing (#3529)");
    }

    [Test]
    public void Payout_WithoutStreakInformation_OnePerVote()
    {
        var summary = new BallotSessionSummary(4, 0, BallotSessionResult.Left, new[] { 0, 4 });

        Assert.AreEqual(4 * 3, VotingBooth.VoteMoney(summary, Party.Blue, 3));
    }

    [Test]
    public void Payout_Caught_IsNothing_StreakOrNot()
    {
        var summary = new BallotSessionSummary(5, 0, BallotSessionResult.Caught, new[] { 5, 0 }, 10f, 5, 2f);

        Assert.AreEqual(0, VotingBooth.Payout(summary, Party.Red, 1, 2));
    }

    [Test]
    public void Record_OnlyBeatenByMore()
    {
        Assert.IsTrue(BoothRecord.Beats(3, 0));
        Assert.IsTrue(BoothRecord.Beats(6, 5));
        Assert.IsFalse(BoothRecord.Beats(5, 5), "equal is no record");
        Assert.IsFalse(BoothRecord.Beats(0, 0), "an empty visit is no record");
    }

    [Test]
    public void Record_SurvivesJson_AndIgnoresUnknownData()
    {
        RecordData data = BoothRecord.Parse(BoothRecord.ToJson(new RecordData { BestBoothVotes = 7 }));
        Assert.AreEqual(7, data.BestBoothVotes);

        Assert.AreEqual(0, BoothRecord.Parse(null).BestBoothVotes);
        Assert.AreEqual(0, BoothRecord.Parse("not json").BestBoothVotes);
        Assert.AreEqual(0, BoothRecord.Parse("{\"Version\":99,\"BestBoothVotes\":5}").BestBoothVotes);
    }

    [Test]
    public void Receipt_AddsUpToThePayout()
    {
        // 5 votes for the own party, the streak reached ×2: 5 × 2 = 10, one for the opponent
        // (-2) and one invalid ballot (neutral, #3529).
        var summary = new BallotSessionSummary(6, 1, BallotSessionResult.Left, new[] { 5, 1 }, 5 * 2f, 5, 2f);
        int wrong = VotingBooth.WrongBallots(summary, Party.Red);
        PoliticalShift.Hud.BoothReceipt receipt = PoliticalShift.Hud.HudRules.Receipt(5, wrong, summary.RewardUnits, 1, 2);

        Assert.AreEqual(1, wrong);
        Assert.AreEqual(5, receipt.Votes);
        Assert.AreEqual(10 - 5, receipt.Streak, "what the multiplier adds");
        Assert.AreEqual(2, receipt.Penalty);
        Assert.AreEqual(VotingBooth.Payout(summary, Party.Red, 1, 2), receipt.Total);
    }

    [Test]
    public void Receipt_WithoutAStreak_OnlyVotesAndPenalty()
    {
        PoliticalShift.Hud.BoothReceipt receipt = PoliticalShift.Hud.HudRules.Receipt(3, 1, 3f, 2, 2);

        Assert.AreEqual(6, receipt.Votes);
        Assert.AreEqual(0, receipt.Streak);
        Assert.AreEqual(6 - 2, receipt.Total);
    }
}
