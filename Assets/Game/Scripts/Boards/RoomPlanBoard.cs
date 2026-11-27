namespace PoliticalShift.Boards
{
    /**
     * The cork board on the east wall of the storeroom: a floor plan of the polling
     * station with three notes pinned beside it, one per room the player works in
     * (voting room, counting room, storeroom). It is the same every day - the plan,
     * the pins and the yarn are built into the prefab.
     *
     * Only its words change, and only with the language, so the board is nothing but
     * its labels (LocalizedLabels). The daily half of the office hangs on the other
     * wall (DayBoard).
     */
    public class RoomPlanBoard : LocalizedLabels
    {
    }
}
