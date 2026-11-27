using UnityEngine;

namespace PoliticalShift.Voters
{
    /**
     * The shifts of the figures working outside (#3566), as pure functions: the campaigners,
     * the TV team and the poster paster don't stand there all day. Every ShiftHours another
     * person takes over (another seed, another look); between two shifts and over the lunch
     * break nobody is there, and in the evening - when the polling station has closed
     * (ParkingRules.IsEvening, #3562) - nobody at all.
     *
     * A change is never seen: a figure appears and disappears only out of the player's sight
     * (OutOfSight). One who can walk leaves along the sidewalk and the next one comes along it;
     * the paster on the ladder (no climbing, #3556) is swapped while the ladder is out of sight,
     * and the poster is a few strips further each time (PosterStrips).
     *
     * Nobody comes to stand there for a few minutes (#3578): a shift only sets off if the way in
     * and some work still fit before it ends (WorthComing), and one still on the way in when the
     * shift ends - above all when the polling station closes - turns round (TurnsBack). After
     * closing nobody stands at the gate.
     */
    public static class WorkShiftRules
    {
        /// <summary>Further than this (m) from the player's eye a figure may come or go even in view: too far to tell.</summary>
        public const float FarDistance = 55f;

        /// <summary>
        /// The shift at <paramref name="hoursSinceOpen"/> (game hours since the polling station
        /// opened; before that the first): 0, 1, 2 ... every <paramref name="shiftHours"/>,
        /// shifted by <paramref name="offsetHours"/> so not all roles change at once.
        /// </summary>
        public static int ShiftIndex(float hoursSinceOpen, float shiftHours, float offsetHours)
        {
            if (shiftHours <= 0f)
                return 0;

            return Mathf.Max(0, Mathf.FloorToInt((Mathf.Max(0f, hoursSinceOpen) + Mathf.Max(0f, offsetHours)) / shiftHours));
        }

        /// <summary>
        /// Whether somebody works there right now: not in the evening, not over the lunch break
        /// (<paramref name="lunch"/>, hours of the day x..y; empty if y &lt;= x) and not in the
        /// last <paramref name="gapHours"/> of a shift, the handover. Before the polling station
        /// opens they are there already.
        /// </summary>
        public static bool OnDuty(float hoursSinceOpen, float timeOfDayHours, float shiftHours, float gapHours, float offsetHours,
            Vector2 lunch, bool evening)
        {
            if (evening)
                return false;

            if (lunch.y > lunch.x && timeOfDayHours >= lunch.x && timeOfDayHours < lunch.y)
                return false;

            if (shiftHours <= 0f || hoursSinceOpen < 0f)
                return true;

            float intoShift = Mathf.Repeat(hoursSinceOpen + Mathf.Max(0f, offsetHours), shiftHours);
            return intoShift < shiftHours - Mathf.Clamp(gapHours, 0f, shiftHours * 0.5f);
        }

        /// <summary>
        /// Game hours the person of this moment could still work before having to go (#3578): until
        /// the handover of the shift, the lunch break or the closing of the polling station
        /// (<paramref name="hoursUntilClose"/>), whichever comes first. 0 if off duty already.
        /// </summary>
        public static float HoursLeftOnDuty(float hoursSinceOpen, float timeOfDayHours, float shiftHours, float gapHours, float offsetHours,
            Vector2 lunch, float hoursUntilClose)
        {
            float left = Mathf.Max(0f, hoursUntilClose);
            if (shiftHours > 0f && hoursSinceOpen >= 0f)
            {
                float intoShift = Mathf.Repeat(hoursSinceOpen + Mathf.Max(0f, offsetHours), shiftHours);
                left = Mathf.Min(left, shiftHours - Mathf.Clamp(gapHours, 0f, shiftHours * 0.5f) - intoShift);
            }

            if (lunch.y > lunch.x && timeOfDayHours < lunch.x)
                left = Mathf.Min(left, lunch.x - timeOfDayHours);

            return Mathf.Max(0f, left);
        }

        /// <summary>
        /// Whether somebody still sets off to work (#3578): the way in (<paramref name="walkHours"/>)
        /// and at least <paramref name="minWorkHours"/> of work have to fit into the
        /// <paramref name="hoursLeft"/> before going again - nobody walks up to the gate just
        /// before closing, only to turn round and go home in the dark.
        /// </summary>
        public static bool WorthComing(float hoursLeft, float walkHours, float minWorkHours)
        {
            return hoursLeft >= Mathf.Max(0f, walkHours) + Mathf.Max(0f, minWorkHours);
        }

        /// <summary>
        /// Whether one on the way in turns round (#3578): the shift is over before he got there (the
        /// polling station closed, the break began, the next one is due).
        /// </summary>
        public static bool TurnsBack(bool onDuty, int shift, int arrivingShift) => !onDuty || shift != arrivingShift;

        /// <summary>The seed of the person of <paramref name="shift"/>: the first one is the figure as placed, the others well mixed.</summary>
        public static int SeedFor(int baseSeed, int shift)
        {
            if (shift <= 0)
                return baseSeed;

            unchecked
            {
                uint x = (uint)baseSeed ^ ((uint)shift * 0x9E3779B9u);
                x ^= x >> 16;
                x *= 0x7FEB352Du;
                x ^= x >> 15;
                x *= 0x846CA68Bu;
                x ^= x >> 16;
                return (int)x;
            }
        }

        /// <summary>
        /// Whether a figure may appear or vanish without the player seeing it: outside the view,
        /// behind something, or too far away to tell (FarDistance). No player: always.
        /// </summary>
        public static bool OutOfSight(bool hasViewer, bool inView, bool occluded, float distance)
        {
            return !hasViewer || !inView || occluded || distance > FarDistance;
        }

        /// <summary>
        /// The strips to show (#3566): never fewer than are shown already - over the day the poster
        /// only grows, a finished one stays finished. <paramref name="shown"/> -1 is the poster as
        /// placed in the scene, before the day has shown anything: then <paramref name="wanted"/>.
        /// </summary>
        public static int PosterForward(int shown, int wanted)
        {
            return shown < 0 ? Mathf.Max(0, wanted) : Mathf.Max(shown, wanted);
        }

        /// <summary>
        /// How many of <paramref name="strips"/> strips of the poster are pasted after
        /// <paramref name="shiftsWorked"/> shifts on the ladder: a few more each shift, all of
        /// them at the end of the day; at least one once anybody worked on it.
        /// </summary>
        public static int PosterStrips(int shiftsWorked, int strips, int stripsPerShift)
        {
            if (shiftsWorked <= 0 || strips <= 0)
                return 0;

            return Mathf.Clamp(shiftsWorked * Mathf.Max(1, stripsPerShift), 1, strips);
        }
    }
}
