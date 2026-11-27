using System;
using PoliticalShift.EndScreen;

namespace PoliticalShift
{
    /**
     * The rules of the campaign ladder (#3520): what an election result does to the
     * campaign - which election comes next, when the ladder is finished, what the
     * election pays, and how the opponent's head start adapts over the campaign.
     *
     * Plain C#, no Unity: the GameManager and the CampaignState apply these with the
     * numbers of the ElectionLadder asset, the tests apply them with their own.
     */
    public static class CampaignRules
    {
        /// <summary>
        /// The election played after <paramref name="election"/> ended that way: a win
        /// goes on (up to <paramref name="count"/>), a loss, a tie or an arrest plays the
        /// same election again.
        /// </summary>
        public static int NextElection(int election, ElectionOutcome outcome, bool arrested, int count)
        {
            int current = Math.Max(1, election);
            int last = Math.Max(1, count);
            if (arrested || outcome != ElectionOutcome.Won)
            {
                return Math.Min(current, last);
            }

            return Math.Min(current + 1, last);
        }

        /// <summary>The campaign is finished with this result: the last election of the ladder was won.</summary>
        public static bool Completes(int election, ElectionOutcome outcome, bool arrested, int count)
        {
            return !arrested && outcome == ElectionOutcome.Won && election >= Math.Max(1, count);
        }

        /// <summary>
        /// The money an election pays (#3520): the full prize for a win, half of it -
        /// rounded up - for a loss or a tie, nothing after an arrest.
        /// </summary>
        public static int Prize(int prize, ElectionOutcome outcome, bool arrested)
        {
            if (arrested || prize <= 0)
            {
                return 0;
            }

            if (outcome == ElectionOutcome.Won)
            {
                return prize;
            }

            return (int)Math.Round(prize / 2.0, MidpointRounding.AwayFromZero);
        }

        /// <summary>
        /// The opponent's head start the player faces: the base of the election plus the
        /// adjustment the campaign has gathered, never below 0.
        /// </summary>
        public static int HeadStart(int stageBase, int adjustment)
        {
            return Math.Max(0, stageBase + adjustment);
        }

        /// <summary>
        /// How the stored head start adjustment changes with a result (#3520): a clear win
        /// makes the next elections harder (the lead beyond <paramref name="winLeadThreshold"/>
        /// times <paramref name="winFactor"/>), a loss or a tie makes them easier (the lead
        /// times <paramref name="lossFactor"/> plus <paramref name="lossStep"/>). An arrest
        /// changes nothing - the day simply did not happen.
        /// </summary>
        public static int Adapt(int adjustment, ElectionOutcome outcome, bool arrested, int lead,
            float winFactor, int winLeadThreshold, float lossFactor, int lossStep)
        {
            if (arrested)
            {
                return adjustment;
            }

            if (outcome == ElectionOutcome.Won)
            {
                int beyond = Math.Max(0, lead - winLeadThreshold);
                return adjustment + Round(winFactor * beyond);
            }

            return adjustment - Round(lossFactor * Math.Abs(lead)) - lossStep;
        }

        /// <summary>
        /// How much shorter the supervisor's rounds are in <paramref name="election"/>:
        /// <paramref name="perElection"/> less for every election past the first, never
        /// below half (#3488).
        ///
        /// Why the pressure of the ladder sits here and not in the clock: every election up
        /// the ladder gives the player a LONGER day, and taking that back would undo the
        /// whole point of climbing. The room gets busier instead. It costs whoever stands at
        /// the counting table most - measured 19.11.2026, that is the skilled player with 12
        /// to 13 boxes a night against the beginner's 4 to 7.
        /// </summary>
        public static float PatrolFactor(int election, float perElection)
        {
            int past = Math.Max(0, election - 1);
            return Math.Max(0.5f, 1f - Math.Max(0f, perElection) * past);
        }

        /// <summary>
        /// How the postal ballots are split so that the opponent ends up exactly
        /// <paramref name="headStart"/> votes ahead: both sides get their share of
        /// <paramref name="total"/> ballots, the opponent the head start on top (one
        /// ballot more when the split would not come out even). So the night always has
        /// the same pile of postal ballots to turn around, however far ahead he is.
        /// </summary>
        public static void SplitPostalVotes(int total, int headStart, out int forPlayer, out int forOpponent)
        {
            int start = Math.Max(0, headStart);
            int sum = Math.Max(0, total) + start;

            // The opponent gets (sum + start) / 2: that only comes out even when the sum
            // and the head start are both odd or both even - one more ballot makes it so.
            if ((sum - start) % 2 != 0)
            {
                sum++;
            }

            forOpponent = (sum + start) / 2;
            forPlayer = sum - forOpponent;
        }

        private static int Round(float value)
        {
            return (int)Math.Round(value, MidpointRounding.AwayFromZero);
        }
    }
}
