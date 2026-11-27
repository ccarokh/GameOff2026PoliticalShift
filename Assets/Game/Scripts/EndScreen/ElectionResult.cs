using System;

namespace PoliticalShift.EndScreen
{
    /// <summary>How an election ended for the player.</summary>
    public enum ElectionOutcome
    {
        Won,
        Lost,

        /// <summary>Both parties have the same number of votes: nobody wins, no bonus.</summary>
        Tied,
    }

    /**
     * The evaluation of an election (#3481): who won, by how much, and the victory
     * bonus. Pure rules - the GameManager evaluates the vote count with it when the
     * clock has run out, the end screen shows it.
     */
    public readonly struct ElectionResult
    {
        public ElectionResult(Party playerParty, int playerVotes, int opponentVotes, int bonus, bool arrested = false)
        {
            PlayerParty = playerParty;
            PlayerVotes = playerVotes;
            OpponentVotes = opponentVotes;
            Bonus = bonus;
            Arrested = arrested;
        }

        /// <summary>The player was arrested (suspicion at the maximum): the election is lost whatever the count says.</summary>
        public bool Arrested { get; }

        public Party PlayerParty { get; }

        public Party OpponentParty => PlayerParty == Party.Red ? Party.Blue : Party.Red;

        public int PlayerVotes { get; }

        public int OpponentVotes { get; }

        /// <summary>The player's lead: positive when won, negative when lost, 0 on a tie.</summary>
        public int Lead => PlayerVotes - OpponentVotes;

        public ElectionOutcome Outcome => Arrested ? ElectionOutcome.Lost : Lead > 0 ? ElectionOutcome.Won : Lead < 0 ? ElectionOutcome.Lost : ElectionOutcome.Tied;

        /// <summary>The party with more votes; on a tie the player's (check Outcome first).</summary>
        public Party Winner => Lead < 0 ? OpponentParty : PlayerParty;

        /// <summary>Money paid on top at the end of the election: the election prize (#3520).</summary>
        public int Bonus { get; }

        /// <summary>
        /// Evaluates the vote count and pays the fixed prize of the election (#3520): the
        /// full <paramref name="prize"/> for a win, half of it for a loss or a tie,
        /// nothing after an arrest.
        /// </summary>
        public static ElectionResult ForPrize(VoteCounter votes, Party playerParty, int prize, bool arrested = false)
        {
            Party opponent = playerParty == Party.Red ? Party.Blue : Party.Red;
            int own = votes != null ? votes.Get(playerParty) : 0;
            int other = votes != null ? votes.Get(opponent) : 0;
            var counted = new ElectionResult(playerParty, own, other, 0, arrested);
            return new ElectionResult(playerParty, own, other, CampaignRules.Prize(prize, counted.Outcome, arrested), arrested);
        }

        /// <summary>Evaluates the vote count for the player's party.</summary>
        public static ElectionResult Evaluate(VoteCounter votes, Party playerParty, int earnedForVotes, int bonusPercent, bool arrested = false)
        {
            Party opponent = playerParty == Party.Red ? Party.Blue : Party.Red;
            int own = votes != null ? votes.Get(playerParty) : 0;
            int other = votes != null ? votes.Get(opponent) : 0;
            return Evaluate(own, other, playerParty, earnedForVotes, bonusPercent, arrested);
        }

        public static ElectionResult Evaluate(int playerVotes, int opponentVotes, Party playerParty, int earnedForVotes, int bonusPercent, bool arrested = false)
        {
            int bonus = !arrested && playerVotes > opponentVotes ? VictoryBonus(earnedForVotes, bonusPercent) : 0;
            return new ElectionResult(playerParty, playerVotes, opponentVotes, bonus, arrested);
        }

        /// <summary>
        /// The bonus for a won election: bonusPercent of the money earned for the own
        /// votes that day, rounded half up (50 % of 19 = 10). Nothing for nothing earned.
        /// </summary>
        public static int VictoryBonus(int earnedForVotes, int bonusPercent)
        {
            if (earnedForVotes <= 0 || bonusPercent <= 0)
            {
                return 0;
            }

            return (int)Math.Round(earnedForVotes * bonusPercent / 100.0, MidpointRounding.AwayFromZero);
        }
    }
}
