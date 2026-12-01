using System;
using System.Collections.Generic;
using Hud;
using Player;
using PoliticalShift;
using PoliticalShift.EndScreen;
using PoliticalShift.Hud;
using PoliticalShift.Menus;
using PoliticalShift.Savegame;
using Settings;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Localization;
using UnityEngine.UI;

/**
 * Title screen and main menu in the CTV 24 look (#3629, concept "Titelbildschirm"; earlier
 * #3442, #3487, #3520). The menu is a broadcast of the channel: behind everything run the
 * live pictures from the polling station - clips recorded in the game scene, one camera after
 * the other with a channel cut between them (UiVideoFeed) - under the channel logo, the
 * camera's caption with a running clock, and the news ticker.
 *
 * 1. Intro: the screen stays black until the picture behind really moves - the video has
 *    played its first moments, the live scene is on air (#3688; at most PictureWaitSeconds).
 *    Then it switches on like an old TV (a white line that opens up), the title slams in,
 *    then "Press any key". A key during the intro finishes it at once; the first half second
 *    is deaf, so the click that focused the browser window does not skip it.
 * 2. Title to menu: the title glides from the middle into the top left corner and shrinks to
 *    its menu size, a red channel wipe runs over the left side and leaves the menu rows behind
 *    it, the card of the next election slides in from the right, the picture cuts to the next
 *    camera. Back from a level, the menu comes straight up - the title was seen - once the
 *    picture moves, switched on the same way (the level switched itself off, TvSwitch).
 * 3. Menu: Continue (with a savegame: its election, day and money), New Campaign (asks first
 *    when it would overwrite a savegame, then opens the character editor, #3666), Election Select (locked until the campaign is won,
 *    the chip says when), Controls, Settings, Credits, Exit (not in the browser, #3528).
 *    The pointer selects what it is over, so mouse, keyboard and gamepad always mark the
 *    same row; Esc / B goes back one step.
 * 4. Starting a level: the picture switches off (it collapses to a line and goes black),
 *    then the level loads, and the screen stays black (TvSwitch) until the level's shift
 *    screen switches on (#3688). Buttons that start a level capture the mouse in the
 *    browser with their click (#3527). The shapes of switching off and on are the ones every
 *    switch of the game uses (TvSwitchMotion).
 *
 * The backdrop is chosen when the game is built (#3636, MenuBackdrop): the recorded clips
 * (Video), or the game scene itself (Live, LiveBackdrop) - loaded behind the menu, asleep, and
 * filmed by one camera that jumps between the same six cameras; the stills stand until it has
 * loaded, and starting a level then only wakes the loaded scene. Its one big hitch - letting
 * the loaded scene in - is allowed during the switch-on, the title and the cuts.
 *
 * Everything is built in code on its own canvas, the way HUD and end screen are; the settings
 * panel stays the shared prefab on the scene's canvas, drawn above it. Texts come from the
 * "Menu" table (MenuText), only the game's name and the channel logo are the same in every
 * language.
 */
public class MainMenuController : MonoBehaviour
{
    /// <summary>One camera of the broadcast: a clip from the game scene and what it shows.</summary>
    [Serializable]
    public class Feed
    {
        [Tooltip("The clip, relative to StreamingAssets (WebM, VP8, no sound).")]
        public string File = string.Empty;

        [Tooltip("A frame of the clip: shown until the video plays, and in its place where it can't.")]
        public Texture2D Still;

        [Tooltip("Menu key of the caption, e.g. FeedCounting (\"COUNTING TABLE\").")]
        public string CaptionKey = string.Empty;

        [Tooltip("The camera number in the caption.")]
        [Min(1)]
        public int Camera = 1;

        [Tooltip("The time of day the clip was recorded at (minutes after midnight) - the caption's clock starts there.")]
        [Range(0, 1439)]
        public int ClockMinute = 480;
    }

    private enum State
    {
        Intro,
        Title,
        ToMenu,
        Menu,
        Confirm,
        Select,
        Credits,
        Controls,
        Settings,
        Character,
        Leaving,
    }

    private enum Leave
    {
        None,
        Continue,
        NewCampaign,
        Election,
        Quit,
    }

    private const float Margin = 72f;
    private const float RowHeight = 70f;
    private const float RowSpacing = 10f;

    /// <summary>The space between the game rows (continue, new, select) and the rest.</summary>
    private const float GroupGap = 26f;
    private const float ColumnWidth = 840f;

    /// <summary>Height of the news ticker at the bottom (canvas units).</summary>
    private const float TickerHeight = 42f;

    /// <summary>Where the lettering and the tagline sit inside the title block, and the block's height.</summary>
    private const float LetteringY = 0f;
    private const float TaglineY = -158f;
    private const float TitleHeight = 202f;

    /// <summary>The air between the tagline and the first menu row.</summary>
    private const float TitleToRows = 70f;
    private const float RevealWidth = 900f;
    private const float CardWidth = 680f;
    // The channel's logo is only on the title screen: in the menu the title takes the top left corner.
    private const float TitleTop = 60f;

    /// <summary>Top of the first menu row, from the top of the screen.</summary>
    private const float RowsTop = TitleTop + TitleHeight + TitleToRows;
    private const float TitleScale = 1.3f;
    private const float PageFadeSeconds = 0.18f;

    // The intro, in seconds from the start.
    private const float DeafSeconds = 0.5f;
    private const float IntroDone = 1.75f;

    // Title to menu.
    private const float ToMenuDone = 1.1f;

    // Back from a level: straight into the menu.
    private const float ReopenDone = 1.25f;

    // Into a level: the picture switches off.
    private const float LeaveDone = TvSwitchMotion.OffSeconds;

    /// <summary>The longest step the intro's animation takes in one frame - a hitch must not skip it.</summary>
    private const float IntroStep = 0.1f;

    /// <summary>The title was seen this session: the menu comes up without it (back from a level).</summary>
    private static bool s_TitleSeen;

    [SerializeField]
    private SettingsMenuController m_SettingsMenu;

    [Tooltip("The cameras of the broadcast behind the menu, in order.")]
    [SerializeField]
    private Feed[] m_Feeds = Array.Empty<Feed>();

    [Tooltip("The size the clips are encoded in.")]
    [SerializeField]
    private Vector2Int m_FeedSize = new(1280, 720);

    [Tooltip("Live backdrop (#3636): the largest size of the feed camera's picture - it renders as big as the feed is on the screen, up to this (#3652).")]
    [SerializeField]
    private Vector2Int m_LiveSize = new(640, 360);

    [Tooltip("Live backdrop (#3636): pictures the feed camera renders per second.")]
    [SerializeField, Min(1f)]
    private float m_LiveFramesPerSecond = 15f;

    [Tooltip("Live backdrop (#3663): the look of a surveillance camera the live picture is drawn with, like the videos have it (CctvFeed). Empty = the clean picture.")]
    [SerializeField]
    private Material m_LiveLook;

    [Tooltip("Live backdrop (#3663): how strong that look is - 0 the clean picture, 1 as tuned in the material.")]
    [SerializeField, Range(0f, 1f)]
    private float m_LiveLookStrength = 1f;

    private Material m_LiveLookInstance;

    [Tooltip("Menu keys of the lines of the news ticker.")]
    [SerializeField]
    private string[] m_TickerKeys = { "MenuTicker01", "MenuTicker02", "MenuTicker03", "MenuTicker04", "MenuTicker05", "MenuTicker06" };

    [Tooltip("Sorting order of the menu's canvas; the settings canvas must be above it.")]
    [SerializeField]
    private int m_SortingOrder;

    [Tooltip("#3688: the screen stays black until the picture behind moves - but no longer than this (s), in case it never does.")]
    [SerializeField, Min(0f)]
    private float m_PictureWaitSeconds = 12f;

    /// <summary>Still black, waiting for the picture behind to move (#3688).</summary>
    private bool m_WaitingForPicture;
    private float m_Waited;

    /// <summary>
    /// How long the menu's own black has to last at least (#3688): after a picture that went off
    /// (the level's, or its own) the screen is black TvSwitch.BlackSeconds in all before it comes on.
    /// </summary>
    private float m_LeastBlack;

    private readonly List<MenuRow> m_MainRows = new();
    private readonly List<MenuRow> m_SelectRows = new();
    private readonly List<Fader> m_Faders = new();
    private readonly List<(LocalizedString text, LocalizedString.ChangeHandler handler)> m_Follows = new();
    private readonly List<MenuText> m_SaveTexts = new();
    private readonly List<string> m_TickerLines = new();

    private InputAction m_CancelAction;
    private HudTexts m_Texts;
    private State m_State = State.Intro;
    private float m_T;
    private float m_LiveTime;
    private Leave m_Leave;
    private int m_LeaveElection;

    // The backdrop (#3636).
    private MenuBackdropKind m_Backdrop;
    private LiveBackdrop m_Live;
    private float m_CutWindow;

    /// <summary>
    /// The UI is built. Not kept over a script reload in play mode: the menu's helper objects
    /// don't survive one, so the menu then stands still instead of throwing every frame.
    /// </summary>
    [NonSerialized]
    private bool m_Built;

    // The savegame (#3487, #3520).
    private bool m_HasSave;
    private CampaignSaveData m_Save;
    private List<ElectionOutcome> m_Results = new();
    private int m_NextElection = 1;
    private int m_OfferedElections;
    private string m_SavedElectionName = string.Empty;

    // Built UI.
    private RectTransform m_Root;
    private RectTransform m_Picture;
    private UiVideoFeed m_Feed;
    private Image m_Flash;
    private Image m_Shade;
    private RawImage m_LeftShade;
    private CanvasGroup m_Header;
    private CanvasGroup m_Caption;
    private CanvasGroup m_Ticker;
    private Image m_LiveDot;
    private Image m_RecDot;
    private Text m_CameraChip;
    private MenuText m_CaptionText;
    private Text m_Clock;
    private NewsTicker m_News;

    private RectTransform m_Title;
    private CanvasGroup m_TitleGroup;
    private RectTransform m_TitleRow;
    private RectTransform m_Political;
    private RectTransform m_Shift;
    private CanvasGroup m_PoliticalGroup;
    private CanvasGroup m_ShiftGroup;
    private Text m_Tagline;
    private CanvasGroup m_TaglineGroup;
    private RectTransform m_Prompt;
    private CanvasGroup m_PromptGroup;

    private RectTransform m_Reveal;
    private Image m_Wipe;
    private CanvasGroup m_WipeGroup;
    private RectTransform m_MainColumn;
    private RectTransform m_SelectColumn;
    private RectTransform m_Card;
    private CanvasGroup m_Hints;

    private MenuRow m_ContinueRow;
    private MenuRow m_NewRow;
    private MenuRow m_SelectRow;
    private MenuRow m_ControlsRow;
    private MenuRow m_SettingsRow;
    private MenuRow m_CreditsRow;
    private MenuRow m_ExitRow;
    private MenuRow m_SelectBackRow;

    private CanvasGroup m_ConfirmGroup;
    private RectTransform m_ConfirmCard;
    private Button m_ConfirmCancel;
    private Button m_ConfirmStart;
    private MenuCreditsPage m_CreditsPage;
    private MenuControlsPage m_ControlsPage;
    private MenuCharacterPage m_CharacterPage;
    private Fader m_CharacterFade;

    private Fader m_MainFade;
    private Fader m_SelectFade;
    private Fader m_CardFade;
    private Fader m_TitleFade;
    private Fader m_HintsFade;
    private Fader m_ConfirmFade;
    private Fader m_CreditsFade;
    private Fader m_ControlsFade;

    private GameObject m_ReturnTo;

    /// <summary>A part of the menu that fades and slides in and out when its page changes.</summary>
    private sealed class Fader
    {
        public CanvasGroup Group;
        public RectTransform Rect;
        public Vector2 Home;
        public Vector2 Away;
        public float Value;
        public float Target;
        public bool Driven;

        public bool Shown => Target > 0.5f;
    }

    #region Unity Event Functions

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        s_TitleSeen = false;
    }

    private void Awake()
    {
        m_CancelAction = new InputAction("Cancel", InputActionType.Button);
        m_CancelAction.AddBinding("<Keyboard>/escape");
        m_CancelAction.AddBinding("<Gamepad>/buttonEast");
    }

    private void OnEnable()
    {
        m_CancelAction.performed += OnCancel;
        m_CancelAction.Enable();
        if (m_SettingsMenu != null)
        {
            m_SettingsMenu.Closed += OnSettingsClosed;
        }

        MenuBackdrop.Changed += OnBackdropChanged;
    }

    private void Start()
    {
        GameManager manager = Manager;
        MenuLook.Init(manager != null ? manager.HudSettings : null);
        m_Texts = new HudTexts();
        m_Texts.Changed += OnHudTextsChanged;
        ReadSave();
        Build();
        m_Built = true;

        m_State = s_TitleSeen ? State.Menu : State.Intro;
        m_T = 0f;
        if (s_TitleSeen)
        {
            // Back from a level: the picture switches on, the menu comes up with it.
            m_State = State.ToMenu;
            m_T = -1f;
        }

        s_TitleSeen = true;

        // The menu switches itself on (#3688): whatever black the level left behind goes, the
        // menu's own black stands in until its picture moves.
        m_WaitingForPicture = true;
        m_Waited = 0f;
        m_LeastBlack = 0f;
        if (TvSwitch.Exists)
        {
            // The level went off before it loaded the menu: the black it has had counts.
            if (m_State == State.ToMenu)
            {
                m_LeastBlack = Mathf.Max(0f, TvSwitch.BlackSeconds - TvSwitch.Instance.BlackFor);
            }

            TvSwitch.Instance.Clear();
        }

        ApplyStatic();
        m_Backdrop = MenuBackdrop.Current;
        if (m_Backdrop == MenuBackdropKind.Live)
        {
            StartLive();
        }

        m_Feed.Play(Clips(), 0);
    }

    private void OnDisable()
    {
        m_CancelAction.performed -= OnCancel;
        m_CancelAction.Disable();
        if (m_SettingsMenu != null)
        {
            m_SettingsMenu.Closed -= OnSettingsClosed;
        }

        MenuBackdrop.Changed -= OnBackdropChanged;
    }

    private void OnDestroy()
    {
        if (m_LiveLookInstance != null)
        {
            Destroy(m_LiveLookInstance);
        }

        m_CancelAction?.Dispose();
        foreach (var (text, handler) in m_Follows)
        {
            text.StringChanged -= handler;
        }

        m_Follows.Clear();
        if (m_Texts != null)
        {
            m_Texts.Changed -= OnHudTextsChanged;
            m_Texts.Dispose();
        }
    }

    private void Update()
    {
        if (!m_Built)
        {
            return;
        }

        float dt = Time.unscaledDeltaTime;
        m_LiveTime += dt;
        UpdateLive();
        UpdateBackdrop(dt);

        switch (m_State)
        {
            case State.Intro:
                if (WaitForPicture(dt))
                {
                    AnimateIntro(0f);
                    break;
                }

                m_T += Mathf.Min(dt, IntroStep);
                if (m_T >= DeafSeconds && AnyPress())
                {
                    m_T = IntroDone;
                }

                AnimateIntro(m_T);
                if (m_T >= IntroDone)
                {
                    m_State = State.Title;
                    m_T = 0f;
                }

                break;

            case State.Title:
                m_T += dt;
                AnimateIntro(IntroDone);
                PulsePrompt(m_T);
                if (AnyPress())
                {
                    m_State = State.ToMenu;
                    m_T = 0f;
                    m_Feed.CutToNext();
                }

                break;

            case State.ToMenu:
                bool reopen = m_T < 0f || m_Reopening;
                if (m_T < 0f)
                {
                    m_Reopening = true;
                    m_T = 0f;
                }

                if (reopen && WaitForPicture(dt))
                {
                    AnimateReopen(0f);
                    break;
                }

                m_T += reopen ? Mathf.Min(dt, IntroStep) : dt;
                if (m_T > 0.2f && AnyPress())
                {
                    m_T = reopen ? ReopenDone : ToMenuDone;
                }

                if (reopen)
                {
                    AnimateReopen(m_T);
                }
                else
                {
                    AnimateToMenu(m_T);
                }

                if (m_T >= (reopen ? ReopenDone : ToMenuDone))
                {
                    m_Reopening = false;
                    EnterMenu();
                }

                break;

            case State.Leaving:
                m_T += dt;
                AnimateLeave(m_T);
                if (m_T >= LeaveDone && m_Leave != Leave.None)
                {
                    Leave leave = m_Leave;
                    m_Leave = Leave.None;
                    Perform(leave);
                }

                break;

            default:
                KeepSelection();
                UpdateShade(dt);
                break;
        }

        PlaceCard();
        UpdateFaders(dt);
        UpdatePoses();
    }

    private bool m_Reopening;

    /// <summary>
    /// True while the screen is to stay black (#3688): until the picture behind moves, there
    /// is nothing left to wait for (a video that failed, stills only), or the wait is too long.
    /// </summary>
    private bool WaitForPicture(float dt)
    {
        if (!m_WaitingForPicture)
        {
            return false;
        }

        m_Waited += dt;
        if (!KeepsWaiting(m_Feed.HasMovingPicture, m_Feed.WaitsForPicture, m_Waited, m_PictureWaitSeconds, m_LeastBlack))
        {
            m_WaitingForPicture = false;
            return false;
        }

        return true;
    }

    /// <summary>
    /// The rule of WaitForPicture (#3688): black for at least <paramref name="least"/>, and on
    /// while a moving picture is coming and the wait is not too long.
    /// </summary>
    public static bool KeepsWaiting(bool moving, bool coming, float waited, float longest, float least = 0f)
    {
        return waited < least || (!moving && coming && waited < longest);
    }

    #endregion

    #region Savegame

    private static GameManager Manager => GameManager.Instance != null ? GameManager.Instance : FindFirstObjectByType<GameManager>();

    private static ElectionLadder Ladder
    {
        get
        {
            GameManager manager = Manager;
            return manager != null ? manager.Ladder : null;
        }
    }

    private static int LadderCount
    {
        get
        {
            ElectionLadder ladder = Ladder;
            return ladder != null ? ladder.Count : ElectionLadder.DefaultCount;
        }
    }

    private void ReadSave()
    {
        m_HasSave = CampaignSave.TryRead(out m_Save, out _, out List<ElectionOutcome> results);
        m_Results = results ?? new List<ElectionOutcome>();
        if (m_HasSave)
        {
            m_NextElection = m_Save.NextElection;
            m_OfferedElections = m_Save.Completed ? Mathf.Min(m_Save.HighestOrNext, LadderCount) : 0;
        }
        else
        {
            m_NextElection = 1;
            m_OfferedElections = 0;
        }
    }

    private bool CanSelectElection => m_HasSave && m_Save.Completed && m_OfferedElections > 1;

    private string Money(int amount)
    {
        return m_Texts != null && m_Texts.IsReady ? m_Texts.Money(amount) : amount.ToString("N0", HudTexts.Culture);
    }

    private static string Hours(int open, int close)
    {
        return open.ToString("00") + ":00–" + close.ToString("00") + ":00";
    }

    /// <summary>The name of the saved campaign's election, its number while the name loads.</summary>
    private string SavedElectionName => string.IsNullOrEmpty(m_SavedElectionName) ? m_NextElection.ToString() : m_SavedElectionName;

    private void OnHudTextsChanged()
    {
        RefreshSaveTexts();
    }

    private void RefreshSaveTexts()
    {
        foreach (MenuText text in m_SaveTexts)
        {
            if (text != null)
            {
                text.Refresh();
            }
        }
    }

    /// <summary>Keeps up with a localized string of another table (the ladder's names).</summary>
    private void Follow(LocalizedString text, Action<string> apply)
    {
        if (text == null || text.IsEmpty)
        {
            return;
        }

        LocalizedString.ChangeHandler handler = value => apply(value ?? string.Empty);
        text.StringChanged += handler;
        m_Follows.Add((text, handler));
    }

    #endregion

    #region Building

    private List<UiVideoFeed.Clip> Clips()
    {
        var clips = new List<UiVideoFeed.Clip>();
        foreach (Feed feed in m_Feeds)
        {
            if (feed == null)
            {
                continue;
            }

            // The live backdrop has no videos: they are not even in its build.
            string url = m_Backdrop == MenuBackdropKind.Live || string.IsNullOrEmpty(feed.File)
                ? string.Empty
                : System.IO.Path.Combine(Application.streamingAssetsPath, feed.File);
            clips.Add(new UiVideoFeed.Clip { Url = url, Poster = feed.Still, StillSeconds = 7f });
        }

        return clips;
    }

    private void Build()
    {
        Canvas canvas = HudUi.Canvas("Main Menu Screen", m_SortingOrder, null, true);
        m_Root = (RectTransform)canvas.transform;

        Image black = HudUi.Image("Black", m_Root, Color.black);
        black.raycastTarget = true;
        HudUi.Fill(black.rectTransform);

        BuildPicture();
        BuildHeader();
        BuildTicker();
        BuildTitle();
        BuildPrompt();
        BuildMenu();
        BuildCard();
        BuildHints();
        if (CanSelectElection)
        {
            BuildElectionSelect();
        }

        m_CreditsPage = MenuCreditsPage.Build(m_Root);
        m_CreditsFade = AddFader(m_CreditsPage.Group, new Vector2(60f, 0f));
        m_ControlsPage = MenuControlsPage.Build(m_Root, PauseMenuController.ControlRows);
        m_ControlsFade = AddFader(m_ControlsPage.Group, new Vector2(60f, 0f));
        m_CreditsPage.Back.onClick.AddListener(ClosePage);
        m_ControlsPage.Back.onClick.AddListener(ClosePage);

        if (m_HasSave)
        {
            BuildConfirm();
        }

        Wire();
    }

    private void BuildPicture()
    {
        m_Picture = HudUi.Rect("Picture", m_Root);
        HudUi.Fill(m_Picture);

        m_Feed = m_Picture.gameObject.AddComponent<UiVideoFeed>();
        m_Feed.Build(m_Picture, m_FeedSize);
        m_Feed.ClipStarted += OnClipStarted;

        var lines = new GameObject("Scanlines", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        lines.transform.SetParent(m_Picture, false);
        lines.texture = MenuLook.Scanlines();
        lines.color = new Color(1f, 1f, 1f, 0.07f);
        lines.raycastTarget = false;
        HudUi.Fill(lines.rectTransform);
        lines.uvRect = new Rect(0f, 0f, 1f, HudUi.ReferenceResolution.y / 4f);

        var vignette = new GameObject("Vignette", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        vignette.transform.SetParent(m_Picture, false);
        vignette.texture = HudUi.Vignette;
        vignette.color = new Color(0f, 0f, 0f, 0.7f);
        vignette.raycastTarget = false;
        HudUi.Fill(vignette.rectTransform);

        m_Shade = HudUi.Image("Shade", m_Picture, new Color(0.02f, 0.03f, 0.06f, 0.3f));
        HudUi.Fill(m_Shade.rectTransform);

        m_LeftShade = new GameObject("Left Shade", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        m_LeftShade.transform.SetParent(m_Picture, false);
        m_LeftShade.texture = MenuLook.HorizontalGradient(0.94f, 0f, 0.38f);
        m_LeftShade.color = new Color(MenuLook.Ground.r, MenuLook.Ground.g, MenuLook.Ground.b, 0f);
        m_LeftShade.raycastTarget = false;
        RectTransform left = m_LeftShade.rectTransform;
        left.anchorMin = new Vector2(0f, 0f);
        left.anchorMax = new Vector2(0.78f, 1f);
        left.offsetMin = left.offsetMax = Vector2.zero;

        var bottom = new GameObject("Bottom Shade", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        bottom.transform.SetParent(m_Picture, false);
        bottom.texture = MenuLook.VerticalGradient(0.85f, 0f);
        bottom.color = MenuLook.Ground;
        bottom.raycastTarget = false;
        RectTransform bottomRect = bottom.rectTransform;
        bottomRect.anchorMin = new Vector2(0f, 0f);
        bottomRect.anchorMax = new Vector2(1f, 0f);
        bottomRect.pivot = new Vector2(0.5f, 0f);
        bottomRect.sizeDelta = new Vector2(0f, 300f);

        var top = new GameObject("Top Shade", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        top.transform.SetParent(m_Picture, false);
        top.texture = MenuLook.VerticalGradient(0f, 0.7f);
        top.color = MenuLook.Ground;
        top.raycastTarget = false;
        RectTransform topRect = top.rectTransform;
        topRect.anchorMin = new Vector2(0f, 1f);
        topRect.anchorMax = new Vector2(1f, 1f);
        topRect.pivot = new Vector2(0.5f, 1f);
        topRect.sizeDelta = new Vector2(0f, 200f);

        // The white of the TV switching on and off.
        m_Flash = HudUi.Image("Flash", m_Picture, Color.white);
        HudUi.Fill(m_Flash.rectTransform);
    }

    private void BuildHeader()
    {
        RectTransform header = HudUi.Rect("Header", m_Root);
        header.anchorMin = new Vector2(0f, 1f);
        header.anchorMax = new Vector2(1f, 1f);
        header.pivot = new Vector2(0.5f, 1f);
        header.sizeDelta = new Vector2(0f, 52f);
        header.anchoredPosition = new Vector2(0f, -48f);
        m_Header = header.gameObject.AddComponent<CanvasGroup>();

        HorizontalLayoutGroup brand = HudUi.Row("Brand", header, 18f, null, null, true, TextAnchor.MiddleLeft);
        brand.childForceExpandHeight = false;
        HudUi.Place((RectTransform)brand.transform, new Vector2(0f, 0.5f), new Vector2(Margin, 0f), new Vector2(0f, 52f));
        MenuLook.Logo(brand.transform, 50f, 33);
        m_LiveDot = Dot(brand.transform, "Live", HudColors.Danger, 15f);
        Text live = MenuLook.Text("Live Text", brand.transform, MenuLook.Bold, 26, MenuLook.TextMuted);
        MenuText.Bind(live, "MenuLive", MenuText.Upper);

        // The camera on air, top right: REC, its number, what it shows, the clock.
        RectTransform caption = HudUi.Rect("Caption", m_Root);
        caption.anchorMin = caption.anchorMax = caption.pivot = new Vector2(1f, 1f);
        caption.anchoredPosition = new Vector2(-Margin, -48f);
        caption.sizeDelta = new Vector2(0f, 52f);
        m_Caption = caption.gameObject.AddComponent<CanvasGroup>();
        HorizontalLayoutGroup row = HudUi.Row("Row", caption, 14f, null, null, true, TextAnchor.MiddleRight);
        row.childForceExpandHeight = false;
        HudUi.Place((RectTransform)row.transform, new Vector2(1f, 0.5f), Vector2.zero, new Vector2(0f, 52f));
        m_RecDot = Dot(row.transform, "Rec", HudColors.Danger, 15f);
        Text rec = MenuLook.Text("Rec Text", row.transform, MenuLook.Heavy, 24, HudColors.White);
        rec.text = "REC";
        m_CameraChip = MenuLook.Chip("Camera", row.transform, MenuLook.Heavy, 24, HudColors.Ink, HudColors.Paper, 12, 3);
        Text where = MenuLook.Text("Where", row.transform, MenuLook.Bold, 26, HudColors.White);
        m_CaptionText = MenuText.Bind(where, "FeedCounting", MenuText.Upper);
        m_Clock = MenuLook.Text("Clock", row.transform, MenuLook.Bold, 26, MenuLook.TextMuted);
        m_Clock.gameObject.AddComponent<LayoutElement>().preferredWidth = 96f;
    }

    private void BuildTicker()
    {
        HorizontalLayoutGroup band = HudUi.Row("Ticker", m_Root, 0f, null, MenuLook.Bar, false);
        var rect = (RectTransform)band.transform;
        rect.anchorMin = new Vector2(0f, 0f);
        rect.anchorMax = new Vector2(1f, 0f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.sizeDelta = new Vector2(0f, TickerHeight);
        rect.anchoredPosition = Vector2.zero;
        band.childForceExpandWidth = false;
        m_Ticker = band.gameObject.AddComponent<CanvasGroup>();

        Text label = HudUi.Chip("Label", band.transform, MenuLook.Heavy, 19, HudColors.Ink, HudColors.Yellow, 16);
        MenuText.Bind(label, "MenuTickerLabel", MenuText.Upper);
        RectTransform view = HudUi.Rect("View", band.transform);
        view.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
        m_News = view.gameObject.AddComponent<NewsTicker>();
        m_News.Build(MenuLook.Bold, 20, HudColors.Paper);
        GameManager manager = Manager;
        m_News.Speed = manager != null ? manager.HudSettings.TickerSpeed : 115f;

        m_TickerLines.Clear();
        for (int i = 0; i < m_TickerKeys.Length; i++)
        {
            int index = i;
            m_TickerLines.Add(string.Empty);
            Follow(new LocalizedString(MenuText.Table, m_TickerKeys[i]), value =>
            {
                m_TickerLines[index] = value;
                RefreshTicker();
            });
        }
    }

    private void RefreshTicker()
    {
        string separator = "   <color=" + HudColors.Hex(HudColors.Red) + ">+++</color>   ";
        var parts = new List<string>();
        foreach (string line in m_TickerLines)
        {
            if (!string.IsNullOrEmpty(line))
            {
                parts.Add(line);
            }
        }

        if (parts.Count > 0)
        {
            m_News.SetContent("   " + string.Join(separator, parts) + separator);
        }
    }

    private void BuildTitle()
    {
        m_Title = HudUi.Rect("Title", m_Root);
        m_Title.anchorMin = m_Title.anchorMax = m_Title.pivot = new Vector2(0f, 1f);
        m_TitleGroup = m_Title.gameObject.AddComponent<CanvasGroup>();
        m_TitleGroup.blocksRaycasts = false;

        // POLITICAL white in the channel's red box, SHIFT black in a paper box beside it - the
        // colours of the CTV 24 logo and of the itch.io cover (#3688, measured from the cover:
        // #F3F1EA paper, #111111 ink).
        HorizontalLayoutGroup row = HudUi.Row("Lettering", m_Title, 26f, null, null, true, TextAnchor.MiddleLeft);
        row.childForceExpandHeight = false;
        m_TitleRow = (RectTransform)row.transform;
        m_TitleRow.anchorMin = m_TitleRow.anchorMax = m_TitleRow.pivot = new Vector2(0f, 1f);
        m_TitleRow.anchoredPosition = new Vector2(0f, LetteringY);
        m_TitleRow.sizeDelta = new Vector2(0f, 136f);

        m_Political = Word(row.transform, "POLITICAL", HudColors.Red, HudColors.White, true, out m_PoliticalGroup);
        m_Shift = Word(row.transform, "SHIFT", HudColors.Paper, HudColors.Ink, true, out m_ShiftGroup);

        m_Tagline = MenuLook.Text("Tagline", m_Title, MenuLook.Body, 34, MenuLook.TextSoft);
        RectTransform tagline = m_Tagline.rectTransform;
        tagline.anchorMin = tagline.anchorMax = tagline.pivot = new Vector2(0f, 1f);
        tagline.anchoredPosition = new Vector2(2f, TaglineY);
        tagline.sizeDelta = new Vector2(1100f, 44f);
        MenuText.Bind(m_Tagline, "MenuTagline");
        m_TaglineGroup = m_Tagline.gameObject.AddComponent<CanvasGroup>();
        Shade(m_Tagline);

        m_TitleFade = AddFader(m_TitleGroup, new Vector2(-40f, 0f));
        m_TitleFade.Driven = true;
    }

    /// <summary>One word of the title: a box that keeps its centre, so it can slam in from a bigger size.</summary>
    private static RectTransform Word(Transform parent, string word, Color background, Color ink, bool box, out CanvasGroup group)
    {
        RectTransform holder = HudUi.Rect(word, parent);
        Text measure = HudUi.Text("Text", holder, MenuLook.Heavy, 124, ink, TextAnchor.MiddleCenter);
        measure.text = word;
        float width = measure.preferredWidth + (box ? 56f : 0f);
        var size = holder.gameObject.AddComponent<LayoutElement>();
        size.preferredWidth = size.minWidth = width;
        size.preferredHeight = size.minHeight = 136f;

        RectTransform face = HudUi.Rect("Face", holder);
        HudUi.Fill(face);
        face.pivot = new Vector2(0.5f, 0.5f);
        group = face.gameObject.AddComponent<CanvasGroup>();
        if (box)
        {
            Image back = HudUi.Image("Box", face, background);
            HudUi.Fill(back.rectTransform);
        }

        measure.rectTransform.SetParent(face, false);
        HudUi.Fill(measure.rectTransform);
        if (!box)
        {
            // Over a bright picture the bare word needs a little shadow; the boxed one has its box.
            Shade(measure);
        }

        // Barlow's capitals sit low in the line: lift them into the middle of the box.
        measure.rectTransform.anchoredPosition = new Vector2(0f, 6f);
        return face;
    }

    private void BuildPrompt()
    {
        Text prompt = MenuLook.Chip("Prompt", m_Root, MenuLook.Heavy, 32, HudColors.Ink, HudColors.Yellow, 26, 8);
        MenuText.Bind(prompt, "TitlePrompt", MenuText.Upper);
        m_Prompt = (RectTransform)prompt.transform.parent;
        m_Prompt.anchorMin = m_Prompt.anchorMax = new Vector2(0.5f, 1f);
        m_Prompt.pivot = new Vector2(0.5f, 1f);
        m_PromptGroup = m_Prompt.gameObject.AddComponent<CanvasGroup>();
        m_PromptGroup.blocksRaycasts = false;
    }

    private void BuildMenu()
    {
        m_Reveal = HudUi.Rect("Reveal", m_Root);
        m_Reveal.anchorMin = m_Reveal.anchorMax = m_Reveal.pivot = new Vector2(0f, 1f);
        m_Reveal.anchoredPosition = new Vector2(Margin - 20f, -(RowsTop - 20f));
        m_Reveal.sizeDelta = new Vector2(RevealWidth, 760f);
        m_Reveal.gameObject.AddComponent<RectMask2D>();

        m_MainColumn = Column("Main Rows", m_Reveal);
        m_MainFade = AddFader(m_MainColumn.gameObject.AddComponent<CanvasGroup>(), new Vector2(-50f, 0f));

        if (m_HasSave)
        {
            m_ContinueRow = AddRow(m_MainColumn, m_MainRows, "Continue", "MenuContinue");
            m_SaveTexts.Add(MenuText.Bind(m_ContinueRow.Detail, "MenuContinueDetail",
                value => MenuText.Fill(value, SavedElectionName, m_Save.NextDay, Money(m_Save.Money))));
            m_ContinueRow.gameObject.AddComponent<PointerLockButton>();
            Follow(Ladder != null ? Ladder.Stage(m_NextElection).Name : null, value =>
            {
                m_SavedElectionName = value;
                RefreshSaveTexts();
            });
        }

        m_NewRow = AddRow(m_MainColumn, m_MainRows, "New Campaign", "MenuNewCampaign");
        if (m_HasSave)
        {
            MenuText.Bind(m_NewRow.Detail, "MenuAsksFirst");
        }

        // New Campaign leads into the character editor (#3666); its start button captures the mouse (#3527).

        m_SelectRow = AddRow(m_MainColumn, m_MainRows, "Election Select", "ElectionSelect");
        if (CanSelectElection)
        {
            MenuText.Bind(m_SelectRow.Detail, "MenuElectionsReached", value => MenuText.Fill(value, m_OfferedElections));
        }
        else
        {
            MenuText.Bind(m_SelectRow.LockText, "MenuLockedAfter", value => MenuText.Upper(MenuText.Fill(value, LadderCount)));
            m_SelectRow.Locked = true;
        }

        Gap(m_MainColumn, GroupGap);
        m_ControlsRow = AddRow(m_MainColumn, m_MainRows, "Controls", "ControlsButtonText");
        m_SettingsRow = AddRow(m_MainColumn, m_MainRows, "Settings", "SettingsButtonText");
        m_CreditsRow = AddRow(m_MainColumn, m_MainRows, "Credits", "MenuCredits");
        if (GameManager.CanQuit)
        {
            m_ExitRow = AddRow(m_MainColumn, m_MainRows, "Exit", "ExitButtonText");
        }

        // The channel wipe that leaves the rows behind it on the way in.
        m_Wipe = HudUi.Image("Wipe", m_Root, HudColors.Red);
        RectTransform wipe = m_Wipe.rectTransform;
        wipe.anchorMin = wipe.anchorMax = new Vector2(0f, 1f);
        wipe.pivot = new Vector2(1f, 1f);
        wipe.sizeDelta = new Vector2(46f, 700f);
        Image edge = HudUi.Image("Edge", wipe, HudColors.Yellow);
        RectTransform edgeRect = edge.rectTransform;
        edgeRect.anchorMin = new Vector2(1f, 0f);
        edgeRect.anchorMax = new Vector2(1f, 1f);
        edgeRect.pivot = new Vector2(1f, 0.5f);
        edgeRect.sizeDelta = new Vector2(8f, 0f);
        m_WipeGroup = m_Wipe.gameObject.AddComponent<CanvasGroup>();
        m_WipeGroup.blocksRaycasts = false;
        m_Wipe.gameObject.SetActive(false);
    }

    private static RectTransform Column(string name, RectTransform parent)
    {
        RectTransform column = HudUi.Rect(name, parent);
        column.anchorMin = column.anchorMax = column.pivot = new Vector2(0f, 1f);
        column.anchoredPosition = new Vector2(20f, -20f);
        column.sizeDelta = new Vector2(ColumnWidth, 0f);
        VerticalLayoutGroup layout = column.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.spacing = RowSpacing;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        layout.childAlignment = TextAnchor.UpperLeft;
        var fitter = column.gameObject.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        return column;
    }

    private static MenuRow AddRow(RectTransform column, List<MenuRow> rows, string name, string key)
    {
        MenuRow row = Row(column, name);
        MenuText.Bind(row.Label, key, MenuText.Upper);
        rows.Add(row);
        return row;
    }

    /// <summary>
    /// A row in a holder: the layout places the holder, the row inside can slide sideways
    /// for the way in without the layout putting it back.
    /// </summary>
    private static MenuRow Row(RectTransform column, string name)
    {
        RectTransform holder = HudUi.Rect(name + " Slot", column);
        var size = holder.gameObject.AddComponent<LayoutElement>();
        size.preferredHeight = size.minHeight = RowHeight;
        size.flexibleWidth = 1f;
        MenuRow row = MenuRow.Create(name, holder, RowHeight);
        HudUi.Fill((RectTransform)row.transform);
        return row;
    }

    private static void Gap(RectTransform column, float height)
    {
        RectTransform gap = HudUi.Rect("Gap", column);
        gap.gameObject.AddComponent<LayoutElement>().preferredHeight = height;
    }

    /// <summary>The next election, bottom right: its name, the prize, the hours, the opponent's head start.</summary>
    private void BuildCard()
    {
        VerticalLayoutGroup card = HudUi.Column("Next Election", m_Root, 10f, new RectOffset(30, 30, 24, 26), MenuLook.Row);
        card.childForceExpandWidth = false;
        m_Card = (RectTransform)card.transform;
        m_Card.anchorMin = m_Card.anchorMax = m_Card.pivot = new Vector2(1f, 0f);
        m_Card.sizeDelta = new Vector2(CardWidth, 0f);
        m_Card.anchoredPosition = new Vector2(-Margin, CardBottom);
        MenuLook.Frame("Border", m_Card, MenuLook.Border, 1.5f);
        m_CardFade = AddFader(m_Card.gameObject.AddComponent<CanvasGroup>(), new Vector2(70f, 0f));
        m_CardFade.Driven = true;

        ElectionLadder ladder = Ladder;
        ElectionStage stage = ladder != null ? ladder.Stage(m_NextElection) : new ElectionStage();
        int headStart = ladder != null ? ladder.HeadStart(m_NextElection, m_HasSave ? m_Save.HeadStartAdjustment : 0) : stage.OpponentHeadStart;

        Text kicker = MenuLook.Text("Kicker", card.transform, MenuLook.Heavy, 22, MenuLook.TextMuted);
        if (m_HasSave)
        {
            m_SaveTexts.Add(MenuText.Bind(kicker, "MenuNextUp", value => MenuText.Upper(MenuText.Fill(value, m_Save.NextDay, m_NextElection, LadderCount))));
        }
        else
        {
            m_SaveTexts.Add(MenuText.Bind(kicker, "MenuFirstElection", value => MenuText.Upper(MenuText.Fill(value, m_NextElection, LadderCount))));
        }

        Text name = MenuLook.Text("Name", card.transform, MenuLook.Heavy, 54, HudColors.White);
        name.text = m_NextElection.ToString();
        if (!stage.Name.IsEmpty)
        {
            MenuText.Bind(name, stage.Name, MenuText.Upper);
        }

        HorizontalLayoutGroup stats = HudUi.Row("Stats", card.transform, 30f, null, null, true, TextAnchor.MiddleLeft);
        stats.childForceExpandHeight = false;
        Stat(stats.transform, "Prize", "MenuPrize", HudColors.GreenText, () => Money(stage.Prize));
        Stat(stats.transform, "Hours", "MenuOpen", HudColors.White, () => Hours(stage.OpenHour, stage.CloseHour));
        if (headStart > 0)
        {
            Stat(stats.transform, "Head Start", "MenuHeadStart", HudColors.Amber, () => "+" + headStart);
        }

        if (m_HasSave)
        {
            // The campaign so far: one dot per day, green won, grey lost, amber tie - and the money.
            HorizontalLayoutGroup campaign = HudUi.Row("Campaign", card.transform, 10f, new RectOffset(0, 0, 8, 0), null, true, TextAnchor.MiddleLeft);
            campaign.childForceExpandHeight = false;
            Text label = MenuLook.Text("Label", campaign.transform, MenuLook.Heavy, 22, MenuLook.TextMuted);
            MenuText.Bind(label, "MenuCampaign", MenuText.Upper);
            int first = Mathf.Max(0, m_Results.Count - 12);
            for (int i = first; i < m_Results.Count; i++)
            {
                Color color = m_Results[i] switch
                {
                    ElectionOutcome.Won => HudColors.GreenText,
                    ElectionOutcome.Lost => HudColors.ClosedDot,
                    _ => HudColors.Amber,
                };
                Dot(campaign.transform, "Day " + (i + 1), color, 16f);
            }

            Spacer(campaign.transform, 14f);
            Text cash = MenuLook.Text("Cash", campaign.transform, MenuLook.Heavy, 30, HudColors.White);
            m_SaveTexts.Add(MenuText.Bind(cash, "MenuCash", value => MenuText.Fill(value, Money(m_Save.Money))));
        }
    }

    private void Stat(Transform parent, string name, string key, Color color, Func<string> value)
    {
        Text text = MenuLook.Text(name, parent, MenuLook.Bold, 26, MenuLook.TextSoft);
        string hex = HudColors.Hex(color);
        m_SaveTexts.Add(MenuText.Bind(text, key, format => MenuText.Fill(format, "<color=" + hex + ">" + value() + "</color>")));
    }

    private void BuildHints()
    {
        HorizontalLayoutGroup hints = HudUi.Row("Hints", m_Root, 10f, null, null, true, TextAnchor.MiddleLeft);
        hints.childForceExpandHeight = false;
        var rect = (RectTransform)hints.transform;
        HudUi.Place(rect, new Vector2(0f, 0f), new Vector2(Margin, TickerHeight + 20f), new Vector2(0f, 36f));
        m_Hints = hints.gameObject.AddComponent<CanvasGroup>();
        m_Hints.blocksRaycasts = false;
        m_HintsFade = AddFader(m_Hints, Vector2.zero);
        m_HintsFade.Driven = true;

        Hint(hints.transform, new[] { "↑", "↓" }, "MenuHintSelect");
        Spacer(hints.transform, 18f);
        Hint(hints.transform, new[] { "ENTER" }, "MenuHintConfirm");
        Spacer(hints.transform, 18f);
        Hint(hints.transform, new[] { "ESC" }, "MenuHintBack");
    }

    private static void Hint(Transform parent, string[] keys, string key)
    {
        foreach (string cap in keys)
        {
            MenuLook.Keycap(parent, 20, 34f).text = cap;
        }

        Text label = MenuLook.Text("Label", parent, MenuLook.Heavy, 22, MenuLook.TextFaint);
        MenuText.Bind(label, key, MenuText.Upper);
    }

    private void BuildElectionSelect()
    {
        m_SelectColumn = Column("Election Rows", m_Reveal);
        m_SelectFade = AddFader(m_SelectColumn.gameObject.AddComponent<CanvasGroup>(), new Vector2(50f, 0f));

        HorizontalLayoutGroup head = HudUi.Row("Head", m_SelectColumn, 14f, new RectOffset(0, 0, 0, 6), null, false, TextAnchor.MiddleLeft);
        head.childForceExpandHeight = false;
        Text chip = MenuLook.Chip("Kicker", head.transform, MenuLook.Heavy, 22, HudColors.Ink, HudColors.Amber, 14, 4);
        MenuText.Bind(chip, "ElectionSelect", MenuText.Upper);
        Text question = MenuLook.Text("Question", head.transform, MenuLook.Bold, 26, MenuLook.TextSoft);
        MenuText.Bind(question, "ElectionSelectTitle");

        ElectionLadder ladder = Ladder;
        for (int election = 1; election <= m_OfferedElections; election++)
        {
            int number = election;
            ElectionStage stage = ladder != null ? ladder.Stage(election) : new ElectionStage();
            MenuRow row = Row(m_SelectColumn, "Election " + election);
            row.Label.text = election.ToString();
            if (!stage.Name.IsEmpty)
            {
                MenuText.Bind(row.Label, stage.Name, MenuText.Upper);
            }

            m_SaveTexts.Add(MenuText.Bind(row.Detail, "MenuElectionDetail",
                value => MenuText.Fill(value, Money(stage.Prize), Hours(stage.OpenHour, stage.CloseHour))));
            row.Button.onClick.AddListener(() => LeaveFor(Leave.Election, number));
            row.gameObject.AddComponent<PointerLockButton>();
            m_SelectRows.Add(row);
        }

        Gap(m_SelectColumn, GroupGap);
        m_SelectBackRow = Row(m_SelectColumn, "Back");
        MenuText.Bind(m_SelectBackRow.Label, "ElectionSelectBack", MenuText.Upper);
        m_SelectBackRow.Detail.text = "ESC";
        m_SelectBackRow.Button.onClick.AddListener(CloseElectionSelect);
        m_SelectRows.Add(m_SelectBackRow);
        Link(m_SelectRows);
        m_SelectFade.Value = m_SelectFade.Target = 0f;
    }

    /// <summary>The question before a new campaign overwrites the savegame: a paper card, Cancel selected.</summary>
    private void BuildConfirm()
    {
        RectTransform overlay = HudUi.Rect("Confirm", m_Root);
        HudUi.Fill(overlay);
        m_ConfirmGroup = overlay.gameObject.AddComponent<CanvasGroup>();
        Image dim = HudUi.Image("Dim", overlay, new Color(0.02f, 0.03f, 0.05f, 0.66f));
        dim.raycastTarget = true;
        HudUi.Fill(dim.rectTransform);

        VerticalLayoutGroup card = HudUi.Column("Card", overlay, 24f, new RectOffset(56, 56, 50, 46), HudColors.Paper);
        card.childForceExpandWidth = true;
        m_ConfirmCard = (RectTransform)card.transform;
        m_ConfirmCard.anchorMin = m_ConfirmCard.anchorMax = m_ConfirmCard.pivot = new Vector2(0.5f, 0.5f);
        m_ConfirmCard.sizeDelta = new Vector2(940f, 0f);
        m_ConfirmCard.anchoredPosition = new Vector2(0f, 20f);
        m_ConfirmFade = AddFader(m_ConfirmGroup, Vector2.zero);
        m_ConfirmFade.Rect = m_ConfirmCard;
        m_ConfirmFade.Home = m_ConfirmCard.anchoredPosition;
        m_ConfirmFade.Away = m_ConfirmCard.anchoredPosition + new Vector2(0f, -30f);

        HorizontalLayoutGroup chipRow = HudUi.Row("Warning", card.transform, 0f, null, null, false, TextAnchor.MiddleLeft);
        chipRow.childForceExpandHeight = false;
        Text chip = MenuLook.Chip("Chip", chipRow.transform, MenuLook.Heavy, 22, HudColors.White, HudColors.Red, 16, 5);
        MenuText.Bind(chip, "ConfirmWarning", MenuText.Upper);

        Text question = MenuLook.Paragraph("Question", card.transform, MenuLook.Heavy, 74, HudColors.Ink, 0.95f);
        MenuText.Bind(question, "ConfirmNewTitle");

        Point(card.transform, "1", HudColors.Ink, "ConfirmNewPoint1",
            value => MenuText.Fill(value, SavedElectionName, m_Save.NextDay, Money(m_Save.Money)));
        Point(card.transform, "2", HudColors.Ink, "ConfirmNewPoint2", null);

        Image rule = HudUi.Image("Rule", card.transform, HudColors.Ink);
        rule.gameObject.AddComponent<LayoutElement>().preferredHeight = 3f;

        HorizontalLayoutGroup buttons = HudUi.Row("Buttons", card.transform, 18f, null, null, false, TextAnchor.MiddleCenter);
        buttons.childForceExpandWidth = true;
        buttons.childForceExpandHeight = true;
        buttons.gameObject.AddComponent<LayoutElement>().preferredHeight = 86f;
        m_ConfirmCancel = CardButton(buttons.transform, "Cancel", "NewCampaignCancel", HudColors.Yellow, HudColors.Ink, "ESC");
        m_ConfirmStart = CardButton(buttons.transform, "Start", "NewCampaignConfirm", HudColors.Red, HudColors.White, null);
        m_ConfirmCancel.onClick.AddListener(CloseConfirm);
        m_ConfirmStart.onClick.AddListener(OpenCharacter);

        Navigation cancel = m_ConfirmCancel.navigation;
        cancel.mode = Navigation.Mode.Explicit;
        cancel.selectOnRight = m_ConfirmStart;
        m_ConfirmCancel.navigation = cancel;
        Navigation start = m_ConfirmStart.navigation;
        start.mode = Navigation.Mode.Explicit;
        start.selectOnLeft = m_ConfirmCancel;
        m_ConfirmStart.navigation = start;
    }

    private void Point(Transform parent, string number, Color mark, string key, Func<string, string> format)
    {
        HorizontalLayoutGroup row = HudUi.Row("Point " + number, parent, 18f, null, null, false, TextAnchor.UpperLeft);
        row.childForceExpandHeight = false;
        Image box = HudUi.Image("Number", row.transform, mark);
        var size = box.gameObject.AddComponent<LayoutElement>();
        size.preferredWidth = size.minWidth = 52f;
        size.preferredHeight = size.minHeight = 52f;
        Text digit = MenuLook.Text("Digit", box.transform, MenuLook.Heavy, 30, HudColors.White, TextAnchor.MiddleCenter);
        HudUi.Fill(digit.rectTransform);
        digit.text = number;
        Text text = MenuLook.Paragraph("Text", row.transform, MenuLook.Body, 32, HudColors.Ink, 1.02f);
        MenuText binding = MenuText.Bind(text, key, format);
        if (format != null)
        {
            m_SaveTexts.Add(binding);
        }
    }

    private static Button CardButton(Transform parent, string name, string key, Color background, Color ink, string keycap)
    {
        return MenuLook.CardButton(parent, name, key, background, ink, keycap, out _);
    }

    /// <summary>A soft drop shadow, for text that stands on the moving picture without a box.</summary>
    private static void Shade(Text text)
    {
        var shadow = text.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.55f);
        shadow.effectDistance = new Vector2(2f, -3f);
    }

    private static Image Dot(Transform parent, string name, Color color, float size)
    {
        Image dot = HudUi.Image(name, parent, color, HudUi.Circle);
        var layout = dot.gameObject.AddComponent<LayoutElement>();
        layout.preferredWidth = layout.preferredHeight = size;
        layout.minWidth = layout.minHeight = size;
        return dot;
    }

    private static void Spacer(Transform parent, float width)
    {
        RectTransform spacer = HudUi.Rect("Spacer", parent);
        spacer.gameObject.AddComponent<LayoutElement>().preferredWidth = width;
    }

    private Fader AddFader(CanvasGroup group, Vector2 away)
    {
        var rect = (RectTransform)group.transform;
        var fader = new Fader
        {
            Group = group,
            Rect = rect,
            Home = rect.anchoredPosition,
            Away = rect.anchoredPosition + away,
        };
        group.alpha = 0f;
        group.interactable = false;
        group.blocksRaycasts = false;
        m_Faders.Add(fader);
        return fader;
    }

    private void Wire()
    {
        m_ContinueRow?.Button.onClick.AddListener(() => LeaveFor(Leave.Continue, 0));
        m_NewRow.Button.onClick.AddListener(OnNewCampaignClicked);
        m_SelectRow.Button.onClick.AddListener(OpenElectionSelect);
        m_ControlsRow.Button.onClick.AddListener(() => OpenPage(State.Controls));
        m_SettingsRow.Button.onClick.AddListener(OpenSettings);
        m_CreditsRow.Button.onClick.AddListener(() => OpenPage(State.Credits));
        m_ExitRow?.Button.onClick.AddListener(() => LeaveFor(Leave.Quit, 0));
        Link(m_MainRows);
    }

    /// <summary>Up and down through the rows that can be pressed, round at the ends.</summary>
    private static void Link(List<MenuRow> rows)
    {
        var open = rows.FindAll(row => !row.Locked);
        for (int i = 0; i < open.Count; i++)
        {
            Navigation nav = open[i].Button.navigation;
            nav.mode = Navigation.Mode.Explicit;
            nav.selectOnUp = open[(i - 1 + open.Count) % open.Count].Button;
            nav.selectOnDown = open[(i + 1) % open.Count].Button;
            nav.selectOnLeft = nav.selectOnRight = null;
            open[i].Button.navigation = nav;
        }
    }

    #endregion

    #region Flow

    private MenuRow DefaultRow => m_ContinueRow != null ? m_ContinueRow : m_NewRow;

    private void EnterMenu()
    {
        m_State = State.Menu;
        m_T = 0f;
        ApplyStatic();
        Show(m_MainFade, true, true);
        Show(m_CardFade, true, true);
        Show(m_TitleFade, true, true);
        Show(m_HintsFade, true, true);
        Select(m_ReturnTo != null ? m_ReturnTo : DefaultRow.gameObject);
    }

    private void OnNewCampaignClicked()
    {
        if (!m_HasSave)
        {
            OpenCharacter();
            return;
        }

        m_State = State.Confirm;
        m_ReturnTo = m_NewRow.gameObject;
        m_MainFade.Group.interactable = false;
        Show(m_ConfirmFade, true);
        Select(m_ConfirmCancel.gameObject);
    }

    private void CloseConfirm()
    {
        Show(m_ConfirmFade, false);
        m_State = State.Menu;
        m_MainFade.Group.interactable = true;
        Select(m_NewRow.gameObject);
    }

    /// <summary>
    /// The character editor (#3666), after New Campaign (and its question): a new random
    /// character to change; "Start campaign" hands it to the GameManager and starts.
    /// </summary>
    private void OpenCharacter()
    {
        GameManager manager = GameManager.Instance;
        if (manager == null || manager.CharacterCatalog == null)
        {
            // Nothing to build the character from: the campaign starts with the fixed one.
            Debug.LogWarning($"{nameof(MainMenuController)}: no character catalog on the {nameof(GameManager)} - no character editor.", this);
            LeaveFor(Leave.NewCampaign, 0);
            return;
        }

        if (m_CharacterPage == null)
        {
            m_CharacterPage = MenuCharacterPage.Build(m_Root, manager.CharacterCatalog);
            m_CharacterFade = AddFader(m_CharacterPage.Group, new Vector2(60f, 0f));
            m_CharacterPage.Back.onClick.AddListener(CloseCharacter);
            m_CharacterPage.StartButton.gameObject.AddComponent<PointerLockButton>();
            m_CharacterPage.Started += StartWithCharacter;
        }

        Show(m_ConfirmFade, false);
        m_MainFade.Group.interactable = true;
        m_State = State.Character;
        m_ReturnTo = m_NewRow.gameObject;
        Show(m_MainFade, false);
        Show(m_CardFade, false);
        Show(m_TitleFade, false);
        Show(m_HintsFade, false);
        m_CharacterPage.Open();
        Show(m_CharacterFade, true);
        Select(m_CharacterPage.FirstRow);
    }

    private void CloseCharacter()
    {
        if (m_State != State.Character)
        {
            return;
        }

        m_CharacterPage.Close();
        Show(m_CharacterFade, false);
        ClosePage();
    }

    private void StartWithCharacter()
    {
        if (m_State != State.Character || GameManager.Instance == null)
        {
            return;
        }

        GameManager.Instance.Character = m_CharacterPage.Character.Clone();
        LeaveFor(Leave.NewCampaign, 0);
    }

    private void OpenElectionSelect()
    {
        if (m_SelectColumn == null)
        {
            return;
        }

        m_State = State.Select;
        m_ReturnTo = m_SelectRow.gameObject;
        Show(m_MainFade, false);
        Show(m_SelectFade, true);
        Select(m_SelectRows[0].gameObject);
    }

    private void CloseElectionSelect()
    {
        m_State = State.Menu;
        Show(m_SelectFade, false);
        Show(m_MainFade, true);
        Select(m_SelectRow.gameObject);
    }

    private void OpenPage(State page)
    {
        m_State = page;
        m_ReturnTo = page == State.Credits ? m_CreditsRow.gameObject : m_ControlsRow.gameObject;
        Show(m_MainFade, false);
        Show(m_CardFade, false);
        Show(m_TitleFade, false);
        Show(m_HintsFade, false);
        if (page == State.Credits)
        {
            Show(m_CreditsFade, true);
            m_CreditsPage.Rewind();
            Select(m_CreditsPage.Back.gameObject);
        }
        else
        {
            m_ControlsPage.ShowDeviceInUse();
            Show(m_ControlsFade, true);
            Select(m_ControlsPage.Back.gameObject);
        }
    }

    private void ClosePage()
    {
        Show(m_CreditsFade, false);
        Show(m_ControlsFade, false);
        m_State = State.Menu;
        Show(m_MainFade, true);
        Show(m_CardFade, true);
        Show(m_TitleFade, true);
        Show(m_HintsFade, true);
        Select(m_ReturnTo != null ? m_ReturnTo : DefaultRow.gameObject);
    }

    private void OpenSettings()
    {
        if (m_SettingsMenu == null)
        {
            return;
        }

        m_State = State.Settings;
        m_ReturnTo = m_SettingsRow.gameObject;
        Show(m_MainFade, false);
        Show(m_CardFade, false);
        Show(m_TitleFade, false);
        Show(m_HintsFade, false);
        m_SettingsMenu.Open();
    }

    private void OnSettingsClosed()
    {
        if (m_State != State.Settings)
        {
            return;
        }

        ClosePage();
    }

    private void OnCancel(InputAction.CallbackContext context)
    {
        switch (m_State)
        {
            case State.Confirm:
                CloseConfirm();
                break;
            case State.Select:
                CloseElectionSelect();
                break;
            case State.Credits:
            case State.Controls:
                ClosePage();
                break;
            case State.Character:
                CloseCharacter();
                break;
            case State.Settings:
                if (m_SettingsMenu.IsOpen)
                {
                    m_SettingsMenu.Close();
                }

                break;
        }
    }

    private void LeaveFor(Leave leave, int election)
    {
        if (m_State == State.Leaving)
        {
            return;
        }

        if (GameManager.Instance == null)
        {
            Debug.LogError($"{nameof(MainMenuController)}: no {nameof(GameManager)} in the scene.", this);
            return;
        }

        m_Leave = leave;
        m_LeaveElection = election;
        m_State = State.Leaving;
        m_T = 0f;
        foreach (Fader fader in m_Faders)
        {
            fader.Group.interactable = false;
        }

        if (EventSystem.current != null)
        {
            EventSystem.current.SetSelectedGameObject(null);
        }
    }

    private void Perform(Leave leave)
    {
        GameManager manager = GameManager.Instance;
        bool done = true;

        // The picture is off: the screen stays black over the load until the level's shift
        // screen switches on (#3688) - not a frame of the level shows before.
        if (leave != Leave.Quit)
        {
            TvSwitch.Instance.HoldBlack();
        }

        switch (leave)
        {
            case Leave.Continue:
                done = manager.ContinueCampaign();
                break;
            case Leave.Election:
                done = manager.ContinueCampaign(m_LeaveElection);
                break;
            case Leave.NewCampaign:
                // GameManager.StartGame deletes the savegame and starts the new campaign.
                manager.StartGame();
                break;
            case Leave.Quit:
                manager.QuitGame();
                break;
        }

        if (!done)
        {
            // The savegame is gone or broken after all: the picture comes back on with what is
            // left - after the black every switch has between off and on (#3688).
            TvSwitch.Instance.Clear();
            m_WaitingForPicture = true;
            m_Waited = 0f;
            m_LeastBlack = TvSwitch.BlackSeconds;
            m_HasSave = false;
            if (m_ContinueRow != null)
            {
                m_ContinueRow.transform.parent.gameObject.SetActive(false);
                m_MainRows.Remove(m_ContinueRow);
                m_ContinueRow = null;
            }

            m_SelectRow.Locked = true;
            Link(m_MainRows);

            m_ReturnTo = null;
            m_State = State.ToMenu;
            m_T = -1f;
            foreach (Fader fader in m_Faders)
            {
                fader.Group.interactable = fader.Shown;
            }
        }
    }

    private void Show(Fader fader, bool shown, bool instant = false)
    {
        if (fader == null)
        {
            return;
        }

        fader.Target = shown ? 1f : 0f;
        fader.Driven = false;
        if (instant)
        {
            fader.Value = fader.Target;
        }

        fader.Group.interactable = shown;
        fader.Group.blocksRaycasts = shown;
        if (shown)
        {
            fader.Group.gameObject.SetActive(true);
        }
    }

    private void UpdateFaders(float dt)
    {
        foreach (Fader fader in m_Faders)
        {
            if (fader.Driven)
            {
                continue;
            }

            fader.Value = Mathf.MoveTowards(fader.Value, fader.Target, dt / PageFadeSeconds);
            float p = MenuLook.EaseOut(fader.Value);
            fader.Group.alpha = p;
            fader.Rect.anchoredPosition = Vector2.LerpUnclamped(fader.Away, fader.Home, p);
            bool visible = fader.Value > 0f || fader.Target > 0f;
            if (fader.Group.gameObject.activeSelf != visible)
            {
                fader.Group.gameObject.SetActive(visible);
            }
        }
    }

    private static void Select(GameObject target)
    {
        if (EventSystem.current != null && target != null)
        {
            EventSystem.current.SetSelectedGameObject(target);
        }
    }

    /// <summary>A click into empty space leaves nothing selected - the arrow keys would be dead.</summary>
    private void KeepSelection()
    {
        EventSystem events = EventSystem.current;
        if (events == null || m_State == State.Settings)
        {
            return;
        }

        GameObject selected = events.currentSelectedGameObject;
        if (selected != null && selected.activeInHierarchy)
        {
            m_LastSelected = selected;
            return;
        }

        GameObject fallback = m_State switch
        {
            State.Confirm => m_ConfirmCancel.gameObject,
            State.Select => m_SelectRows[0].gameObject,
            State.Credits => m_CreditsPage.Back.gameObject,
            State.Controls => m_ControlsPage.Back.gameObject,
            State.Character => m_CharacterPage.FirstRow,
            _ => DefaultRow.gameObject,
        };
        if (m_LastSelected != null && m_LastSelected.activeInHierarchy && OnPage(m_LastSelected))
        {
            fallback = m_LastSelected;
        }

        events.SetSelectedGameObject(fallback);
    }

    private GameObject m_LastSelected;

    private bool OnPage(GameObject target)
    {
        Transform t = target.transform;
        return m_State switch
        {
            State.Confirm => t.IsChildOf(m_ConfirmCard),
            State.Select => t.IsChildOf(m_SelectColumn),
            State.Credits => t.IsChildOf(m_CreditsPage.transform),
            State.Controls => t.IsChildOf(m_ControlsPage.transform),
            State.Character => t.IsChildOf(m_CharacterPage.transform),
            _ => t.IsChildOf(m_MainColumn),
        };
    }

    /// <summary>Any key, mouse button or gamepad button pressed this frame.</summary>
    private static bool AnyPress()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && keyboard.anyKey.wasPressedThisFrame)
        {
            return true;
        }

        Mouse mouse = Mouse.current;
        if (mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame))
        {
            return true;
        }

        Gamepad pad = Gamepad.current;
        return pad != null && (pad.buttonSouth.wasPressedThisFrame || pad.buttonEast.wasPressedThisFrame
                                                                   || pad.buttonNorth.wasPressedThisFrame || pad.buttonWest.wasPressedThisFrame
                                                                   || pad.startButton.wasPressedThisFrame);
    }

    #endregion

    #region Animation

    /// <summary>What does not move: the picture on, the chrome in place - the start of every animation's end.</summary>
    private void ApplyStatic()
    {
        SetPicture(1f, 1f, 0f);
        m_Caption.alpha = m_Ticker.alpha = 1f;
        Offset(m_Header, 0f);
        Offset(m_Caption, 0f);
        OffsetTicker(0f);
        m_Wipe.gameObject.SetActive(false);
        m_Reveal.sizeDelta = new Vector2(RevealWidth, m_Reveal.sizeDelta.y);
        foreach (MenuRow row in m_MainRows)
        {
            Slide(row, 0f);
        }

        m_Political.localScale = m_Shift.localScale = Vector3.one;
        m_PoliticalGroup.alpha = m_ShiftGroup.alpha = m_TaglineGroup.alpha = 1f;

        bool menu = m_State != State.Intro && m_State != State.Title;
        m_Header.alpha = menu ? 0f : 1f;
        m_PromptGroup.alpha = menu ? 0f : 1f;
        m_Prompt.gameObject.SetActive(!menu);
        if (menu)
        {
            m_TitleFade.Value = 1f;
            m_TitleGroup.alpha = 1f;
            m_LeftShade.color = ShadeColor(1f);
            m_Shade.color = new Color(m_Shade.color.r, m_Shade.color.g, m_Shade.color.b, 0.12f);
            m_CardFade.Value = 1f;
            m_HintsFade.Value = 1f;
        }
    }

    /// <summary>Behind a page of text the picture goes darker, so the page reads; back in the menu it lights up again.</summary>
    private void UpdateShade(float dt)
    {
        bool page = m_State == State.Credits || m_State == State.Controls || m_State == State.Settings || m_State == State.Character;
        float target = page ? 0.62f : 0.12f;
        Color color = m_Shade.color;
        color.a = Mathf.MoveTowards(color.a, target, dt / 0.3f);
        m_Shade.color = color;
    }

    private Color ShadeColor(float amount)
    {
        return new Color(MenuLook.Ground.r, MenuLook.Ground.g, MenuLook.Ground.b, amount);
    }

    /// <summary>The TV: <paramref name="width"/> and <paramref name="height"/> of the picture (0..1), the white over it.</summary>
    private void SetPicture(float width, float height, float white)
    {
        SetPicture(new TvPicture(width, height, white));
    }

    /// <summary>The TV in the shape of a moment of its switching (TvSwitchMotion, #3688).</summary>
    private void SetPicture(TvPicture picture)
    {
        m_Picture.localScale = picture.Scale;
        m_Flash.color = new Color(1f, 1f, 1f, picture.White);
        m_Flash.enabled = picture.White > 0.001f;
    }

    private void AnimateIntro(float t)
    {
        // The TV switches on: a white line grows, opens into the picture, the white fades.
        SetPicture(TvSwitchMotion.TitleOn(t));

        // Logo and caption come down, the ticker comes up.
        float chrome = MenuLook.EaseOut(MenuLook.Phase(t, 0.7f, 1.0f));
        m_Header.alpha = m_Caption.alpha = m_Ticker.alpha = chrome;
        Offset(m_Header, 70f * (1f - chrome));
        Offset(m_Caption, 70f * (1f - chrome));
        OffsetTicker(-60f * (1f - chrome));

        // The title: POLITICAL slams in, SHIFT after it, the block shakes once.
        m_TitleGroup.alpha = 1f;
        Slam(m_Political, m_PoliticalGroup, MenuLook.Phase(t, 0.85f, 1.05f));
        Slam(m_Shift, m_ShiftGroup, MenuLook.Phase(t, 0.98f, 1.18f));
        float shake = t > 1.05f && t < 1.25f ? (1f - MenuLook.Phase(t, 1.05f, 1.25f)) * 7f : 0f;
        m_TitleRow.anchoredPosition = new Vector2((UnityEngine.Random.value - 0.5f) * shake, LetteringY + (UnityEngine.Random.value - 0.5f) * shake);

        float tagline = MenuLook.EaseOut(MenuLook.Phase(t, 1.25f, 1.55f));
        m_TaglineGroup.alpha = tagline;
        m_Tagline.rectTransform.anchoredPosition = new Vector2(2f, TaglineY - 14f * (1f - tagline));

        m_Prompt.gameObject.SetActive(true);
        m_PromptGroup.alpha = MenuLook.EaseOut(MenuLook.Phase(t, 1.5f, 1.75f));
        m_TitlePose = 0f;
        m_LeftShade.color = ShadeColor(0f);
        m_Shade.color = new Color(m_Shade.color.r, m_Shade.color.g, m_Shade.color.b, 0.3f);
        m_TitleFade.Value = 1f;
        m_CardFade.Value = 0f;
        m_HintsFade.Value = 0f;
        m_MainFade.Value = m_MainFade.Target = 0f;
        m_MainFade.Group.alpha = 0f;
    }

    private static void Slam(RectTransform word, CanvasGroup group, float p)
    {
        float scale = Mathf.Lerp(1.7f, 1f, MenuLook.EaseOutBack(p));
        word.localScale = new Vector3(scale, scale, 1f);
        group.alpha = Mathf.Clamp01(p * 2.5f);
    }

    private void PulsePrompt(float t)
    {
        m_PromptGroup.alpha = 0.62f + 0.38f * (0.5f + 0.5f * Mathf.Cos(t * Mathf.PI * 2f * 0.8f));
    }

    private void AnimateToMenu(float t)
    {
        // The title glides into its corner.
        m_TitlePose = MenuLook.EaseInOut(MenuLook.Phase(t, 0f, 0.55f));
        m_TitleGroup.alpha = 1f;

        float prompt = MenuLook.Phase(t, 0f, 0.18f);
        m_PromptGroup.alpha = (1f - prompt) * m_PromptGroup.alpha;

        // The channel's logo goes up and out: the title takes its corner.
        float brand = MenuLook.EaseInOut(MenuLook.Phase(t, 0f, 0.35f));
        m_Header.alpha = 1f - brand;
        Offset(m_Header, 60f * brand);
        m_Prompt.gameObject.SetActive(prompt < 1f);

        float shade = MenuLook.EaseOut(MenuLook.Phase(t, 0.05f, 0.6f));
        m_LeftShade.color = ShadeColor(shade);
        m_Shade.color = new Color(m_Shade.color.r, m_Shade.color.g, m_Shade.color.b, Mathf.Lerp(0.3f, 0.12f, shade));

        // The rows come once the title has nearly settled - they start right under it.
        RevealMenu(t - 0.4f);
    }

    /// <summary>Back from a level: the TV switches on with the menu already in place.</summary>
    private void AnimateReopen(float t)
    {
        SetPicture(TvSwitchMotion.On(t));

        float chrome = MenuLook.EaseOut(MenuLook.Phase(t, 0.4f, 0.7f));
        m_Caption.alpha = m_Ticker.alpha = chrome;
        m_Header.alpha = 0f;
        Offset(m_Caption, 70f * (1f - chrome));
        OffsetTicker(-60f * (1f - chrome));

        m_TitlePose = 1f;
        float title = MenuLook.EaseOut(MenuLook.Phase(t, 0.4f, 0.7f));
        m_TitleGroup.alpha = title;
        m_TitleFade.Value = title;
        m_Prompt.gameObject.SetActive(false);
        m_LeftShade.color = ShadeColor(MenuLook.EaseOut(MenuLook.Phase(t, 0.3f, 0.7f)));
        m_Shade.color = new Color(m_Shade.color.r, m_Shade.color.g, m_Shade.color.b, 0.12f);
        RevealMenu(t - 0.45f);
    }

    /// <summary>The channel wipe over the left side, the rows behind it, the card and the hints.</summary>
    private void RevealMenu(float t)
    {
        m_MainFade.Driven = true;
        m_MainFade.Group.gameObject.SetActive(true);
        m_MainFade.Group.alpha = 1f;
        m_MainFade.Rect.anchoredPosition = m_MainFade.Home;
        m_MainFade.Group.interactable = false;

        float wipe = MenuLook.EaseInOut(MenuLook.Phase(t, 0f, 0.42f));
        float width = RevealWidth * wipe;
        m_Reveal.sizeDelta = new Vector2(width, m_Reveal.sizeDelta.y);
        m_Wipe.gameObject.SetActive(t > 0f && t < 0.62f);

        // The band is as tall as the rows, so it never runs over the title.
        RectTransform band = m_Wipe.rectTransform;
        float rows = m_MainColumn.rect.height;
        band.sizeDelta = new Vector2(band.sizeDelta.x, rows + 24f);
        band.anchoredPosition = new Vector2(m_Reveal.anchoredPosition.x + width + 46f * (1f - MenuLook.Phase(t, 0.42f, 0.62f)), -(RowsTop - 12f));
        m_WipeGroup.alpha = 1f - MenuLook.Phase(t, 0.42f, 0.62f);

        for (int i = 0; i < m_MainRows.Count; i++)
        {
            float p = MenuLook.EaseOut(MenuLook.Phase(t, 0.05f + i * 0.04f, 0.32f + i * 0.04f));
            Slide(m_MainRows[i], 1f - p);
        }

        float card = MenuLook.EaseOut(MenuLook.Phase(t, 0.25f, 0.6f));
        m_CardFade.Value = card;
        m_CardFade.Group.alpha = card;
        m_CardFade.Rect.anchoredPosition = Vector2.Lerp(m_CardFade.Away, m_CardFade.Home, card);
        m_CardFade.Group.gameObject.SetActive(true);

        float hints = MenuLook.Phase(t, 0.4f, 0.7f);
        m_HintsFade.Value = hints;
        m_HintsFade.Group.alpha = hints;
        m_HintsFade.Group.gameObject.SetActive(true);
    }

    /// <summary>Where the card of the next election stands until the rows have their size.</summary>
    private const float CardBottom = 160f;

    /// <summary>
    /// The card of the next election stands bottom right, its lower edge on the line of the last
    /// menu row - so card and rows end on the same line, however many rows there are.
    /// </summary>
    private void PlaceCard()
    {
        if (m_CardFade == null || m_MainColumn == null)
        {
            return;
        }

        float rows = m_MainColumn.rect.height;
        float bottom = rows > 1f ? m_Root.rect.height - (RowsTop + rows) : CardBottom;
        m_CardFade.Home = new Vector2(-Margin, bottom);
        m_CardFade.Away = m_CardFade.Home + new Vector2(70f, 0f);
    }

    /// <summary>A row away to the left of its place (1) or in it (0).</summary>
    private static void Slide(MenuRow row, float away)
    {
        ((RectTransform)row.transform).anchoredPosition = new Vector2(-70f * away, 0f);
    }

    /// <summary>Into a level: the menu goes, the TV switches off - the picture collapses into a line, the line into nothing.</summary>
    private void AnimateLeave(float t)
    {
        float menu = 1f - MenuLook.Phase(t, 0f, 0.15f);
        foreach (Fader fader in m_Faders)
        {
            fader.Driven = true;
            fader.Group.alpha = Mathf.Min(fader.Group.alpha, menu * fader.Value);
        }

        m_Caption.alpha = m_Ticker.alpha = 1f - MenuLook.Phase(t, 0.05f, 0.25f);
        m_Header.alpha = Mathf.Min(m_Header.alpha, m_Caption.alpha);
        SetPicture(TvSwitchMotion.Off(t));
    }

    private float m_TitlePose;

    /// <summary>The title between its two places: big in the middle (0) and in the top left corner (1).</summary>
    private void UpdatePoses()
    {
        Vector2 size = m_Root.rect.size;
        float width = Mathf.Max(m_TitleRow.rect.width, Mathf.Min(m_Tagline.preferredWidth, 1100f));
        const float height = TitleHeight;

        float centreY = size.y * 0.42f;
        var titlePosition = new Vector2((size.x - width * TitleScale) * 0.5f, -(centreY - height * TitleScale * 0.5f));
        var menuPosition = new Vector2(Margin, -TitleTop);
        float k = m_TitlePose;
        float scale = Mathf.Lerp(TitleScale, 1f, k);
        m_Title.localScale = new Vector3(scale, scale, 1f);
        Vector2 position = Vector2.Lerp(titlePosition, menuPosition, k);

        // Pages slide the title out a little to the left as it fades.
        if (!m_TitleFade.Driven)
        {
            position += new Vector2(-40f * (1f - MenuLook.EaseOut(m_TitleFade.Value)), 0f);
            m_TitleGroup.alpha = MenuLook.EaseOut(m_TitleFade.Value);
        }

        m_Title.anchoredPosition = position;
        m_Title.sizeDelta = new Vector2(width, height);
        m_Prompt.anchoredPosition = new Vector2(0f, -(centreY + height * TitleScale * 0.5f + 70f));
    }

    private void Offset(CanvasGroup group, float up)
    {
        var rect = (RectTransform)group.transform;
        rect.anchoredPosition = new Vector2(group == m_Caption ? -Margin : 0f, -48f + up);
    }

    private void OffsetTicker(float down)
    {
        ((RectTransform)m_Ticker.transform).anchoredPosition = new Vector2(0f, down);
    }

    /// <summary>The blinking dots and the clock of the camera on air.</summary>
    private void UpdateLive()
    {
        bool on = Mathf.Repeat(m_LiveTime, 1.2f) < 0.8f;
        m_LiveDot.enabled = on;
        m_RecDot.enabled = on;

        Feed feed = CurrentFeed;
        int minute = feed != null ? feed.ClockMinute : 480;
        int seconds = minute * 60 + Mathf.FloorToInt(m_ClipTime);
        m_ClipTime += Time.unscaledDeltaTime;
        int h = seconds / 3600 % 24, m = seconds / 60 % 60, s = seconds % 60;
        m_Clock.text = h.ToString("00") + ":" + m.ToString("00") + ":" + s.ToString("00");
    }

    private float m_ClipTime;

    private Feed CurrentFeed
    {
        get
        {
            if (m_Feeds == null || m_Feeds.Length == 0 || m_Feed == null || m_Feed.Current < 0)
            {
                return null;
            }

            int index = 0;
            for (int i = 0; i < m_Feeds.Length; i++)
            {
                if (m_Feeds[i] == null)
                {
                    continue;
                }

                if (index == m_Feed.Current)
                {
                    return m_Feeds[i];
                }

                index++;
            }

            return null;
        }
    }

    private void OnClipStarted(int index)
    {
        m_ClipTime = 0f;
        m_CutWindow = m_Feed.CutSeconds;
        Feed feed = CurrentFeed;
        if (feed == null)
        {
            return;
        }

        m_CameraChip.text = "CAM " + feed.Camera;
        if (m_CaptionText != null)
        {
            Destroy(m_CaptionText);
        }

        if (!string.IsNullOrEmpty(feed.CaptionKey))
        {
            m_CaptionText = MenuText.Bind(m_Clock.transform.parent.Find("Where").GetComponent<Text>(), feed.CaptionKey, MenuText.Upper);
        }
    }

    #endregion

    #region Backdrop (#3636)

    /// <summary>The strength of the surveillance look in its material (#3663).</summary>
    private static readonly int LiveLookStrengthId = Shader.PropertyToID("_Strength");

    private void StartLive()
    {
        var captions = new List<string>();
        foreach (Feed feed in m_Feeds)
        {
            if (feed != null)
            {
                captions.Add(feed.CaptionKey);
            }
        }

        GameManager manager = Manager;
        m_Live = gameObject.AddComponent<LiveBackdrop>();
        m_Live.Begin(manager != null ? manager.GameSceneName : "GameScene", captions, m_LiveSize, m_LiveFramesPerSecond);
        m_Feed.LiveSource = m_Live;
        m_Feed.LiveSeconds = 8f;

        // The look of a surveillance camera on the live picture (#3663): an instance, its strength from here.
        if (m_LiveLook != null && m_LiveLookInstance == null)
        {
            m_LiveLookInstance = new Material(m_LiveLook) { name = m_LiveLook.name + " (live)" };
        }

        if (m_LiveLookInstance != null)
        {
            m_LiveLookInstance.SetFloat(LiveLookStrengthId, m_LiveLookStrength);
        }

        m_Live.Look = m_LiveLookInstance;
    }

    /// <summary>
    /// The loaded scene may come in - one long frame - while the picture switches on, under the
    /// title and during a cut; never while the menu is being used.
    /// </summary>
    private void UpdateBackdrop(float dt)
    {
        m_CutWindow = Mathf.Max(0f, m_CutWindow - dt);
        if (m_Live != null)
        {
            m_Live.MayActivate = MayLetSceneIn(m_State, m_CutWindow > 0f);

            // The surveillance look follows its strength, also when it is changed while the menu runs (#3663).
            if (m_LiveLookInstance != null)
            {
                m_LiveLookInstance.SetFloat(LiveLookStrengthId, m_LiveLookStrength);
            }

            // As sharp as the feed is big on the screen (#3652).
            m_Live.Fit(m_Feed.PixelSize);
        }
    }

    /// <summary>The rule of UpdateBackdrop: the states of the menu that hide a hitch, and every cut.</summary>
    private static bool MayLetSceneIn(State state, bool cutting)
    {
        return cutting || state is State.Intro or State.Title or State.ToMenu or State.Leaving;
    }

    /// <summary>The editor switched the backdrop in play mode: the menu changes over at once.</summary>
    private void OnBackdropChanged(MenuBackdropKind kind)
    {
        if (!m_Built || kind == m_Backdrop || m_State == State.Leaving)
        {
            return;
        }

        m_Backdrop = kind;
        if (kind == MenuBackdropKind.Live)
        {
            StartLive();
        }
        else if (m_Live != null)
        {
            m_Feed.LiveSource = null;
            m_Live.Dispose();
            m_Live = null;
        }

        m_Feed.Play(Clips(), Mathf.Max(0, m_Feed.Current));
    }

    #endregion
}
