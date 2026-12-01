using System;
using Player;
using PoliticalShift.EndScreen;
using TimeSystem;
using UnityEngine;
using UnityEngine.SceneManagement;

/**
 * The GameManager runs the flow of the game: it starts and restarts a level, goes
 * back to the main menu, quits, and owns the pause state. It lives for the whole
 * session (DontDestroyOnLoad), so every scene may carry its own copy of the prefab -
 * a second one removes itself. That keeps each scene startable on its own in the
 * editor.
 *
 * Whenever a level is loaded it spawns the player prefab on the scene's spawn point,
 * facing the way the spawn point faces, and puts a pause menu into the scene. The
 * main menu scene gets neither. The spawned player is exposed through Player so
 * other systems can reach it without searching the scene.
 *
 * It also holds the state of the election in a run - the player's disguise
 * (Disguise), the vote count of both parties (Votes) and what happened during the
 * day (Stats) start over with every level. The game is a campaign (#3485,
 * Campaign): every election is a day, and the player's money (Wallet) and what was
 * bought with it (Shop) carry over into the next day (StartNextElection); a new
 * campaign (StartGame) starts them over, a restart (RestartLevel) goes back to what
 * the day started with. Every new day is fought between another pair of candidates
 * (Duel, #3512), drawn from the GameSettings in a shuffled order, and the player rigs it
 * for a side drawn with it (PlayerParty); a restart keeps both.
 *
 * The days climb a ladder of five elections (#3520, ElectionLadder): the election of
 * the running day (Election, Stage) brings its own opening hours, its own prize, its
 * own head start for the opponent (OpponentHeadStart) and its own ballots. A win moves
 * the campaign up one step, a loss or a tie plays the same election again the next day,
 * an arrest plays the day again as it started. Winning the last election finishes the
 * campaign; from then on the main menu plays any election again (ContinueCampaign(int)).
 *
 * When the clock has run out (Clock.Finished) the election is evaluated (#3481,
 * ElectionResult): it pays the prize of the election (full for a win, half for a loss
 * or a tie, nothing after an arrest), the campaign records the outcome and moves on,
 * the pause is locked and the end screen comes up (ElectionEndScreen).
 *
 * The counting night (#3428): the votes cast during the day (Votes) are only what lies
 * in the ballot boxes; what counts is the official result (Official) that the counting
 * centre of the scene (CountingCentre) builds during the night - box by box, and at the
 * end of the night the honest count of every box nobody counted. A scene without a
 * counting centre is evaluated on the cast votes. The supervisor's suspicion of the
 * player (Suspicion) starts at 0 with every election; caught in a booth or faking in the
 * counting room adds to it, and at the maximum the player is arrested (Arrest): the
 * election ends at once and is lost.
 *
 * And it runs the time of a level (#3448): the game clock (Clock, a GameClock on the
 * manager's object) and the opening hours of the election day (Schedule: the voting
 * and counting windows), both set up from the TimeSettings with every level. The
 * clock starts with the level, stands still in the pause (it runs on scaled time)
 * and in the main menu, and stops when the last window has closed - the end of the
 * election (Clock.Finished).
 */
public class GameManager : MonoBehaviour
{
    /// <summary>
    /// Name of the spawn marker the manager looks for when no spawn point is assigned
    /// in the inspector, so a scene with a "PlayerSpawn" object works without wiring.
    /// </summary>
    private const string DefaultSpawnPointName = "PlayerSpawn";

    public static GameManager Instance { get; private set; }

    [SerializeField]
    private PlayerController m_PlayerPrefab;

    /// <summary>
    /// Only valid for the scene the manager was placed in - after a scene change the
    /// reference is gone and the manager falls back to the "PlayerSpawn" marker.
    /// </summary>
    [SerializeField]
    private Transform m_PlayerSpawnPoint;

    /// <summary>
    /// The day seed of the player's own clothes (#3557): rolled anew at every day start, also
    /// when the day is repeated, and kept for the day. OwnClothesLook makes plain clothes of it.
    /// </summary>
    private int m_OwnClothesDaySeed;

    private bool m_HasOwnClothesDaySeed;

    /// <summary>The plain look made from the day seed, for the catalog it was made for.</summary>
    private int m_OwnClothesSeed;

    private PoliticalShift.Characters.CharacterPartCatalog m_OwnClothesCatalog;

    private bool m_HasOwnClothesSeed;

    /// <summary>
    /// One seed per costume, worn in this order. How many costumes an election has comes
    /// from the GameSettings (CostumeCount) and the upgrades; costumes past the end of
    /// the list get a seed made from the last ones.
    /// </summary>
    [Header("Disguise")]
    [SerializeField]
    private int[] m_CostumeSeeds = { 48213, 90577, 31846, 66120, 12759 };

    private DisguiseState m_Disguise;

    [Tooltip("The capsule character catalog of the player's character (#3666): the character editor in the main menu builds from it.")]
    [SerializeField]
    private PoliticalShift.Characters.CharacterPartCatalog m_CharacterCatalog;

    private PlayerCharacter m_Character;

    /// <summary>Default party, candidates (names, party colours) and other tuned values of the game.</summary>
    [Header("Election")]
    [SerializeField]
    private GameSettings m_Settings;

    /// <summary>The five elections of the campaign (names, opening hours, prizes, head starts). Built-in defaults when empty.</summary>
    [SerializeField]
    private PoliticalShift.ElectionLadder m_Ladder;

    private PoliticalShift.ElectionLadder m_DefaultLadder;

    private string m_StageName = string.Empty;
    private UnityEngine.Localization.LocalizedString m_StageNameSource;
    private UnityEngine.Localization.LocalizedString.ChangeHandler m_StageNameHandler;

    private VoteCounter m_Votes;

    private Wallet m_Wallet;

    private PoliticalShift.Shop.ShopState m_Shop;
    private PoliticalShift.Printing.PaperStock m_Paper;
    private PoliticalShift.GuardRoom.EggPocket m_Egg;

    private ElectionStats m_Stats;

    private CampaignState m_Campaign;

    /// <summary>How the next level that is loaded starts (set by StartGame, StartNextElection, RestartLevel).</summary>
    private LevelStart m_NextStart = LevelStart.NewCampaign;

    private ElectionResult? m_Result;

    private VoteCounter m_Official;

    private PoliticalShift.Counting.SuspicionState m_Suspicion;

    private bool m_Arrested;

    /// <summary>Ballot boxes, the supervisor, the poll workers and the suspicion. Built-in defaults when empty.</summary>
    [Header("Counting night")]
    [SerializeField]
    private PoliticalShift.Counting.CountingSettings m_CountingSettings;

    private PoliticalShift.Counting.CountingSettings m_DefaultCountingSettings;

    /// <summary>Speed of the game clock, start time and opening hours. Built-in defaults when empty.</summary>
    [Header("Time")]
    [SerializeField]
    private TimeSettings m_TimeSettings;

    private TimeSettings m_DefaultTimeSettings;

    private GameClock m_Clock;

    private ElectionSchedule m_Schedule;

    [Header("Scenes")]
    [SerializeField]
    private string m_MainMenuSceneName = "MainMenu";

    /// <summary>The scene "Play Game" starts.</summary>
    [SerializeField]
    private string m_GameSceneName = "GameScene";

    /// <summary>
    /// What the upgrade computer sells - to find the items of a saved campaign by their
    /// asset name (#3487). Empty = a continued campaign starts without its purchases.
    /// </summary>
    [Header("Savegame")]
    [SerializeField]
    private PoliticalShift.Shop.ShopCatalog m_ShopCatalog;

    /// <summary>Fonts and timings of the HUD (ElectionHud). Built-in defaults when empty.</summary>
    [Header("HUD")]
    [SerializeField]
    private PoliticalShift.Hud.HudSettings m_HudSettings;

    private PoliticalShift.Hud.HudSettings m_DefaultHudSettings;

    /// <summary>Spawned into every level, never into the main menu. Optional.</summary>
    [Header("Pause")]
    [SerializeField]
    private PauseMenuController m_PauseMenuPrefab;

    private bool m_ClockRunningBeforePause;

    private PoliticalShift.GameSpeed m_Speed;

    private bool m_SceneSetUp;

    private bool m_InputEnabledBeforePause = true;
    private bool m_CursorFreeBeforePause;

    /// <summary>On the way to the main menu (#3701): resuming from the pause must not take the pointer again.</summary>
    private bool m_LeavingForMenu;

    /// <summary>The player spawned for this level, null in the main menu.</summary>
    public PlayerController Player { get; private set; }

    /// <summary>
    /// Whether the player was recognized at a booth, and which costumes he has left.
    /// One instance for the whole session (mirror and booths hold on to it); every
    /// level starts it over (Reset in SetUpScene).
    /// </summary>
    public DisguiseState Disguise => m_Disguise ??= new DisguiseState(CostumeCount);

    /// <summary>
    /// The vote count of both parties. One instance for the whole session, like
    /// Disguise; every level starts it at 0:0 (Reset in SetUpScene).
    /// </summary>
    public VoteCounter Votes => m_Votes ??= new VoteCounter();

    /// <summary>
    /// The player's money. One instance for the whole session, like Votes; a new
    /// campaign starts it at StartingMoney, the next day keeps it (StartDay).
    /// </summary>
    public Wallet Wallet => m_Wallet ??= new Wallet();

    /// <summary>
    /// What the player bought at the upgrade computer, and the buying itself (TryBuy,
    /// Purchased). One instance for the whole session; kept from day to day, empty
    /// with a new campaign.
    /// </summary>
    public PoliticalShift.Shop.ShopState Shop => m_Shop ??= new PoliticalShift.Shop.ShopState();

    /// <summary>
    /// The ready-made ballots (#3631): the ballot printer's tray and the player's pockets. One
    /// instance for the whole session like the Shop; kept from day to day and in the savegame,
    /// back to the day's start on a restarted day, empty with a new campaign (StartDay).
    /// </summary>
    public PoliticalShift.Printing.PaperStock Paper => m_Paper ??= new PoliticalShift.Printing.PaperStock();

    /// <summary>
    /// The egg in the player's pocket (#3660): taken from the carton in the management office, used
    /// by the microwave. One instance for the session like Paper; kept from day to day and in the
    /// savegame, back to the day's start on a restarted day, none with a new campaign (StartDay).
    /// </summary>
    public PoliticalShift.GuardRoom.EggPocket Egg => m_Egg ??= new PoliticalShift.GuardRoom.EggPocket();

    /// <summary>
    /// The weapons a guard took off the player today (#3677, GuardPenalty): out of the slot bar
    /// until the day is over. Every level starts with all of them again - a new day, the day
    /// played again and a loaded campaign alike.
    /// </summary>
    public PoliticalShift.Tools.ConfiscatedWeapons Confiscated { get; } = new();

    /// <summary>The ballot printer's level (#3631): 0 = none bought.</summary>
    public int PrinterLevel => PoliticalShift.Shop.UpgradeEffects.PrinterLevel(Shop);

    /// <summary>How fast the printer prints and what its tray holds at the level owned (#3631, GameSettings).</summary>
    public PoliticalShift.Printing.PrinterLevel Printer => PoliticalShift.Printing.PrinterRules.Level(
        m_Settings != null ? m_Settings.PrinterLevels : PoliticalShift.Printing.PrinterRules.DefaultLevels(), PrinterLevel);

    /// <summary>Ready-made ballots the player can carry (#3631): GameSettings, raised by Deep Pockets.</summary>
    public int PocketSize => PoliticalShift.Shop.UpgradeEffects.PocketSize(Shop,
        m_Settings != null ? m_Settings.PocketSize : PoliticalShift.Printing.PrinterRules.DefaultPocket);

    /// <summary>What happened during the current election (for the end screen); starts over every day.</summary>
    public ElectionStats Stats => m_Stats ??= new ElectionStats();

    /// <summary>
    /// The official result: the votes counted in the counting room during the night. Starts
    /// at 0:0 with every level; the end of the election adds the boxes nobody counted.
    /// </summary>
    public VoteCounter Official => m_Official ??= new VoteCounter();

    /// <summary>The supervisor's suspicion of the player; starts at 0 with every level.</summary>
    public PoliticalShift.Counting.SuspicionState Suspicion
    {
        get
        {
            if (m_Suspicion == null)
            {
                m_Suspicion = new PoliticalShift.Counting.SuspicionState();
                m_Suspicion.Maxed += Arrest;

                // Rising suspicion is heard (#3594): a short warning tone of the menus' kind.
                m_Suspicion.Risen += () => PoliticalShift.Sounds.Sfx.Play(PoliticalShift.Sounds.SfxSound.SuspicionUp, Vector3.zero);
            }

            return m_Suspicion;
        }
    }

    /// <summary>The player was arrested this level (suspicion at the maximum).</summary>
    public bool IsArrested => m_Arrested;

    /// <summary>The counting settings asset, or the built-in defaults. Never null.</summary>
    public PoliticalShift.Counting.CountingSettings CountingSettings
    {
        get
        {
            if (m_CountingSettings != null)
            {
                return m_CountingSettings;
            }

            if (m_DefaultCountingSettings == null)
            {
                m_DefaultCountingSettings = PoliticalShift.Counting.CountingSettings.CreateDefault();
            }

            return m_DefaultCountingSettings;
        }
    }

    /// <summary>The campaign: day number, place on the election ladder and the outcome of every day so far.</summary>
    public CampaignState Campaign => m_Campaign ??= new CampaignState();

    /// <summary>The ladder of elections the campaign climbs, or the built-in defaults. Never null.</summary>
    public PoliticalShift.ElectionLadder Ladder
    {
        get
        {
            if (m_Ladder != null)
            {
                return m_Ladder;
            }

            if (m_DefaultLadder == null)
            {
                m_DefaultLadder = PoliticalShift.ElectionLadder.CreateDefault();
            }

            return m_DefaultLadder;
        }
    }

    /// <summary>
    /// The election this level is played for (1-based, #3520). Taken when the day starts -
    /// the campaign may already have moved on to the next one while the end screen is up.
    /// </summary>
    public int Election { get; private set; } = 1;

    /// <summary>The election of the running level: opening hours, prize, head start, ballots. Never null.</summary>
    public PoliticalShift.ElectionStage Stage => Ladder.Stage(Election);

    /// <summary>
    /// Votes the opponent is ahead by in this election (the postal ballots give him exactly
    /// that many more than the player): the base of the election plus what the campaign has
    /// adapted. Taken when the day starts.
    /// </summary>
    public int OpponentHeadStart { get; private set; }

    /// <summary>
    /// The name of the running election in the player's language; empty while the string
    /// table is still loading. StageNameChanged says when it arrives or changes.
    /// </summary>
    public string StageName => m_StageName;

    /// <summary>The name of the running election has arrived, or the language changed.</summary>
    public event Action StageNameChanged;

    /// <summary>The election of the level is over and evaluated (the end screen is up).</summary>
    public bool IsElectionOver => m_Result.HasValue;

    /// <summary>The evaluation of the level's election once it is over (IsElectionOver), else null.</summary>
    public ElectionResult? Result => m_Result;

    /// <summary>Raised once per level when the election has been evaluated, before the end screen comes up.</summary>
    public event Action<ElectionResult> ElectionEnded;

    /// <summary>Victory bonus in percent of the money earned for votes (GameSettings, else the default).</summary>
    public int VictoryBonusPercent => m_Settings != null ? m_Settings.VictoryBonusPercent : GameSettings.DefaultVictoryBonusPercent;

    /// <summary>Money per valid ballot for the own party (GameSettings, else the default).</summary>
    public int RewardPerVote => m_Settings != null ? m_Settings.RewardPerVote : GameSettings.DefaultRewardPerVote;

    /// <summary>Money taken per ballot for the other party (GameSettings, else the default) - invalid ones are free, #3529.</summary>
    public int PenaltyPerWrongBallot => m_Settings != null ? m_Settings.PenaltyPerWrongBallot : GameSettings.DefaultPenaltyPerWrongBallot;

    /// <summary>The balance a new campaign starts with (GameSettings, else the default).</summary>
    public int StartingMoney => m_Settings != null ? m_Settings.StartingMoney : GameSettings.DefaultStartingMoney;

    /// <summary>Real seconds in a booth until the poll worker comes: GameSettings, raised by the upgrades (UpgradeEffects).</summary>
    public float BoothSeconds => PoliticalShift.Shop.UpgradeEffects.BoothSeconds(Shop, m_Settings != null ? m_Settings.BoothSeconds : GameSettings.DefaultBoothSeconds);

    /// <summary>Costumes per election: GameSettings, raised by the upgrades (UpgradeEffects).</summary>
    public int CostumeCount => PoliticalShift.Shop.UpgradeEffects.CostumeCount(Shop, m_Settings != null ? m_Settings.CostumeCount : GameSettings.DefaultCostumeCount);

    /// <summary>Ballots one booth visit hands out: GameSettings, raised by the upgrades (UpgradeEffects).</summary>
    public int BallotStack => PoliticalShift.Shop.UpgradeEffects.BallotStack(Shop, m_Settings != null ? m_Settings.BallotStack : GameSettings.DefaultBallotStack);

    /// <summary>
    /// How much more often the election supervisor takes a break (his spells at the check-in
    /// post are divided by it, the breaks themselves stay as short as they are): 1 without a
    /// break upgrade, raised by the upgrades (UpgradeEffects). Read by his day patrol
    /// (ElectionSupervisor, GuardDaySettings).
    /// </summary>
    public float GuardBreakFactor => PoliticalShift.Shop.UpgradeEffects.GuardBreakFactor(Shop);

    /// <summary>Seconds until the streak in the booth breaks (GameSettings).</summary>
    public float StreakWindow => m_Settings != null ? m_Settings.StreakWindow : GameSettings.DefaultStreakWindow;

    /// <summary>
    /// The party the player rigs the election for. With duels set up (#3512) every new day
    /// draws it with the duel (Campaign.Duels.Target) and a restart of the day keeps it;
    /// without duels it is GameSettings.DefaultParty, or what StartGame(Party) was given.
    /// </summary>
    public Party PlayerParty { get; set; }

    /// <summary>The game settings asset. May be null (not assigned) - use CandidateNameOf / PartyColorOf.</summary>
    public GameSettings Settings => m_Settings;

    /// <summary>
    /// The duel the running election is fought between (#3512), or null when the settings
    /// have none or none has been drawn yet (a level started without a campaign).
    /// </summary>
    public PoliticalShift.Duels.Duel Duel
    {
        get
        {
            int count = m_Settings != null ? m_Settings.DuelCount : 0;
            PoliticalShift.Duels.DuelRotation duels = Campaign.Duels;
            return duels.Fits(count) ? m_Settings.Duels[duels.Duel] : null;
        }
    }

    /// <summary>The HUD settings asset, or the built-in defaults when none is assigned. Never null.</summary>
    public PoliticalShift.Hud.HudSettings HudSettings
    {
        get
        {
            if (m_HudSettings != null)
            {
                return m_HudSettings;
            }

            if (m_DefaultHudSettings == null)
            {
                m_DefaultHudSettings = PoliticalShift.Hud.HudSettings.CreateDefault();
            }

            return m_DefaultHudSettings;
        }
    }

    /// <summary>The time settings asset, or the built-in defaults when none is assigned. Never null.</summary>
    public TimeSettings TimeSettings
    {
        get
        {
            if (m_TimeSettings != null)
            {
                return m_TimeSettings;
            }

            if (m_DefaultTimeSettings == null)
            {
                m_DefaultTimeSettings = TimeSettings.CreateDefault();
            }

            return m_DefaultTimeSettings;
        }
    }

    /// <summary>The game clock of the level (on the manager's object, lives across scenes).</summary>
    public GameClock Clock
    {
        get
        {
            if (m_Clock == null && !TryGetComponent(out m_Clock))
            {
                m_Clock = gameObject.AddComponent<GameClock>();
            }

            return m_Clock;
        }
    }

    /// <summary>
    /// The opening hours of the election day (voting and counting windows) on the game
    /// clock. One instance for the whole session; every level starts it over from the
    /// TimeSettings (Reset in SetUpScene). Upgrades may change its windows during a run.
    /// </summary>
    public ElectionSchedule Schedule => m_Schedule ??= new ElectionSchedule();

    /// <summary>The polling station is open: booths take votes, voters come in.</summary>
    public bool IsPollingStationOpen => Schedule.IsPollingStationOpen;

    /// <summary>
    /// Where the player is spawned (the assigned point, else the "PlayerSpawn" marker) - also
    /// where a knocked-out player wakes up (PlayerHealth). Null if the level has neither.
    /// </summary>
    public Transform PlayerSpawnPoint => ResolveSpawnPoint();

    /// <summary>The other party - the one the NPC voters push.</summary>
    public Party OpponentParty => PlayerParty == Party.Red ? Party.Blue : Party.Red;

    public bool IsPaused { get; private set; }

    /// <summary>
    /// The one rule for Time.timeScale (#3503): the pause and modal cards hold the time,
    /// sitting speeds it up, the debug x10 of the clock wins over that. Change the time
    /// scale only through this - the manager writes it to Time.timeScale.
    /// </summary>
    public PoliticalShift.GameSpeed Speed
    {
        get
        {
            if (m_Speed == null)
            {
                m_Speed = new PoliticalShift.GameSpeed();
                m_Speed.Changed += ApplyTimeScale;
            }

            return m_Speed;
        }
    }

    /// <summary>
    /// Writes GameSpeed to Time.timeScale again - after something it depends on changed
    /// outside of it, e.g. the debug speed of the clock (ClockDebugKeys).
    /// </summary>
    public void ApplyTimeScale()
    {
        Time.timeScale = Speed.TimeScale(m_Clock != null ? m_Clock.Speed : 1f);
    }

    public bool IsInMainMenu => SceneManager.GetActiveScene().name == m_MainMenuSceneName;

    /// <summary>The scene of the levels - the one the main menu's live backdrop loads behind it (#3636).</summary>
    public string GameSceneName => m_GameSceneName;

    /// <summary>What the upgrade computer sells (null without a catalog asset).</summary>
    public PoliticalShift.Shop.ShopCatalog ShopCatalog => m_ShopCatalog;

    /// <summary>
    /// The election's clock stands although the run is not over - before the player punches
    /// in (#3532) and in the pause. What moves the day on waits with it: voters coming in and
    /// going to the booths, the supervisor's day patrol, the desk phone.
    /// </summary>
    public bool IsClockHeld => IsClockHeldFor(Clock.IsRunning, Clock.IsFinished);

    /// <summary>The rule of IsClockHeld: stopped, but not because the run has ended.</summary>
    public static bool IsClockHeldFor(bool clockRunning, bool clockFinished) => !clockRunning && !clockFinished;

    /// <summary>Raised with the new state whenever the game is paused or resumed.</summary>
    public event Action<bool> PauseChanged;

    /// <summary>
    /// The player pressed the pause button (PlayerController.PauseRequested, so not
    /// in a mini game and not during a fade). The pause menu listens to this and
    /// decides what the press means - open, close, or leave the settings. Without a
    /// listener the manager simply toggles the pause.
    /// </summary>
    public event Action PauseRequested;

    #region Unity Event Functions

    private void Awake()
    {
        // A second manager must do nothing but disappear: every scene carries one, so
        // loading a level from the menu always produces a duplicate.
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        PlayerParty = m_Settings != null ? m_Settings.DefaultParty : GameSettings.FallbackParty;

        transform.parent = null;
        DontDestroyOnLoad(gameObject);

        SceneManager.sceneLoaded += OnSceneLoaded;
        Clock.Finished += OnClockFinished;
        Shop.Changed += ApplyUpgrades;
    }

    private void Start()
    {
        // The first scene normally arrives through sceneLoaded before Start; this
        // only covers the case that it did not.
        if (!m_SceneSetUp)
        {
            SetUpScene(SceneManager.GetActiveScene());
        }
    }

    private void OnDestroy()
    {
        if (Instance != this)
        {
            return;
        }

        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (m_Shop != null)
        {
            m_Shop.Changed -= ApplyUpgrades;
        }

        if (m_Clock != null)
        {
            m_Clock.Finished -= OnClockFinished;
        }

        // Never leave the time stopped or sped up behind, e.g. when play mode ends while paused or sitting.
        m_Speed?.Reset();
        Time.timeScale = 1f;

        if (m_DefaultTimeSettings != null)
        {
            Destroy(m_DefaultTimeSettings);
        }

        if (m_DefaultCountingSettings != null)
        {
            Destroy(m_DefaultCountingSettings);
        }

        DropStageName();
        if (m_DefaultLadder != null)
        {
            Destroy(m_DefaultLadder);
        }

        Instance = null;
    }

    #endregion

    #region Public Methods

    /// <summary>
    /// The name of the party's candidate: the one of the running duel (#3512), else the one
    /// from the settings of the running GameManager; the built-in default without a
    /// GameManager or settings asset (e.g. a prefab opened on its own).
    /// </summary>
    public static string CandidateNameOf(Party party)
    {
        PoliticalShift.Duels.DuelCandidate candidate = CandidateOf(party);
        if (candidate != null && !string.IsNullOrWhiteSpace(candidate.Name))
        {
            return candidate.Name;
        }

        GameSettings settings = Instance != null ? Instance.m_Settings : null;
        return settings != null ? settings.CandidateName(party) : GameSettings.DefaultName(party);
    }

    /// <summary>
    /// The candidate standing on <paramref name="party"/>'s place in the running duel - poster,
    /// poster lines, cans (#3512). Null without a duel: the scene keeps what it was built with.
    /// </summary>
    public static PoliticalShift.Duels.DuelCandidate CandidateOf(Party party)
    {
        PoliticalShift.Duels.Duel duel = Instance != null ? Instance.Duel : null;
        return duel != null ? duel.Of(party) : null;
    }

    /// <summary>
    /// The party colour: the one of the running duel's candidate (#3512, the colour field of
    /// his poster - Olaf against Fritz is red against black), else the place's from the
    /// settings, like CandidateNameOf. Everything that shows a party asks here: HUD, ballots,
    /// trays, caps and balloons, signs, stands, the billboard and the decoration (PartyTint).
    /// </summary>
    public static Color PartyColorOf(Party party)
    {
        PoliticalShift.Duels.DuelCandidate candidate = CandidateOf(party);
        if (candidate != null && candidate.PartyColor.a > 0f)
        {
            return candidate.PartyColor;
        }

        GameSettings settings = Instance != null ? Instance.m_Settings : null;
        return settings != null ? settings.PartyColor(party) : GameSettings.DefaultColor(party);
    }

    /// <summary>
    /// The Hud key of the party's name ("RED PARTY", "BLACK PARTY"): the running duel's
    /// candidate's colour (#3512), else the place's - party_red / party_blue.
    /// </summary>
    public static string PartyNameKeyOf(Party party)
    {
        PoliticalShift.Duels.DuelCandidate candidate = CandidateOf(party);
        if (candidate != null && !string.IsNullOrEmpty(candidate.PartyKey))
        {
            return candidate.PartyKey;
        }

        return party == Party.Red ? "party_red" : "party_blue";
    }

    /// <summary>The catalog the player's character is built from (#3666).</summary>
    public PoliticalShift.Characters.CharacterPartCatalog CharacterCatalog => m_CharacterCatalog;

    /// <summary>
    /// The player's character of the running campaign (#3666): set by the character editor before
    /// a new campaign starts, read from the savegame by Continue, saved with every day. Null until
    /// then - CharacterFor gives the fixed one of an older savegame instead.
    /// </summary>
    public PlayerCharacter Character
    {
        get => m_Character;
        set => m_Character = value;
    }

    /// <summary>The character of the campaign, or the fixed one if there is none yet (a level started without the main menu).</summary>
    public PlayerCharacter CharacterFor(PoliticalShift.Characters.CharacterPartCatalog catalog)
    {
        return m_Character ??= PlayerCharacter.Legacy(catalog != null ? catalog : m_CharacterCatalog);
    }

    /// <summary>
    /// Starts a new campaign in the game scene with the party the player has now (PlayerParty).
    /// The saved campaign is gone (the main menu asks before).
    /// </summary>
    public void StartGame()
    {
        PoliticalShift.Savegame.CampaignSave.Delete();
        m_NextStart = LevelStart.NewCampaign;
        LoadScene(m_GameSceneName);
    }

    /// <summary>
    /// Whether there is a saved campaign to continue (#3487), and the day it goes on with.
    /// </summary>
    public static bool TryGetSavedCampaign(out int nextDay)
    {
        bool saved = TryGetSavedCampaign(out PoliticalShift.Savegame.CampaignSaveData data);
        nextDay = saved ? data.NextDay : 0;
        return saved;
    }

    /// <summary>
    /// The saved campaign as it stands (#3487, #3520): the day, the election it goes on
    /// with, the elections reached so far and whether the ladder is through. False -
    /// and nothing - without a usable savegame.
    /// </summary>
    public static bool TryGetSavedCampaign(out PoliticalShift.Savegame.CampaignSaveData data)
    {
        return PoliticalShift.Savegame.CampaignSave.TryRead(out data, out _, out _);
    }

    /// <summary>
    /// Continues the saved campaign (main menu, "Continue"): its party, days, money,
    /// purchases and its place on the election ladder, at the start of the day after the
    /// last one that ended. False if there is no usable savegame.
    /// </summary>
    public bool ContinueCampaign()
    {
        return ContinueCampaign(0);
    }

    /// <summary>
    /// Continues the saved campaign at <paramref name="election"/> instead of the one it
    /// stopped at (0 = the saved one): the election select of a finished campaign (#3520)
    /// plays any election reached so far with the money and purchases that were kept.
    /// </summary>
    public bool ContinueCampaign(int election)
    {
        if (!PoliticalShift.Savegame.CampaignSave.TryRead(out PoliticalShift.Savegame.CampaignSaveData data,
                out Party party, out System.Collections.Generic.List<ElectionOutcome> results))
        {
            return false;
        }

        PlayerParty = party;

        // The character the campaign was started with (#3666); a savegame from before the editor gets the fixed one.
        m_Character = data.Character != null && data.Character.Made ? data.Character.Clone() : PlayerCharacter.Legacy(m_CharacterCatalog);

        Campaign.Restore(results, data.NextElection, data.HighestOrNext, data.HeadStartAdjustment, data.Completed);
        if (election > 0)
        {
            Campaign.SelectElection(election);
        }

        // The order of the duels goes on where it stopped; the next day draws the next one.
        // One that does not fit (an older savegame, another list) is drawn anew then.
        Campaign.Duels.Restore(data.DuelOrder, data.DuelTargets, data.DuelPosition,
            m_Settings != null ? m_Settings.DuelCount : 0);

        Wallet.Reset(data.Money);
        Shop.Restore(PoliticalShift.Savegame.CampaignSave.ResolveItems(data, m_ShopCatalog != null ? m_ShopCatalog.Items : null));

        // What lay in the printer's tray and in the pockets when the last day ended (#3631).
        Paper.Restore(data.PrinterTray, data.Pocket);

        // And the egg in the pocket (#3660); the carton is the eggs owned, restored with the shop.
        Egg.Restore(data.EggInPocket);

        // Like "Next Election": the next day with the money and purchases as they are.
        m_NextStart = LevelStart.NextDay;
        LoadScene(m_GameSceneName);
        return true;
    }

    /// <summary>
    /// Starts a new campaign in the game scene for <paramref name="party"/>. With duels set up
    /// (#3512) the side is drawn with every day's duel instead, so the party only holds
    /// until the level starts; without duels it is kept for the rest of the run -
    /// RestartLevel does not touch it.
    /// </summary>
    public void StartGame(Party party)
    {
        PlayerParty = party;
        StartGame();
    }

    /// <summary>
    /// The next election of the campaign (end screen): the running scene again as the
    /// next day, with the money and purchases the player has now.
    /// </summary>
    public void StartNextElection()
    {
        m_NextStart = LevelStart.NextDay;
        LoadScene(SceneManager.GetActiveScene().name);
    }

    /// <summary>
    /// The button of the end screen (#3520): a win goes on to the next election, a loss
    /// or a tie plays the same one again with the money and purchases that were kept -
    /// an arrest plays the day again as it started, its earnings are gone.
    /// </summary>
    public void ContinueAfterElection()
    {
        if (m_Result.HasValue && m_Result.Value.Arrested)
        {
            RestartLevel();
            return;
        }

        StartNextElection();
    }

    /// <summary>
    /// Loads the running scene again: the same day from its start, with the money and
    /// purchases the day started with.
    /// </summary>
    public void RestartLevel()
    {
        m_NextStart = LevelStart.RetryDay;
        LoadScene(SceneManager.GetActiveScene().name);
    }

    /// <summary>
    /// Writes the vote counters into the stats at the game hour the clock is at - an hour
    /// just begun counts as the next one (ElectionStatsRecorder calls it every full hour,
    /// the end of the election once more).
    /// </summary>
    public void RecordHour()
    {
        int hour = Mathf.CeilToInt(Clock.ElapsedMinutes / TimeSystem.ClockTime.MinutesPerHour - 0.01f);
        Stats.RecordHour(hour, TakeVoteSnapshot());
    }

    /// <summary>
    /// Casts ballots of voters - NPCs, complices, smugglers and the postal pile, never the
    /// player's own booth ballots (#3620): each one is spoiled with the chance of
    /// CountingSettings.SpoiledShare right now, so Votes always holds exactly what an honest
    /// count will find and the lead on screen is the true one, by day as well.
    /// </summary>
    public void CastBallots(Party party, int ballots)
    {
        Votes.Cast(party, ballots, CountingSettings.SpoiledShare, m_SpoilRoll ??= new System.Random().NextDouble);
    }

    /// <summary>The player's lead in valid votes, positive while he is ahead - what an honest count of everything cast would give.</summary>
    public int CastLead => Votes.Get(PlayerParty) - Votes.Get(OpponentParty);

    /// <summary>The roll for spoiled ballots (CastBallots), made on first use.</summary>
    private Func<double> m_SpoilRoll;

    /// <summary>The cast and counted votes of both parties and the player's own part, as of now.</summary>
    public VoteSnapshot TakeVoteSnapshot()
    {
        return new VoteSnapshot(Votes.Get(PlayerParty), Votes.Get(OpponentParty), Official.Get(PlayerParty), Official.Get(OpponentParty),
            Stats.BallotsForYou, Stats.NightVotes);
    }

    /// <summary>
    /// The suspicion reached its maximum: the supervisor calls the police. The election ends
    /// at once and is lost (Result.Arrested); the end screen offers to try the day again.
    /// </summary>
    public void Arrest()
    {
        if (IsInMainMenu || IsElectionOver || m_Arrested)
        {
            return;
        }

        m_Arrested = true;

        // Caught for good: the guard's whistle (#3591).
        if (Player != null)
        {
            PoliticalShift.Sounds.Sfx.Play(PoliticalShift.Sounds.SfxSound.Caught, Player.transform.position + Vector3.up);
        }

        Clock.SetEnd(Clock.ElapsedMinutes);
    }

    public void ReturnToMainMenu()
    {
        LoadScene(m_MainMenuSceneName);
    }

    /// <summary>
    /// Whether this build can close itself (#3528). In the browser Application.Quit does
    /// nothing, so the menus hide their quit buttons there. Desktop and editor can.
    /// </summary>
    public static bool CanQuit => CanQuitOn(Application.platform);

    /// <summary>The rule behind <see cref="CanQuit"/>, for one platform.</summary>
    public static bool CanQuitOn(RuntimePlatform platform)
    {
        return platform != RuntimePlatform.WebGLPlayer;
    }

    /// <summary>Closes the game. In the editor it ends play mode instead.</summary>
    public void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    /// <summary>
    /// Stops the time, takes the input away from the player and frees the cursor.
    /// Does nothing in the main menu.
    /// </summary>
    public void PauseGame()
    {
        // The end screen has its own buttons; a pause menu over it would only get in the way.
        if (IsInMainMenu || IsElectionOver)
        {
            return;
        }

        SetPaused(true);
    }

    public void ResumeGame()
    {
        SetPaused(false);
    }

    public void TogglePause()
    {
        if (IsPaused)
        {
            ResumeGame();
        }
        else
        {
            PauseGame();
        }
    }

    /// <summary>
    /// Spawns the player on the spawn point. If a player was already spawned it is
    /// removed first, so this also works as "respawn".
    /// </summary>
    public PlayerController SpawnPlayer()
    {
        if (m_PlayerPrefab == null)
        {
            Debug.LogError($"{nameof(GameManager)}: no player prefab assigned.", this);
            return null;
        }

        if (Player != null)
        {
            Player.PauseRequested -= OnPlayerPauseRequested;
            Destroy(Player.gameObject);
        }

        Transform spawnPoint = ResolveSpawnPoint();
        Vector3 position = spawnPoint != null ? spawnPoint.position : Vector3.zero;
        // Only the yaw of the marker is used - a tilted marker must not tilt the player capsule.
        float yaw = spawnPoint != null ? spawnPoint.eulerAngles.y : 0f;

        Player = Instantiate(m_PlayerPrefab, position, Quaternion.Euler(0f, yaw, 0f));
        Player.name = m_PlayerPrefab.name;

        // The eyes of the figure chosen in the editor (#3698), not the prefab's: the camera has read
        // its home in Awake, crouching reads it in Start - after this. The capsule stays as it is.
        if (Player.Camera != null && m_CharacterCatalog != null && Player.TryGetComponent(out CharacterController capsule))
        {
            Player.Camera.SetHomeEyeHeight(PlayerCharacter.EyeHeight(m_CharacterCatalog, CharacterFor(m_CharacterCatalog), capsule.height));
        }
        Player.PauseRequested += OnPlayerPauseRequested;

        // The tool slots (the bat in slot 1) belong to this game, not to the generic player of Components.
        if (!Player.TryGetComponent(out PoliticalShift.Tools.PlayerTools _))
        {
            Player.gameObject.AddComponent<PoliticalShift.Tools.PlayerTools>();
        }

        // The player's footsteps (#3594): heard while walking, not while sneaking crouched.
        if (!Player.TryGetComponent(out PoliticalShift.Sounds.PlayerFootsteps _))
        {
            Player.gameObject.AddComponent<PoliticalShift.Sounds.PlayerFootsteps>();
        }

        // Every hint goes into the one yellow box at the bottom (#3627, ShiftHud), like the punch
        // clock's since #3576: the overlay keeps only the crosshair.
        if (Player.Interactor != null)
        {
            Player.Interactor.ShowsPromptLabel = false;
        }

        // Hits, the vignette and the knock-out of the player (#3469) - game rules as well.
        if (!Player.TryGetComponent(out PoliticalShift.Health.PlayerHealth _))
        {
            Player.gameObject.AddComponent<PoliticalShift.Health.PlayerHealth>();
        }

        return Player;
    }

    /// <summary>
    /// The CharacterAppearance seed of an outfit: DisguiseState.OwnClothes (-1) for the
    /// player's own clothes (the day seed - use GetOwnClothesSeed to get plain clothes for a
    /// catalog), otherwise the index of the costume.
    /// </summary>
    public int GetOutfitSeed(int outfit)
    {
        if (outfit < 0 || m_CostumeSeeds == null || m_CostumeSeeds.Length == 0)
        {
            return OwnClothesDaySeed;
        }

        if (outfit < m_CostumeSeeds.Length)
        {
            return m_CostumeSeeds[outfit];
        }

        // More costumes than seeds: a different, but fixed look for every extra one.
        return unchecked(m_CostumeSeeds[outfit % m_CostumeSeeds.Length] * 31 + outfit * 7919);
    }

    /// <summary>
    /// The CharacterAppearance seed of the player's own clothes today, in <paramref name="catalog"/>:
    /// a new plain look every day (no costume, no helmet, OwnClothesLook), the same all day long.
    /// </summary>
    public int GetOwnClothesSeed(PoliticalShift.Characters.CharacterPartCatalog catalog)
    {
        if (!m_HasOwnClothesSeed || m_OwnClothesCatalog != catalog)
        {
            m_OwnClothesSeed = OwnClothesLook.PlainSeed(OwnClothesDaySeed, catalog);
            m_OwnClothesCatalog = catalog;
            m_HasOwnClothesSeed = true;
        }

        return m_OwnClothesSeed;
    }

    /// <summary>The day seed of the own clothes; rolled on first use if no day has started yet (main menu, tests).</summary>
    private int OwnClothesDaySeed
    {
        get
        {
            if (!m_HasOwnClothesDaySeed)
            {
                RollOwnClothes();
            }

            return m_OwnClothesDaySeed;
        }
    }

    /// <summary>A new day: new own clothes (#3557).</summary>
    private void RollOwnClothes()
    {
        m_OwnClothesDaySeed = UnityEngine.Random.Range(int.MinValue, int.MaxValue);
        m_HasOwnClothesDaySeed = true;
        m_HasOwnClothesSeed = false;
    }

    /// <summary>
    /// Applies what the player owns from the upgrade computer (UpgradeEffects) to the
    /// running level: the number of costumes and the player's speed. Runs when a level
    /// starts and after every purchase - upgrades work at once. The booths read their
    /// time and helpers themselves (BoothSeconds, VotingBooth), the tools their bat
    /// (PlayerTools).
    /// </summary>
    public void ApplyUpgrades()
    {
        Disguise.SetCostumeCount(CostumeCount);

        if (Player != null && Player.TryGetComponent(out PlayerMovement movement))
        {
            // The shop's upgrade, times a can of cola if one is working (#3571).
            movement.SpeedMultiplier = PoliticalShift.Shop.UpgradeEffects.MoveSpeedMultiplier(Shop) * PoliticalShift.Cola.ColaEffects.MoveSpeedFactor;
        }
    }

    #endregion

    #region Private Methods

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        // An additively loaded scene is a part of the running level, not a new one.
        if (mode == LoadSceneMode.Additive)
        {
            return;
        }

        SetUpScene(scene);
    }

    private void OnPlayerPauseRequested()
    {
        // Not over the end screen, and not while the TV switches (#3688): a pause opened under
        // the switch would stand over the next picture.
        if (IsElectionOver || Hud.TvSwitch.IsBusy)
        {
            return;
        }

        if (PauseRequested != null)
        {
            PauseRequested.Invoke();
        }
        else
        {
            TogglePause();
        }
    }

    private void SetUpScene(Scene scene)
    {
        m_SceneSetUp = true;

        // A new level starts at normal speed with nothing holding the time - holds of
        // cards that died with the last scene included.
        if (!IsPaused)
        {
            Speed.Reset();
        }

        m_Result = null;

        if (scene.name == m_MainMenuSceneName)
        {
            Player = null;

            // No election in the menu: the clock waits for the next level.
            Clock.StopClock();

            // The player locked the cursor; the menu needs it back - in the browser too, even
            // if a lock asked for on the way out only arrives now (#3701).
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            BrowserPointerLock.Release();
            return;
        }

        // The manager outlives the level - a new day must not keep the disguise or the
        // votes of the last one. Money and purchases depend on how the day starts.
        Disguise.Reset();
        Confiscated.Reset();
        Votes.Reset();
        Official.Reset();
        Suspicion.Reset();
        m_Arrested = false;
        StartDay(m_NextStart);
        m_NextStart = LevelStart.NewCampaign;

        // The election day starts now: the clock at the hour this election's polling
        // station opens, the opening hours of the election (upgrades of the last run are
        // gone). Before the scene's Start, so spawner, booths and doors find the windows
        // already in their first state.
        PoliticalShift.ElectionStage stage = Stage;
        Clock.Configure(TimeSettings.ClockAt(stage.OpenHour));
        Clock.Restart();
        Schedule.Reset(TimeSettings, Clock, stage);

        SpawnPlayer();
        ApplyUpgrades();

        if (m_PauseMenuPrefab != null)
        {
            // Not kept across scenes: it dies with the level and is spawned again.
            PauseMenuController pauseMenu = Instantiate(m_PauseMenuPrefab);
            pauseMenu.name = m_PauseMenuPrefab.name;
        }

        // The HUD of the level (Capsule TV): not kept across scenes either.
        new GameObject("Election HUD").AddComponent<PoliticalShift.Hud.ElectionHud>();

        // The screens at the shift changes: the doors open, the doors are shut.
        new GameObject("Shift Screens").AddComponent<PoliticalShift.ShiftScreens.ShiftScreenCue>();

        // Collects what the end screen shows.
        new GameObject("Election Stats").AddComponent<ElectionStatsRecorder>();
    }

    /// <summary>
    /// Money, purchases and the campaign day for a level that starts the given way
    /// (LevelStart); then remembers what the day starts with and starts the stats.
    /// </summary>
    private void StartDay(LevelStart start)
    {
        // Every day - a new one, a repeated one or the first of a campaign - in other own clothes.
        RollOwnClothes();

        bool running = Campaign.Day > 0;
        if (start == LevelStart.NextDay && running)
        {
            // Money and purchases stay as the last day left them.
            Campaign.NextDay();
        }
        else if (start == LevelStart.RetryDay && running)
        {
            Campaign.RetryDay();
            Wallet.Reset(Campaign.DayStartMoney);
            Shop.Restore(Campaign.DayStartItems);
            Paper.Restore(Campaign.DayStartTray, Campaign.DayStartPocket);
            Egg.Restore(Campaign.DayStartEgg);
        }
        else
        {
            Campaign.Begin();
            Wallet.Reset(StartingMoney);
            Shop.Reset();
            Paper.Reset();
            Egg.Reset();
        }

        DrawDuel(start, running);
        Campaign.MarkDayStart(Wallet.Balance, Shop.Owned);
        Campaign.MarkDayStartPaper(Paper.Tray, Paper.Pocket);
        Campaign.MarkDayStartEgg(Egg.HasEgg);
        Stats.Reset(Wallet.Balance);

        // The election of this day, taken once: the campaign moves on while the end
        // screen is still up, the running level must not change under it (#3520).
        Election = Mathf.Max(1, Campaign.Election);
        OpponentHeadStart = Ladder.HeadStart(Election, Campaign.HeadStartAdjustment);
        FollowStageName();
    }

    /// <summary>
    /// The duel of the day and the side the player rigs it for (#3512): a new campaign draws
    /// a fresh order, a new day the next duel of it, a restart of the day keeps both. Without
    /// duels in the settings the party stays as it is.
    /// </summary>
    /// <summary>How likely the duel at <paramref name="index"/> runs when its turn comes (#3684, Duel.Chance).</summary>
    private float DuelChance(int index)
    {
        return m_Settings != null && index >= 0 && index < m_Settings.DuelCount && m_Settings.Duels[index] != null ? m_Settings.Duels[index].Chance : 1f;
    }

        private void DrawDuel(LevelStart start, bool running)
    {
        int count = m_Settings != null ? m_Settings.DuelCount : 0;
        if (count == 0)
        {
            return;
        }

        PoliticalShift.Duels.DuelRotation duels = Campaign.Duels;
        if (start == LevelStart.RetryDay && running && duels.Fits(count))
        {
            // The same day again: same duel, same side.
        }
        else if (start == LevelStart.NextDay && running)
        {
            duels.Advance(count, () => UnityEngine.Random.value, DuelChance);
        }
        else
        {
            // Every campaign opens with the same plain pair (#3624), the rest stays shuffled.
            duels.Begin(count, () => UnityEngine.Random.value, m_Settings.FirstDuel, DuelChance);
        }

        PlayerParty = duels.Target;
    }

    /// <summary>
    /// Keeps StageName up to date with the name of the running election: it arrives when
    /// the string table has loaded and comes again when the language changes.
    /// </summary>
    private void FollowStageName()
    {
        UnityEngine.Localization.LocalizedString name = Stage.Name;
        if (ReferenceEquals(m_StageNameSource, name))
        {
            return;
        }

        DropStageName();
        if (name == null || name.IsEmpty)
        {
            m_StageName = string.Empty;
            StageNameChanged?.Invoke();
            return;
        }

        m_StageNameSource = name;
        m_StageNameHandler = value =>
        {
            m_StageName = value ?? string.Empty;
            StageNameChanged?.Invoke();
        };
        name.StringChanged += m_StageNameHandler;
    }

    private void DropStageName()
    {
        if (m_StageNameSource != null && m_StageNameHandler != null)
        {
            m_StageNameSource.StringChanged -= m_StageNameHandler;
        }

        m_StageNameSource = null;
        m_StageNameHandler = null;
    }

    /// <summary>
    /// The clock has run out: the election is over. Evaluates it, pays the victory
    /// bonus, records the outcome in the campaign and brings up the end screen.
    /// </summary>
    private void OnClockFinished()
    {
        if (IsInMainMenu || IsElectionOver)
        {
            return;
        }

        // The last hour as the night left it - then whatever nobody counted is counted
        // honestly (the morning shift); the end screen shows that as a part of its own.
        RecordHour();
        PoliticalShift.Counting.CountingCentre centre = PoliticalShift.Counting.CountingCentre.Instance;
        if (centre != null)
        {
            centre.CountRest();
            Stats.RecordRest(TakeVoteSnapshot());
        }

        VoteCounter counted = centre != null ? Official : Votes;

        // The fixed prize of the election (#3520), not a share of the day's earnings.
        ElectionResult result = ElectionResult.ForPrize(counted, PlayerParty, Stage.Prize, m_Arrested);
        Stats.Bonus = result.Bonus;
        if (result.Bonus > 0)
        {
            Wallet.Add(result.Bonus);
        }

        Campaign.Record(result.Outcome);

        // The ladder: a win goes on to the next election, a loss or a tie plays this one
        // again, an arrest changes nothing but the day (#3520).
        Campaign.MoveOn(result, Ladder);
        m_Result = result;

        // The campaign is saved here, as the next day will start (#3487): leaving now -
        // main menu or closing the game - loses nothing. After an arrest the day's
        // earnings are gone, so the day it starts over with is saved instead.
        int money = m_Arrested ? Campaign.DayStartMoney : Wallet.Balance;
        System.Collections.Generic.IReadOnlyDictionary<PoliticalShift.Shop.ShopItem, int> items =
            m_Arrested ? Campaign.DayStartItems : Shop.Owned;
        PoliticalShift.Savegame.CampaignSaveData save = PoliticalShift.Savegame.CampaignSave.Create(PlayerParty, Campaign, money, items);

        // The printer's tray and the pockets go into the next day (#3631) - after an arrest as the day began.
        save.PrinterTray = m_Arrested ? Campaign.DayStartTray : Paper.Tray;
        save.Pocket = m_Arrested ? Campaign.DayStartPocket : Paper.Pocket;
        save.EggInPocket = m_Arrested ? Campaign.DayStartEgg : Egg.HasEgg;
        save.Character = CharacterFor(m_CharacterCatalog).Clone();
        PoliticalShift.Savegame.CampaignSave.Write(save);

        // A pause that is open now (debug skip from the menu) must not stay over the end screen.
        SetPaused(false);

        ElectionEnded?.Invoke(result);
        new GameObject("End Screen").AddComponent<ElectionEndScreen>();
    }

    private void LoadScene(string sceneName)
    {
        if (!Application.CanStreamedLevelBeLoaded(sceneName))
        {
            Debug.LogError($"{nameof(GameManager)}: scene '{sceneName}' can't be loaded - is it in the build settings?", this);
            return;
        }

        // Out of a level - restart, next election, main menu - the picture switches off first,
        // the way the main menu's does (#3688); it stays black over the load until the next
        // screen switches on. The main menu switches its own picture off.
        if (Application.isPlaying && !IsInMainMenu && !Hud.TvSwitch.IsBlack)
        {
            if (Hud.TvSwitch.IsSwitchingOff)
            {
                // A second click while the picture goes: the first one counts.
                return;
            }

            Hud.TvSwitch.Instance.SwitchOff(null, () => LoadNow(sceneName));
            return;
        }

        LoadNow(sceneName);
    }

    private void LoadNow(string sceneName)
    {
        // A scene loaded while paused would start with the time still stopped - and one
        // loaded while sitting still sped up (#3503). Bound for the menu, the pointer is let
        // go instead of taken again (#3701): in the browser the lock the game asks for comes
        // a moment later, and the menu would then hold it.
        m_LeavingForMenu = sceneName == m_MainMenuSceneName;
        SetPaused(false);
        m_LeavingForMenu = false;
        Speed.Reset();
        if (sceneName == m_MainMenuSceneName)
        {
            BrowserPointerLock.Release();
        }

        // Another level: the cursor stays captured on the way, so the browser keeps the
        // pointer lock the click on the button took (#3527). The menu frees it itself.
        if (Player != null)
        {
            Player.KeepCursorWhenDisabled = sceneName != m_MainMenuSceneName;
        }

        // The live backdrop of the main menu has the level loaded already (#3636): it only
        // becomes the running one, set up like a freshly loaded level.
        if (PreloadedLevel.TryEnter(sceneName, SetUpScene))
        {
            return;
        }

        SceneManager.LoadScene(sceneName);
    }

    private void SetPaused(bool paused)
    {
        if (IsPaused == paused)
        {
            return;
        }

        IsPaused = paused;

        // Held, not set to 0: sitting keeps its factor beneath the pause (GameSpeed).
        if (paused)
        {
            Speed.Hold(this);
        }
        else
        {
            Speed.Release(this);
        }

        // The game clock (and with it the day and night) holds in the pause on its own
        // through the time scale; stopping it as well keeps it held even if something
        // else touches the time scale while the menu is open.
        if (paused)
        {
            m_ClockRunningBeforePause = Clock.IsRunning;
            Clock.StopClock();
        }
        else if (m_ClockRunningBeforePause)
        {
            Clock.StartClock();
        }

        if (Player != null)
        {
            if (paused)
            {
                // Remembered instead of assumed, so resuming does not hand back input
                // that something else had taken away before. The cursor is only free
                // on purpose in focus mode (a mini game); Cursor.lockState can't be
                // asked, the editor already drops the lock on Escape.
                m_InputEnabledBeforePause = Player.InputEnabled;
                m_CursorFreeBeforePause = Player.IsCameraFocused;

                Player.InputEnabled = false;
                Player.SetCursorLocked(false);
            }
            else
            {
                Player.InputEnabled = m_InputEnabledBeforePause;
                Player.SetCursorLocked(!m_CursorFreeBeforePause && !m_LeavingForMenu);
            }
        }

        PauseChanged?.Invoke(paused);
    }

    private Transform ResolveSpawnPoint()
    {
        if (m_PlayerSpawnPoint == null)
        {
            GameObject marker = GameObject.Find(DefaultSpawnPointName);
            if (marker != null)
            {
                m_PlayerSpawnPoint = marker.transform;
            }
            else
            {
                Debug.LogWarning($"{nameof(GameManager)}: no spawn point assigned and no '{DefaultSpawnPointName}' found - spawning at the world origin.", this);
            }
        }

        return m_PlayerSpawnPoint;
    }

    #endregion
}
