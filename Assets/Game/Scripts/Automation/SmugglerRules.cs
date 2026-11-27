using System;

namespace PoliticalShift.Automation
{
    /**
     * The opponent's automatic voter - the **smuggler** (#3581; the concept is in
     * Docs/Concepts/Automation.md, section 6). Plain C#, so the whole day can be measured in
     * EditMode (SmugglerRulesTests).
     *
     * He queues like everybody else, looks like everybody else, and in the booth he puts
     * several of the opponent's ballots in at once. The player can catch him at it and report
     * him. He is the day's answer to the forger of the night (#3543) and the second source of
     * risk the day was missing: until now the only one was "hammer plus guard".
     *
     * What the measurements said (Bot-Lauf 3, 19.11.2026, #3488): the skilled profiles spend
     * 50-110 s of every day waiting for the guard to go on his break, because nothing else
     * asks anything of them. The smugglers fill exactly that window with looking rather than
     * waiting.
     *
     * Three decisions of the user (24.11.2026) shape the rules:
     *
     * - **Several per day, sometimes at the same time.** <see cref="PerDay"/> gives 3 from
     *   election 3, then one more per election up to 5. They come out of a shuffle bag over
     *   the opponent's voters (<see cref="BagWeights"/>), the way the day's leanings already
     *   do (#3522), so a day has exactly that many - no luck - while the order stays random
     *   and two in a row can overlap in the booths.
     * - **Additive.** His ballots are votes the opponent would not otherwise have had. Letting
     *   him through is a real loss, which is what makes looking worth anything.
     * - **The prompt is the same over every voter in a booth.** The yellow "?" is the whole
     *   tell. A prompt that only appeared over the guilty one would BE the tell - stronger
     *   than the sign - and reporting would turn into pressing E down the booth row. This is
     *   the rule HelperReport already follows for the poll workers (#3543).
     */
    public static class SmugglerRules
    {
        /// <summary>The election the first smugglers turn up in - before that the day is clean.</summary>
        public const int DefaultFirstElection = 3;

        /// <summary>How many of them the first of those elections brings.</summary>
        public const int DefaultPerDay = 3;

        /// <summary>However far the ladder goes, never more than this many in one day.</summary>
        public const int MaxPerDay = 5;

        /// <summary>Opponent ballots one of them puts in on top of his own vote.</summary>
        public const int DefaultBallots = 3;

        /// <summary>
        /// Money for reporting one. Deliberately well under the forger's 25 EUR: he is once per
        /// election, a smuggler is three to five times a day. At 25 EUR each a day would pay
        /// 75-125 EUR against an election prize of 70 EUR in election 3, and the money of the
        /// whole game would tip over.
        /// </summary>
        public const int DefaultReportReward = 10;

        /// <summary>
        /// Opponent voters a day brings, for the size of the bag: measured 83 voters a day at
        /// the 55 : 45 : 20 weights of the spawner, so about 46 of them lean to the opponent
        /// (Bot-Lauf 3). The bag only has to be about right - it decides how evenly the
        /// smugglers are spread, not how many there are.
        /// </summary>
        public const int DefaultOpponentVotersPerDay = 46;

        /// <summary>
        /// How many smugglers the day of <paramref name="election"/> brings: none before
        /// <paramref name="firstElection"/>, then <see cref="DefaultPerDay"/> and one more per
        /// election after that, up to <see cref="MaxPerDay"/>.
        ///
        /// They get more, never bolder: one figure doing a bigger thing would mean one bigger
        /// loss for missing it, and the point is more to look at, not a heavier punishment.
        /// </summary>
        public static int PerDay(int election, int firstElection, int perDay = DefaultPerDay)
        {
            if (election < Math.Max(1, firstElection))
            {
                return 0;
            }

            int count = Math.Max(0, perDay) + (election - Math.Max(1, firstElection));
            return Math.Min(count, MaxPerDay);
        }

        /// <summary>
        /// The weights of the bag the smugglers are drawn from, one draw per voter who leans to
        /// the opponent: index 0 a smuggler, index 1 a plain voter. Over a full bag exactly
        /// <paramref name="perDay"/> of <paramref name="opponentVotersPerDay"/> come out, in a
        /// random order - so two of them can follow each other and stand in the booths at the
        /// same time, which is the point.
        /// </summary>
        public static float[] BagWeights(int perDay, int opponentVotersPerDay)
        {
            int smugglers = Math.Max(0, perDay);
            int plain = Math.Max(0, Math.Max(smugglers, opponentVotersPerDay) - smugglers);
            return new float[] { smugglers, plain };
        }

        /// <summary>How many ballots a smuggler puts in altogether: his own and the smuggled ones.</summary>
        public static int Ballots(int smuggled)
        {
            return 1 + Math.Max(0, smuggled);
        }

        /// <summary>
        /// He carries the yellow "?" and glances about: he is in the booth with the ballots in
        /// his hand, and his vote has not gone in yet. The whole booth visit, not a slice of it -
        /// unlike the night's forger, who sits at the same table for half a minute, a voter is
        /// only in there for a few seconds, and a window inside a window would be unhittable.
        /// </summary>
        public static bool IsSmugglingNow(bool inBooth, bool hasVoted, bool stopped)
        {
            return inBooth && !hasVoted && !stopped;
        }

        /// <summary>
        /// Pressing E on a voter does something: he is in a booth and has not been reported
        /// before. True for honest voters too - the prompt may not give the answer away, so
        /// being wrong has to be possible (<see cref="FalseReport"/>).
        /// </summary>
        public static bool CanReport(bool inBooth, bool alreadyReported)
        {
            return inBooth && !alreadyReported;
        }

        /// <summary>The report is a hit: this voter really is smuggling at this moment.</summary>
        public static bool IsHit(bool smugglingNow)
        {
            return smugglingNow;
        }

        /// <summary>
        /// The report was wrong, and that costs: the player accused somebody who was voting
        /// honestly. Once per voter, right or wrong, so the booth row cannot be tried out until
        /// something sticks (CanReport).
        /// </summary>
        public static bool FalseReport(bool smugglingNow)
        {
            return !smugglingNow;
        }

        /// <summary>
        /// The opponent votes a hit keeps out of the count: the smuggled ones, never his own
        /// single vote. He is thrown out before he can put the bundle in; the one vote he came
        /// for was his to cast.
        /// </summary>
        public static int VotesPrevented(int smuggled)
        {
            return Math.Max(0, smuggled);
        }
    }
}
