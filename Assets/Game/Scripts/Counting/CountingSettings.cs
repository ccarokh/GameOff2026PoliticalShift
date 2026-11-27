using PoliticalShift.Automation;
using UnityEngine;

namespace PoliticalShift.Counting
{
    /**
     * The tuned values of the counting night (#3428): how the votes of the day are packed
     * into ballot boxes (all of them stand on the platforms when the night begins), how the honest poll
     * workers count, the rules of the counting table, how fast the supervisor notices the
     * player and what being caught costs.
     *
     * The poll workers who are not honest are here too (#3543, #3505): what a bought one's
     * record is worth at each of his two levels and what the forger of the opponent costs and
     * pays. Their rules are in HelperRules.
     *
     * How the player's own man can be given away is no longer a number here (#3582). It used to
     * be a chance rolled once per closed box out of the player's suspicion - a floor, a base
     * chance and a maximum, all of them invisible to the player. The catch now hangs on the
     * supervisor reaching the door, it is certain when nobody warned the man, and what is left
     * to tune is the warning: how long the window is (WarnSeconds), how far "in the room"
     * reaches (WarnRange) and what a catch costs (ExposureSuspicion).
     *
     * Times marked "real seconds" run in real time like the booth time; game minutes are
     * minutes on the game clock after the counting centre opened (20:00).
     */
    [CreateAssetMenu(fileName = "CountingSettings", menuName = "Political Shift/Counting Settings")]
    public class CountingSettings : ScriptableObject
    {
        public const int DefaultBallotsPerUrn = 10;
        public const int DefaultSuspicionPerCatch = 35;
        public const int DefaultSeenSuspicion = 10;
        public const float DefaultSeenCooldownSeconds = 10f;
        public const float DefaultSpoiledShare = 0.08f;

        // The poll workers of #3543. All of these are first guesses from the bot run that found
        // the problem (87 boxes counted honestly over 24 election days, each about 7 lead
        // against the player) - they are meant to be pulled straight after the next bot run.
        public const int DefaultBoughtHelperLead = 5;
        public const int DefaultBoughtHelperInvalid = 2;
        public const int DefaultExposureSuspicion = 15;

        // Warning your own man and the forger's tell (#3582).
        public const float DefaultWarnSeconds = 3f;
        public const float DefaultWarnRange = 18f;
        public const float DefaultForgerTellShare = 0.4f;
        public const int DefaultFirstForgerElection = 2;
        public const int DefaultForgerReportReward = 25;
        public const int DefaultForgerReportSuspicion = 15;
        public const int DefaultFalseReportSuspicion = 10;
        public const float DefaultPatrolPerElection = 0.1f;

        [Header("Ballot boxes")]
        [Tooltip("Ballots per ballot box. The votes of the day are packed into boxes of this size.")]
        [Min(1)]
        [SerializeField]
        private int m_BallotsPerUrn = DefaultBallotsPerUrn;

        [Tooltip("Font of the numbers on the ballot boxes (#3565): the static world font of the signs (WorldText SDF). Empty = the default TMP font.")]
        [SerializeField]
        private TMPro.TMP_FontAsset m_NumberFont;

        [Header("Counting table")]
        [Tooltip("Chance that a voter's ballot is spoiled (both crossed, nothing, scribbled) - it is invalid in the box. Rolled when it is cast (#3620); the player's own booth ballots never are.")]
        [Range(0f, 0.5f)]
        [SerializeField]
        private float m_SpoiledShare = DefaultSpoiledShare;

        [Header("Being seen by a guard (#3539)")]
        [Tooltip("Suspicion for standing in a guard's view with a weapon in your hands. The fists do not count - the player has those out from the first day on.")]
        [Range(0, 100)]
        [SerializeField]
        private int m_SeenSuspicion = DefaultSeenSuspicion;

        [Tooltip("Real seconds before the same guard charges for seeing the weapon again. Standing in his view keeps costing, but at most this often.")]
        [Min(0f)]
        [SerializeField]
        private float m_SeenCooldownSeconds = DefaultSeenCooldownSeconds;

        [Header("Honest poll workers")]
        [Tooltip("Real seconds a box waits on a platform before a poll worker takes it.")]
        [Min(1f)]
        [SerializeField]
        private float m_HelperPatience = 15f;

        [Tooltip("Real seconds a poll worker needs to count one box.")]
        [Min(1f)]
        [SerializeField]
        private float m_HelperCountSeconds = 35f;

        [SerializeField]
        private float m_HelperWalkSpeed = 2f;

        [Header("End of the night: the poll workers leave (#3589)")]
        [Tooltip("Real seconds after the last box before the poll workers get up.")]
        [SerializeField, Min(0f)]
        private float m_FarewellDelay = 3f;

        [Tooltip("Their pace (m/s) on the way out - a slow end-of-shift walk.")]
        [SerializeField, Min(0.2f)]
        private float m_FarewellWalkSpeed = 0.9f;

        [Tooltip("Real seconds they stand together chatting in the counting room.")]
        [SerializeField, Min(0f)]
        private float m_ChatInRoomSeconds = 12f;

        [Tooltip("Real seconds they stand together chatting in the corridor.")]
        [SerializeField, Min(0f)]
        private float m_ChatInCorridorSeconds = 10f;

        [Tooltip("Real seconds they wave each other goodbye on the sidewalk, before they go their ways.")]
        [SerializeField, Min(0f)]
        private float m_WaveSeconds = 4f;

        [Tooltip("Radius (m) of the little circle they stand in, facing each other.")]
        [SerializeField, Min(0.3f)]
        private float m_FarewellCircle = 0.75f;

        [Tooltip("How far (m) from the counting room door into the room they meet, towards their tables.")]
        [SerializeField, Min(0.5f)]
        private float m_RoomMeetDistance = 3f;

        [Tooltip("Where they meet in the corridor: this far (m) out of the door, and this far along the corridor, away from where the supervisor comes from.")]
        [SerializeField]
        private Vector2 m_CorridorMeet = new(2f, 2.5f);

        [Header("Bought poll workers (#3543)")]
        [Tooltip("Lead per box the record of a bought poll worker gives the player. Measured: an honest count of the same box costs about 7 lead, so this is what turns the biggest recurring loss of the night around.")]
        [Range(0, 20)]
        [SerializeField]
        private int m_BoughtHelperLead = DefaultBoughtHelperLead;

        [Tooltip("How many opponent ballots a level-1 poll worker dares to put on the invalid pile per box (#3505). This is his whole yield - every spoiled ballot is one vote of lead - and his own measure of nerve: the table has no invalid limit any more (#3574), so nothing but his caution holds him back.")]
        [Min(0)]
        [SerializeField]
        private int m_BoughtHelperInvalid = DefaultBoughtHelperInvalid;

        [Tooltip("Suspicion added when a bought poll worker is caught. His boxes are recounted honestly and he is out for the rest of the election. Since #3582 a catch is certain, not rolled - this is the whole price of one.")]
        [Range(0, 100)]
        [SerializeField]
        private int m_ExposureSuspicion = DefaultExposureSuspicion;

        [Header("Warning your own man (#3582)")]
        [Tooltip("Real seconds before the supervisor reaches the door that the red \"!\" goes up over a faking poll worker and [G] warns him. Short on purpose: a reaction, not a plan - the HUD lane has been amber for about twice as long by then.")]
        [Min(0f)]
        [SerializeField]
        private float m_WarnSeconds = DefaultWarnSeconds;

        [Tooltip("How far from the middle of the counting room the player can still warn (m). Being in the room is the whole condition - he need not see the figure, and at the counting table he always counts as in it.")]
        [Min(0f)]
        [SerializeField]
        private float m_WarnRange = DefaultWarnRange;

        [Tooltip("Which share of a box's counting time the opponent's forger carries the yellow \"?\" - the end of it, while he writes. The far tell; the pen in his hand stays the near one. It lies inside the window in which reporting him is a hit, so it adds no way to be wrong.")]
        [Range(0f, 1f)]
        [SerializeField]
        private float m_ForgerTellShare = DefaultForgerTellShare;

        [Tooltip("How much shorter the supervisor's rounds get with every election past the first (0.1 = 10 % per election, floor at half). The nights get longer up the ladder, so the room has to get busier with them - and it costs whoever stands at the table most, which is the skilled player (#3488).")]
        [Range(0f, 0.3f)]
        [SerializeField]
        private float m_PatrolPerElection = DefaultPatrolPerElection;

        [Header("The forger (#3543)")]
        [Tooltip("From this election on exactly one poll worker forges for the opponent. The first election is the player's quiet one.")]
        [Min(1)]
        [SerializeField]
        private int m_FirstForgerElection = DefaultFirstForgerElection;

        [Tooltip("Money for reporting the forger while he is actually forging (pen in his hand).")]
        [Min(0)]
        [SerializeField]
        private int m_ForgerReportReward = DefaultForgerReportReward;

        [Tooltip("Suspicion taken off for reporting the forger - the only place in the whole game where suspicion goes down. It is the counter-move to the exposure risk above.")]
        [Range(0, 100)]
        [SerializeField]
        private int m_ForgerReportSuspicion = DefaultForgerReportSuspicion;

        [Tooltip("Suspicion added for reporting a poll worker - or a voter (#3581) - who was doing nothing wrong. Once per figure, so the row cannot be tried out until something sticks.")]
        [Range(0, 100)]
        [SerializeField]
        private int m_FalseReportSuspicion = DefaultFalseReportSuspicion;

        [Header("The opponent's smugglers (#3581)")]
        [Tooltip("From this election on the opponent sends smugglers into the booths. Elections 1 and 2 keep the day clean - the forger of the night is the player's first opponent.")]
        [Min(1)]
        [SerializeField]
        private int m_FirstSmugglerElection = SmugglerRules.DefaultFirstElection;

        [Tooltip("Smugglers in the first of those elections; one more per election after it, up to five. They get more, never bolder - more to look at, not a heavier punishment for missing one.")]
        [Min(0)]
        [SerializeField]
        private int m_SmugglersPerDay = SmugglerRules.DefaultPerDay;

        [Tooltip("Opponent ballots one smuggler puts in on top of his own vote. Additive: letting him through is a real loss, which is what makes looking worth anything.")]
        [Min(0)]
        [SerializeField]
        private int m_SmuggledBallots = SmugglerRules.DefaultBallots;

        [Tooltip("Money for catching a smuggler at it. Well under the forger's 25 EUR on purpose: he is once per election, a smuggler is three to five times a day.")]
        [Min(0)]
        [SerializeField]
        private int m_SmugglerReportReward = SmugglerRules.DefaultReportReward;

        [Tooltip("Opponent voters a day brings, for the size of the bag the smugglers are drawn from (measured 83 voters a day, about 46 of them leaning to the opponent). It decides how evenly they are spread, not how many there are.")]
        [Min(1)]
        [SerializeField]
        private int m_OpponentVotersPerDay = SmugglerRules.DefaultOpponentVotersPerDay;

        [Header("Election supervisor")]
        [Tooltip("Real seconds between two looks through the door (random in this range), shortened by the suspicion.")]
        [SerializeField]
        private Vector2 m_PatrolInterval = new(40f, 65f);

        [Tooltip("Real seconds he stands in the doorway and looks around (random in this range).")]
        [SerializeField]
        private Vector2 m_DoorLookSeconds = new(4f, 7f);

        [SerializeField]
        private float m_SupervisorWalkSpeed = 2.3f;

        [Tooltip("Half the angle of his view (degrees).")]
        [SerializeField]
        private float m_ViewHalfAngle = 60f;

        [Tooltip("How far he sees (m).")]
        [SerializeField]
        private float m_ViewRange = 13f;

        [Tooltip("Real seconds he has to watch the player faking until he has seen enough.")]
        [Min(0.1f)]
        [SerializeField]
        private float m_DetectSeconds = 0.7f;

        [Tooltip("How fast his attention drops again when he sees nothing (per real second, 1 = the full meter).")]
        [SerializeField]
        private float m_DetectDecay = 0.6f;

        [Header("Suspicion")]
        [Tooltip("Suspicion added every time the player is caught (booth or counting room). 100 = arrested.")]
        [Range(1, 100)]
        [SerializeField]
        private int m_SuspicionPerCatch = DefaultSuspicionPerCatch;

        public int BallotsPerUrn => m_BallotsPerUrn;

        /// <summary>Font of the numbers on the ballot boxes; null = the default TMP font.</summary>
        public TMPro.TMP_FontAsset NumberFont => m_NumberFont;

        public float SpoiledShare => m_SpoiledShare;

        public float HelperPatience => m_HelperPatience;

        public float HelperCountSeconds => m_HelperCountSeconds;

        public float HelperWalkSpeed => m_HelperWalkSpeed;

        /// <summary>Real seconds after the last box before the poll workers get up (#3589).</summary>
        public float FarewellDelay => m_FarewellDelay;

        /// <summary>Their pace (m/s) on the way out (#3589).</summary>
        public float FarewellWalkSpeed => m_FarewellWalkSpeed;

        /// <summary>Real seconds they chat in the counting room (#3589).</summary>
        public float ChatInRoomSeconds => m_ChatInRoomSeconds;

        /// <summary>Real seconds they chat in the corridor (#3589).</summary>
        public float ChatInCorridorSeconds => m_ChatInCorridorSeconds;

        /// <summary>Real seconds they wave goodbye on the sidewalk (#3589).</summary>
        public float WaveSeconds => m_WaveSeconds;

        /// <summary>Radius (m) of the circle they stand in (#3589).</summary>
        public float FarewellCircle => m_FarewellCircle;

        /// <summary>How far (m) into the counting room from its door they meet (#3589).</summary>
        public float RoomMeetDistance => m_RoomMeetDistance;

        /// <summary>Where they meet in the corridor (#3589): x m out of the door, y m along the corridor.</summary>
        public Vector2 CorridorMeet => m_CorridorMeet;

        public int BoughtHelperLead => m_BoughtHelperLead;

        /// <summary>How many opponent ballots the quiet level 1 spoils per box (HelperRules.InvalidatedBallots, #3505).</summary>
        public int BoughtHelperInvalid => m_BoughtHelperInvalid;

        public int ExposureSuspicion => m_ExposureSuspicion;

        /// <summary>Real seconds before the supervisor reaches the door that [G] can warn (#3582).</summary>
        public float WarnSeconds => m_WarnSeconds;

        /// <summary>How far from the room's middle the player can still warn (m, #3582).</summary>
        public float WarnRange => m_WarnRange;

        /// <summary>Share of his counting time the forger carries the yellow "?" (#3582).</summary>
        public float ForgerTellShare => m_ForgerTellShare;

        public int FirstForgerElection => m_FirstForgerElection;

        public int ForgerReportReward => m_ForgerReportReward;

        public int ForgerReportSuspicion => m_ForgerReportSuspicion;

        public int FalseReportSuspicion => m_FalseReportSuspicion;

        /// <summary>The election the opponent's smugglers first turn up in (#3581).</summary>
        public int FirstSmugglerElection => m_FirstSmugglerElection;

        /// <summary>Smugglers in the first of those elections (SmugglerRules.PerDay adds one per election).</summary>
        public int SmugglersPerDay => m_SmugglersPerDay;

        /// <summary>Opponent ballots one smuggler puts in on top of his own vote (#3581).</summary>
        public int SmuggledBallots => m_SmuggledBallots;

        /// <summary>Money for catching a smuggler at it (#3581).</summary>
        public int SmugglerReportReward => m_SmugglerReportReward;

        /// <summary>Opponent voters a day brings - the size of the smugglers' bag (#3581).</summary>
        public int OpponentVotersPerDay => m_OpponentVotersPerDay;

        /// <summary>How many smugglers the day of <paramref name="election"/> brings (#3581).</summary>
        public int SmugglersIn(int election)
        {
            return SmugglerRules.PerDay(election, m_FirstSmugglerElection, m_SmugglersPerDay);
        }

        public Vector2 PatrolInterval => m_PatrolInterval;

        /// <summary>How much shorter his rounds get per election past the first (CampaignRules.PatrolFactor).</summary>
        public float PatrolPerElection => m_PatrolPerElection;

        public Vector2 DoorLookSeconds => m_DoorLookSeconds;

        public float SupervisorWalkSpeed => m_SupervisorWalkSpeed;

        public float ViewHalfAngle => m_ViewHalfAngle;

        public float ViewRange => m_ViewRange;

        public float DetectSeconds => m_DetectSeconds;

        public float DetectDecay => m_DetectDecay;

        public int SuspicionPerCatch => m_SuspicionPerCatch;

        /// <summary>Suspicion for being seen with a weapon in a guard's view (#3539).</summary>
        public int SeenSuspicion => m_SeenSuspicion;

        /// <summary>Real seconds before the same guard charges for the weapon again (#3539).</summary>
        public float SeenCooldownSeconds => m_SeenCooldownSeconds;

        [Header("Postal votes")]
        [Tooltip("Postal ballots that come in over the election day (first election).")]
        [SerializeField, Min(0)]
        private int m_PostalVotes = 50;

        [Tooltip("Game minutes between two postal deliveries of the day (0 = with every minute of the clock).")]
        [SerializeField, Min(0f)]
        private float m_PostalEveryMinutes = 30f;

        [Tooltip("More postal ballots with every further election of the campaign.")]
        [SerializeField, Min(0)]
        private int m_PostalGrowthPerElection = 10;

        [Tooltip("Share of the postal ballots for the opponent.")]
        [SerializeField, Range(0f, 1f)]
        private float m_PostalOpponentShare = 0.72f;

        public int PostalVotes => m_PostalVotes;

        /// <summary>Game minutes between two postal deliveries of the day (#3573; 0 = every minute).</summary>
        public float PostalEveryMinutes => m_PostalEveryMinutes;

        public int PostalGrowthPerElection => m_PostalGrowthPerElection;

        public float PostalOpponentShare => m_PostalOpponentShare;

        /// <summary>Settings with the built-in defaults, for a scene without an asset.</summary>
        public static CountingSettings CreateDefault()
        {
            var settings = CreateInstance<CountingSettings>();
            settings.name = "CountingSettings (defaults)";
            settings.hideFlags = HideFlags.DontSave;
            return settings;
        }
    }
}
