using System;
using System.Collections.Generic;
using PoliticalShift.Duels;
using PoliticalShift.Shop;

namespace PoliticalShift.EndScreen
{
    /// <summary>How a level is started (GameManager): a new campaign, the next day, or the same day again.</summary>
    public enum LevelStart
    {
        /// <summary>Day 1 with the starting money and nothing bought (main menu, or a level started directly).</summary>
        NewCampaign,

        /// <summary>The next day: money and purchases are kept (end screen, "Next Election").</summary>
        NextDay,

        /// <summary>The same day again, with the money and purchases it started with (pause menu, "Restart").</summary>
        RetryDay,
    }

    /**
     * The campaign (#3485, #3520): every election is a day, money and purchases carry
     * over into the next one. Keeps the day number, the outcome of every day so far and
     * what the current day started with (for a restart of the day).
     *
     * The days climb a ladder of elections (ElectionLadder): a win moves on to the next
     * election (Election), a loss or a tie plays the same one again the next day, an
     * arrest does the same and loses the day's earnings. Winning the last election
     * finishes the campaign (Completed); from then on every election reached so far
     * (HighestElection) can be played again. How far ahead the opponent starts adapts
     * over the whole campaign in one stored number (HeadStartAdjustment).
     *
     * Every day is fought between another pair of candidates, and the player rigs it for a
     * side drawn with it (Duels, #3512); the GameManager draws them as the day starts.
     *
     * Plain C# state, owned by the GameManager (GameManager.Instance.Campaign) for the
     * whole session.
     */
    public class CampaignState
    {
        private readonly List<ElectionOutcome> m_Results = new();
        private readonly Dictionary<ShopItem, int> m_DayStartItems = new();

        /// <summary>The order of the duels, the running one and the side the player rigs it for.</summary>
        public DuelRotation Duels { get; } = new();

        /// <summary>The current day, 1 for the first election; 0 before a campaign started.</summary>
        public int Day { get; private set; }

        /// <summary>The election the campaign stands at (1-based, never 0): the one the next day is played for.</summary>
        public int Election { get; private set; } = 1;

        /// <summary>The highest election the campaign ever reached - what the election select offers.</summary>
        public int HighestElection { get; private set; } = 1;

        /// <summary>The last election of the ladder has been won: the campaign is through.</summary>
        public bool Completed { get; private set; }

        /// <summary>
        /// What the campaign has done to the opponent's head start so far: a clear win
        /// raises it, a loss or a tie lowers it (CampaignRules.Adapt). Added to the base
        /// of every election.
        /// </summary>
        public int HeadStartAdjustment { get; private set; }

        /// <summary>The outcome of every finished day, day 1 first.</summary>
        public IReadOnlyList<ElectionOutcome> Results => m_Results;

        /// <summary>The current day has been evaluated already (the end screen is up).</summary>
        public bool IsDayOver => Day > 0 && m_Results.Count >= Day;

        /// <summary>Days won in a row up to the last finished day.</summary>
        public int WinStreak
        {
            get
            {
                int streak = 0;
                for (int i = m_Results.Count - 1; i >= 0 && m_Results[i] == ElectionOutcome.Won; i--)
                {
                    streak++;
                }

                return streak;
            }
        }

        /// <summary>The balance the current day started with.</summary>
        public int DayStartMoney { get; private set; }

        /// <summary>What was owned when the current day started (item, count).</summary>
        public IReadOnlyDictionary<ShopItem, int> DayStartItems => m_DayStartItems;

        /// <summary>Sheets in the ballot printer's tray when the current day started (#3631).</summary>
        public int DayStartTray { get; private set; }

        /// <summary>Ready-made ballots in the player's pockets when the current day started (#3631).</summary>
        public int DayStartPocket { get; private set; }

        /// <summary>
        /// The player took his time card off the whiteboard (#3669). Only day 1 asks for it; a restart
        /// of the day keeps it (the state lives for the whole session), a new campaign takes it away.
        /// </summary>
        public bool HasTimeCard { get; private set; }

        /// <summary>Whether an egg was in the pocket when the current day started (#3660).</summary>
        public bool DayStartEgg { get; private set; }

        #region Public Methods

        /// <summary>A new campaign: day 1, election 1, no results, no head start adjustment.</summary>
        public void Begin()
        {
            Day = 1;
            m_Results.Clear();
            m_DayStartItems.Clear();
            DayStartMoney = 0;
            DayStartTray = 0;
            DayStartPocket = 0;
            DayStartEgg = false;
            Election = 1;
            HighestElection = 1;
            Completed = false;
            HeadStartAdjustment = 0;
            HasTimeCard = false;
        }

        /// <summary>The player took his time card off the whiteboard (#3669).</summary>
        public void TakeTimeCard()
        {
            HasTimeCard = true;
        }

        /// <summary>
        /// A saved campaign (#3487): the days finished so far, the last of them as the current
        /// day - NextDay then goes on with the one after it, like "Next Election".
        /// </summary>
        public void Restore(IEnumerable<ElectionOutcome> results)
        {
            Restore(results, 1, 1, 0, false);
        }

        /// <summary>
        /// A saved campaign with its place on the election ladder (#3520). A savegame from
        /// before the ladder has none: it continues at election 1.
        /// </summary>
        public void Restore(IEnumerable<ElectionOutcome> results, int election, int highestElection, int headStartAdjustment, bool completed)
        {
            m_Results.Clear();
            m_DayStartItems.Clear();
            DayStartMoney = 0;
            if (results != null)
            {
                m_Results.AddRange(results);
            }

            Day = m_Results.Count;
            Election = Math.Max(1, election);
            HighestElection = Math.Max(Election, highestElection);
            HeadStartAdjustment = headStartAdjustment;
            Completed = completed;

            // A saved campaign is past its first day: the time card was taken then (#3669).
            HasTimeCard = true;
        }

        /// <summary>
        /// The election select of a finished campaign (#3520): the next day is played for
        /// <paramref name="election"/> again. Never past the elections reached so far.
        /// </summary>
        public void SelectElection(int election)
        {
            Election = Math.Min(Math.Max(1, election), Math.Max(1, HighestElection));
        }

        /// <summary>
        /// The ladder moves on with the result of the day (#3520): a win climbs one step -
        /// and finishes the campaign when it was the last election - a loss or a tie plays
        /// the same election again, and the head start adapts. An arrest changes nothing:
        /// the day is played again as it was.
        /// </summary>
        public void MoveOn(ElectionResult result, ElectionLadder ladder)
        {
            int count = ladder != null ? ladder.Count : ElectionLadder.DefaultCount;
            if (result.Arrested)
            {
                return;
            }

            HeadStartAdjustment = ladder != null
                ? ladder.Adapt(HeadStartAdjustment, result.Outcome, false, result.Lead)
                : CampaignRules.Adapt(HeadStartAdjustment, result.Outcome, false, result.Lead, ElectionLadder.DefaultWinFactor,
                    ElectionLadder.DefaultWinLeadThreshold, ElectionLadder.DefaultLossFactor, ElectionLadder.DefaultLossStep);

            Completed |= CampaignRules.Completes(Election, result.Outcome, false, count);
            Election = CampaignRules.NextElection(Election, result.Outcome, false, count);
            HighestElection = Math.Max(HighestElection, Election);
        }

        /// <summary>
        /// Moves on to the next day. A day that was left without a result (main menu
        /// before the end) counts as nothing - its slot stays empty only until the next
        /// result, so the results stay one per finished day.
        /// </summary>
        public void NextDay()
        {
            if (Day <= 0)
            {
                Begin();
                return;
            }

            Day = m_Results.Count + 1;
        }

        /// <summary>Plays the current day again: its result, if it had one, is forgotten.</summary>
        public void RetryDay()
        {
            if (Day <= 0)
            {
                Begin();
                return;
            }

            while (m_Results.Count >= Day)
            {
                m_Results.RemoveAt(m_Results.Count - 1);
            }
        }

        /// <summary>Remembers what the current day starts with, for RetryDay.</summary>
        public void MarkDayStart(int money, IReadOnlyDictionary<ShopItem, int> items)
        {
            DayStartMoney = money;
            m_DayStartItems.Clear();
            if (items == null)
            {
                return;
            }

            foreach (KeyValuePair<ShopItem, int> pair in items)
            {
                m_DayStartItems[pair.Key] = pair.Value;
            }
        }

        /// <summary>Remembers the printer's tray and the pockets the current day starts with (#3631), for RetryDay.</summary>
        public void MarkDayStartPaper(int tray, int pocket)
        {
            DayStartTray = Math.Max(0, tray);
            DayStartPocket = Math.Max(0, pocket);
        }

        /// <summary>Remembers whether the current day starts with an egg in the pocket (#3660), for RetryDay.</summary>
        public void MarkDayStartEgg(bool inPocket)
        {
            DayStartEgg = inPocket;
        }

        /// <summary>The outcome of the current day. Only the first one per day counts; says whether it was taken.</summary>
        public bool Record(ElectionOutcome outcome)
        {
            if (Day <= 0 || IsDayOver)
            {
                return false;
            }

            m_Results.Add(outcome);
            return true;
        }

        #endregion
    }
}
