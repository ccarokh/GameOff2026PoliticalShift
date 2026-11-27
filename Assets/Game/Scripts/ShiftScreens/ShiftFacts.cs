using System.Collections.Generic;
using PoliticalShift.Counting;
using PoliticalShift.EndScreen;
using PoliticalShift.Hud;
using PoliticalShift.Shop;
using UnityEngine;

namespace PoliticalShift.ShiftScreens
{
    /// <summary>The two seams of an election day that get a screen of their own.</summary>
    public enum ShiftMoment
    {
        /// <summary>The polling station opens: the day shift begins.</summary>
        DayStart,

        /// <summary>The polling station has closed, the count has not started: halftime.</summary>
        Halftime,
    }

    /// <summary>One number with its label in the band's bottom row.</summary>
    public readonly struct ShiftFact
    {
        public ShiftFact(string value, string labelKey, Color color)
        {
            Value = value;
            LabelKey = labelKey;
            Color = color;
        }

        /// <summary>Already formatted for the player's language.</summary>
        public string Value { get; }

        /// <summary>Key in the string table "Hud".</summary>
        public string LabelKey { get; }

        public Color Color { get; }
    }

    /**
     * Everything the day-start and halftime screens show, read once when the screen comes up
     * (ShiftScreen). Nothing is recorded for these screens: the day screen reads the election's
     * own rules (ElectionLadder, CountingSettings, ShopState), the halftime screen reads what
     * the day left behind (ElectionStats, SuspicionState).
     *
     * The rule that matters: the halftime bar is an EXIT POLL, not a count. It uses
     * GameManager.Votes (cast), never GameManager.Official - at closing time nothing has been
     * counted, and the player must not be handed a result he could not know. It is exact all the
     * same (#3620): the voters' spoiled ballots are decided when they are cast, the postal pile is
     * in the cast votes since #3573 and its rest is handed over before the screen comes up
     * (ShiftScreenCue). So the headline carries the very number the HUD shows - nothing is added
     * on top any more; the head start used to be added a second time and made the night look
     * 10 to 75 votes harder than it was.
     *
     * Plain data; <see cref="Capture"/> builds it from the running game.
     */
    public sealed class ShiftFacts
    {
        private readonly List<ShiftFact> m_Facts = new();

        private ShiftFacts()
        {
        }

        public ShiftMoment Moment { get; private set; }

        /// <summary>Game hour the screen stands at: the opening hour or the closing hour.</summary>
        public int Hour { get; private set; }

        public int Day { get; private set; } = 1;

        public int Election { get; private set; } = 1;

        public int ElectionCount { get; private set; } = ElectionLadder.DefaultCount;

        public Party Player { get; private set; } = Party.Red;

        public Party Opponent { get; private set; } = Party.Blue;

        public Color PlayerColor { get; private set; } = new Color32(0xC8, 0x3C, 0x37, 0xFF);

        public Color OpponentColor { get; private set; } = new Color32(0x32, 0x5F, 0xB4, 0xFF);

        /// <summary>Votes the opponent is ahead by when the first box is opened (postal ballots).</summary>
        public int HeadStart { get; private set; }

        /// <summary>Money a win pays.</summary>
        public int Prize { get; private set; }

        /// <summary>Hours the polling station is open.</summary>
        public int VotingHours { get; private set; }

        /// <summary>Ballots cast for the player so far - the exit poll, never the official count.</summary>
        public int CastOwn { get; private set; }

        public int CastOpponent { get; private set; }

        /// <summary>Invalid ballots - the player's and the ones spoiled by their voters (#3620) - counted for nobody.</summary>
        public int Invalid { get; private set; }

        /// <summary>Sealed ballot boxes the night has to get through.</summary>
        public int Boxes { get; private set; }

        /// <summary>Where the count will stand for the player if every box is counted honestly.</summary>
        public int ProjectedOwn => CastOwn;

        public int ProjectedOpponent => CastOpponent;

        /// <summary>One more than the gap - the number the halftime headline carries.</summary>
        public int VotesToFind => Mathf.Max(0, ProjectedOpponent - ProjectedOwn + 1);

        public int Suspicion { get; private set; }

        public int SuspicionMax { get; private set; } = SuspicionState.Max;

        /// <summary>The five numbers in the band's bottom row, left to right.</summary>
        public IReadOnlyList<ShiftFact> Facts => m_Facts;

        /// <summary>Reads the running game. Never null; without a manager it falls back to the built-in ladder.</summary>
        public static ShiftFacts Capture(GameManager manager, ShiftMoment moment, HudTexts texts)
        {
            var facts = new ShiftFacts { Moment = moment };
            ElectionStage stage = null;
            ElectionStats stats = null;
            ShopState shop = null;
            CountingSettings counting = null;

            if (manager != null)
            {
                stage = manager.Stage;
                stats = manager.Stats;
                shop = manager.Shop;
                counting = manager.CountingSettings;
                facts.Day = Mathf.Max(1, manager.Campaign.Day);
                facts.Election = Mathf.Max(1, manager.Election);
                facts.Player = manager.PlayerParty;
                facts.Opponent = manager.OpponentParty;
                facts.PlayerColor = GameManager.PartyColorOf(facts.Player);
                facts.OpponentColor = GameManager.PartyColorOf(facts.Opponent);
                facts.Suspicion = manager.Suspicion != null ? manager.Suspicion.Value : 0;
                facts.CastOwn = manager.Votes.Get(facts.Player);
                facts.CastOpponent = manager.Votes.Get(facts.Opponent);
                facts.Invalid = manager.Votes.AllInvalid;
                facts.ElectionCount = manager.Ladder != null ? manager.Ladder.Count : ElectionLadder.DefaultCount;
                facts.HeadStart = manager.Ladder != null
                    ? manager.Ladder.HeadStart(facts.Election, manager.Campaign.HeadStartAdjustment)
                    : 0;
            }

            if (stage != null)
            {
                facts.Prize = stage.Prize;
                facts.VotingHours = Mathf.Max(0, stage.CloseHour - stage.OpenHour);
                facts.Hour = moment == ShiftMoment.DayStart ? stage.OpenHour : stage.CloseHour;
            }

            int perBox = counting != null ? Mathf.Max(1, counting.BallotsPerUrn) : 10;
            int ballots = facts.CastOwn + facts.CastOpponent + facts.Invalid;
            facts.Boxes = Mathf.CeilToInt(ballots / (float)perBox);
            facts.BuildFacts(stats, shop, counting, texts);
            return facts;
        }

        /// <summary>"20:00" in the player's clock format.</summary>
        public string ClockText()
        {
            return Hour.ToString("00") + ":00";
        }

        private void BuildFacts(ElectionStats stats, ShopState shop, CountingSettings counting, HudTexts texts)
        {
            m_Facts.Clear();
            string Number(int value)
            {
                return texts != null ? texts.Number(value) : value.ToString();
            }

            // While the string table is still loading, Money gives back an empty string - then the
            // bare number has to do, and the band is built again once the table is there.
            string Money(int value)
            {
                string money = texts != null ? texts.Money(value) : string.Empty;
                bool missing = string.IsNullOrEmpty(money) || money.Contains("KeyNotFound");
                return missing ? value.ToString() : money;
            }

            if (Moment == ShiftMoment.DayStart)
            {
                int costumes = shop != null ? UpgradeEffects.CostumeCount(shop, DefaultCostumes) : DefaultCostumes;
                int smugglers = counting != null ? counting.SmugglersIn(Election) : 0;
                m_Facts.Add(new ShiftFact(Money(Prize), "shift_fact_prize", HudColors.GreenText));
                m_Facts.Add(new ShiftFact(Number(VotingHours) + " h", "shift_fact_hours", HudColors.Paper));
                m_Facts.Add(new ShiftFact(Number(smugglers), "shift_fact_smugglers_due", HudColors.Amber));
                m_Facts.Add(new ShiftFact(Number(costumes), "shift_fact_costumes", HudColors.Paper));
                m_Facts.Add(new ShiftFact(Money(stats != null ? stats.StartMoney : 0), "shift_fact_account", HudColors.Paper));
                return;
            }

            // Counted, not worked out from the money: the wage and the forger's reward are money too (#3622).
            int caught = stats != null ? stats.SmugglersReported : 0;
            int due = counting != null ? counting.SmugglersIn(Election) : 0;
            // What the complices brought in takes the place of the wrong ballots: the mistakes are
            // already paid for and the end screen counts them again, while the ballots the
            // player's own people cast without him are the day's automation - counted as they
            // come in (AccompliceCrew.Votes), so a complice who has gone home still counts.
            var crew = Object.FindObjectOfType<Automation.AccompliceCrew>();
            int byCrew = crew != null ? crew.Votes : 0;
            m_Facts.Add(new ShiftFact(Number(stats != null ? stats.BallotsForYou : 0), "shift_fact_ballots", HudColors.Paper));
            m_Facts.Add(new ShiftFact(Number(byCrew), "shift_fact_accomplice_votes",
                byCrew > 0 ? HudColors.GreenText : HudColors.Muted));
            m_Facts.Add(new ShiftFact(Number(caught) + "/" + Number(due), "shift_fact_smugglers_caught", HudColors.Amber));
            m_Facts.Add(new ShiftFact(Number(stats != null ? stats.VotersBonked : 0), "shift_fact_bonks", HudColors.Paper));
            m_Facts.Add(new ShiftFact(Money(stats != null ? stats.EndMoney : 0), "shift_fact_account", HudColors.GreenText));
        }

        /// <summary>Costumes the player starts a campaign with, before any upgrade.</summary>
        private const int DefaultCostumes = 3;
    }
}
