using NUnit.Framework;
using PoliticalShift.Counting;
using UnityEngine;

/**
 * The rules behind the bought poll workers and the forger (#3543, #3505, HelperRules) and the
 * values they are tuned with (CountingSettings).
 *
 * Why these cases: the measurement that started the ticket found the poll workers taking 87
 * boxes off the platforms over 24 election days and counting them honestly, each about 7 lead
 * against the player. Everything here guards one of the three promises that turn that around:
 * the room keeps the same roles all night, a faked record never changes how many ballots are in
 * the box (only a recount of the marks can catch it, never counting the stack), and the risk is
 * the player's own suspicion and nothing else.
 *
 * Since #3505 the shop sells one man at two levels instead of two men: level 1 moves opponent
 * ballots onto the invalid pile and is capped by the box's invalid limit, level 2 counts them as
 * the player's. The cases below hold that line - the payroll never grows, and the quiet level
 * never hands the player's own box to the recount.
 */
public class HelperRulesTests
{
    private const int FirstForgerElection = CountingSettings.DefaultFirstForgerElection;

    [Test]
    public void WithoutAnybodyOnThePayroll_EverybodyCountsHonestly()
    {
        HelperRole[] roles = HelperRules.Assign(3, 0, 1, FirstForgerElection, 0.5f);

        Assert.AreEqual(3, roles.Length);
        foreach (HelperRole role in roles)
        {
            Assert.AreEqual(HelperRole.Honest, role, "the first election has no forger either");
        }
    }

    [Test]
    public void TheShopPaysForOneOfThePeopleWhoAlreadyWorkHere()
    {
        // The shop buys one of the three figures in the room - no new one appears.
        HelperRole[] one = HelperRules.Assign(3, HelperRules.InvalidLevel, 1, FirstForgerElection, 0.5f);
        Assert.AreEqual(HelperRole.Bought, one[0]);
        Assert.AreEqual(HelperRole.Honest, one[1]);
        Assert.AreEqual(HelperRole.Honest, one[2]);
    }

    [Test]
    public void TheSecondLevel_BuysTheSameManMoreNerve_NotASecondMan()
    {
        // #3505: the level is how far he goes, never how many there are. Whoever pays 180 EUR
        // for level 2 must not end up with two men at the tables.
        HelperRole[] two = HelperRules.Assign(3, HelperRules.ForgeLevel, 1, FirstForgerElection, 0.5f);
        Assert.AreEqual(HelperRole.Bought, two[0]);
        Assert.AreEqual(HelperRole.Honest, two[1]);
        Assert.AreEqual(HelperRole.Honest, two[2]);

        Assert.AreEqual(1, HelperRules.BoughtCount(HelperRules.InvalidLevel, 3));
        Assert.AreEqual(1, HelperRules.BoughtCount(HelperRules.ForgeLevel, 3));
        Assert.AreEqual(1, HelperRules.BoughtCount(7, 3), "a level out of range is still one man");
        Assert.AreEqual(0, HelperRules.BoughtCount(0, 3), "nothing bought, nobody bought");
        Assert.AreEqual(0, HelperRules.BoughtCount(2, 0), "an empty room has nobody to buy");
    }

    [Test]
    public void TheForgerOnlyComesFromTheSecondElection()
    {
        Assert.AreEqual(-1, HelperRules.ForgerIndex(3, 0, 1, FirstForgerElection, 0.5f), "the first election is the quiet one");
        Assert.AreEqual(1, HelperRules.ForgerIndex(3, 0, 2, FirstForgerElection, 0.5f));
        Assert.AreEqual(1, HelperRules.ForgerIndex(3, 0, 9, FirstForgerElection, 0.5f), "and in every election after it");
    }

    [Test]
    public void WithTheOnlyFigureOnThePayroll_NobodyForges()
    {
        Assert.AreEqual(-1, HelperRules.ForgerIndex(1, HelperRules.ForgeLevel, 4, FirstForgerElection, 0.5f));

        HelperRole[] roles = HelperRules.Assign(1, HelperRules.ForgeLevel, 4, FirstForgerElection, 0.5f);
        Assert.AreEqual(1, roles.Length);
        Assert.AreEqual(HelperRole.Bought, roles[0], "the player's own man is never the opponent's");
    }

    [Test]
    public void TheForgerIsNeverOneOfThePlayersOwn()
    {
        for (int level = 0; level <= 2; level++)
        {
            int bought = HelperRules.BoughtCount(level, 3);
            for (int step = 0; step <= 10; step++)
            {
                int index = HelperRules.ForgerIndex(3, level, 2, FirstForgerElection, step / 10f);
                Assert.GreaterOrEqual(index, bought, $"level {level}, roll {step / 10f}");
                Assert.Less(index, 3);
            }
        }
    }

    [Test]
    public void ARollOfExactlyOne_StaysOnTheLastTable()
    {
        Assert.AreEqual(0, HelperRules.ForgerIndex(3, 0, 2, FirstForgerElection, 0f));
        Assert.AreEqual(2, HelperRules.ForgerIndex(3, 0, 2, FirstForgerElection, 1f), "not past the last one");
        Assert.AreEqual(2, HelperRules.ForgerIndex(3, 0, 2, FirstForgerElection, 2f), "a roll out of range is clamped too");
    }

    [Test]
    public void TheRollMovesTheForgerAround()
    {
        // Not the same table every election - that is the whole reason there is a roll.
        Assert.AreEqual(0, HelperRules.ForgerIndex(4, 0, 2, FirstForgerElection, 0.1f));
        Assert.AreEqual(1, HelperRules.ForgerIndex(4, 0, 2, FirstForgerElection, 0.3f));
        Assert.AreEqual(2, HelperRules.ForgerIndex(4, 0, 2, FirstForgerElection, 0.6f));
        Assert.AreEqual(3, HelperRules.ForgerIndex(4, 0, 2, FirstForgerElection, 0.9f));
    }

    [Test]
    public void ARecord_NeverChangesHowManyBallotsAreInTheBox()
    {
        // The one rule that keeps a faked record alive: counting the stack at the collection
        // bin has to come out right, whatever the split says.
        for (int valid = 0; valid <= 11; valid++)
        {
            for (int lead = -14; lead <= 14; lead++)
            {
                HelperRules.Record(valid, lead, out int forPlayer, out int forOpponent);

                Assert.AreEqual(valid, forPlayer + forOpponent, $"{valid} ballots, lead {lead}");
                Assert.GreaterOrEqual(forPlayer, 0);
                Assert.GreaterOrEqual(forOpponent, 0);
            }
        }
    }

    [Test]
    public void AnOddBallotCount_HitsAnOddLeadExactly()
    {
        HelperRules.Record(9, 5, out int forPlayer, out int forOpponent);

        Assert.AreEqual(7, forPlayer);
        Assert.AreEqual(2, forOpponent);
        Assert.AreEqual(5, forPlayer - forOpponent, "9 and 5 have the same parity: the lead comes out exactly");
    }

    [Test]
    public void AnEvenBallotCount_StaysOneShortOfAnOddLead()
    {
        HelperRules.Record(10, 5, out int forPlayer, out int forOpponent);

        Assert.AreEqual(7, forPlayer);
        Assert.AreEqual(3, forOpponent);
        Assert.AreEqual(4, forPlayer - forOpponent, "one short rather than inventing a ballot");
    }

    [Test]
    public void ARecordCanAtMostTakeTheWholeBox()
    {
        HelperRules.Record(10, 50, out int forPlayer, out int forOpponent);
        Assert.AreEqual(10, forPlayer);
        Assert.AreEqual(0, forOpponent);

        HelperRules.Record(10, -50, out int lost, out int opponentGot);
        Assert.AreEqual(0, lost);
        Assert.AreEqual(10, opponentGot, "the forger writes the same thing the other way round");
    }

    [Test]
    public void AnEmptyBoxHasNothingToSplit()
    {
        HelperRules.Record(0, CountingSettings.DefaultBoughtHelperLead, out int forPlayer, out int forOpponent);

        Assert.AreEqual(0, forPlayer);
        Assert.AreEqual(0, forOpponent);
    }

    [Test]
    public void TheLeadOfARecord_IsWhatAnExposureHasToTakeBackOut()
    {
        // An honest count finds 2:8, the record says 7:3 - five votes gained and five taken
        // off the opponent is ten lead the official result has to lose again.
        Assert.AreEqual(10, HelperRules.LeadOver(7, 3, 2, 8));
        Assert.AreEqual(0, HelperRules.LeadOver(2, 8, 2, 8), "an honest record moves nothing");
        Assert.AreEqual(-10, HelperRules.LeadOver(2, 8, 7, 3), "the forger's record, the other way round");
    }

    [Test]
    public void WithoutALead_TheEndScreenLineHasNothingToSay()
    {
        Assert.AreEqual(0, HelperRules.LeadFromHelpers(24, 0), "a tie");
        Assert.AreEqual(0, HelperRules.LeadFromHelpers(24, -12), "the election was lost");
        Assert.AreEqual(0, HelperRules.LeadFromHelpers(0, 58), "nobody on the payroll brought anything");
        Assert.AreEqual(0, HelperRules.LeadFromHelpers(-7, 58), "their records were all taken back");
    }

    [Test]
    public void ThePeopleNeverBroughtMoreThanTheWholeLead()
    {
        Assert.AreEqual(24, HelperRules.LeadFromHelpers(24, 58), "24 of 58 votes ahead");
        Assert.AreEqual(58, HelperRules.LeadFromHelpers(80, 58), "they turned a loss into a win: the whole lead at most");
        Assert.AreEqual(58, HelperRules.LeadFromHelpers(58, 58));
    }

    [Test]
    public void ARoomWithNobodyInIt_GetsNoRoles()
    {
        Assert.AreEqual(0, HelperRules.Assign(0, 2, 4, FirstForgerElection, 0.5f).Length);
        Assert.AreEqual(0, HelperRules.Assign(-3, 2, 4, FirstForgerElection, 0.5f).Length);
        Assert.AreEqual(-1, HelperRules.ForgerIndex(0, 0, 4, FirstForgerElection, 0.5f));
    }

    [Test]
    public void NullsInTheListOfFigures_AreNotCounted()
    {
        var helpers = new object[] { new object(), null, new object() };

        Assert.AreEqual(2, HelperRules.Assign(helpers, 1, 1, FirstForgerElection, 0.5f).Length);
        Assert.AreEqual(0, HelperRules.Assign((object[])null, 1, 1, FirstForgerElection, 0.5f).Length);
    }

    [Test]
    public void TheQuietLevel_SpoilsAsManyBallotsAsHisNerveAllows()
    {
        const int dares = CountingSettings.DefaultBoughtHelperInvalid;

        // A full box: he spoils what he dares, and that is his whole yield (+2 lead). What the
        // box already holds in spoiled ballots does not come into it any more (#3574) - nothing
        // gets recounted for holding too many, so there is no ceiling left to stay under.
        Assert.AreEqual(dares, HelperRules.InvalidatedBallots(7, dares));

        // He can only spoil ballots that are there - a box without the opponent gives nothing.
        Assert.AreEqual(1, HelperRules.InvalidatedBallots(1, dares));
        Assert.AreEqual(0, HelperRules.InvalidatedBallots(0, dares));

        // No nerve at all, or a nonsense setting: he leaves the box alone.
        Assert.AreEqual(0, HelperRules.InvalidatedBallots(7, 0));
        Assert.AreEqual(0, HelperRules.InvalidatedBallots(7, -3));
    }

    [Test]
    public void TheQuietLevel_NeverSpoilsMoreThanTheBoxHolds()
    {
        // What he writes has to stay a possible record: he cannot spoil ballots that are not
        // in the box, and never fewer than none.
        for (int dares = 0; dares <= 4; dares++)
        {
            for (int trueOpponent = 0; trueOpponent <= 9; trueOpponent++)
            {
                int spoiled = HelperRules.InvalidatedBallots(trueOpponent, dares);
                Assert.GreaterOrEqual(spoiled, 0, $"dares {dares}, opponent {trueOpponent}");
                Assert.LessOrEqual(spoiled, trueOpponent, "he can only spoil ballots that are in the box");
                Assert.LessOrEqual(spoiled, dares, "and never more than he dares");
            }
        }
    }

    [Test]
    public void TheQuietLevel_LeavesTheNumberOfBallotsAlone()
    {
        // Same promise as for the split: the stack at the collection bin still adds up, only
        // the marks tell a different story. (The record itself is written in CountingCentre;
        // this is the arithmetic it is built from.)
        const int dares = CountingSettings.DefaultBoughtHelperInvalid;
        for (int player = 0; player <= 6; player++)
        {
            for (int opponent = 0; opponent <= 6; opponent++)
            {
                for (int invalid = 0; invalid <= 3; invalid++)
                {
                    int spoiled = HelperRules.InvalidatedBallots(opponent, dares);
                    int forPlayer = player;
                    int forOpponent = opponent - spoiled;
                    int forInvalid = invalid + spoiled;

                    Assert.AreEqual(player + opponent + invalid, forPlayer + forOpponent + forInvalid,
                        $"{player}/{opponent}/{invalid}: the stack at the bin still adds up");
                    Assert.GreaterOrEqual(forOpponent, 0);

                    // The same sum Urn.Swing uses: own votes gained plus opponent votes lost.
                    Assert.AreEqual(spoiled, forPlayer - player + (opponent - forOpponent),
                        "every ballot he spoils is exactly one vote of lead");
                }
            }
        }
    }

    [Test]
    public void AForgedRecord_NeverWorksAgainstTheSideThatPaidForIt()
    {
        const int forge = CountingSettings.DefaultBoughtHelperLead;

        // The box is worse than what he writes: he writes his number (that is the upgrade).
        Assert.AreEqual(forge, HelperRules.ForgedLead(-7, forge, true));
        Assert.AreEqual(forge, HelperRules.ForgedLead(0, forge, true));

        // The box is ALREADY better than his number: he leaves it alone instead of pulling it
        // back down to +5. Measured over 522 boxes, that was 4 boxes his own man would have
        // spoiled for the player (#3488).
        Assert.AreEqual(9, HelperRules.ForgedLead(9, forge, true), "his own man never writes a box worse than it is");

        // The opponent's forger, the other way round.
        Assert.AreEqual(-forge, HelperRules.ForgedLead(7, forge, false));
        Assert.AreEqual(-9, HelperRules.ForgedLead(-9, forge, false), "and the forger never writes one better");

        // The sign of the number he is given must not matter.
        Assert.AreEqual(forge, HelperRules.ForgedLead(0, -forge, true));
        Assert.AreEqual(-forge, HelperRules.ForgedLead(0, -forge, false));
    }

    [Test]
    public void TheStartingValues_AreTheOnesTheTicketAsksFor()
    {
        CountingSettings settings = CountingSettings.CreateDefault();
        try
        {
            // A bought record is worth +4 to +6 lead per box instead of the measured -7.
            Assert.AreEqual(CountingSettings.DefaultBoughtHelperLead, settings.BoughtHelperLead);
            Assert.GreaterOrEqual(settings.BoughtHelperLead, 4);
            Assert.LessOrEqual(settings.BoughtHelperLead, 6);

            // Being caught costs this much suspicion. Since #3582 it is no longer rolled per
            // closed box: the supervisor arriving at the door catches an unwarned man for
            // certain, so there is no floor and no chance left to tune - only this price.
            Assert.AreEqual(CountingSettings.DefaultExposureSuspicion, settings.ExposureSuspicion);
            Assert.Greater(settings.ExposureSuspicion, 0, "a certain catch still has to cost something");
            Assert.Less(settings.ExposureSuspicion, SuspicionState.Max,
                "one catch may never be the whole arrest - three of them are");

            // The forger starts in the second election and reporting him is the way back down.
            Assert.AreEqual(2, settings.FirstForgerElection);
            Assert.AreEqual(CountingSettings.DefaultForgerReportReward, settings.ForgerReportReward);
            Assert.AreEqual(15, settings.ForgerReportSuspicion, "suspicion -15 for a hit");
            Assert.AreEqual(10, settings.FalseReportSuspicion, "suspicion +10 for a wrong report");
            Assert.Greater(settings.ForgerReportSuspicion, settings.FalseReportSuspicion,
                "reporting right has to be worth more than reporting wrong costs");
        }
        finally
        {
            Object.DestroyImmediate(settings);
        }
    }
}
