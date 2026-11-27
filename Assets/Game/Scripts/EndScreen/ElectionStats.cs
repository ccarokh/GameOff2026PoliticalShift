using System.Collections.Generic;
using PoliticalShift.BallotMiniGame;
using PoliticalShift.Shop;

namespace PoliticalShift.EndScreen
{
    /// <summary>The vote counters at one moment of an election, seen from the player's party.</summary>
    public readonly struct VoteSnapshot
    {
        public VoteSnapshot(int castOwn, int castOpponent, int countedOwn, int countedOpponent, int boothVotes, int nightVotes)
        {
            CastOwn = castOwn;
            CastOpponent = castOpponent;
            CountedOwn = countedOwn;
            CountedOpponent = countedOpponent;
            BoothVotes = boothVotes;
            NightVotes = nightVotes;
        }

        /// <summary>Votes cast for the player's party so far (GameManager.Votes).</summary>
        public int CastOwn { get; }

        public int CastOpponent { get; }

        /// <summary>Votes counted for the player's party so far (GameManager.Official).</summary>
        public int CountedOwn { get; }

        public int CountedOpponent { get; }

        /// <summary>The player's own valid ballots from the booths so far (ElectionStats.BallotsForYou).</summary>
        public int BoothVotes { get; }

        /// <summary>Votes the player gained by faking at the counting table so far (ElectionStats.NightVotes).</summary>
        public int NightVotes { get; }
    }

    /// <summary>The votes that came in during one game hour - cast by day, counted by night - or the rest counted at the end.</summary>
    public readonly struct HourVotes
    {
        public HourVotes(int hour, int own, int opponent, int byYou, bool counted, bool isRest)
        {
            Hour = hour;
            Own = own;
            Opponent = opponent;
            ByYou = byYou;
            Counted = counted;
            IsRest = isRest;
        }

        /// <summary>The hour since the start of the day this one ends at (1 = the first hour).</summary>
        public int Hour { get; }

        /// <summary>Votes for the player's party in this hour.</summary>
        public int Own { get; }

        public int Opponent { get; }

        /// <summary>The part of Own the player brought in himself: booth ballots by day, fakes by night.</summary>
        public int ByYou { get; }

        /// <summary>Counted in the counting room (night) rather than cast (day).</summary>
        public bool Counted { get; }

        /// <summary>The boxes nobody counted in the night, counted honestly at the end.</summary>
        public bool IsRest { get; }
    }

    /**
     * What happened during one election, for the end screen (#3486): the player's
     * ballots, fights, knock-outs, money and the vote counters at every full game
     * hour (Snapshots) - for the votes hour by hour (VotesByHour).
     *
     * Plain C# state, owned by the GameManager (GameManager.Instance.Stats) and started
     * over with every day; the ElectionStatsRecorder of the level fills it.
     */
    public class ElectionStats
    {
        private readonly List<VoteSnapshot> m_Snapshots = new();
        private VoteSnapshot? m_Rest;
        private readonly List<float> m_KnockOutHours = new();
        private readonly List<ShopItem> m_BoughtToday = new();

        /// <summary>The balance the day started with.</summary>
        public int StartMoney { get; private set; }

        /// <summary>Valid ballots for the own party that were counted (left the booth in time).</summary>
        public int BallotsForYou { get; private set; }

        /// <summary>Votes gained for the player by faking at the counting table (paid like booth votes).</summary>
        public int NightVotes { get; private set; }

        /// <summary>Counted ballots for the other party (invalid ones are neutral, #3529).</summary>
        public int WrongBallots { get; private set; }

        /// <summary>Money paid for BallotsForYou.</summary>
        public int Earned { get; private set; }

        /// <summary>Money taken for WrongBallots (a positive number).</summary>
        public int Penalties { get; private set; }

        /// <summary>Money spent at the upgrade computer (a positive number).</summary>
        public int Spent { get; private set; }

        /// <summary>The victory bonus paid at the end (0 if not won).</summary>
        public int Bonus { get; set; }

        /// <summary>Rewards for reporting a forging poll worker (#3543) or a smuggler (#3581), a positive number.</summary>
        public int Bounties { get; private set; }

        /// <summary>Smugglers the player turned in this day (#3581) - counted, not worked out from the money (#3622).</summary>
        public int SmugglersReported { get; private set; }

        /// <summary>The wage for the worked shift (#3488, PunchClock), a positive number.</summary>
        public int Wages { get; private set; }

        /// <summary>Money spent at the vending machine (#3571), a positive number.</summary>
        public int MachineSpent { get; private set; }

        /// <summary>Hits with the bat that landed on a voter.</summary>
        public int VotersBonked { get; private set; }

        public int KnockOuts => m_KnockOutHours.Count;

        /// <summary>Booth visits that ended with the ballot box seized.</summary>
        public int TimesCaught { get; private set; }

        /// <summary>When the player was knocked out, in game hours since the start of the day.</summary>
        public IReadOnlyList<float> KnockOutHours => m_KnockOutHours;

        /// <summary>
        /// The vote counters at every full game hour since the start of the day; index 0
        /// is the start (all 0).
        /// </summary>
        public IReadOnlyList<VoteSnapshot> Snapshots => m_Snapshots;

        /// <summary>The counters after the boxes nobody counted were counted at the end (RecordRest), if that happened.</summary>
        public VoteSnapshot? Rest => m_Rest;

        /// <summary>Items bought today, in order (a repeatable item may be in here more than once).</summary>
        public IReadOnlyList<ShopItem> BoughtToday => m_BoughtToday;

        /// <summary>The balance at the end of the day as the stats see it - matches the wallet.</summary>
        public int EndMoney => StartMoney + Earned + Bounties + Wages - Penalties - Spent - MachineSpent + Bonus;

        #region Public Methods

        /// <summary>A new day, starting with startMoney on the account.</summary>
        public void Reset(int startMoney)
        {
            StartMoney = startMoney;
            BallotsForYou = 0;
            NightVotes = 0;
            WrongBallots = 0;
            Earned = 0;
            Penalties = 0;
            Spent = 0;
            Bonus = 0;
            Bounties = 0;
            SmugglersReported = 0;
            Wages = 0;
            MachineSpent = 0;
            VotersBonked = 0;
            TimesCaught = 0;
            m_KnockOutHours.Clear();
            m_BoughtToday.Clear();
            m_Snapshots.Clear();
            m_Snapshots.Add(default);
            m_Rest = null;
        }

        /// <summary>
        /// One booth visit, booked like VotingBooth.Payout: only a visit the player got
        /// out of in time counts; a caught one only counts as caught.
        /// </summary>
        public void RecordBoothVisit(BallotSessionSummary summary, Party playerParty, int reward, int penalty)
        {
            if (summary.Result != BallotSessionResult.Left)
            {
                TimesCaught++;
                return;
            }

            int right = summary.ValidFor((int)playerParty);
            int wrong = VotingBooth.WrongBallots(summary, playerParty);
            BallotsForYou += right;
            WrongBallots += wrong;
            // With the best multiplier of the visit, like the wallet (VotingBooth.VoteMoney).
            Earned += VotingBooth.VoteMoney(summary, playerParty, reward);
            Penalties += wrong * penalty;
        }

        /// <summary>A ballot box handed in at night brought <paramref name="votes"/> more for the player than an honest count - paid like booth votes.</summary>
        public void RecordNightVotes(int votes, int reward)
        {
            if (votes <= 0)
            {
                return;
            }

            NightVotes += votes;
            Earned += votes * reward;
        }

        /// <summary>
        /// Money that came in for turning somebody in: the poll worker who forged for the opponent
        /// (#3543). It has its own counter so that <see cref="EndMoney"/> still matches the wallet:
        /// the reward is paid straight into it, and without this line the end screen's day
        /// accounting would come up short. A smuggler goes through RecordSmugglerReport, the shift's
        /// wage through RecordWage (#3622) - they used to come in here as well, and the halftime
        /// screen, which divided this sum by the smuggler's reward, counted a punched-out shift as a
        /// smuggler turned in.
        /// </summary>
        public void RecordBounty(int money)
        {
            if (money <= 0)
            {
                return;
            }

            Bounties += money;
        }

        /// <summary>A smuggler turned in (#3581): one more on the halftime screen, and his reward (#3622).</summary>
        public void RecordSmugglerReport(int reward)
        {
            SmugglersReported++;
            RecordBounty(reward);
        }

        /// <summary>The wage for a worked shift (#3488), on its own line of the end screen (#3622).</summary>
        public void RecordWage(int money)
        {
            if (money > 0)
            {
                Wages += money;
            }
        }

        /// <summary>A can from the vending machine (#3571) - spent like the shop's money (#3622).</summary>
        public void RecordMachinePurchase(int price)
        {
            if (price > 0)
            {
                MachineSpent += price;
            }
        }

        /// <summary>
        /// What the streaks added to the booth's money (#3622): everything earned beyond one plain
        /// reward per vote. The end screen names it, so its line adds up.
        /// </summary>
        public int StreakBonus(int reward)
        {
            return System.Math.Max(0, Earned - (BallotsForYou + NightVotes) * System.Math.Max(0, reward));
        }

        public void RecordBonk()
        {
            VotersBonked++;
        }

        public void RecordKnockOut(float hour)
        {
            m_KnockOutHours.Add(hour);
        }

        public void RecordPurchase(ShopItem item, int price)
        {
            if (item != null)
            {
                m_BoughtToday.Add(item);
            }

            Spent += System.Math.Max(0, price);
        }

        /// <summary>
        /// The counters at game hour <paramref name="hour"/> since the start. Hours skipped
        /// in between keep the last known counters; an hour recorded again is overwritten.
        /// </summary>
        public void RecordHour(int hour, VoteSnapshot snapshot)
        {
            if (hour < 0)
            {
                return;
            }

            if (m_Snapshots.Count == 0)
            {
                m_Snapshots.Add(default);
            }

            while (m_Snapshots.Count <= hour)
            {
                m_Snapshots.Add(m_Snapshots[m_Snapshots.Count - 1]);
            }

            m_Snapshots[hour] = snapshot;
        }

        /// <summary>The counters after the boxes nobody counted were counted at the end of the night.</summary>
        public void RecordRest(VoteSnapshot snapshot)
        {
            m_Rest = snapshot;
        }

        /// <summary>
        /// The votes of every hour: hours of the voting (ending at or before
        /// <paramref name="votingEndHour"/>) show the votes cast, the later ones the votes
        /// counted - plus the rest counted at the end (Rest), if there is one. The player's
        /// own part is his booth ballots by day and his fakes by night.
        /// </summary>
        public List<HourVotes> VotesByHour(float votingEndHour)
        {
            var hours = new List<HourVotes>();
            for (int hour = 1; hour < m_Snapshots.Count; hour++)
            {
                bool counted = hour - 1 >= votingEndHour - 0.001f;
                hours.Add(Between(m_Snapshots[hour - 1], m_Snapshots[hour], hour, counted, false));
            }

            if (m_Rest.HasValue && m_Snapshots.Count > 0)
            {
                hours.Add(Between(m_Snapshots[m_Snapshots.Count - 1], m_Rest.Value, m_Snapshots.Count, true, true));
            }

            return hours;
        }

        private static HourVotes Between(VoteSnapshot from, VoteSnapshot to, int hour, bool counted, bool isRest)
        {
            int own = counted ? to.CountedOwn - from.CountedOwn : to.CastOwn - from.CastOwn;
            int opponent = counted ? to.CountedOpponent - from.CountedOpponent : to.CastOpponent - from.CastOpponent;
            int byYou = isRest ? 0 : counted ? to.NightVotes - from.NightVotes : to.BoothVotes - from.BoothVotes;
            own = System.Math.Max(0, own);
            return new HourVotes(hour, own, System.Math.Max(0, opponent), System.Math.Min(own, System.Math.Max(0, byYou)), counted, isRest);
        }

        #endregion
    }
}
