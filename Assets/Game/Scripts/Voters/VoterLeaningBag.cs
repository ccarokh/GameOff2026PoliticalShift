namespace PoliticalShift.Voters
{
    /**
     * Whom the voters of a day lean to, drawn from shuffle bags (#3522): one bag for the
     * leaning (opponent, player's party, undecided - e.g. 55 : 45 : 20) and one for what an
     * undecided voter ends up voting in the booth (opponent : own, the same two weights).
     *
     * Because it is a bag and not a free roll, the share of a day matches the weights within
     * a vote or two - with 55 : 45 : 20 about 45 % of all votes go to the player's party -
     * while the order of the voters stays random.
     *
     * Plain C#, the rolls come from outside (Draw) - testable in EditMode.
     */
    public sealed class VoterLeaningBag
    {
        private const int Opponent = 0;
        private const int Own = 1;
        private const int Undecided = 2;

        private readonly ShuffleBag m_Leaning;
        private readonly ShuffleBag m_UndecidedVote;

        public VoterLeaningBag(float opponentWeight, float ownWeight, float undecidedWeight, int size = ShuffleBag.DefaultSize)
        {
            m_Leaning = new ShuffleBag(new[] { opponentWeight, ownWeight, undecidedWeight }, size);
            m_UndecidedVote = new ShuffleBag(new[] { opponentWeight, ownWeight }, size);
        }

        /// <summary>The bag of the leanings (0 = opponent, 1 = player's party, 2 = undecided).</summary>
        public ShuffleBag Leaning => m_Leaning;

        /// <summary>The bag of what the undecided voters vote (0 = opponent, 1 = player's party).</summary>
        public ShuffleBag UndecidedVote => m_UndecidedVote;

        /// <summary>
        /// The next voter: which party it shows (null = undecided, no marker) and which one it
        /// will vote - the same, or for an undecided voter one from the second bag.
        /// <paramref name="leaningRoll"/> and <paramref name="undecidedRoll"/> are random numbers
        /// in [0, 1). Without any weight everybody leans to the opponent.
        /// </summary>
        public Party? Draw(float leaningRoll, float undecidedRoll, Party playerParty, Party opponentParty, out Party vote)
        {
            int drawn = m_Leaning.Draw(leaningRoll);
            if (drawn == Own)
            {
                vote = playerParty;
                return playerParty;
            }

            if (drawn == Undecided)
            {
                vote = m_UndecidedVote.Draw(undecidedRoll) == Own ? playerParty : opponentParty;
                return null;
            }

            vote = opponentParty;
            return opponentParty;
        }

        /// <summary>Fills both bags again (a new day).</summary>
        public void Refill()
        {
            m_Leaning.Refill();
            m_UndecidedVote.Refill();
        }
    }
}
