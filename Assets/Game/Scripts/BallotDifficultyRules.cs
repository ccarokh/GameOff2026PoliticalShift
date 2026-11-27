using PoliticalShift.BallotMiniGame;

namespace PoliticalShift
{
    /**
     * How hard the ballots of the running election are: the stage of the campaign says it
     * (ElectionStage.Ballots) - from the same order in colour over a new order on every ballot
     * to a mixed black-and-white copy, where only the name tells who is where. A stage can also
     * print a third candidate who is not standing at all (ElectionStage.Misprint): a cross for
     * him makes the ballot invalid.
     *
     * The same ballots go into the boxes, so the counting table gets them alike (CountingTable,
     * VotingBooth), and the news ticker announces them (HeadlineKey, MisprintHeadlineKey).
     */
    public static class BallotDifficultyRules
    {
        /// <summary>The ballots of the running election (normal without a GameManager).</summary>
        public static BallotDifficulty Current
        {
            get
            {
                GameManager manager = GameManager.Instance;
                return manager != null ? manager.Stage.Ballots : BallotDifficulty.Normal;
            }
        }

        /// <summary>The ballots of the running election show the misprinted third candidate.</summary>
        public static bool CurrentMisprint
        {
            get
            {
                GameManager manager = GameManager.Instance;
                return manager != null && manager.Stage.Misprint;
            }
        }

        /// <summary>The breaking news that announces the ballots of <paramref name="difficulty"/>; null for the normal ones.</summary>
        public static string HeadlineKey(BallotDifficulty difficulty)
        {
            switch (difficulty)
            {
                case BallotDifficulty.Shuffled: return "head_ballots_shuffled";
                case BallotDifficulty.ShuffledCopy: return "head_ballots_copy";
                default: return null;
            }
        }

        /// <summary>The breaking news about the misprinted third candidate.</summary>
        public const string MisprintHeadlineKey = "head_ballots_misprint";

        /// <summary>The message in the ticker that explains the misprint.</summary>
        public const string MisprintMessageKey = "msg_ballots_misprint";
    }
}
