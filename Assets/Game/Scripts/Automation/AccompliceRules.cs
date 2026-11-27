using System;

namespace PoliticalShift.Automation
{
    /**
     * The player's automatic voters - the **complices** (#3504; the concept is in
     * Docs/Concepts/Automation.md, section 7). Plain C#, so a day can be measured in EditMode
     * (AccompliceRulesTests).
     *
     * What they are for, measured (Bot-Lauf 2 and 3, #3488): the skilled profiles spend 50-110 s
     * of every day waiting for the guard to go on his break, because the hammer is the only
     * thing the day asks of them. The complices fill that window with a decision instead - and
     * they do it without making the strong player stronger, because the yield is the same for
     * everybody and only attention is asked on top.
     *
     * The user's rules for them (21.11.2026), which these functions have to keep:
     *
     * - **Fully automatic.** Queue, vote, change, queue again. No order, no waypoint, no
     *   babysitting. A complice brings a fixed span of votes a day; more comes from an upgrade,
     *   never from better play.
     * - **The only input is the warning.** One to two times a day a guard checks a complice.
     *   Three... five seconds before, a red "!" stands over his head; E in time and he breaks
     *   off harmlessly. Missed, he may not vote again today and the player gets +10 suspicion.
     * - **No total loss.** The worst case is one complice fewer for today plus the suspicion -
     *   never the election, never the day.
     * - **No obligation.** Somebody who ignores them completely still gets their votes; he
     *   only pays the missed checks in suspicion.
     *
     * Why the span really is the 2-8 of the ticket: a complice may vote once per costume plus
     * once in his own clothes, exactly like the player (DisguiseState). One complice with the
     * one costume he starts with is 2 votes; two complices with the spare costumes (+2 each) is
     * 2 x 4 = 8. The ends of the span are therefore not a guess but the two ends of the shop.
     */
    public static class AccompliceRules
    {
        /// <summary>The election the first complice can be hired in.</summary>
        public const int DefaultFirstElection = 3;

        /// <summary>Costumes a complice starts with - so his first day is two booth visits.</summary>
        public const int DefaultCostumes = 1;

        /// <summary>Costumes the spare-costumes upgrade adds to every complice.</summary>
        public const int DefaultExtraCostumes = 2;

        /// <summary>Complices the shop can put on the payroll at all.</summary>
        public const int MaxCount = 2;

        /// <summary>Checks a complice gets per day, at the least and at the most.</summary>
        public const int DefaultControlsMin = 1;
        public const int DefaultControlsMax = 2;

        /// <summary>Real seconds the player has to reach a checked complice and warn him.</summary>
        public const float DefaultControlSeconds = 5f;

        /// <summary>Suspicion for a check the player did not answer.</summary>
        public const int DefaultMissSuspicion = 10;

        /// <summary>
        /// How many complices the shop has hired at <paramref name="level"/>: one from level 1,
        /// two from level 2, never more. Unlike the bought counter of the night - where the level
        /// buys the same man more nerve (#3505) - a level here really is another person, because
        /// a complice has nothing to be braver about: he votes, and that is all.
        /// </summary>
        public static int Count(int level)
        {
            return Math.Clamp(level, 0, MaxCount);
        }

        /// <summary>
        /// Costumes each complice has today: the one he starts with, plus the spare ones if the
        /// shop has them. They are the ceiling of his day - the upgrade raises the span, better
        /// play does not.
        /// </summary>
        public static int Costumes(int baseCostumes, int extra)
        {
            return Math.Max(0, baseCostumes) + Math.Max(0, extra);
        }

        /// <summary>
        /// Booth visits one complice gets out of <paramref name="costumes"/>: once in his own
        /// clothes and once per costume, the same rule the player lives by (DisguiseState).
        /// </summary>
        public static int RunsEach(int costumes)
        {
            return 1 + Math.Max(0, costumes);
        }

        /// <summary>
        /// The votes a day can bring at most: every complice's visits added up. With the shop's
        /// two ends this is 2 (one complice, one costume) to 8 (two complices, three costumes) -
        /// the span of the ticket.
        /// </summary>
        public static int MaxVotes(int count, int costumes)
        {
            return Math.Max(0, count) * RunsEach(costumes);
        }

        /// <summary>
        /// How many checks a complice gets today: <paramref name="min"/> to <paramref name="max"/>,
        /// picked by <paramref name="roll"/> in [0, 1). Rolled once a day per complice, so his
        /// day does not get busier the longer he works.
        /// </summary>
        public static int ControlsPerDay(float roll, int min, int max)
        {
            min = Math.Max(0, Math.Min(min, max));
            max = Math.Max(min, Math.Max(min, max));
            int count = min + (int)(Math.Clamp(roll, 0f, 0.999f) * (max - min + 1));
            return Math.Clamp(count, min, max);
        }

        /// <summary>
        /// When check number <paramref name="index"/> of <paramref name="count"/> starts, as a
        /// share of the voting day (0 at the opening, 1 at the closing): the day is cut into
        /// <paramref name="count"/> equal windows and the check falls somewhere inside its own
        /// (<paramref name="roll"/> in [0, 1)).
        ///
        /// Windows rather than free rolls for the same reason the voters come out of a bag
        /// (#3522): two checks that landed in the same minute would be one event the player
        /// cannot answer twice, and a day whose checks all fell in the last hour would teach him
        /// nothing. The first and last tenth stay clear, so no check is cut off by the opening
        /// or the closing.
        /// </summary>
        public static float ControlAt(int index, int count, float roll)
        {
            if (count <= 0)
            {
                return 0f;
            }

            index = Math.Clamp(index, 0, count - 1);
            float window = 1f / count;
            float start = index * window;
            float inset = window * 0.1f;
            return start + inset + Math.Clamp(roll, 0f, 1f) * (window - 2f * inset);
        }

        /// <summary>
        /// The same windows, laid over what is left of the day after <paramref name="from"/>
        /// (#3608): a complice hired in the middle of the day gets his checks after he came in,
        /// not all at once at the door. From 0 it is the whole day, as above.
        /// </summary>
        public static float ControlAt(int index, int count, float roll, float from)
        {
            float start = Math.Clamp(from, 0f, 1f);
            return start + (1f - start) * ControlAt(index, count, roll);
        }

        /// <summary>
        /// The check is running: it started <paramref name="sinceStart"/> s ago and
        /// <paramref name="seconds"/> is its window. This is when the red "!" stands over his
        /// head and E saves him.
        /// </summary>
        public static bool InWindow(float sinceStart, float seconds)
        {
            return sinceStart >= 0f && sinceStart < Math.Max(0f, seconds);
        }

        /// <summary>
        /// Pressing E on this complice does something: he is being checked, nobody has warned
        /// him yet, and he is still working today.
        /// </summary>
        public static bool CanWarn(bool checkRunning, bool warned, bool outForToday)
        {
            return checkRunning && !warned && !outForToday;
        }

        /// <summary>
        /// He shows the red "!": whatever could be warned. It hangs over his own head, so it
        /// cannot depend on where the player is - the point is that he sees it across the hall
        /// and decides to run over.
        /// </summary>
        public static bool ShowsSign(bool checkRunning, bool warned, bool outForToday)
        {
            return CanWarn(checkRunning, warned, outForToday);
        }

        /// <summary>
        /// The window has run out and nobody warned him: he is out for the rest of the day and
        /// the player pays <see cref="DefaultMissSuspicion"/>. Once per complice and day, which
        /// needs no rule of its own - a complice who is out gets no further checks.
        /// </summary>
        public static bool IsMissed(bool checkRan, bool warned, bool outForToday)
        {
            return checkRan && !warned && !outForToday;
        }

        /// <summary>
        /// The votes a complice still has in him: one per booth visit he has left. What a missed
        /// check costs, and the number the report shows the player ("4 votes lost").
        /// </summary>
        public static int VotesLeft(int runsLeft)
        {
            return Math.Max(0, runsLeft);
        }

        /// <summary>
        /// Whether a place in the queue has to be held for a complice right now (#3588): only for
        /// one on his way back to it - from the booth to the mirror, or changing there - with a
        /// booth visit still in him. Not for one standing in the queue already, not for one walking
        /// to a booth or voting in it (he needs a place only once he has changed, and his last
        /// visit sends him home), not for one going home or caught.
        ///
        /// Holding places for the men in the booths as well kept two of the five places empty
        /// nearly all day, and the line outside waited at the door of a half-empty corridor.
        /// </summary>
        public static bool NeedsQueuePlace(bool inQueue, bool comingBack, bool outForToday, int runsLeft)
        {
            return !inQueue && comingBack && !outForToday && runsLeft > 0;
        }

        /// <summary>
        /// Men on the payroll not hired yet today (#3608). Asked every frame while the station is
        /// open, so a payroll bought after the opening is hired the same day.
        /// </summary>
        public static int StillToHire(int payroll, int hired)
        {
            return Math.Max(0, Math.Max(0, payroll) - Math.Max(0, hired));
        }

        /// <summary>
        /// Queue places the ordinary voters leave free for the complices (#3588): one for every
        /// man coming back to the queue (NeedsQueuePlace) and one for every man on the payroll
        /// not hired yet - never more than the payroll.
        /// </summary>
        public static int QueueReserve(int payroll, int hired, int comingBack)
        {
            int count = Math.Max(0, payroll);
            int notHired = StillToHire(count, hired);
            return Math.Min(count, Math.Max(0, comingBack) + notHired);
        }

        /// <summary>
        /// The worst a day of ignored checks can cost in suspicion: one per complice, because a
        /// caught complice stops working and cannot be caught again. With two complices and 35
        /// suspicion per real catch, that is well short of an arrest - which is what makes
        /// ignoring them an allowed way to play.
        /// </summary>
        public static int WorstSuspicionPerDay(int count, int missSuspicion)
        {
            return Math.Max(0, count) * Math.Max(0, missSuspicion);
        }
    }
}
