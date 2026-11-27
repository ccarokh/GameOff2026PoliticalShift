using System;
using System.Collections.Generic;

namespace PoliticalShift.Counting
{
    /// <summary>What a poll worker in the counting room writes down (#3543).</summary>
    public enum HelperRole
    {
        /// <summary>He counts what is in the box. The default - and what every poll worker did before #3543.</summary>
        Honest,

        /// <summary>
        /// On the player's payroll (ShopEffect.BoughtHelperLevel): his record favours the
        /// player. How far he goes is his level (#3505): <see cref="HelperRules.InvalidLevel"/>
        /// marks opponent ballots invalid, <see cref="HelperRules.ForgeLevel"/> counts them as
        /// the player's.
        /// </summary>
        Bought,

        /// <summary>The opponent's man: his record favours the opponent. Exactly one from the second election on.</summary>
        Forger,
    }

    /**
     * The rules behind the bought poll workers and the forger (#3543) - plain C#, so they
     * can be measured in EditMode (HelperRulesTests).
     *
     * Why they exist: a bot run over 24 election days and three player skills showed the
     * honest poll workers taking 87 boxes off the delivery platforms and counting them
     * properly, each one about 7 lead against the player. That is the biggest recurring
     * loss of the game and the only part of the night that runs without the player at all -
     * which is exactly where an automation upgrade belongs.
     *
     * The three pieces:
     * - Assign: who of the poll workers already standing in the room is whose man. Rolled
     *   once a night, not once a box, so the room stays the same room all night.
     * - Record and InvalidatedBallots: what a bought (or forging) poll worker writes on the
     *   record of a box. The number of ballots never changes - only how they are split - so
     *   counting the stack can never catch him. Only a recount of the marks can. Which of
     *   the two he uses is his level (#3505): at InvalidLevel he moves opponent ballots onto
     *   the invalid pile (InvalidatedBallots, as many as his nerve allows), at
     *   ForgeLevel he splits the valid ballots in the player's favour (Record).
     *
     * What is NOT here any more (#3582): the chance that a bought man's record is looked at.
     * It used to be rolled once per closed box out of the player's suspicion, which made the
     * biggest risk of the game invisible - and a measurement over 522 boxes found it firing in
     * 44 % of the beginner's nights and 0 % of the expert's, so the upgrade was free for the
     * strong player and paid for by the weak one (#3488). The risk now hangs on the supervisor
     * arriving at the door, where the player can see it coming and warn his man (WarnRules).
     * Caught is certain there, so there is no chance left to compute.
     */
    public static class HelperRules
    {
        /// <summary>Level 1 of the bought poll worker: he marks opponent ballots invalid, nothing more (#3505).</summary>
        public const int InvalidLevel = 1;

        /// <summary>Level 2: he counts the opponent's ballots as the player's - the loud one (#3505).</summary>
        public const int ForgeLevel = 2;

        /// <summary>
        /// Who is whose man tonight, one role per poll worker in the room:
        /// the first of them is on the player's payroll from <paramref name="boughtLevel"/> 1
        /// on (the shop pays for people who already work here, not for new ones, and a higher
        /// level buys the same man more nerve, never a second one - #3505), and from
        /// election <paramref name="firstForgerElection"/> on exactly one of the others
        /// forges for the opponent - which one follows <paramref name="roll"/> (0 to 1), so
        /// it is not the same table every election.
        ///
        /// A bought poll worker is never the forger: the player's own man is paid, and the
        /// visible band on his arm would otherwise lie.
        /// </summary>
        public static HelperRole[] Assign(int helperCount, int boughtLevel, int election, int firstForgerElection, float roll)
        {
            helperCount = Math.Max(0, helperCount);
            var roles = new HelperRole[helperCount];
            for (int i = 0; i < BoughtCount(boughtLevel, helperCount); i++)
            {
                roles[i] = HelperRole.Bought;
            }

            int forger = ForgerIndex(helperCount, boughtLevel, election, firstForgerElection, roll);
            if (forger >= 0)
            {
                roles[forger] = HelperRole.Forger;
            }

            return roles;
        }

        /// <summary>
        /// Which poll worker forges for the opponent, or -1 when nobody does: before
        /// <paramref name="firstForgerElection"/> (the first election is the player's
        /// quiet one) and when every poll worker in the room is already on the payroll.
        /// </summary>
        public static int ForgerIndex(int helperCount, int boughtLevel, int election, int firstForgerElection, float roll)
        {
            int bought = BoughtCount(boughtLevel, helperCount);
            int free = Math.Max(0, helperCount) - bought;
            if (free <= 0 || election < Math.Max(1, firstForgerElection))
            {
                return -1;
            }

            // Clamped, not wrapped: a roll of exactly 1 must not fall past the last one.
            int offset = Math.Clamp((int)(Math.Clamp(roll, 0f, 1f) * free), 0, free - 1);
            return bought + offset;
        }

        /// <summary>
        /// How many poll workers the shop has put on the player's payroll at
        /// <paramref name="level"/>: one from level 1 on, and never more (#3505). The levels
        /// buy the same man more nerve, not a bigger payroll - which is why the shop can raise
        /// the risk per level instead of multiplying it.
        /// </summary>
        public static int BoughtCount(int level, int helperCount)
        {
            return level > 0 && helperCount > 0 ? 1 : 0;
        }

        /// <summary>
        /// How many opponent ballots a level-1 man dares to put on the invalid pile:
        /// <paramref name="dares"/> of them (CountingSettings.BoughtHelperInvalid), as far as the
        /// box holds that many of the opponent's. Every ballot he spoils is one vote of lead, so
        /// this is his whole yield per box.
        ///
        /// It is his nerve, not a rule of the room: since #3574 no number of invalid ballots gets
        /// a box recounted, so nothing outside him sets the ceiling. What is already spoiled in
        /// the box does not count against him either - a box full of ruined ballots is no reason
        /// for him to do less.
        /// </summary>
        public static int InvalidatedBallots(int trueOpponent, int dares)
        {
            return Math.Clamp(Math.Max(0, dares), 0, Math.Max(0, trueOpponent));
        }

        /// <summary>
        /// What goes on the record of a box: the valid ballots split so that the player is
        /// <paramref name="lead"/> votes ahead in it (negative: the opponent is). An odd
        /// number of ballots cannot hit an odd lead exactly - then the record stays one
        /// short rather than inventing a ballot, because the number of ballots in the box
        /// must match the record or the recount at the collection bin finds it at once.
        ///
        /// Invalid ballots are left out of this entirely: the caller keeps them as they are,
        /// because this level shifts the split between the two candidates, not the pile of the
        /// ruined ones.
        /// </summary>
        public static void Record(int validBallots, int lead, out int forPlayer, out int forOpponent)
        {
            validBallots = Math.Max(0, validBallots);
            lead = Math.Clamp(lead, -validBallots, validBallots);
            forPlayer = Math.Clamp((validBallots + lead) / 2, 0, validBallots);
            forOpponent = validBallots - forPlayer;
        }

        /// <summary>
        /// The lead a forged record is written with: the player's man never writes a box
        /// worse than it really is, the opponent's forger never writes one better (#3488).
        /// Without this, both of them sometimes worked against their own side - a box that
        /// already stood better than <paramref name="forgeLead"/> for the player was pulled
        /// back down to it by his own man. Measured over 522 boxes: 4 the bought man would
        /// have spoiled, 18 the forger would have improved.
        /// </summary>
        public static int ForgedLead(int honestLead, int forgeLead, bool forPlayer)
        {
            forgeLead = Math.Abs(forgeLead);
            return forPlayer ? Math.Max(honestLead, forgeLead) : Math.Min(honestLead, -forgeLead);
        }

        /// <summary>
        /// The lead a record of <paramref name="forPlayer"/> to <paramref name="forOpponent"/>
        /// brings over the honest count of the same box - what an exposure has to take back
        /// out of the official result again.
        /// </summary>
        public static int LeadOver(int forPlayer, int forOpponent, int truePlayer, int trueOpponent)
        {
            return forPlayer - truePlayer + (trueOpponent - forOpponent);
        }

        /// <summary>
        /// How many of a lead of <paramref name="lead"/> votes the player's own people
        /// brought him - for the one line of the end screen. Never more than the whole lead
        /// (they may well have turned a loss into a win), and nothing at all without a lead:
        /// the line then has nothing to say and is left out.
        /// </summary>
        public static int LeadFromHelpers(int helperLead, int lead)
        {
            if (lead <= 0 || helperLead <= 0)
            {
                return 0;
            }

            return Math.Min(helperLead, lead);
        }

        /// <summary>The roles of <paramref name="helpers"/> (nulls skipped), in the order they are listed.</summary>
        public static HelperRole[] Assign<T>(IReadOnlyList<T> helpers, int boughtLevel, int election, int firstForgerElection, float roll)
            where T : class
        {
            int count = 0;
            if (helpers != null)
            {
                foreach (T helper in helpers)
                {
                    if (helper != null)
                    {
                        count++;
                    }
                }
            }

            return Assign(count, boughtLevel, election, firstForgerElection, roll);
        }
    }
}
