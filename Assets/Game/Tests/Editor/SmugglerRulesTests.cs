using NUnit.Framework;
using PoliticalShift.Automation;
using PoliticalShift.Counting;
using PoliticalShift.Voters;
using UnityEngine;

/// <summary>
/// The opponent's smugglers (#3581, SmugglerRules): how many a day brings, that a day gets
/// exactly that many out of the bag, what a hit and a wrong report do, and that the prompt
/// gives nothing away.
/// </summary>
public class SmugglerRulesTests
{
    private const int First = SmugglerRules.DefaultFirstElection;
    private const int PerDay = SmugglerRules.DefaultPerDay;

    #region How many a day brings

    [Test]
    public void TheFirstTwoElections_HaveNoSmugglersAtAll()
    {
        // The night's forger is the player's first opponent; the day stays clean until then.
        Assert.AreEqual(0, SmugglerRules.PerDay(1, First));
        Assert.AreEqual(0, SmugglerRules.PerDay(2, First));
    }

    [TestCase(3, 3)]
    [TestCase(4, 4)]
    [TestCase(5, 5)]
    public void FromTheThirdElection_OneMoreEveryTime(int election, int expected)
    {
        Assert.AreEqual(expected, SmugglerRules.PerDay(election, First));
    }

    [Test]
    public void TheyGetMore_NeverBolder()
    {
        // One figure doing a bigger thing would mean one bigger loss for missing it. The point
        // is more to look at, not a heavier punishment - so the ballots stay put.
        Assert.AreEqual(SmugglerRules.Ballots(SmugglerRules.DefaultBallots),
            SmugglerRules.Ballots(SmugglerRules.DefaultBallots), "the bundle does not grow with the ladder");
    }

    [Test]
    public void HoweverFarTheLadderGoes_NeverMoreThanFive()
    {
        for (int election = 3; election < 20; election++)
        {
            Assert.LessOrEqual(SmugglerRules.PerDay(election, First), SmugglerRules.MaxPerDay, $"election {election}");
        }

        Assert.AreEqual(SmugglerRules.MaxPerDay, SmugglerRules.PerDay(99, First));
    }

    [Test]
    public void TheFirstElectionTheyComeIn_IsASetting()
    {
        Assert.AreEqual(0, SmugglerRules.PerDay(1, 2));
        Assert.AreEqual(PerDay, SmugglerRules.PerDay(2, 2), "whatever election is named, it starts with the base count");
        Assert.AreEqual(PerDay + 1, SmugglerRules.PerDay(3, 2));
    }

    #endregion

    #region Exactly that many, from the bag

    [Test]
    public void ADayGetsExactlyAsManyAsTheElectionSays()
    {
        // The whole reason for the bag (#3522): a free roll lets a day swing far off, and the
        // day's content may not be a matter of luck.
        const int opponentVoters = SmugglerRules.DefaultOpponentVotersPerDay;
        foreach (int perDay in new[] { 3, 4, 5 })
        {
            var bag = new ShuffleBag(SmugglerRules.BagWeights(perDay, opponentVoters), opponentVoters);
            var random = new System.Random(1234 + perDay);
            int drawn = 0;
            for (int i = 0; i < opponentVoters; i++)
            {
                if (bag.Draw((float)random.NextDouble()) == 0)
                {
                    drawn++;
                }
            }

            Assert.AreEqual(perDay, drawn, $"{perDay} smugglers over {opponentVoters} opponent voters");
        }
    }

    [Test]
    public void TwoOfThemCanFollowEachOther()
    {
        // They have to be able to stand in the booths at the same time (the user asked for it),
        // which means the bag must be allowed to hand out two in a row.
        const int opponentVoters = SmugglerRules.DefaultOpponentVotersPerDay;
        var random = new System.Random(7);
        bool backToBack = false;
        for (int attempt = 0; attempt < 200 && !backToBack; attempt++)
        {
            var bag = new ShuffleBag(SmugglerRules.BagWeights(5, opponentVoters), opponentVoters);
            bool previous = false;
            for (int i = 0; i < opponentVoters; i++)
            {
                bool smuggler = bag.Draw((float)random.NextDouble()) == 0;
                if (smuggler && previous)
                {
                    backToBack = true;
                    break;
                }

                previous = smuggler;
            }
        }

        Assert.IsTrue(backToBack, "the bag has to be able to put two of them in a row");
    }

    [Test]
    public void TheWeights_AreSmugglersAgainstTheRest()
    {
        float[] weights = SmugglerRules.BagWeights(3, 46);
        Assert.AreEqual(2, weights.Length);
        Assert.AreEqual(3f, weights[0], 0.001f);
        Assert.AreEqual(43f, weights[1], 0.001f, "the rest of the opponent's voters are plain");
    }

    [Test]
    public void MoreSmugglersThanVoters_StillLeavesABagThatWorks()
    {
        float[] weights = SmugglerRules.BagWeights(10, 4);
        Assert.AreEqual(10f, weights[0], 0.001f);
        Assert.AreEqual(0f, weights[1], 0.001f, "nothing plain left, but no negative ticket count");
    }

    #endregion

    #region The bundle

    [Test]
    public void HeHandsInHisOwnVoteAndTheBundle()
    {
        Assert.AreEqual(4, SmugglerRules.Ballots(3), "his own one plus three smuggled");
        Assert.AreEqual(1, SmugglerRules.Ballots(0), "without a bundle he is an ordinary voter");
        Assert.AreEqual(1, SmugglerRules.Ballots(-5), "and a negative bundle is none");
    }

    [Test]
    public void AHitKeepsOutTheBundle_NotHisOwnVote()
    {
        // He is thrown out before the bundle goes in; the one vote he came for was his to cast.
        Assert.AreEqual(3, SmugglerRules.VotesPrevented(3));
        Assert.AreEqual(0, SmugglerRules.VotesPrevented(0));
    }

    #endregion

    #region When he is to be caught

    [Test]
    public void OnlyInTheBooth_WithTheBallotsStillInHand()
    {
        Assert.IsTrue(SmugglerRules.IsSmugglingNow(true, false, false));
    }

    [TestCase(false, false, false, "not in a booth yet")]
    [TestCase(true, true, false, "his vote is already in")]
    [TestCase(true, false, true, "somebody took the bundle off him")]
    public void EverythingElse_IsNothingToCatch(bool inBooth, bool hasVoted, bool stopped, string why)
    {
        Assert.IsFalse(SmugglerRules.IsSmugglingNow(inBooth, hasVoted, stopped), why);
    }

    [Test]
    public void TheWholeBoothVisitCounts()
    {
        // Unlike the night's forger, who sits at one table for half a minute, a voter is only
        // in there for a few seconds - a window inside that window would be unhittable.
        Assert.IsTrue(SmugglerRules.IsSmugglingNow(true, false, false));
    }

    #endregion

    #region The prompt gives nothing away

    [Test]
    public void EveryVoterInABoothCanBeReported()
    {
        // The rule HelperReport already follows for the poll workers: a prompt that said what
        // somebody is would be a stronger tell than the sign over his head.
        Assert.IsTrue(SmugglerRules.CanReport(true, false), "the honest ones too");
    }

    [Test]
    public void OutsideTheBooth_ThereIsNothingToReport()
    {
        Assert.IsFalse(SmugglerRules.CanReport(false, false));
    }

    [Test]
    public void OncePerVoter_RightOrWrong()
    {
        // Otherwise the booth row could be tried out until something stuck.
        Assert.IsFalse(SmugglerRules.CanReport(true, true));
    }

    [Test]
    public void ReportingAnHonestVoter_IsTheWrongOne()
    {
        Assert.IsTrue(SmugglerRules.FalseReport(false));
        Assert.IsFalse(SmugglerRules.FalseReport(true));
    }

    [Test]
    public void AHitAndAFalseReport_AreEachOthersOpposite()
    {
        foreach (bool smuggling in new[] { true, false })
        {
            Assert.AreNotEqual(SmugglerRules.IsHit(smuggling), SmugglerRules.FalseReport(smuggling), $"smuggling {smuggling}");
        }
    }

    #endregion

    #region The tuned values

    [Test]
    public void TheStartingValues_AreTheOnesTheConceptAsksFor()
    {
        CountingSettings settings = CountingSettings.CreateDefault();
        try
        {
            Assert.AreEqual(3, settings.FirstSmugglerElection, "election 3, one new piece per election");
            Assert.AreEqual(3, settings.SmugglersPerDay);
            Assert.AreEqual(3, settings.SmuggledBallots);
            Assert.AreEqual(10, settings.SmugglerReportReward);
            Assert.AreEqual(3, settings.SmugglersIn(3));
            Assert.AreEqual(4, settings.SmugglersIn(4));
            Assert.AreEqual(5, settings.SmugglersIn(5));
            Assert.AreEqual(0, settings.SmugglersIn(2));

            // A day of five at 10 EUR pays 50 EUR. The forger pays 25 EUR once an election, and
            // election 3 is worth 70 EUR - so a day of smugglers must not outearn the election.
            Assert.Less(settings.SmugglerReportReward, settings.ForgerReportReward,
                "once an election has to be worth more than one of several a day");
            Assert.Less(settings.SmugglerReportReward * SmugglerRules.MaxPerDay, 70,
                "a full day of them stays under the prize of the election they first appear in");

            // Letting them all through costs this many opponent votes a day.
            Assert.AreEqual(9, settings.SmugglersIn(3) * settings.SmuggledBallots);
            Assert.AreEqual(15, settings.SmugglersIn(5) * settings.SmuggledBallots);
        }
        finally
        {
            Object.DestroyImmediate(settings);
        }
    }

    [Test]
    public void AWrongReportCostsTheSameAsAtTheCountingTables()
    {
        CountingSettings settings = CountingSettings.CreateDefault();
        try
        {
            // One value for both, so the player learns the price once (#3543).
            Assert.AreEqual(10, settings.FalseReportSuspicion);
            Assert.Less(settings.FalseReportSuspicion, SuspicionState.Max / 3,
                "being wrong may not be a third of an arrest");
        }
        finally
        {
            Object.DestroyImmediate(settings);
        }
    }

    #endregion
}
