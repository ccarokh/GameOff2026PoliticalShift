using System;
using PoliticalShift.BallotMiniGame;
using PoliticalShift.EndScreen;
using UnityEngine;
using UnityEngine.Localization;

namespace PoliticalShift
{
    /**
     * One election of the campaign ladder (#3520): its name, its opening hours, how far
     * the opponent is ahead before the first vote is cast, what it pays and how the
     * ballots are printed.
     *
     * Plain serialized data in the ElectionLadder asset - the designer tunes the whole
     * ladder there, nothing of this lives in code.
     */
    [Serializable]
    public class ElectionStage
    {
        [Tooltip("Name of the election, shown in the HUD, on the end screen and in the menu. Lives in the string table \"Hud\".")]
        [SerializeField]
        private LocalizedString m_Name = new LocalizedString();

        [Tooltip("Game hour the polling station opens. The game clock of the day starts here.")]
        [SerializeField]
        [Range(0, 23)]
        private int m_OpenHour = 8;

        [Tooltip("Game hour the polling station closes - the counting night begins.")]
        [SerializeField]
        [Range(0, 23)]
        private int m_CloseHour = 20;

        [Tooltip("Game hour the counting ends (the next morning): the end of the election day.")]
        [SerializeField]
        [Range(0, 23)]
        private int m_CountingEndHour = 6;

        [Tooltip("Votes the opponent is ahead by when the counting starts: the postal ballots give him exactly this many more than the player.")]
        [SerializeField]
        [Min(0)]
        private int m_OpponentHeadStart;

        [Tooltip("Money for winning this election. Half of it for a loss or a tie, nothing after an arrest.")]
        [SerializeField]
        [Min(0)]
        private int m_Prize = 20;

        [Tooltip("How the ballots of this election are printed (booths and counting table alike).")]
        [SerializeField]
        private BallotDifficulty m_Ballots = BallotDifficulty.Normal;

        [Tooltip("Misprinted ballots in this election.")]
        [SerializeField]
        private bool m_Misprint;

        public ElectionStage()
        {
        }

        public ElectionStage(string nameKey, int openHour, int closeHour, int countingEndHour, int opponentHeadStart,
            int prize, BallotDifficulty ballots, bool misprint)
        {
            m_Name = string.IsNullOrEmpty(nameKey) ? new LocalizedString() : new LocalizedString(Hud.HudTexts.TableName, nameKey);
            m_OpenHour = openHour;
            m_CloseHour = closeHour;
            m_CountingEndHour = countingEndHour;
            m_OpponentHeadStart = opponentHeadStart;
            m_Prize = prize;
            m_Ballots = ballots;
            m_Misprint = misprint;
        }

        /// <summary>The name of the election in the player's language. Never null.</summary>
        public LocalizedString Name => m_Name ??= new LocalizedString();

        /// <summary>Game hour the polling station opens - the clock of the day starts here.</summary>
        public int OpenHour => m_OpenHour;

        /// <summary>Game hour the polling station closes and the counting starts.</summary>
        public int CloseHour => m_CloseHour;

        /// <summary>Game hour the counting ends (the next day) - the end of the election.</summary>
        public int CountingEndHour => m_CountingEndHour;

        /// <summary>Votes the opponent is ahead by, before the adjustment of the campaign.</summary>
        public int OpponentHeadStart => m_OpponentHeadStart;

        /// <summary>Money a win pays (half of it for a loss or a tie, nothing after an arrest).</summary>
        public int Prize => m_Prize;

        /// <summary>How the ballots of this election are printed.</summary>
        public BallotDifficulty Ballots => m_Ballots;

        /// <summary>Misprinted ballots in this election.</summary>
        public bool Misprint => m_Misprint;
    }

    /**
     * The ladder of elections the campaign climbs (#3520): five elections from the
     * village council to the national vote. A win moves the campaign up one step, a
     * loss or a tie plays the same election again the next day, an arrest does the same
     * and loses the day's earnings. Winning the last one finishes the campaign - from
     * then on every election can be played again (the election select of the main menu).
     *
     * Every election brings its own opening hours, its own prize, its own head start for
     * the opponent and its own ballots (Stage, ElectionStage); the asset in
     * Assets/Game/Settings holds them, the GameManager reads them (GameManager.Ladder,
     * GameManager.Stage). The factors the head start adapts with over the campaign live
     * here as well - no balancing value belongs in code.
     */
    [CreateAssetMenu(fileName = "ElectionLadder", menuName = "Political Shift/Election Ladder")]
    public class ElectionLadder : ScriptableObject
    {
        /// <summary>Elections of the built-in ladder (a GameManager without an asset).</summary>
        public const int DefaultCount = 5;

        public const float DefaultWinFactor = 1.4f;
        public const int DefaultWinLeadThreshold = 5;
        public const float DefaultLossFactor = 0.7f;
        public const int DefaultLossStep = 3;

        [Tooltip("The elections of the campaign, the first one first. Election 1 is the first entry.")]
        [SerializeField]
        private ElectionStage[] m_Stages = DefaultStages();

        [Header("Head start adaptation")]
        [Tooltip("A won election raises the head start of all later ones by this times the lead beyond the threshold below.")]
        [SerializeField]
        [Min(0f)]
        private float m_WinFactor = DefaultWinFactor;

        [Tooltip("Lead a win may have without making the campaign harder.")]
        [SerializeField]
        [Min(0)]
        private int m_WinLeadThreshold = DefaultWinLeadThreshold;

        [Tooltip("A lost or tied election lowers the head start by this times the lead the player was behind.")]
        [SerializeField]
        [Min(0f)]
        private float m_LossFactor = DefaultLossFactor;

        [Tooltip("Votes a lost or tied election takes off the head start on top of the factor above.")]
        [SerializeField]
        [Min(0)]
        private int m_LossStep = DefaultLossStep;

        private ElectionStage m_Fallback;

        /// <summary>How many elections the campaign has. At least 1.</summary>
        public int Count => m_Stages != null && m_Stages.Length > 0 ? m_Stages.Length : 1;

        public float WinFactor => m_WinFactor;

        public int WinLeadThreshold => m_WinLeadThreshold;

        public float LossFactor => m_LossFactor;

        public int LossStep => m_LossStep;

        #region Public Methods

        /// <summary>
        /// The election with the number <paramref name="election"/> (1-based), clamped to
        /// the ladder. Never null - an empty asset gives the built-in defaults.
        /// </summary>
        public ElectionStage Stage(int election)
        {
            if (m_Stages == null || m_Stages.Length == 0)
            {
                return m_Fallback ??= new ElectionStage();
            }

            int index = Mathf.Clamp(election, 1, m_Stages.Length) - 1;
            return m_Stages[index] ?? (m_Fallback ??= new ElectionStage());
        }

        /// <summary>The opponent's head start in <paramref name="election"/> with the campaign's adjustment.</summary>
        public int HeadStart(int election, int adjustment)
        {
            return CampaignRules.HeadStart(Stage(election).OpponentHeadStart, adjustment);
        }

        /// <summary>The stored head start adjustment after a result, with the factors of this asset.</summary>
        public int Adapt(int adjustment, ElectionOutcome outcome, bool arrested, int lead)
        {
            return CampaignRules.Adapt(adjustment, outcome, arrested, lead, m_WinFactor, m_WinLeadThreshold, m_LossFactor, m_LossStep);
        }

        /// <summary>The ladder with the built-in defaults, for a GameManager without an asset.</summary>
        public static ElectionLadder CreateDefault()
        {
            var ladder = CreateInstance<ElectionLadder>();
            ladder.name = "ElectionLadder (defaults)";
            ladder.hideFlags = HideFlags.DontSave;
            return ladder;
        }

        /// <summary>The five elections as the designer tuned them - also what a new asset starts with.</summary>
        public static ElectionStage[] DefaultStages()
        {
            return new[]
            {
                new ElectionStage("election_village", 13, 20, 2, 0, 20, BallotDifficulty.Normal, false),
                new ElectionStage("election_mayor", 12, 20, 3, 10, 40, BallotDifficulty.Shuffled, false),
                new ElectionStage("election_county", 10, 20, 4, 22, 70, BallotDifficulty.ShuffledCopy, false),
                new ElectionStage("election_state", 9, 20, 5, 36, 110, BallotDifficulty.ShuffledCopy, true),
                new ElectionStage("election_national", 8, 20, 6, 52, 160, BallotDifficulty.ShuffledCopy, true),
            };
        }

        #endregion
    }
}
