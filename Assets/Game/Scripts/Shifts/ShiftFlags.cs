using PoliticalShift.Savegame;

namespace PoliticalShift.Shifts
{
    /**
     * The "seen once ever" flag of the punch clock (#3521): the card about punching out is
     * explained once per player, not once per campaign. Kept in the general store of the
     * tutorial cards (SeenCards, #3525).
     */
    public static class ShiftFlags
    {
        /// <summary>The key of the card in the store of the tutorial cards.</summary>
        public const string PunchOutCardKey = "card_punch_clock";

        /// <summary>Whether the card about punching out was shown before (in any run).</summary>
        public static bool SeenPunchOutCard => SeenCards.IsSeen(PunchOutCardKey);

        /// <summary>Remembers that the card was shown - from now on it never opens again.</summary>
        public static void MarkPunchOutCardSeen()
        {
            SeenCards.MarkSeen(PunchOutCardKey);
        }
    }
}
