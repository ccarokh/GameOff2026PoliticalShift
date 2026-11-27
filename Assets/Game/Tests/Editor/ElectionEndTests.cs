using System.Collections.Generic;
using NUnit.Framework;
using PoliticalShift.BallotMiniGame;
using PoliticalShift.EndScreen;
using PoliticalShift.Shop;
using UnityEngine;

/**
 * The evaluation of an election (#3481), the stats of the day (#3486) and the
 * campaign (#3485) - the rules behind the end screen.
 */
public class ElectionResultTests
{
    [Test]
    public void MoreVotes_Wins_WithBonus()
    {
        ElectionResult result = ElectionResult.Evaluate(214, 187, Party.Red, 19, 50);

        Assert.AreEqual(ElectionOutcome.Won, result.Outcome);
        Assert.AreEqual(Party.Red, result.Winner);
        Assert.AreEqual(27, result.Lead);
        Assert.AreEqual(10, result.Bonus, "50 % of 19 rounds half up");
    }

    [Test]
    public void FewerVotes_Loses_WithoutBonus()
    {
        ElectionResult result = ElectionResult.Evaluate(162, 201, Party.Blue, 11, 50);

        Assert.AreEqual(ElectionOutcome.Lost, result.Outcome);
        Assert.AreEqual(Party.Red, result.Winner, "the opponent of the blue player");
        Assert.AreEqual(-39, result.Lead);
        Assert.AreEqual(0, result.Bonus);
    }

    [Test]
    public void SameVotes_IsATie_WithoutBonus()
    {
        ElectionResult result = ElectionResult.Evaluate(50, 50, Party.Red, 30, 50);

        Assert.AreEqual(ElectionOutcome.Tied, result.Outcome);
        Assert.AreEqual(0, result.Lead);
        Assert.AreEqual(0, result.Bonus);
    }

    [Test]
    public void Evaluate_ReadsTheCounterForThePlayersParty()
    {
        var votes = new VoteCounter();
        votes.Add(Party.Red, 3);
        votes.Add(Party.Blue, 5);

        ElectionResult result = ElectionResult.Evaluate(votes, Party.Blue, 4, 50);

        Assert.AreEqual(5, result.PlayerVotes);
        Assert.AreEqual(3, result.OpponentVotes);
        Assert.AreEqual(ElectionOutcome.Won, result.Outcome);
        Assert.AreEqual(2, result.Bonus);
    }

    [TestCase(0, 50, 0)]
    [TestCase(10, 0, 0)]
    [TestCase(-4, 50, 0)]
    [TestCase(1, 50, 1)]
    [TestCase(20, 50, 10)]
    [TestCase(7, 100, 7)]
    public void VictoryBonus_IsAShareOfTheMoneyForVotes(int earned, int percent, int expected)
    {
        Assert.AreEqual(expected, ElectionResult.VictoryBonus(earned, percent));
    }
}

public class ElectionStatsTests
{
    private static BallotSessionSummary Visit(BallotSessionResult result, int red, int blue, int invalid)
    {
        return new BallotSessionSummary(red + blue, invalid, result, new[] { red, blue });
    }

    [Test]
    public void BoothVisit_BooksRightAndWrongBallotsLikeThePayout()
    {
        var stats = new ElectionStats();
        stats.Reset(12);

        stats.RecordBoothVisit(Visit(BallotSessionResult.Left, 4, 1, 1), Party.Red, 1, 2);

        // One for the opponent costs 2, the invalid one nothing (#3529).
        Assert.AreEqual(4, stats.BallotsForYou);
        Assert.AreEqual(1, stats.WrongBallots);
        Assert.AreEqual(4, stats.Earned);
        Assert.AreEqual(2, stats.Penalties);
        Assert.AreEqual(12 + 4 - 2, stats.EndMoney);
        Assert.AreEqual(VotingBooth.Payout(Visit(BallotSessionResult.Left, 4, 1, 1), Party.Red, 1, 2), stats.Earned - stats.Penalties);
    }

    [Test]
    public void CaughtVisit_CountsNoBallots()
    {
        var stats = new ElectionStats();
        stats.Reset(0);

        stats.RecordBoothVisit(Visit(BallotSessionResult.Caught, 4, 0, 0), Party.Red, 1, 2);

        Assert.AreEqual(0, stats.BallotsForYou);
        Assert.AreEqual(0, stats.Earned);
        Assert.AreEqual(1, stats.TimesCaught);
    }

    [Test]
    public void Purchases_AreSpentAndRememberedForToday()
    {
        var item = ScriptableObject.CreateInstance<ShopItem>();
        try
        {
            var stats = new ElectionStats();
            stats.Reset(10);

            stats.RecordPurchase(item, 6);

            Assert.AreEqual(6, stats.Spent);
            CollectionAssert.AreEqual(new[] { item }, stats.BoughtToday);
            Assert.AreEqual(4, stats.EndMoney);
        }
        finally
        {
            Object.DestroyImmediate(item);
        }
    }

    // castOwn, castOpponent, countedOwn, countedOpponent, boothVotes, nightVotes
    private static VoteSnapshot Snap(int castOwn, int castOpponent, int countedOwn = 0, int countedOpponent = 0, int booth = 0, int night = 0)
    {
        return new VoteSnapshot(castOwn, castOpponent, countedOwn, countedOpponent, booth, night);
    }

    [Test]
    public void Hours_SkippedHoursKeepTheLastCounters()
    {
        var stats = new ElectionStats();
        stats.Reset(0);

        stats.RecordHour(1, Snap(3, 1));
        stats.RecordHour(4, Snap(9, 6));

        Assert.AreEqual(5, stats.Snapshots.Count);
        Assert.AreEqual(3, stats.Snapshots[3].CastOwn, "hours 2 and 3 keep hour 1");
        Assert.AreEqual(9, stats.Snapshots[4].CastOwn);
    }

    [Test]
    public void VotesByHour_DayShowsCastVotes_NightShowsCountedVotes()
    {
        var stats = new ElectionStats();
        stats.Reset(0);
        stats.RecordHour(1, Snap(5, 2, booth: 3));
        stats.RecordHour(2, Snap(8, 6, booth: 3));
        // Polls closed after hour 2: from now on the counting room fills the official result.
        stats.RecordHour(3, Snap(8, 6, countedOwn: 6, countedOpponent: 2, booth: 3, night: 4));

        List<HourVotes> hours = stats.VotesByHour(2f);

        Assert.AreEqual(3, hours.Count);
        Assert.IsFalse(hours[0].Counted);
        Assert.AreEqual(5, hours[0].Own);
        Assert.AreEqual(2, hours[0].Opponent);
        Assert.AreEqual(3, hours[0].ByYou, "the booth ballots of the hour");
        Assert.AreEqual(3, hours[1].Own);
        Assert.AreEqual(4, hours[1].Opponent);
        Assert.AreEqual(0, hours[1].ByYou);
        Assert.IsTrue(hours[2].Counted);
        Assert.AreEqual(6, hours[2].Own);
        Assert.AreEqual(2, hours[2].Opponent);
        Assert.AreEqual(4, hours[2].ByYou, "the fakes of the hour");
    }

    [Test]
    public void VotesByHour_TheRestComesLast_WithoutAPartByYou()
    {
        var stats = new ElectionStats();
        stats.Reset(0);
        stats.RecordHour(1, Snap(10, 10, booth: 2));
        stats.RecordHour(2, Snap(10, 10, countedOwn: 4, countedOpponent: 3, booth: 2, night: 1));
        stats.RecordRest(Snap(10, 10, countedOwn: 11, countedOpponent: 10, booth: 2, night: 1));

        List<HourVotes> hours = stats.VotesByHour(1f);

        Assert.AreEqual(3, hours.Count);
        Assert.IsTrue(hours[2].IsRest);
        Assert.IsTrue(hours[2].Counted);
        Assert.AreEqual(7, hours[2].Own);
        Assert.AreEqual(7, hours[2].Opponent);
        Assert.AreEqual(0, hours[2].ByYou);
    }

    [Test]
    public void VotesByHour_YourPartNeverExceedsTheBar()
    {
        var stats = new ElectionStats();
        stats.Reset(0);
        // A fake that only took votes from the opponent: the swing is larger than the own bar.
        stats.RecordHour(1, Snap(0, 0, countedOwn: 2, countedOpponent: 0, night: 5));

        HourVotes hour = stats.VotesByHour(0f)[0];

        Assert.AreEqual(2, hour.Own);
        Assert.AreEqual(2, hour.ByYou);
    }

    [Test]
    public void Reset_StartsTheDayOver()
    {
        var stats = new ElectionStats();
        stats.Reset(0);
        stats.RecordBonk();
        stats.RecordKnockOut(3.5f);
        stats.RecordHour(2, Snap(5, 1));
        stats.RecordRest(Snap(5, 1, 5, 1));
        stats.Bonus = 4;

        stats.Reset(7);

        Assert.AreEqual(7, stats.StartMoney);
        Assert.AreEqual(0, stats.VotersBonked);
        Assert.AreEqual(0, stats.KnockOuts);
        Assert.AreEqual(0, stats.Bonus);
        Assert.AreEqual(1, stats.Snapshots.Count);
        Assert.IsFalse(stats.Rest.HasValue);
        Assert.IsEmpty(stats.VotesByHour(12f));
    }
}

public class CampaignStateTests
{
    [Test]
    public void Begin_StartsAtDayOne()
    {
        var campaign = new CampaignState();

        campaign.Begin();

        Assert.AreEqual(1, campaign.Day);
        Assert.IsEmpty(campaign.Results);
        Assert.IsFalse(campaign.IsDayOver);
    }

    [Test]
    public void Record_TakesOneResultPerDay()
    {
        var campaign = new CampaignState();
        campaign.Begin();

        Assert.IsTrue(campaign.Record(ElectionOutcome.Won));
        Assert.IsFalse(campaign.Record(ElectionOutcome.Lost), "the day has its result already");

        CollectionAssert.AreEqual(new[] { ElectionOutcome.Won }, campaign.Results);
        Assert.IsTrue(campaign.IsDayOver);
    }

    [Test]
    public void NextDay_CountsOnAndKeepsTheResults()
    {
        var campaign = new CampaignState();
        campaign.Begin();
        campaign.Record(ElectionOutcome.Won);
        campaign.NextDay();
        campaign.Record(ElectionOutcome.Won);
        campaign.NextDay();

        Assert.AreEqual(3, campaign.Day);
        Assert.AreEqual(2, campaign.WinStreak);
    }

    [Test]
    public void WinStreak_EndsWithALoss()
    {
        var campaign = new CampaignState();
        campaign.Begin();
        campaign.Record(ElectionOutcome.Won);
        campaign.NextDay();
        campaign.Record(ElectionOutcome.Lost);

        Assert.AreEqual(0, campaign.WinStreak);
    }

    [Test]
    public void RetryDay_ForgetsTheResultOfTheDay()
    {
        var campaign = new CampaignState();
        campaign.Begin();
        campaign.Record(ElectionOutcome.Won);
        campaign.NextDay();
        campaign.Record(ElectionOutcome.Lost);

        campaign.RetryDay();

        Assert.AreEqual(2, campaign.Day);
        CollectionAssert.AreEqual(new[] { ElectionOutcome.Won }, campaign.Results);
    }

    [Test]
    public void NextDay_WithoutACampaign_Begins()
    {
        var campaign = new CampaignState();

        campaign.NextDay();

        Assert.AreEqual(1, campaign.Day);
    }

    [Test]
    public void MarkDayStart_CopiesTheItems()
    {
        var item = ScriptableObject.CreateInstance<ShopItem>();
        try
        {
            var campaign = new CampaignState();
            campaign.Begin();
            var owned = new Dictionary<ShopItem, int> { { item, 2 } };

            campaign.MarkDayStart(15, owned);
            owned.Clear();

            Assert.AreEqual(15, campaign.DayStartMoney);
            Assert.AreEqual(2, campaign.DayStartItems[item]);
        }
        finally
        {
            Object.DestroyImmediate(item);
        }
    }
}
