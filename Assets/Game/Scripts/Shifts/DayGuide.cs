namespace PoliticalShift.Shifts
{
    /// <summary>What the day guide (#3692) asks of the player right now.</summary>
    public enum DayGuideStep
    {
        /// <summary>Nothing - the player knows the way, or there is nothing to point at.</summary>
        None,

        /// <summary>Go and vote: "Vote in a free booth - voting room", arrows over the free booths.</summary>
        Vote,

        /// <summary>Seen voting: "change clothes at the mirror", the arrow over the mirror.</summary>
        Change,
    }

    /**
     * The day guide (#3692) - plain C#, measured in DayGuideTests. Between punching in and the
     * first night the yellow line at the bottom (ShiftHud) and a yellow arrow (HintArrow) say
     * what comes next, like the arrows of the counting room do at night (CountingArrows, #3691).
     *
     * The rule behind all of it: every objective of the yellow line has its arrow over its target.
     * The time card (#3669) and the upgrade computer (#3691) had theirs; the clock, the booths
     * and the mirror get theirs here.
     *
     * - The vote and the change of clothes are learning steps, not days: each is shown until the
     *   player has done it once (a booth visit, a change at the mirror) and never again - kept in
     *   SeenCards under BoothLearntKey / MirrorLearntKey, so a new campaign does not bring them
     *   back, "Tutorials - Show again" in the settings does.
     * - The clock's arrow is no learning step: it hangs whenever the line asks the player to punch
     *   in or out (the user's decision of 2026-12-01) - before every shift and whenever there is
     *   nothing left to do and the fast forward waits.
     */
    public static class DayGuide
    {
        /// <summary>SeenCards key: the player has been in a booth once.</summary>
        public const string BoothLearntKey = "guide_booth";

        /// <summary>SeenCards key: the player has changed clothes at the mirror once.</summary>
        public const string MirrorLearntKey = "guide_mirror";

        /// <summary>
        /// What the guide asks for. Only on shift by day (not before the punch in, not in the
        /// fast forward) and only while the player is free - in a booth, at the mirror or the
        /// computer the view is taken and the line has nothing to say.
        /// </summary>
        public static DayGuideStep Step(bool onShift, bool votingOpen, bool playerBusy, bool recognized, int costumesLeft,
            bool boothLearnt, bool mirrorLearnt)
        {
            if (!onShift || !votingOpen || playerBusy)
            {
                return DayGuideStep.None;
            }

            if (!recognized)
            {
                return boothLearnt ? DayGuideStep.None : DayGuideStep.Vote;
            }

            // Recognized without a costume left is the clock's business ("nothing left to do").
            return costumesLeft > 0 && !mirrorLearnt ? DayGuideStep.Change : DayGuideStep.None;
        }

        /// <summary>The arrow over a booth: while the guide sends the player to vote and this booth would take him.</summary>
        public static bool AtBooth(DayGuideStep step, bool boothTakesPlayer)
        {
            return step == DayGuideStep.Vote && boothTakesPlayer;
        }

        /// <summary>The arrow over the mirror: while the guide sends the player to change clothes.</summary>
        public static bool AtMirror(DayGuideStep step)
        {
            return step == DayGuideStep.Change;
        }

        /// <summary>
        /// The arrow over the punch clock: while the line asks for the punch in - unless it sends the
        /// player to the time card or the upgrade computer first, which have arrows of their own and
        /// two targets at once would be none - or says there is nothing left to do but punch out.
        /// It follows the state, not the text on screen: looking at something else for a moment
        /// swaps the line's text, the arrow stays.
        /// </summary>
        public static bool AtClock(bool punchInDue, bool needsTimeCard, bool needsFirstUpgrade, bool nothingLeftToDo)
        {
            return (punchInDue && !needsTimeCard && !needsFirstUpgrade) || nothingLeftToDo;
        }
    }
}
