using System;
using UnityEngine;

/**
 * Settings of the game that designers tune in one place: the election (the party the
 * player plays for when a level is started without the main menu), the two
 * candidates (per party the candidate's name and the party colour) that the party
 * selection of the main menu and the results board show, and the economy (what a
 * booth visit earns or costs, the starting money) and the player's health (how many
 * hits knock the player out, how much game time is lost then, when the hits are
 * forgotten - PlayerHealth, #3469). Another pair of candidates = other values in the asset.
 *
 * The GameManager holds the asset (GameManager.Settings); its CandidateNameOf,
 * PartyColorOf, RewardPerVote, PenaltyPerWrongBallot and StartingMoney fall back to
 * the defaults below when there is none. Game time values do not belong here
 * (TimeSettings, #3448) - except the game minutes a knock-out costs, which belong to
 * the player's health; its reset time is real seconds.
 *
 * The duels (#3512): every election is fought between another pair from Duels - names,
 * campaign posters, poster lines, cans and ticker lines - drawn by the campaign
 * (DuelRotation), and the player rigs it for a side drawn with it. The candidates
 * m_Red / m_Blue below keep the colours of the two places (the ballot's red and blue) and
 * are the names when no duel is set up.
 */
[CreateAssetMenu(fileName = "GameSettings", menuName = "Political Shift/Game Settings")]
public class GameSettings : ScriptableObject
{
    [Serializable]
    public class Candidate
    {
        [Tooltip("Shown as it is in the party selection, in capitals on the results board. Not localized - a name stays a name.")]
        public string Name = string.Empty;

        [Tooltip("Party colour: party selection, results board. Keep it close to the ballot colours (BallotLayout).")]
        public Color Color = Color.white;
    }

    public const string DefaultRedName = "The Don";
    public const string DefaultBlueName = "Tired Joey";

    public static readonly Color DefaultRedColor = new Color32(200, 60, 55, 255);
    public static readonly Color DefaultBlueColor = new Color32(50, 95, 180, 255);

    public const Party FallbackParty = Party.Red;

    public const int DefaultRewardPerVote = 1;
    public const int DefaultPenaltyPerWrongBallot = 2;
    public const int DefaultStartingMoney = 0;
    public const int DefaultVictoryBonusPercent = 50;
    public const float DefaultBoothSeconds = 15f;
    public const int DefaultCostumeCount = 3;
    public const int DefaultBallotStack = PoliticalShift.BallotMiniGame.BallotStack.DefaultSize;
    public const float DefaultStreakWindow = PoliticalShift.BallotMiniGame.BallotStreak.DefaultWindow;

    [Header("Election")]
    [Tooltip("The player's party when a level is started directly (in the editor, without the main menu's party selection).")]
    [SerializeField]
    private Party m_DefaultParty = FallbackParty;

    [Header("Candidates")]
    [Tooltip("The candidate of the red party (Party.Red).")]
    [SerializeField]
    private Candidate m_Red = new() { Name = DefaultRedName, Color = DefaultRedColor };

    [Tooltip("The candidate of the blue party (Party.Blue).")]
    [SerializeField]
    private Candidate m_Blue = new() { Name = DefaultBlueName, Color = DefaultBlueColor };

    [Header("Duels")]
    [Tooltip("The pairs of candidates the elections are fought between (#3512), one per election in a shuffled order, each with a side drawn for the player. Empty: always the two candidates above, the player keeps his party.")]
    [SerializeField]
    private PoliticalShift.Duels.Duel[] m_Duels = Array.Empty<PoliticalShift.Duels.Duel>();

    [Tooltip("Id of the duel every new campaign opens with (#3624) - a plain pair for the first day; the rest stays shuffled. Empty or unknown: the first one is drawn like all others.")]
    [SerializeField]
    private string m_FirstDuelId = DefaultFirstDuelId;

    [Header("Economy")]
    [Tooltip("Money for every valid ballot the player casts for the own party at a booth and gets out with.")]
    [SerializeField]
    [Min(0)]
    private int m_RewardPerVote = DefaultRewardPerVote;

    [Tooltip("Money taken for every ballot of a booth visit marked for the other party. Invalid ballots cost nothing and earn nothing (#3529). The balance may go into debt (below 0).")]
    [SerializeField]
    [Min(0)]
    private int m_PenaltyPerWrongBallot = DefaultPenaltyPerWrongBallot;

    [Tooltip("The balance a new campaign starts with (day 1). Later days start with what was left of the day before.")]
    [SerializeField]
    [Min(0)]
    private int m_StartingMoney = DefaultStartingMoney;

    [Tooltip("Bonus for a won election, in percent of the money earned for the own votes that day (50 = every vote pays half again). Paid on the end screen.")]
    [SerializeField]
    [Min(0)]
    private int m_VictoryBonusPercent = DefaultVictoryBonusPercent;

    [Header("Booth and disguise")]
    [Tooltip("Real seconds in a booth until the poll worker checks it and the player is caught. The Lazy Poll Worker upgrade raises it (its value).")]
    [SerializeField]
    [Min(1f)]
    private float m_BoothSeconds = DefaultBoothSeconds;

    [Tooltip("Costumes per election - with n costumes the player can vote n + 1 times. The More Costumes upgrade raises it (its value). GameManager needs a costume seed for each.")]
    [SerializeField]
    [Min(0)]
    private int m_CostumeCount = DefaultCostumeCount;

    [Tooltip("Ballots one booth visit hands out - the ready-made ones from the player's pockets come on top (#3631). With the last one in the box the visit ends. The Bigger Stack upgrade raises it (its value).")]
    [SerializeField]
    [Min(1)]
    private int m_BallotStack = DefaultBallotStack;

    [Tooltip("Seconds the next ballot may take before the streak in the booth breaks. Short enough that it only holds with the time-saving upgrades (stamp, origami).")]
    [SerializeField]
    [Min(0.5f)]
    private float m_StreakWindow = DefaultStreakWindow;

    [Header("Ballot printer (#3631)")]
    [Tooltip("Ready-made ballots the player can carry without Deep Pockets. Deep Pockets I and II raise it (their value).")]
    [SerializeField]
    [Min(0)]
    private int m_PocketSize = PoliticalShift.Printing.PrinterRules.DefaultPocket;

    [Tooltip("The printer's levels, level I first: sheets per game hour and what the tray holds. A full tray stops it until the player takes the sheets.")]
    [SerializeField]
    private PoliticalShift.Printing.PrinterLevel[] m_PrinterLevels = PoliticalShift.Printing.PrinterRules.DefaultLevels();

    [Tooltip("Real seconds between two warning beeps of a full printer (not while paused).")]
    [SerializeField]
    [Min(0.5f)]
    private float m_PrinterBeepSeconds = PoliticalShift.Printing.PrinterRules.DefaultBeepSeconds;

    [Header("Player health")]
    [Tooltip("Hits the player takes until knocked out (the last one knocks out).")]
    [SerializeField]
    [Min(1)]
    private int m_PlayerHitsToKnockOut = PoliticalShift.Health.PlayerHealthState.DefaultHitsToKnockOut;

    [Tooltip("Real seconds without a hit after which the hits are forgotten and the vignette fades. Every hit starts them over.")]
    [SerializeField]
    [Min(0f)]
    private float m_PlayerHitResetSeconds = PoliticalShift.Health.PlayerHealthState.DefaultResetSeconds;

    [Tooltip("Game minutes the clock jumps ahead when the player is knocked out: they wake up in their room that much later, with no hits.")]
    [SerializeField]
    [Min(0f)]
    private float m_PlayerKnockOutGameMinutes = PoliticalShift.Health.PlayerHealthState.DefaultKnockOutGameMinutes;

    /// <summary>The player's party until the main menu's party selection picks one.</summary>
    public Party DefaultParty => m_DefaultParty;

    /// <summary>The duels of the campaign (#3512); empty when none are set up.</summary>
    public System.Collections.Generic.IReadOnlyList<PoliticalShift.Duels.Duel> Duels => m_Duels ?? Array.Empty<PoliticalShift.Duels.Duel>();

    /// <summary>How many duels the campaign draws from.</summary>
    public int DuelCount => m_Duels != null ? m_Duels.Length : 0;

    /// <summary>The duel a new campaign opens with (#3624): The Don against Tired Joey - not the mirror gag of Vlad against Vlad.</summary>
    public const string DefaultFirstDuelId = "don-joey";

    /// <summary>Index of the duel every new campaign opens with (#3624), -1 if none is set or found.</summary>
    public int FirstDuel
    {
        get
        {
            if (string.IsNullOrEmpty(m_FirstDuelId) || m_Duels == null)
            {
                return -1;
            }

            for (int i = 0; i < m_Duels.Length; i++)
            {
                if (m_Duels[i] != null && m_Duels[i].Id == m_FirstDuelId)
                {
                    return i;
                }
            }

            return -1;
        }
    }

    public int RewardPerVote => m_RewardPerVote;

    public int PenaltyPerWrongBallot => m_PenaltyPerWrongBallot;

    public int StartingMoney => m_StartingMoney;

    public int VictoryBonusPercent => m_VictoryBonusPercent;

    public float BoothSeconds => m_BoothSeconds;

    public int CostumeCount => m_CostumeCount;

    public int BallotStack => m_BallotStack;

    /// <summary>Seconds until the streak in the booth breaks.</summary>
    public float StreakWindow => m_StreakWindow;

    /// <summary>Ready-made ballots the player carries without Deep Pockets (#3631).</summary>
    public int PocketSize => m_PocketSize;

    /// <summary>The printer's levels, level I first (#3631).</summary>
    public System.Collections.Generic.IReadOnlyList<PoliticalShift.Printing.PrinterLevel> PrinterLevels =>
        m_PrinterLevels != null && m_PrinterLevels.Length > 0 ? m_PrinterLevels : PoliticalShift.Printing.PrinterRules.DefaultLevels();

    /// <summary>Real seconds between two warning beeps of a full printer (#3631).</summary>
    public float PrinterBeepSeconds => m_PrinterBeepSeconds;

    public int PlayerHitsToKnockOut => m_PlayerHitsToKnockOut;

    public float PlayerHitResetSeconds => m_PlayerHitResetSeconds;

    public float PlayerKnockOutGameMinutes => m_PlayerKnockOutGameMinutes;

    /// <summary>The candidate's name; the default name when the field is left empty.</summary>
    public string CandidateName(Party party)
    {
        string name = Get(party).Name;
        return string.IsNullOrWhiteSpace(name) ? DefaultName(party) : name;
    }

    public Color PartyColor(Party party)
    {
        return Get(party).Color;
    }

    public static string DefaultName(Party party)
    {
        return party == Party.Red ? DefaultRedName : DefaultBlueName;
    }

    public static Color DefaultColor(Party party)
    {
        return party == Party.Red ? DefaultRedColor : DefaultBlueColor;
    }

    private Candidate Get(Party party)
    {
        return party == Party.Red ? m_Red : m_Blue;
    }
}
