using TimeSystem;

namespace PoliticalShift.Shifts
{
    /**
     * How the punch clock holds the day until the player punches in (#3532): it stops the
     * game clock, not the game. The time scale stays where it is, so the player walks and
     * looks around in the start room (a locked door keeps them in), while the time of day,
     * the opening hours and everything that waits for the clock (GameManager.IsClockHeld:
     * voters coming in, the supervisor's patrol, the desk phone) stand still.
     *
     * Plain C# on a GameClock: tested in ShiftTimeTests.
     */
    public static class ShiftTime
    {
        /// <summary>
        /// Holds (<paramref name="hold"/> true) or lets go of the clock and returns whether it is
        /// held now. Holding stops it every call (something may have started it again, e.g. a
        /// scene load); letting go starts it only if it was held here before - not in the pause,
        /// which starts the clock itself when it closes, and not once the run is over.
        /// </summary>
        public static bool Apply(GameClock clock, bool hold, bool wasHeld, bool paused)
        {
            if (clock == null)
            {
                return hold;
            }

            if (hold)
            {
                clock.StopClock();
                return true;
            }

            if (wasHeld && !paused && !clock.IsFinished)
            {
                clock.StartClock();
            }

            return false;
        }
    }
}
