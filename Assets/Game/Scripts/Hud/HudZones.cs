namespace PoliticalShift.Hud
{
    /// <summary>What the alarm zone of the counting night shows, worst first (<see cref="HudZones.Alarm"/>).</summary>
    public enum HudAlarm
    {
        /// <summary>Nothing is going on - the zone stays empty, which is what makes it stand out when it is not.</summary>
        None,

        /// <summary>The supervisor is in his room: the lane, quiet.</summary>
        Resting,

        /// <summary>He is on his way to the counting room.</summary>
        Coming,

        /// <summary>He is watching the player fake right now - the one thing that decides the night.</summary>
        Watching,
    }

    /**
     * Where the parts of the HUD live (#3542). Until now ElectionHud, CountingHud and BoothHud each
     * placed their panels absolutely into the same surface without knowing of each other, so they
     * overlapped by construction, not by accident: the popup row sits at (42, -113) and grows to the
     * right with its text, the supervisor's suspicion bar at (0, -134) with a width of 900, i.e. from
     * x = 510 - a 23 px band they share in every single frame. Measured over 150 minutes of play, a
     * popup covered the suspicion readout 100 % of the time it was up, because all 105 headlines are
     * long enough to reach it (median 54 characters).
     *
     * So the surface is divided into zones, and every HUD asks for one instead of choosing coordinates:
     *
     *   Bug        top left, under it the popup card
     *   Popup      its own column: it ends where the alarm zone begins and grows DOWNWARD, so a long
     *              headline wraps instead of walking into someone else's area. It keeps the position
     *              it has today (42, -113) - only its width is now bounded.
     *   Alarm      top centre: the supervisor's lane, the catch warning, the booth's control timer.
     *              Exactly one occupant at a time (<see cref="Alarm"/>), and it grows downward into
     *              the free middle of the screen, never sideways. By day the occupant is the guard's
     *              lane instead (GuardDayHud, <see cref="DayStackHeight"/>).
     *   Seen       "a guard sees you" (GuardSeenHud): not an occupant of its own but hung directly
     *              under the zone's lower edge, wherever that is this frame (<see cref="SeenTop"/>).
     *              It is the one line that may never be covered: it is what turns into an arrest.
     *   Score      top right: lead, suspicion, money, boxes - and the only place where a change of a
     *              number appears. That is what makes popups about numbers unnecessary.
     *
     * Pure numbers, tested in HudZonesTests. The canvas is scaled to a fixed reference resolution
     * (UiScale.ReferenceResolution), so these are the same on every screen.
     */
    public static class HudZones
    {
        /// <summary>The distance every zone keeps from the edge of the screen.</summary>
        public const float Margin = 42f;

        /// <summary>The gap a zone keeps from its neighbour.</summary>
        public const float Gap = 12f;

        /// <summary>Height of the channel bug (logo, LIVE, clock).</summary>
        public const float BugHeight = 60f;

        /// <summary>Top of the popup card, measured from the top edge - right under the bug.</summary>
        public const float PopupTop = Margin + BugHeight + 11f;

        /// <summary>How tall the popup card may grow before its text is cut (three lines).</summary>
        public const float PopupMaxHeight = 118f;

        /// <summary>The narrowest the popup card may ever get, whatever the screen says.</summary>
        public const float PopupMinWidth = 240f;

        public const float AlarmWidth = 900f;

        /// <summary>The quiet alarm zone: the lane alone.</summary>
        public const float AlarmHeight = 84f;

        /// <summary>The alarm zone with the attention bar inside it - it grows downward, not sideways.</summary>
        public const float AlarmAlertHeight = 124f;

        public const float ScoreWidth = 300f;

        /// <summary>The score bug's lines (#3542): the lead, then suspicion, money and the fourth row (boxes or crew).</summary>
        public const float ScoreLeadRowHeight = 58f;
        public const float ScoreRowHeight = 34f;
        public const float ScoreMoneyRowHeight = 42f;

        /// <summary>The score bug at its tallest - with the fourth row (boxes by night, the crew by day).</summary>
        public const float ScoreMaxHeight = ScoreLeadRowHeight + ScoreRowHeight + ScoreMoneyRowHeight + ScoreRowHeight;

        /// <summary>
        /// The score bug is drawn above the booth and the counting table (#3620): how many votes are
        /// missing is what matters most in there. Above the booth HUD (50), the night's HUD (45) and
        /// the day cards (47); it hides itself while a card or the pause holds the time.
        /// </summary>
        public const int ScoreSortingOrder = 52;

        /// <summary>
        /// Top of a panel that hangs in the right column under the score bug - the booth's ballot box
        /// and the counting table's record (#3620). They used to sit on the score bug's own place and
        /// hid the one number the player needs there.
        /// </summary>
        public const float UnderScoreTop = Margin + ScoreMaxHeight + Gap;

        /// <summary>Left edge of the alarm zone, which is centred.</summary>
        public static float AlarmLeft(float screenWidth)
        {
            return (screenWidth - AlarmWidth) * 0.5f;
        }

        /// <summary>Right edge of the alarm zone.</summary>
        public static float AlarmRight(float screenWidth)
        {
            return AlarmLeft(screenWidth) + AlarmWidth;
        }

        /// <summary>Left edge of the score bug, which hangs on the right margin.</summary>
        public static float ScoreLeft(float screenWidth)
        {
            return screenWidth - Margin - ScoreWidth;
        }

        /// <summary>
        /// How wide the popup card may be: up to the alarm zone, never into it. It stays this width by
        /// day as well, where the alarm zone is empty - a card that changed width between day and night
        /// would redraw its text for no reason the player can see.
        /// </summary>
        public static float PopupWidth(float screenWidth)
        {
            float width = AlarmLeft(screenWidth) - Margin - Gap;
            return width < PopupMinWidth ? PopupMinWidth : width;
        }

        /// <summary>True while the two would share a pixel - what the zones exist to prevent.</summary>
        public static bool Overlaps(float popupWidth, float screenWidth)
        {
            return Margin + popupWidth > AlarmLeft(screenWidth);
        }

        /// <summary>
        /// Who owns the alarm zone right now. Exactly one, worst first: being watched beats him coming,
        /// which beats him resting. Outside the counting night the zone belongs to nobody
        /// (<see cref="HudAlarm.None"/>) and stays empty.
        /// </summary>
        public static HudAlarm Alarm(bool night, bool watching, bool coming)
        {
            if (!night)
            {
                return HudAlarm.None;
            }

            if (watching)
            {
                return HudAlarm.Watching;
            }

            return coming ? HudAlarm.Coming : HudAlarm.Resting;
        }

        /// <summary>How tall the alarm zone is for its occupant: only the watched state carries a bar.</summary>
        public static float AlarmHeightFor(HudAlarm alarm)
        {
            return alarm == HudAlarm.Watching ? AlarmAlertHeight : AlarmHeight;
        }

        /// <summary>True while the supervisor is out of his room and the lane turns amber.</summary>
        public static bool SupervisorComing(Counting.SupervisorLane lane)
        {
            return lane == Counting.SupervisorLane.Coming
                || lane == Counting.SupervisorLane.Door
                || lane == Counting.SupervisorLane.Room;
        }

        /// <summary>Height of the day lane alone (GuardDayHud) - the alarm zone's day occupant.</summary>
        public const float DayLaneHeight = 76f;

        /// <summary>Top of the day suspicion bar, 8 px under the lane.</summary>
        public const float DaySuspicionTop = Margin + DayLaneHeight + 8f;

        public const float DaySuspicionHeight = 26f;

        /// <summary>Top of the day catch report, 10 px under the suspicion bar.</summary>
        public const float DayCaughtTop = DaySuspicionTop + DaySuspicionHeight + 10f;

        public const float DayCaughtHeight = 42f;

        /// <summary>
        /// How far the day lane reaches down from <see cref="Margin"/>. It is a stack, not one panel:
        /// the suspicion bar only appears once there is suspicion, the catch report only for a few
        /// seconds after a catch, and each of them makes the zone taller - downward, like the night's.
        /// </summary>
        public static float DayStackHeight(bool suspicion, bool caught)
        {
            if (caught)
            {
                return DayCaughtTop + DayCaughtHeight - Margin;
            }

            return suspicion ? DaySuspicionTop + DaySuspicionHeight - Margin : DayLaneHeight;
        }

        /// <summary>
        /// Where the "a guard sees you" line hangs (#3542): under the lower edge of whatever occupies
        /// the alarm zone right now, so the two can never share a pixel. It sat at a fixed 132 px
        /// before, which put it 20 px on the day suspicion bar, 10 px on the catch report and 34 px
        /// on the night lane while the supervisor watched - all three visible at exactly the moment
        /// the line itself shows, because every one of them needs a weapon in the player's hand.
        ///
        /// With an empty zone (<paramref name="zoneHeight"/> 0) the line takes the zone's own top
        /// edge, where it is read fastest.
        /// </summary>
        public static float SeenTop(float zoneHeight)
        {
            return zoneHeight <= 0f ? Margin : Margin + zoneHeight + Gap;
        }

        /// <summary>Height of the warning row of the automation (#3582, <see cref="WarnTop"/>).</summary>
        public const float WarnHeight = 40f;

        /// <summary>
        /// Where the warning row hangs (#3582): the slot right under the alarm zone - the same one
        /// <see cref="SeenTop"/> names, and it takes it.
        ///
        /// Why it goes above the "a guard sees you" line and not below: this row carries a
        /// countdown of a few seconds, and missing it costs the night's yield plus 15 suspicion at
        /// once. The seen line costs suspicion slowly and keeps saying so for as long as the player
        /// stands there, so it loses nothing by sliding down - it is still whole, which is what
        /// #3542 asks of it ("may never be covered"), not that it always sits highest.
        ///
        /// The two rarely show together anyway: the seen line needs a weapon in the player's hand,
        /// and at the counting table - where this row matters most - he has none.
        /// </summary>
        public static float WarnTop(float zoneHeight)
        {
            return SeenTop(zoneHeight);
        }

        /// <summary>
        /// Where the "a guard sees you" line hangs while the warning row is up (#3582): one row
        /// further down, so the two never share a pixel either.
        /// </summary>
        public static float SeenTop(float zoneHeight, bool warnShown)
        {
            float top = SeenTop(zoneHeight);
            return warnShown ? top + WarnHeight + Gap : top;
        }
    }
}
