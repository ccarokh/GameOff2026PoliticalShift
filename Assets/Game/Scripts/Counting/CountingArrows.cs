namespace PoliticalShift.Counting
{
    /**
     * Where the yellow arrows of the counting room point (#3691) - plain C#, measured in
     * CountingArrowsTests. The arrows themselves hang over the stations (CountingStation.m_Arrow).
     *
     * - A signed box in the hands: over the collection bin, until it is handed in.
     * - Empty hands and no box on the player's table: over every delivery platform that has a
     *   box to take. A box on the table means the player has walked away from his work - no
     *   arrow sends him for another one then. An empty platform gets none: there is nothing to
     *   fetch there.
     */
    public static class CountingArrows
    {
        /// <summary>The arrow over the collection bin.</summary>
        public static bool AtBin(bool carryingSignedBox)
        {
            return carryingSignedBox;
        }

        /// <summary>The arrow over a delivery platform with <paramref name="boxes"/> on it.</summary>
        public static bool AtPlatform(bool handsFree, bool boxOnTable, int boxes)
        {
            return handsFree && !boxOnTable && boxes > 0;
        }
    }
}
