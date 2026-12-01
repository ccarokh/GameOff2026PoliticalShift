using System.Collections.Generic;
using System.Text;
using Hud;
using Player;
using PoliticalShift.BallotMiniGame;
using PoliticalShift.Counting;
using PoliticalShift.Health;
using PoliticalShift.Sounds;
using PoliticalShift.Tools;
using TimeSystem;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace PoliticalShift.Hud
{
    /**
     * The HUD of a level in the look of the TV channel Capsule TV ("CTV 24", #3457):
     *
     * Minimal (always): the channel logo with the time of day, and the tool slot bar
     * (PlayerTools). Above it, only when there is something the player needs to know,
     * one line at a time:
     * - LIVE: the polling station closes in an hour / closed / open again, the counting
     *   centre opens, opening hours changed, an hour lost to a knock-out, the end;
     * - BREAKING (first in line): recognized after a booth visit, caught in a booth.
     * Plus, by themselves: the projection every few game hours for a few seconds, and
     * the campaign fund whenever money comes in or goes out - it counts (CountingBalance).
     *
     * Expanded (Tab / gamepad View: a short press switches, holding shows it while held):
     * the open time windows (NOW), the fund, the disguise, the ready-made ballots (pocket and
     * printer tray, once a printer is owned - #3631), the projection and the news ticker at the
     * bottom - jokes, with fresh headlines of what just happened in front. The slot bar moves up
     * over the ticker. A printer whose tray has just filled says so once as a LIVE line.
     *
     * Everything fades out in the pause, while the view belongs to a booth or the
     * computer, and while knocked out. The booth has its own HUD (BoothHud), built here
     * as well. All texts come from the string table "Hud" (HudTexts) - only the logo
     * "CTV 24" is the same in every language.
     *
     * The GameManager creates it with every level; it lives and dies with the level.
     */
    public class ElectionHud : MonoBehaviour
    {
        private const int SortingOrder = 30;
        private const float Margin = 42f;
        private const int JokeCount = 25;

        /// <summary>Below this brightness a party colour gets a light rim on the dark panel (#3512: black).</summary>
        private const float DarkParty = 0.15f;
        private const int MaxHeadlines = 6;

        /// <summary>Height of the LIVE / BREAKING line (from the top, canvas units).</summary>
        private const float MessageY = -113f;

        // --- The score bug's lines (canvas units, #3542), shared with the panels under it (HudZones).
        private const float LeadRowHeight = HudZones.ScoreLeadRowHeight;
        private const float RowHeight = HudZones.ScoreRowHeight;
        private const float MoneyRowHeight = HudZones.ScoreMoneyRowHeight;
        private const float ScoreHeightDay = LeadRowHeight + RowHeight + MoneyRowHeight;
        private const float ScoreHeightNight = HudZones.ScoreMaxHeight;

        /// <summary>How long the delta beside a changed number stays before it fades.</summary>
        private const float LeadDeltaSeconds = 2.4f;

        /// <summary>How far the slot bar moves up while the ticker shows (canvas units).</summary>
        public const float SlotLift = 38f;

        /// <summary>
        /// Where the stamp of a report stands (#3641): 150 above the middle - clear of the
        /// crosshair, the prompt and the face of the one reported, and under the warning and
        /// "seen" lines at the top.
        /// </summary>
        public const float ReportStampY = 150f;

        /// <summary>How long the stamp of a report is up: down in 0.22 s, about 1.8 s standing, then it fades.</summary>
        public const float ReportStampSeconds = 2.3f;

        /// <summary>How long it takes to fade at the end of that.</summary>
        public const float ReportStampFade = 0.25f;

        /// <summary>
        /// How a popup card reads (#3582). The first two are the channel's own words; the third
        /// was added for the automation, where the card has to say whether what the player just
        /// did worked.
        /// </summary>
        private enum Tone
        {
            /// <summary>"LIVE" on white, dark panel: something happened.</summary>
            Live,

            /// <summary>"BREAKING" on yellow, red panel: something happened TO the player.</summary>
            Breaking,

            /// <summary>
            /// A verdict on what the player just did: "CAUGHT" on green when it worked,
            /// "FALSE ALARM" on yellow over red when it did not. Neither of the other two fits -
            /// a hit as "BREAKING" would read red, like being caught oneself, and as "LIVE" it
            /// would be too quiet for something the player went out of his way to do.
            /// </summary>
            Verdict,
        }

        private struct Message
        {
            public string Key;
            public object[] Args;
            public Tone Tone;

            /// <summary>For <see cref="Tone.Verdict"/>: the player's doing worked.</summary>
            public bool Hit;

            public bool Alert => Tone != Tone.Live;
        }

        private readonly HudModeInput m_Mode = new();
        private readonly MessageQueue<Message> m_Messages = new();
        private readonly CountingBalance m_Fund = new();
        private readonly List<Message> m_Headlines = new();
        private readonly List<(Image box, Image dot, Text text)> m_NowChips = new();

        private HudSettings m_Settings;
        private bool m_BallotPrintDirty = true;
        private HudTexts m_Texts;
        private InputAction m_Toggle;

        /// <summary>The jokes of the ticker in their shuffled order: the general ones and the running duel's (DuelTicker).</summary>
        private string[] m_JokeKeys;

        private GameManager m_Manager;
        private PlayerController m_Player;
        private PlayerHealth m_Health;
        private PlayerTools m_Tools;
        private BoothHud m_Booth;
        private CountingHud m_Counting;

        /// <summary>The warning row of the automation (#3582) - the only HUD part that stays up at the counting table.</summary>
        private TellHud m_Tell;

        /// <summary>
        /// The card that explains the opponent's smugglers (#3581), shown once per player the
        /// first time one of them actually stands in a booth with his bundle - not when the
        /// election starts, because a card about something nobody has seen yet teaches nothing.
        /// </summary>
        private HudCard m_SmugglerCard;
        private bool m_SmugglerCardSeen;

        /// <summary>Its moment has come, but another card holds the slot (#3621): it opens as soon as that one is gone.</summary>
        private bool m_SmugglerCardDue;
        private const string SmugglerCardKey = "card_smuggler";

        /// <summary>
        /// The card that explains the player's complices (#3504), the first time one of them is
        /// actually being checked - the moment the red "!" is up and the player has to decide
        /// whether to run. The shop is the wrong place to learn a key he presses in the hall.
        /// </summary>
        private HudCard m_AccompliceCard;
        private bool m_AccompliceCardSeen;
        private bool m_AccompliceCardDue;
        private const string AccompliceCardKey = "card_accomplice";

        /// <summary>
        /// The card that explains the opponent's forger in the counting room (#3691) - the night's
        /// twin of the smuggler card, shown once per player the first time the forger really wears
        /// his yellow "?" over a box he is rewriting.
        /// </summary>
        private HudCard m_ForgerCard;
        private bool m_ForgerCardSeen;
        private bool m_ForgerCardDue;
        private const string ForgerCardKey = "card_forger";
        private CountingCentre m_Centre;

        private bool m_Subscribed;

        /// <summary>The name of the election the HUD has announced - said again when the language changes.</summary>
        private string m_AnnouncedElection = string.Empty;
        private bool m_Dirty = true;
        private bool m_TickerDirty = true;
        private bool m_ShowingMessage;
        private int m_ShownVersion = -1;
        private bool m_Ended;
        private float m_ProjectionLeft;
        private string m_ProjectionKey = "projection";
        private string m_ProjectionTime = string.Empty;
        private float m_FundAfterLeft;
        private int m_LastBalance;
        private int m_LastVotingEnd;
        private int m_LastCountingEnd;
        private int m_LastOutfit;
        private int m_LastMinute = -1;
        private float m_LastSpeed = 1f;

        // UI
        private CanvasGroup m_Root;
        private GameObject m_LiveChip;
        private Text m_LiveText;
        private Text m_Time;
        private GameObject m_SpeedChip;

        /// <summary>The stamp of a report while walking (#3641): CAUGHT or INNOCENT.</summary>
        private HudStamp m_ReportStamp;

        /// <summary>What sounds under the report stamp when it lands.</summary>
        private SfxSound m_ReportSound;

        /// <summary>"Click to play" in the middle of the screen (browser only, #3527).</summary>
        private GameObject m_ClickToPlay;
        private Text m_ClickToPlayText;
        private Text m_SpeedText;
        private HudFader m_UpdateFader;
        private Image m_UpdateTagBox;
        private Text m_UpdateTag;
        private Image m_UpdateMsgBox;
        private Text m_UpdateMsg;
        private HudFader m_NowFader;
        private Transform m_NowRow;
        private Text m_NowLabel;
        private HudFader m_FundFader;
        private Text m_FundLabel;
        private Text m_FundAmount;
        private GameObject m_DebtStamp;
        private Text m_DebtText;
        private CanvasGroup m_DeltaGroup;
        private Text m_DeltaText;

        // --- Score bug (#3542)
        private RectTransform m_ScoreBox;
        private Text m_ScoreLeadLabel;
        private Text m_ScoreLead;
        private Text m_ScoreLeadDelta;
        private CanvasGroup m_ScoreLeadDeltaGroup;
        private Text m_ScoreSuspicionLabel;
        private Text m_ScoreSuspicion;
        private Image m_ScoreSuspicionFill;
        private Text m_ScoreBoxesLabel;
        private Text m_ScoreBoxes;
        private GameObject m_ScoreBoxesRow;
        private Text m_ScoreCrewLabel;
        private Text m_ScoreCrew;
        private GameObject m_ScoreCrewRow;
        private PoliticalShift.Automation.AccompliceCrew m_Accomplices;

        /// <summary>The lead the score bug last showed, so a change can flash a delta beside it.</summary>
        private int m_ShownLead;
        private bool m_HasShownLead;

        /// <summary>The lead row reads "needed to win" (behind or level) instead of "lead" (#3620).</summary>
        private bool m_ShowsNeed;
        private float m_LeadDeltaLeft;
        private HudFader m_DisguiseFader;
        private Image m_DisguiseBox;
        private Text m_DisguiseText;

        /// <summary>The ready-made ballots in the expanded HUD (#3631): pocket and printer tray.</summary>
        private HudFader m_PaperFader;
        private Image m_PaperBox;

        /// <summary>The paper chip showed the egg when it was last visible (#3660): it fades out reading 0/1, not 1/1.</summary>
        private bool m_PaperShowedEgg;
        private Text m_PaperText;
        // Enough for the More Costumes upgrade (5) and some room; only CostumeCount of them are shown.
        private readonly Image[] m_Dots = new Image[8];
        private HudFader m_ProjectionFader;
        private Text m_ProjectionTitle;
        private Text m_ProjectionDesk;
        private Text m_RedName;
        private Text m_RedParty;
        private Text m_BlueName;
        private Text m_BlueParty;
        private Image m_RedBar;
        private Image m_BlueBar;
        private Text m_RedPercent;
        private Text m_BluePercent;
        private Text m_Votes;
        private Text m_Lead;
        private HudFader m_TickerFader;
        private NewsTicker m_Ticker;
        private Text m_TickerLabel;

        public static ElectionHud Instance { get; private set; }

        /// <summary>The texts of the "Hud" table, for prompts that live outside the HUD (#3581).</summary>
        public HudTexts Texts => m_Texts;

        /// <summary>The booth HUD (for VotingBooth).</summary>
        public BoothHud Booth => m_Booth;

        /// <summary>The counting night HUD (for CountingTable).</summary>
        public CountingHud Counting => m_Counting;

        /// <summary>What the HUD shows right now: minimal (false) or expanded (true).</summary>
        public bool IsExpanded => m_Mode.Expanded;

        #region Unity Event Functions

        private void Awake()
        {
            Instance = this;
            m_Manager = GameManager.Instance;
            m_Settings = m_Manager != null ? m_Manager.HudSettings : HudSettings.CreateDefault();
            m_Texts = new HudTexts();
            m_Texts.Changed += OnTextsChanged;

            m_Mode.HoldThreshold = m_Settings.HoldSeconds;
            m_Messages.Duration = m_Settings.MessageSeconds;
            m_Fund.HoldBefore = m_Settings.IncomeHoldSeconds;
            m_Fund.CountDuration = m_Settings.CountSeconds;
            m_Fund.HoldAfter = m_Settings.ExpenseHoldSeconds;
            m_Fund.ChangeShown += OnFundChangeShown;
            HudFader.Duration = m_Settings.FadeSeconds;

            // The general jokes and the lines of the running duel (#3512), shuffled.
            m_JokeKeys = Duels.DuelTicker.Keys(
                m_Manager != null && m_Manager.Settings != null ? m_Manager.Settings.Duels : null,
                m_Manager != null ? m_Manager.Duel : null, JokeCount).ToArray();
            for (int i = m_JokeKeys.Length - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                (m_JokeKeys[i], m_JokeKeys[j]) = (m_JokeKeys[j], m_JokeKeys[i]);
            }

            m_Toggle = new InputAction("HudToggle", InputActionType.Button);
            m_Toggle.AddBinding("<Keyboard>/tab");
            m_Toggle.AddBinding("<Gamepad>/select");
            m_Toggle.Enable();

            Build();

            m_Booth = new GameObject("Booth HUD").AddComponent<BoothHud>();
            m_Booth.transform.SetParent(transform, false);
            m_Booth.Build(m_Settings, m_Texts);

            m_Counting = new GameObject("Counting HUD").AddComponent<CountingHud>();
            m_Counting.transform.SetParent(transform, false);
            m_Counting.Build(m_Settings, m_Texts, CanShow);

            // Where the supervisor is by day, while the bat is in hand (#3526).
            var guard = new GameObject("Guard Day HUD").AddComponent<PoliticalShift.Guard.GuardDayHud>();
            guard.transform.SetParent(transform, false);
            guard.Build(m_Settings, m_Texts);

            // The smuggler card (#3581): its own canvas over everything, like the night's cards.
            Canvas cards = HudUi.Canvas("Day Cards", 47, transform);
            m_SmugglerCardSeen = PoliticalShift.Savegame.SeenCards.IsSeen(SmugglerCardKey);
            // The sign and what it costs you (#3586): yellow like the ? in the booth, then red.
            m_SmugglerCard = new HudCard(cards.transform, "Smuggler Explanation", 2, Heavy, Font,
                new[] { HudColors.Amber, HudColors.Red });
            m_AccompliceCardSeen = PoliticalShift.Savegame.SeenCards.IsSeen(AccompliceCardKey);
            m_AccompliceCard = new HudCard(cards.transform, "Accomplice Explanation", 2, Heavy, Font,
                new[] { HudColors.Ink, HudColors.Red });
            // The forger's card (#3691) looks like the smuggler's: the yellow ?, then the report.
            m_ForgerCardSeen = PoliticalShift.Savegame.SeenCards.IsSeen(ForgerCardKey);
            m_ForgerCard = new HudCard(cards.transform, "Forger Explanation", 2, Heavy, Font,
                new[] { HudColors.Amber, HudColors.Red });
            PoliticalShift.Savegame.SeenCards.Cleared += OnCardsCleared;

            // "Warn your man [G]" while one of the player's own people shows the red "!" (#3582).
            // Built before the seen line, which hangs under it while it is up.
            m_Tell = new GameObject("Tell HUD").AddComponent<TellHud>();
            m_Tell.transform.SetParent(transform, false);
            m_Tell.Build(m_Settings, m_Texts, () => guard.StackHeight);

            // "The guard sees you" while the player stands in a guard's view (#3530).
            var seen = new GameObject("Guard Seen HUD").AddComponent<PoliticalShift.Guard.GuardSeenHud>();
            seen.transform.SetParent(transform, false);
            seen.Build(m_Settings, m_Texts, guard, () => m_Tell != null && m_Tell.IsShowing);
        }

        private void Start()
        {
            Subscribe();
        }

        private void OnDestroy()
        {
            PoliticalShift.Savegame.SeenCards.Cleared -= OnCardsCleared;
            Unsubscribe();
            WatchCentre(null);
            if (Instance == this)
            {
                Instance = null;
            }

            m_Toggle?.Dispose();
            m_Texts.Changed -= OnTextsChanged;
            m_Texts.Dispose();
        }

        /// <summary>
        /// The player reset the tutorials in the settings: what this HUD remembered for the
        /// level goes too, so the cards open again in the running day.
        /// </summary>
        private void OnCardsCleared()
        {
            m_SmugglerCardSeen = false;
            m_AccompliceCardSeen = false;
            m_ForgerCardSeen = false;
        }

        private void Update()
        {
            m_Manager = GameManager.Instance;
            if (m_Manager == null)
            {
                return;
            }

            ResolvePlayer();
            WatchCentre(CountingCentre.Instance);
            if (m_BallotPrintDirty && m_Texts.IsReady)
            {
                PrintBallots();
            }

            float dt = Time.unscaledDeltaTime;
            bool scoreShown = CanShowScore();
            bool canShow = scoreShown && !m_Player.IsCameraFocused;
            m_Root.alpha = Mathf.MoveTowards(m_Root.alpha, canShow ? 1f : 0f,
                m_Settings.FadeSeconds > 0f ? dt / m_Settings.FadeSeconds : 1f);

            if (canShow)
            {
                float time = Time.unscaledTime;
                if (m_Toggle.WasPressedThisFrame())
                {
                    m_Mode.Press(time);
                }

                if (m_Toggle.WasReleasedThisFrame())
                {
                    m_Mode.Release(time);
                }

                m_Mode.Update(time);

                m_Messages.Tick(dt);
                m_ProjectionLeft = Mathf.Max(0f, m_ProjectionLeft - dt);
            }
            else if (m_Mode.IsPressed || m_Mode.Holding)
            {
                m_Mode.Cancel();
            }

            // The fund counts wherever the score bug shows it (#3640): a purchase at the upgrade PC
            // counts down right away, not only once the player has stepped back from the monitor.
            if (HudRules.FundTicks(scoreShown, m_Player != null && m_Player.IsCameraFocused))
            {
                m_Fund.Tick(dt);
                if (!m_Fund.IsBusy)
                {
                    m_FundAfterLeft = Mathf.Max(0f, m_FundAfterLeft - dt);
                }
            }

            bool expanded = m_Mode.Expanded;
            if (m_Tools != null)
            {
                m_Tools.BarLift = expanded && canShow ? SlotLift : 0f;
            }

            GameClock clock = m_Manager.Clock;
            int minute = Mathf.FloorToInt(clock.ElapsedMinutes);
            if (minute != m_LastMinute || !Mathf.Approximately(clock.Speed, m_LastSpeed))
            {
                m_LastMinute = minute;
                m_LastSpeed = clock.Speed;
                m_Dirty = true;
            }

            if (m_Dirty)
            {
                m_Dirty = false;
                RefreshTexts();
            }

            if (m_TickerDirty && m_Texts.IsReady)
            {
                m_TickerDirty = false;
                RefreshTicker();
            }

            // The stamp of a report is seen with the rest of the walking HUD; the time goes on,
            // and so does its sound wherever the camera looks.
            m_ReportStamp.Tick(canShow);
            ApplyMessage();
            ApplyScore();
            UpdateSmugglerCard();
            UpdateAccompliceCard();
            UpdateForgerCard();

            // One card, one occupant (#3542): the time windows have it while no message does. They used
            // to slide out of the message's way, which only worked because both were one line tall.
            m_NowFader.Visible = expanded && !m_Messages.HasCurrent;
            m_DisguiseFader.Visible = expanded;
            RefreshPaper(expanded);
            // The fast forward of the punch clock (#3521) keeps the result bar up - the clock
            // and the bar are what the player watches while the shift runs out.
            m_ProjectionFader.Visible = expanded || m_ProjectionLeft > 0f || m_Ended || PoliticalShift.Shifts.PunchClock.IsFastForwarding;
            m_ProjectionFader.ShownPosition = new Vector2(Margin, expanded ? 25f + SlotLift : 25f);
            m_TickerFader.Visible = expanded;
            m_Ticker.Running = canShow && expanded;

            bool clickToPlay = HudRules.ClickToPlayVisible(Application.platform == RuntimePlatform.WebGLPlayer,
                m_Player != null && m_Player.IsWaitingForCursorClick);
            if (m_ClickToPlay.activeSelf != clickToPlay)
            {
                m_ClickToPlay.SetActive(clickToPlay);
            }
        }

        #endregion

        #region Building

        private Font Font => m_Settings.Font;

        private Font Bold => m_Settings.BoldFont;

        private Font Heavy => m_Settings.HeavyFont;

        private void Build()
        {
            Canvas canvas = HudUi.Canvas("Election HUD", SortingOrder, transform);
            m_Root = canvas.gameObject.AddComponent<CanvasGroup>();
            m_Root.alpha = 0f;
            m_Root.interactable = false;
            m_Root.blocksRaycasts = false;
            Transform root = canvas.transform;

            // --- Logo with the time: always there.
            HorizontalLayoutGroup bug = HudUi.Row("Logo", root, 0f);
            HudUi.Place((RectTransform)bug.transform, new Vector2(0f, 1f), new Vector2(Margin, -Margin), new Vector2(0f, 60f));
            Text logo = HudUi.Chip("Channel", bug.transform, Heavy, 30, HudColors.Ink, HudColors.Paper, 14);
            logo.text = "CTV<size=16><color=" + HudColors.Hex(HudColors.Red) + ">24</color></size>";

            HorizontalLayoutGroup live = HudUi.Row("Live", bug.transform, 8f, new RectOffset(13, 13, 0, 0), HudColors.Red, false, TextAnchor.MiddleCenter);
            live.childForceExpandHeight = false;
            Image dot = HudUi.Image("Dot", live.transform, Color.white, HudUi.Circle);
            dot.gameObject.AddComponent<LayoutElement>().preferredWidth = 13f;
            dot.GetComponent<LayoutElement>().preferredHeight = 13f;
            m_LiveText = HudUi.Text("Text", live.transform, Bold, 22, Color.white, TextAnchor.MiddleCenter);
            m_LiveChip = live.gameObject;
            m_LiveChip.SetActive(false);

            m_Time = HudUi.Chip("Time", bug.transform, Bold, 38, Color.white, HudColors.Panel, 17);
            m_Time.text = "08:00";
            m_SpeedText = HudUi.Chip("Speed", bug.transform, Heavy, 21, HudColors.Ink, HudColors.Yellow, 10);
            m_SpeedChip = m_SpeedText.transform.parent.gameObject;
            m_SpeedChip.SetActive(false);

            // --- The popup card under the logo: its own column (#3542). It keeps the row it always
            // had, but it no longer grows to the right into the alarm zone - a long headline wraps
            // and the card grows downward instead.
            float cardWidth = HudZones.PopupWidth(HudUi.ReferenceResolution.x);
            VerticalLayoutGroup update = HudUi.Column("Message", root, 3f);
            HudUi.Place((RectTransform)update.transform, new Vector2(0f, 1f), new Vector2(Margin, MessageY), new Vector2(cardWidth, 44f));
            m_UpdateTag = HudUi.Chip("Tag", update.transform, Heavy, 25, HudColors.Red, HudColors.Paper, 12);
            m_UpdateTagBox = m_UpdateTag.transform.parent.GetComponent<Image>();
            m_UpdateMsg = HudUi.Block("Text", update.transform, Font, 25, Color.white, HudColors.Panel, 15, 7);
            m_UpdateMsgBox = m_UpdateMsg.transform.parent.GetComponent<Image>();
            m_UpdateFader = Fader(update.gameObject, new Vector2(-28f, 0f));

            // --- NOW: the open time windows (expanded). Same card, same column - and never at the
            // same time as a message: one zone, one occupant.
            VerticalLayoutGroup now = HudUi.Column("Now", root, 4f);
            HudUi.Place((RectTransform)now.transform, new Vector2(0f, 1f), new Vector2(Margin, MessageY), new Vector2(cardWidth, 32f));
            m_NowLabel = HudUi.Chip("Label", now.transform, Bold, 22, HudColors.Ink, HudColors.Paper, 11);
            m_NowRow = HudUi.Row("Windows", now.transform, 7f).transform;
            for (int i = 0; i < 2; i++)
            {
                HorizontalLayoutGroup chip = HudUi.Row("Window " + (i + 1), m_NowRow, 7f, new RectOffset(11, 11, 0, 0), HudColors.PanelSoft, false, TextAnchor.MiddleCenter);
                chip.childForceExpandHeight = false;
                Image chipDot = HudUi.Image("Dot", chip.transform, HudColors.ClosedDot, HudUi.Circle);
                var size = chipDot.gameObject.AddComponent<LayoutElement>();
                size.preferredWidth = size.preferredHeight = 11f;
                Text text = HudUi.Text("Text", chip.transform, Bold, 22, Color.white, TextAnchor.MiddleCenter);
                m_NowChips.Add((chip.GetComponent<Image>(), chipDot, text));
            }

            m_NowFader = Fader(now.gameObject, new Vector2(-28f, 0f));

            BuildScore(root);
            BuildDisguise(root);
            BuildPaper(root);
            BuildProjection(root);
            BuildTicker(root);

            // --- "Click to play": below the middle, where the player looks.
            HorizontalLayoutGroup click = HudUi.Row("Click To Play", root, 0f, null, null, true, TextAnchor.MiddleCenter);
            HudUi.Place((RectTransform)click.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, -90f), new Vector2(0f, 52f));
            m_ClickToPlayText = HudUi.Chip("Text", click.transform, Heavy, 28, HudColors.Ink, HudColors.Paper, 18);
            m_ClickToPlay = click.gameObject;
            m_ClickToPlay.SetActive(false);

            // --- The stamp of a report (#3641), the look of SIGNED at the counting table.
            m_ReportStamp = HudStamp.Create("Report Stamp", root, Heavy, Bold, new Vector2(0f, ReportStampY));
            m_ReportStamp.Landed += OnReportStampLanded;
        }

        /// <summary>
        /// The score bug, top right (#3542): lead, suspicion, money and - at night - the boxes still
        /// open, in that order of importance. It is up the whole time, by day as well, which the
        /// campaign fund never was: measured over a run the money stood on screen 46 % of the time and
        /// the lead 19 %, so the game showed the means more than twice as often as the goal.
        ///
        /// It is also the only place where a change of a number appears, as a short delta beside it.
        /// That is what lets the popups drop every message that only said a number had moved.
        /// </summary>
        private void BuildScore(Transform root)
        {
            Image box = HudUi.Image("Score", root, HudColors.Panel);
            RectTransform rect = HudUi.Place(box.rectTransform, new Vector2(1f, 1f), new Vector2(-Margin, -Margin),
                new Vector2(HudZones.ScoreWidth, ScoreHeightNight));
            m_ScoreBox = rect;

            // --- Lead: the number the whole game is about.
            RectTransform lead = ScoreRow(rect, 0f, LeadRowHeight, "Lead", out m_ScoreLeadLabel);
            HorizontalLayoutGroup leadValue = ScoreValues(lead, LeadRowHeight);
            m_ScoreLeadDelta = HudUi.Text("Delta", leadValue.transform, Heavy, 20, HudColors.GreenText, TextAnchor.MiddleRight);
            m_ScoreLeadDeltaGroup = m_ScoreLeadDelta.gameObject.AddComponent<CanvasGroup>();
            m_ScoreLeadDeltaGroup.alpha = 0f;
            m_ScoreLead = HudUi.Text("Value", leadValue.transform, Heavy, 40, Color.white, TextAnchor.MiddleRight);

            // --- Suspicion: a bar, because its distance to 100 is what matters, not its digits.
            RectTransform susp = ScoreRow(rect, LeadRowHeight, RowHeight, "Suspicion", out m_ScoreSuspicionLabel);
            HorizontalLayoutGroup suspValue = ScoreValues(susp, RowHeight);
            Image back = HudUi.Image("Bar", suspValue.transform, new Color(1f, 1f, 1f, 0.14f));
            var barSize = back.gameObject.AddComponent<LayoutElement>();
            barSize.preferredWidth = 104f;
            barSize.preferredHeight = 11f;
            m_ScoreSuspicionFill = HudUi.Image("Fill", back.rectTransform, HudColors.Amber);
            HudUi.Fill(m_ScoreSuspicionFill.rectTransform);
            m_ScoreSuspicionFill.type = Image.Type.Filled;
            m_ScoreSuspicionFill.fillMethod = Image.FillMethod.Horizontal;
            m_ScoreSuspicionFill.fillAmount = 0f;
            m_ScoreSuspicion = HudUi.Text("Value", suspValue.transform, Heavy, 24, Color.white, TextAnchor.MiddleRight);

            // --- Money, with the change beside it instead of in a box of its own.
            RectTransform money = ScoreRow(rect, LeadRowHeight + RowHeight, MoneyRowHeight, "Campaign Fund", out m_FundLabel);
            HorizontalLayoutGroup moneyValue = ScoreValues(money, MoneyRowHeight);
            m_DeltaText = HudUi.Text("Change", moneyValue.transform, Heavy, 22, HudColors.GreenText, TextAnchor.MiddleRight);
            m_DeltaGroup = m_DeltaText.gameObject.AddComponent<CanvasGroup>();
            m_DeltaGroup.alpha = 0f;
            m_FundAmount = HudUi.Text("Amount", moneyValue.transform, Heavy, 32, Color.white, TextAnchor.MiddleRight);

            Image stamp = HudUi.Image("Debt", money, new Color(0.08f, 0.02f, 0.02f, 0.55f));
            HudUi.Place(stamp.rectTransform, new Vector2(0f, 0.5f), new Vector2(6f, 0f), new Vector2(104f, 34f));
            stamp.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 12f);
            Image frame = HudUi.Image("Frame", stamp.rectTransform, HudColors.Danger, HudUi.Frame);
            HudUi.Fill(frame.rectTransform);
            m_DebtText = HudUi.Text("Text", stamp.rectTransform, Heavy, 22, HudColors.Danger, TextAnchor.MiddleCenter);
            HudUi.Fill(m_DebtText.rectTransform);
            m_DebtStamp = stamp.gameObject;
            m_DebtStamp.SetActive(false);

            // --- Boxes still open: only at night, and it replaces the chip that used to float in the
            // middle of the screen on the same coordinates as the catch warning.
            RectTransform boxes = ScoreRow(rect, LeadRowHeight + RowHeight + MoneyRowHeight, RowHeight, "Boxes", out m_ScoreBoxesLabel);
            HorizontalLayoutGroup boxesValue = ScoreValues(boxes, RowHeight);
            m_ScoreBoxes = HudUi.Text("Value", boxesValue.transform, Heavy, 28, Color.white, TextAnchor.MiddleRight);
            m_ScoreBoxesRow = boxes.gameObject;
            m_ScoreBoxesRow.SetActive(false);

            // --- The player's own people (#3504): how many still work and what they brought in.
            // Under the boxes row, and only ever one of the two shows - the complices work by
            // day, the boxes are counted at night - so the bug never grows past five rows.
            RectTransform crew = ScoreRow(rect, LeadRowHeight + RowHeight + MoneyRowHeight, RowHeight, "Crew", out m_ScoreCrewLabel);
            HorizontalLayoutGroup crewValue = ScoreValues(crew, RowHeight);
            m_ScoreCrew = HudUi.Text("Value", crewValue.transform, Heavy, 28, Color.white, TextAnchor.MiddleRight);
            m_ScoreCrewRow = crew.gameObject;
            m_ScoreCrewRow.SetActive(false);

            m_FundFader = Fader(box.gameObject, new Vector2(28f, 0f));

            // The score bug outlives the rest of the HUD: in a booth and at the counting table the
            // election HUD fades out (the camera is focused), but lead, suspicion and boxes are exactly
            // what is needed there. Its fader's group ignores the root's fade, so it can stay.
            box.GetComponent<CanvasGroup>().ignoreParentGroups = true;

            // And it lies above the booth's and the counting table's HUD (#3620): their panels hang
            // under it now (HudZones.UnderScoreTop) instead of covering it.
            Canvas own = box.gameObject.AddComponent<Canvas>();
            own.overrideSorting = true;
            own.sortingOrder = HudZones.ScoreSortingOrder;
        }

        /// <summary>One line of the score bug: a quiet label on the left, the value block on the right.</summary>
        private RectTransform ScoreRow(RectTransform parent, float top, float height, string name, out Text label)
        {
            RectTransform row = HudUi.Rect(name, parent);
            HudUi.Place(row, new Vector2(0f, 1f), new Vector2(0f, -top), new Vector2(HudZones.ScoreWidth, height));
            if (top > 0f)
            {
                Image line = HudUi.Image("Line", row, new Color(1f, 1f, 1f, 0.1f));
                HudUi.Place(line.rectTransform, new Vector2(0f, 1f), new Vector2(14f, 0f), new Vector2(HudZones.ScoreWidth - 28f, 1f));
            }

            label = HudUi.Text("Label", row, Bold, 17, new Color(1f, 1f, 1f, 0.62f), TextAnchor.MiddleLeft);
            HudUi.Place(label.rectTransform, new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(150f, height));
            return row;
        }

        /// <summary>The right-hand block of a score line: it sizes to its contents and hangs on the margin.</summary>
        private static HorizontalLayoutGroup ScoreValues(RectTransform row, float height)
        {
            HorizontalLayoutGroup values = HudUi.Row("Values", row, 8f, null, null, true, TextAnchor.MiddleRight);
            values.childForceExpandHeight = false;
            HudUi.Place((RectTransform)values.transform, new Vector2(1f, 0.5f), new Vector2(-14f, 0f), new Vector2(0f, height));
            return values;
        }

        private void BuildDisguise(Transform root)
        {
            HorizontalLayoutGroup row = HudUi.Row("Disguise", root, 10f, new RectOffset(15, 15, 0, 0), HudColors.PanelSoft);
            row.childForceExpandHeight = false;
            row.childAlignment = TextAnchor.MiddleRight;
            // Under the score bug at its tallest (#3631): at -164 it lay behind the bug since #3542, which
            // grew down to 210 with the boxes or crew row.
            HudUi.Place((RectTransform)row.transform, new Vector2(1f, 1f), new Vector2(-Margin, -HudZones.UnderScoreTop), new Vector2(0f, 36f));
            m_DisguiseBox = row.GetComponent<Image>();
            m_DisguiseText = HudUi.Text("Text", row.transform, Bold, 22, Color.white, TextAnchor.MiddleRight);
            HorizontalLayoutGroup dots = HudUi.Row("Outfits", row.transform, 6f, null, null, false, TextAnchor.MiddleCenter);
            dots.childForceExpandHeight = false;
            for (int i = 0; i < m_Dots.Length; i++)
            {
                Image dot = HudUi.Image("Outfit " + (i + 1), dots.transform, HudColors.Paper, HudUi.Frame);
                var size = dot.gameObject.AddComponent<LayoutElement>();
                size.preferredWidth = 17f;
                size.preferredHeight = 25f;
                m_Dots[i] = dot;
            }

            m_DisguiseFader = Fader(row.gameObject, new Vector2(28f, 0f));
        }

        /// <summary>One chip under the disguise (#3631): "Pocket 4/6 · Printer 5/5".</summary>
        private void BuildPaper(Transform root)
        {
            HorizontalLayoutGroup row = HudUi.Row("Paper", root, 10f, new RectOffset(15, 15, 0, 0), HudColors.PanelSoft);
            row.childForceExpandHeight = false;
            row.childAlignment = TextAnchor.MiddleRight;
            HudUi.Place((RectTransform)row.transform, new Vector2(1f, 1f), new Vector2(-Margin, -HudZones.UnderScoreTop - 44f), new Vector2(0f, 36f));
            m_PaperBox = row.GetComponent<Image>();
            m_PaperText = HudUi.Text("Text", row.transform, Bold, 22, Color.white, TextAnchor.MiddleRight);
            m_PaperFader = Fader(row.gameObject, new Vector2(28f, 0f));
        }

        /// <summary>
        /// The paper chip: only in the expanded HUD and only once a printer is owned or the pocket
        /// holds some - ballots or the egg (#3660, "Egg 1/1" beside the ballots).
        /// </summary>
        private void RefreshPaper(bool expanded)
        {
            PoliticalShift.Printing.PaperStock paper = m_Manager.Paper;
            int level = m_Manager.PrinterLevel;
            bool egg = m_Manager.Egg.HasEgg;
            bool ballots = level > 0 || paper.Pocket > 0;
            bool show = expanded && (ballots || egg);
            m_PaperFader.Visible = show;
            bool eggGone = !show && m_PaperShowedEgg && !egg;
            if ((!show && !eggGone) || !m_Texts.IsReady)
            {
                return;
            }

            // Written once more as the egg goes into the microwave, then left to fade.
            m_PaperShowedEgg = show && egg;

            int tray = m_Manager.Printer.TrayCapacity;
            bool full = level > 0 && paper.IsTrayFull(tray);
            string pocket = ballots ? m_Texts.Get("paper_pocket", paper.Pocket, m_Manager.PocketSize) : string.Empty;
            string eggs = egg || eggGone
                ? (ballots ? "  ·  " : string.Empty) + m_Texts.Get(PoliticalShift.GuardRoom.EggTexts.PocketChipKey, egg ? 1 : 0, PoliticalShift.GuardRoom.EggRules.PocketSize)
                : string.Empty;
            string printer = level <= 0 ? string.Empty
                : full ? "  ·  " + m_Texts.Get("paper_printer_full")
                : "  ·  " + m_Texts.Get("paper_printer", paper.Tray, tray);
            m_PaperText.text = pocket + eggs + printer;
            m_PaperBox.color = full ? HudColors.Red : HudColors.PanelSoft;
        }

        private void BuildProjection(Transform root)
        {
            Image panel = HudUi.Image("Projection", root, HudColors.PanelStrong);
            RectTransform rect = HudUi.Place(panel.rectTransform, new Vector2(0f, 0f), new Vector2(Margin, 25f), new Vector2(710f, 206f));

            Image top = HudUi.Image("Title Bar", rect, HudColors.Paper);
            top.rectTransform.anchorMin = new Vector2(0f, 1f);
            top.rectTransform.anchorMax = new Vector2(1f, 1f);
            top.rectTransform.pivot = new Vector2(0.5f, 1f);
            top.rectTransform.sizeDelta = new Vector2(0f, 38f);
            top.rectTransform.anchoredPosition = Vector2.zero;
            m_ProjectionTitle = HudUi.Text("Title", top.rectTransform, Heavy, 23, HudColors.Ink, TextAnchor.MiddleLeft);
            HudUi.Fill(m_ProjectionTitle.rectTransform).offsetMin = new Vector2(15f, 0f);
            m_ProjectionDesk = HudUi.Text("Desk", top.rectTransform, Heavy, 23, HudColors.Red, TextAnchor.MiddleRight);
            HudUi.Fill(m_ProjectionDesk.rectTransform).offsetMax = new Vector2(-15f, 0f);

            BuildCandidateRow(rect, -52f, Party.Red, out m_RedName, out m_RedParty, out m_RedBar, out m_RedPercent);
            BuildCandidateRow(rect, -110f, Party.Blue, out m_BlueName, out m_BlueParty, out m_BlueBar, out m_BluePercent);

            Image line = HudUi.Image("Line", rect, new Color(1f, 1f, 1f, 0.14f));
            HudUi.Place(line.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 38f), new Vector2(710f, 2f));
            m_Votes = HudUi.Text("Votes", rect, Bold, 22, Color.white, TextAnchor.MiddleLeft);
            HudUi.Place(m_Votes.rectTransform, new Vector2(0f, 0f), new Vector2(15f, 4f), new Vector2(340f, 32f));
            m_Lead = HudUi.Text("Lead", rect, Bold, 22, Color.white, TextAnchor.MiddleRight);
            HudUi.Place(m_Lead.rectTransform, new Vector2(1f, 0f), new Vector2(-15f, 4f), new Vector2(340f, 32f));

            m_ProjectionFader = Fader(panel.gameObject, new Vector2(0f, -23f));
        }

        private void BuildCandidateRow(RectTransform parent, float y, Party party, out Text name, out Text partyLabel, out Image bar, out Text percent)
        {
            RectTransform row = HudUi.Rect(party + " Row", parent);
            HudUi.Place(row, new Vector2(0f, 1f), new Vector2(0f, y), new Vector2(710f, 52f));
            // The duel's party colour (#3512): Olaf against Fritz is red against black.
            Color partyColor = GameManager.PartyColorOf(party);

            // A dot in the party colour in front of the name.
            Image dot = HudUi.Image("Party Colour", row, partyColor, HudUi.Circle);
            HudUi.Place(dot.rectTransform, new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(24f, 24f));
            if (partyColor.grayscale < DarkParty)
            {
                // A black party (#3512, Fritz) would vanish on the dark panel: a faint light rim.
                Outline rim = dot.gameObject.AddComponent<Outline>();
                rim.effectColor = new Color(1f, 1f, 1f, 0.45f);
                rim.effectDistance = new Vector2(1.5f, -1.5f);
            }

            name = HudUi.Text("Name", row, Heavy, 26, Color.white, TextAnchor.UpperLeft);
            HudUi.Place(name.rectTransform, new Vector2(0f, 1f), new Vector2(56f, -2f), new Vector2(190f, 30f));
            partyLabel = HudUi.Text("Party", row, Bold, 16, HudColors.Muted, TextAnchor.UpperLeft);
            HudUi.Place(partyLabel.rectTransform, new Vector2(0f, 1f), new Vector2(56f, -30f), new Vector2(190f, 20f));

            Image back = HudUi.Image("Bar", row, new Color(1f, 1f, 1f, 0.1f));
            HudUi.Place(back.rectTransform, new Vector2(0f, 0.5f), new Vector2(250f, 0f), new Vector2(350f, 27f));
            bar = HudUi.Image("Fill", back.rectTransform, partyColor);
            HudUi.Fill(bar.rectTransform);
            bar.type = Image.Type.Filled;
            bar.fillMethod = Image.FillMethod.Horizontal;
            bar.fillAmount = 0.5f;

            percent = HudUi.Text("Percent", row, Heavy, 35, Color.white, TextAnchor.MiddleRight);
            HudUi.Place(percent.rectTransform, new Vector2(1f, 0.5f), new Vector2(-15f, 0f), new Vector2(90f, 40f));
        }

        private void BuildTicker(Transform root)
        {
            HorizontalLayoutGroup band = HudUi.Row("Ticker", root, 0f, null, HudColors.Paper, false);
            var rect = (RectTransform)band.transform;
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(1f, 0f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.sizeDelta = new Vector2(0f, 48f);
            rect.anchoredPosition = Vector2.zero;
            band.childForceExpandWidth = false;

            m_TickerLabel = HudUi.Chip("Label", band.transform, Heavy, 24, Color.white, HudColors.Red, 17);
            RectTransform view = HudUi.Rect("View", band.transform);
            view.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            m_Ticker = view.gameObject.AddComponent<NewsTicker>();
            m_Ticker.Build(Font, 25, HudColors.Ink);
            m_Ticker.Speed = m_Settings.TickerSpeed;

            m_TickerFader = Fader(band.gameObject, new Vector2(0f, -23f));
        }

        private static HudFader Fader(GameObject go, Vector2 hiddenOffset)
        {
            var fader = go.AddComponent<HudFader>();
            fader.Init(hiddenOffset);
            return fader;
        }

        #endregion

        #region Data

        private void ResolvePlayer()
        {
            PlayerController player = m_Manager.Player;
            if (player == m_Player)
            {
                return;
            }

            if (m_Health != null)
            {
                m_Health.StoodUp -= OnStoodUp;
            }

            m_Player = player;
            m_Health = player != null ? player.GetComponent<PlayerHealth>() : null;
            m_Tools = player != null ? player.GetComponent<PlayerTools>() : null;
            if (m_Health != null)
            {
                m_Health.StoodUp += OnStoodUp;
            }
        }

        private bool CanShow()
        {
            return CanShowScore() && !m_Player.IsCameraFocused;
        }

        /// <summary>
        /// The score bug stays up where the rest of the HUD steps aside: in a booth and at the counting
        /// table the camera is focused, and that is where the lead, the suspicion and the boxes left
        /// matter most (#3542). It goes only for the things that replace the whole screen.
        /// </summary>
        private bool CanShowScore()
        {
            // The end screen (#3481) takes over once it is up.
            if (m_Manager.IsInMainMenu || m_Manager.IsPaused || m_Player == null || m_Manager.IsElectionOver)
            {
                return false;
            }

            if (m_Health != null && m_Health.IsKnockedOut)
            {
                return false;
            }

            // The shop fills the view with its own header (balance) - the bug would lie on it (#3699).
            if (PoliticalShift.Shop.ShopScreen.IsAnyOpen)
            {
                return false;
            }

            PlayerCamera playerCamera = m_Player.Camera;
            return playerCamera == null || playerCamera.FadeAlpha < 0.5f;
        }

        private void Subscribe()
        {
            if (m_Subscribed || m_Manager == null)
            {
                return;
            }

            m_Subscribed = true;
            ElectionSchedule schedule = m_Manager.Schedule;
            m_Manager.StageNameChanged += OnStageNameChanged;
            m_Manager.Clock.MinuteChanged += OnMinute;
            m_Manager.Clock.Finished += OnFinished;
            schedule.Voting.Opened += OnVotingOpened;
            schedule.Voting.Closed += OnVotingClosed;
            schedule.Voting.WindowChanged += OnVotingWindowChanged;
            schedule.Counting.Opened += OnCountingOpened;
            schedule.Counting.WindowChanged += OnCountingWindowChanged;
            m_Manager.Votes.Changed += MarkDirty;
            m_Manager.Official.Changed += MarkDirty;
            m_Manager.Wallet.Changed += OnWalletChanged;
            m_Manager.Disguise.Changed += OnDisguiseChanged;
            VotingBooth.VisitEnded += OnVisitEnded;
            PoliticalShift.Printing.BallotPrinter.TrayFilled += OnPrinterFull;
            PoliticalShift.GuardRoom.EggCarton.Delivered += OnEggsDelivered;

            m_LastBalance = m_Manager.Wallet.Balance;
            m_Fund.SetImmediate(m_LastBalance);
            m_LastVotingEnd = schedule.Voting.EndMinute;
            m_LastCountingEnd = schedule.Counting.EndMinute;
            m_LastOutfit = m_Manager.Disguise.CurrentOutfit;
            m_Ended = m_Manager.Clock.IsFinished;

            if (schedule.Voting.IsOpen && m_Manager.Clock.ElapsedMinutes < 1f)
            {
                // Which election the day is about (#3520) - the name may still be loading.
                AnnounceElection();

                // New ballots today (mixed, copied) make the first headline.
                string ballots = BallotDifficultyRules.HeadlineKey(BallotDifficultyRules.Current);
                if (ballots != null)
                {
                    Alert(ballots == "head_ballots_copy" ? "msg_ballots_copy" : "msg_ballots_shuffled");
                    Headline(ballots);
                }
                else
                {
                    Headline("head_polls_open");
                }

                // A third candidate on the ballots who is not standing at all (#3523).
                if (BallotDifficultyRules.CurrentMisprint)
                {
                    Alert(BallotDifficultyRules.MisprintMessageKey, BallotLayout.NameOf(BallotLayout.MisprintOption));
                    Headline(BallotDifficultyRules.MisprintHeadlineKey, BallotLayout.NameOf(BallotLayout.MisprintOption));
                }
            }
        }

        private void Unsubscribe()
        {
            if (!m_Subscribed)
            {
                return;
            }

            m_Subscribed = false;
            GameManager manager = GameManager.Instance;
            if (manager != null)
            {
                manager.StageNameChanged -= OnStageNameChanged;
                manager.Clock.MinuteChanged -= OnMinute;
                manager.Clock.Finished -= OnFinished;
                manager.Schedule.Voting.Opened -= OnVotingOpened;
                manager.Schedule.Voting.Closed -= OnVotingClosed;
                manager.Schedule.Voting.WindowChanged -= OnVotingWindowChanged;
                manager.Schedule.Counting.Opened -= OnCountingOpened;
                manager.Schedule.Counting.WindowChanged -= OnCountingWindowChanged;
                manager.Votes.Changed -= MarkDirty;
                manager.Official.Changed -= MarkDirty;
                manager.Wallet.Changed -= OnWalletChanged;
                manager.Disguise.Changed -= OnDisguiseChanged;
            }

            VotingBooth.VisitEnded -= OnVisitEnded;
            PoliticalShift.Printing.BallotPrinter.TrayFilled -= OnPrinterFull;
            PoliticalShift.GuardRoom.EggCarton.Delivered -= OnEggsDelivered;
            if (m_Health != null)
            {
                m_Health.StoodUp -= OnStoodUp;
            }
        }

        /// <summary>The printer's tray has just filled (#3631): once per filling, a LIVE line - it prints no more until emptied.</summary>
        private void OnPrinterFull()
        {
            Info("msg_printer_full");
        }

        /// <summary>Eggs bought while the level runs (#3660): a LIVE line where the carton stands.</summary>
        private void OnEggsDelivered()
        {
            Info(PoliticalShift.GuardRoom.EggTexts.DeliveredKey);
        }

        private string Now => m_Manager != null ? m_Manager.Clock.TimeOfDay.ToString() : "08:00";

        /// <summary>
        /// The election the day is played for, as the first LIVE line and as a headline
        /// (#3520). Waits for the name of the election to arrive from the string table,
        /// and says it again in the new language after a language change.
        /// </summary>
        private void AnnounceElection()
        {
            string name = m_Manager != null ? m_Manager.StageName : string.Empty;
            if (string.IsNullOrEmpty(name) || name == m_AnnouncedElection || !m_Manager.Schedule.Voting.IsOpen)
            {
                return;
            }

            m_AnnouncedElection = name;
            Info("msg_election", name, m_Manager.Schedule.Voting.Window.End.ToString());
            Headline("head_election", name);
        }

        private void OnStageNameChanged()
        {
            m_Dirty = true;
            m_TickerDirty = true;
            AnnounceElection();
        }

        /// <summary>
        /// The smuggler card (#3581): up the first time one of the opponent's smugglers really
        /// stands in a booth with his bundle, so the player sees the yellow "?" and reads what it
        /// means in the same moment. The game time stands still while it is open, like every card.
        /// </summary>
        private void UpdateSmugglerCard()
        {
            if (m_SmugglerCard == null)
            {
                return;
            }

            if (!m_SmugglerCardSeen && m_Texts.IsReady && !m_Manager.IsElectionOver && SmugglerInABooth())
            {
                m_SmugglerCardSeen = true;
                m_SmugglerCardDue = true;
            }

            TickCard(m_SmugglerCard, ref m_SmugglerCardDue, SmugglerCardKey, "smuggler_card");
        }

        /// <summary>
        /// One of the day's cards (#3621): it opens once its moment has come and the card slot is free,
        /// holds the time with a holder of its own (the card, not this HUD - two cards used to share one,
        /// and closing either let the time run on under the other), takes a press only while it holds
        /// the slot uncovered, and gives both back when it is closed.
        /// </summary>
        private void TickCard(HudCard card, ref bool due, string seenKey, string prefix, params object[] args)
        {
            if (due && !m_Manager.IsElectionOver && CardSlot.TryTake(this, prefix))
            {
                due = false;
                PoliticalShift.Savegame.SeenCards.MarkSeen(seenKey);
                card.Open(m_Texts, prefix, args);
                m_Manager.Speed.Hold(card);
            }

            bool wasOpen = card.IsOpen;
            card.Tick(m_Texts, CardSlot.CanConfirm(this, prefix));
            if (wasOpen && !card.IsOpen)
            {
                m_Manager.Speed.Release(card);
                CardSlot.Release(this, prefix);
            }
        }

        /// <summary>
        /// The forger card (#3691): up the first time the opponent's man among the poll workers
        /// wears his yellow "?", so the player reads what it means while it hangs over a head in
        /// the counting room - the smuggler card of the night. Time stands still while it is open.
        /// </summary>
        private void UpdateForgerCard()
        {
            if (m_ForgerCard == null)
            {
                return;
            }

            if (!m_ForgerCardSeen && m_Texts.IsReady && !m_Manager.IsElectionOver && ForgerShowsSign())
            {
                m_ForgerCardSeen = true;
                m_ForgerCardDue = true;
            }

            TickCard(m_ForgerCard, ref m_ForgerCardDue, ForgerCardKey, "forger_card");
        }

        /// <summary>The opponent's forger wears his yellow "?" right now.</summary>
        private static bool ForgerShowsSign()
        {
            CountingCentre centre = CountingCentre.Instance;
            if (centre == null || !centre.IsNight)
            {
                return false;
            }

            foreach (CountingHelper helper in centre.Helpers)
            {
                if (helper != null && helper.ShowsForgerSign)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>One of the opponent's smugglers is in a booth with his bundle right now.</summary>
        private static bool SmugglerInABooth()
        {
            foreach (PoliticalShift.Voters.VoterNpc voter in PoliticalShift.Voters.VoterNpc.Active)
            {
                if (voter != null && voter.TryGetComponent(out PoliticalShift.Voters.SmugglerVoter smuggler)
                    && smuggler.IsSmugglingNow)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// The complice card (#3504): up the first time one of them is really being checked, so
        /// the player reads what the red "!" means while it is standing over a head in front of
        /// him. The game time stands still while it is open.
        /// </summary>
        private void UpdateAccompliceCard()
        {
            if (m_AccompliceCard == null)
            {
                return;
            }

            if (!m_AccompliceCardSeen && m_Texts.IsReady && !m_Manager.IsElectionOver
                && m_Accomplices != null && m_Accomplices.Checked != null)
            {
                m_AccompliceCardSeen = true;
                m_AccompliceCardDue = true;
            }

            TickCard(m_AccompliceCard, ref m_AccompliceCardDue, AccompliceCardKey, "accomplice_card", "E");
        }

        private void Info(string key, params object[] args)
        {
            m_Messages.Enqueue(new Message { Key = key, Args = args, Tone = Tone.Live });
        }

        private void Alert(string key, params object[] args)
        {
            m_Messages.Enqueue(new Message { Key = key, Args = args, Tone = Tone.Breaking }, true);
        }

        /// <summary>
        /// What one of the player's own doings came to (#3582): a card that says whether it
        /// worked and what it changed - a complice warned in time, or one exposed and what he cost.
        ///
        /// The interactions of the automation report through here, because a number moving in
        /// the score bug does not say what the player caused - all but the reports of voters and
        /// poll workers, which get their stamp instead (ReportStamp, #3641). It jumps the queue
        /// like an alert: the answer to a key the player just pressed may not wait behind a
        /// headline.
        /// </summary>
        public void Report(bool hit, string key, params object[] args)
        {
            m_Messages.Enqueue(new Message { Key = key, Args = args, Tone = Tone.Verdict, Hit = hit }, true);
        }

        /// <summary>
        /// The answer to a report (#3641): a voter in a booth or a poll worker at his table.
        /// A stamp slams in over the middle - CAUGHT in green or INNOCENT in red, with what it
        /// brought or cost - and when it lands, the thump of the stamp with the till or a "nope".
        ///
        /// It takes the place of the verdict card (Report) for reports: one key, one answer,
        /// and the numbers are on the stamp. The game runs on; nothing waits for it.
        /// </summary>
        public void ReportStamp(ReportVerdict verdict)
        {
            m_ReportSound = verdict.Sound;
            m_ReportStamp.Show(verdict.Hit ? HudColors.GreenText : HudColors.RedText, m_Texts.Get(verdict.TitleKey),
                m_Texts.Get(verdict.SubKey, verdict.Args), ReportStampSeconds, ReportStampFade);
        }

        /// <summary>The report stamp (for tests and probes).</summary>
        public HudStamp ReportStampView => m_ReportStamp;

        private void OnReportStampLanded()
        {
            Sfx.PlayUi(SfxSound.ReportStamp);
            Sfx.PlayUi(m_ReportSound);
        }

        /// <summary>Puts the headline of <paramref name="key"/> (Hud table) on top of the ticker.</summary>
        public void ShowHeadline(string key)
        {
            Headline(key);
        }

        private void Headline(string key, params object[] args)
        {
            m_Headlines.RemoveAll(h => h.Key == key);
            m_Headlines.Insert(0, new Message { Key = key, Args = args });
            if (m_Headlines.Count > MaxHeadlines)
            {
                m_Headlines.RemoveAt(m_Headlines.Count - 1);
            }

            m_TickerDirty = true;
        }

        private void ShowProjection(string titleKey)
        {
            m_ProjectionKey = titleKey;
            m_ProjectionTime = Now;
            m_ProjectionLeft = m_Settings.ProjectionSeconds;
            m_Dirty = true;
        }

        private void MarkDirty()
        {
            m_Dirty = true;
        }

        /// <summary>
        /// What is printed on the ballots (BallotLayout): the title and hint in the current
        /// language, the candidates' names and colours, in the HUD's heavy font. No faces (#3664,
        /// replaces the portraits of #3619): the two candidates of a duel always have different
        /// names - in the mirror duel Tsar Vlad against Comrade Vlad.
        /// </summary>
        private void PrintBallots()
        {
            m_BallotPrintDirty = false;
            Party[] parties = { Party.Red, Party.Blue };
            var names = new string[parties.Length];
            var colors = new Color32[parties.Length];
            for (int i = 0; i < parties.Length; i++)
            {
                names[i] = GameManager.CandidateNameOf(parties[i]);
                colors[i] = GameManager.PartyColorOf(parties[i]);
            }

            BallotLayout.Configure(m_Texts.Get("ballot_title"), m_Texts.Get("ballot_hint"), names, colors, Heavy);
        }

        private void OnTextsChanged()
        {
            m_BallotPrintDirty = true;
            m_Dirty = true;
            m_TickerDirty = true;
            m_ShowingMessage = false;
        }

        private void OnMinute(int minute)
        {
            ElectionSchedule schedule = m_Manager.Schedule;
            if (HudRules.PreWarnDue(minute, schedule.Voting.IsOpen, schedule.Voting.EndMinute, m_Settings.PreWarnMinutes))
            {
                Info("msg_closes_soon", schedule.Voting.Window.End.ToString());
            }

            if (HudRules.ProjectionDue(minute, m_Settings.ProjectionEveryHours, schedule.Voting.EndMinute, m_Manager.Clock.EndMinute))
            {
                ShowProjection("projection_title");
            }
        }

        private void OnFinished()
        {
            m_Ended = true;
            m_ProjectionKey = "final_title";
            m_ProjectionTime = Now;
            Info("msg_election_over");
            m_Dirty = true;
        }

        private void OnVotingOpened(ScheduledWindow window)
        {
            Info("msg_polls_reopened", window.Window.End.ToString());
            m_Dirty = true;
        }

        private void OnVotingClosed(ScheduledWindow window)
        {
            Info("msg_polls_closed");
            ShowProjection("polls_closed_title");
        }

        private void OnVotingWindowChanged(ScheduledWindow window)
        {
            int end = window.EndMinute;
            if (end != m_LastVotingEnd)
            {
                Info("msg_voting_hours", window.Window.End.ToString());
                if (end > m_LastVotingEnd)
                {
                    Headline("head_voting_extended");
                }

                m_LastVotingEnd = end;
            }

            m_Dirty = true;
        }

        private void OnCountingOpened(ScheduledWindow window)
        {
            // Only the overlap is news: that both windows are open at once changes what to do. The plain
            // "counting centre open until 06:00" is already said by the night's title card and by the
            // window chips of the expanded HUD - no popup for it (#3542).
            if (m_Manager.Schedule.Voting.IsOpen)
            {
                Info("msg_counting_open_overlap", window.Window.End.ToString());
            }

            m_Dirty = true;
        }

        private void OnCountingWindowChanged(ScheduledWindow window)
        {
            if (window.EndMinute != m_LastCountingEnd)
            {
                Info("msg_counting_hours", window.Window.End.ToString());
                m_LastCountingEnd = window.EndMinute;
            }

            m_Dirty = true;
        }

        private void OnWalletChanged()
        {
            int balance = m_Manager.Wallet.Balance;
            m_Fund.Add(balance - m_LastBalance);
            m_LastBalance = balance;
        }

        private void OnFundChangeShown()
        {
            m_FundAfterLeft = m_Settings.FundAfterSeconds;
        }

        private void OnDisguiseChanged()
        {
            DisguiseState disguise = m_Manager.Disguise;
            if (!disguise.IsRecognized && disguise.CurrentOutfit != m_LastOutfit && disguise.CurrentOutfit != DisguiseState.OwnClothes)
            {
                Headline("head_costume");
            }

            m_LastOutfit = disguise.CurrentOutfit;
            m_Dirty = true;
        }

        private void OnVisitEnded(VotingBooth booth, BallotSessionSummary summary)
        {
            bool outfitsLeft = m_Manager.Disguise.CostumesLeft > 0;
            if (summary.Result == BallotSessionResult.Caught)
            {
                Alert(outfitsLeft ? "msg_caught" : "msg_caught_no_outfits");
                Headline("head_caught", summary.ValidVotes + summary.InvalidVotes);
            }
            else
            {
                Alert(outfitsLeft ? "msg_seen" : "msg_seen_no_outfits");
                int number = HudRules.BoothNumber(booth != null ? booth.name : null);
                if (booth != null && booth.LastVisitSetRecord)
                {
                    // A new booth record makes the headlines.
                    Headline("head_booth_record", number > 0 ? number : Random.Range(1, 11), summary.ValidFor((int)m_Manager.PlayerParty));
                }
                else
                {
                    Headline("head_suspicious", number > 0 ? number : Random.Range(1, 11));
                }
            }

            m_Dirty = true;
        }

        /// <summary>Follows the counting centre of the level for its news.</summary>
        private void WatchCentre(CountingCentre centre)
        {
            if (centre == m_Centre)
            {
                return;
            }

            if (m_Centre != null)
            {
                m_Centre.News -= OnCountingNews;
            }

            m_Centre = centre;
            if (m_Centre != null)
            {
                m_Centre.News += OnCountingNews;
            }
        }

        private void OnCountingNews(CountingNews news, int value)
        {
            int penalty = m_Manager != null ? m_Manager.CountingSettings.SuspicionPerCatch : 0;
            switch (news)
            {
                case CountingNews.Footsteps:
                    // No popup: the supervisor's own lane says it, bigger and in the right place.
                    break;
                case CountingNews.PostalStarted:
                    // The postal ballots come in over the day (#3573): saying so once is what
                    // keeps the projection readable - the numbers move without a voter in sight.
                    Info("msg_postal_start", value);
                    Headline("head_postal");
                    break;
                case CountingNews.Postal:
                    Alert(value > 0 ? "msg_postal_behind" : "msg_postal_ahead", Mathf.Abs(value));
                    break;
                case CountingNews.Counted:
                    // No popup: the player signed the box himself. The lead and the money move in the
                    // score bug, which is where every change of a number belongs (#3542).
                    if (value > 0)
                    {
                        Headline("head_counted", value);
                    }

                    break;
                case CountingNews.HelperTook:
                    // No popup: the poll worker visibly carries the box off and the lead drops. The most
                    // frequent message of the whole game (24 % of all popups) and it asked for nothing.
                    break;
                case CountingNews.OwnManWarned:
                    // A verdict, not news: the player pressed a key and has to see that it
                    // worked (#3582). The score bug would only show that nothing changed.
                    //
                    // Both vessels every time, and neither needs to ask where the player is: the
                    // card is only visible while he walks, the stamp only at the table, so
                    // exactly one of them shows.
                    Report(true, "msg_warned");
                    m_Counting?.ShowReport(true, "ct_warned", "ct_warned_sub");
                    break;
                case CountingNews.OwnManExposed:
                    Report(false, "msg_exposed", value,
                        m_Manager != null ? m_Manager.CountingSettings.ExposureSuspicion : 0);
                    m_Counting?.ShowReport(false, "ct_exposed", "ct_exposed_sub", value);
                    Headline("head_caught_counting");
                    break;
                case CountingNews.CaughtBox:
                    Alert("msg_caught_box", penalty);
                    Headline("head_caught_counting");
                    break;
                default:
                    Alert("msg_caught_counting", penalty);
                    Headline("head_caught_counting");
                    break;
            }

            m_Dirty = true;
        }

        private void OnStoodUp()
        {
            // Tasered by a guard or beaten by a voter - the hour is the same, the reason is not.
            PoliticalShift.Health.PlayerHealth health = m_Manager != null && m_Manager.Player != null
                ? m_Manager.Player.GetComponent<PoliticalShift.Health.PlayerHealth>()
                : null;
            Info(health != null && health.WasTasered ? "msg_tasered" : "msg_knocked_out", Now);

            // And what the guard took off him while he lay there (#3677).
            if (m_Manager != null && m_Manager.Confiscated.TryTakeNews(out PoliticalShift.Tools.PlayerAttack weapon))
            {
                Info(PoliticalShift.Tools.ConfiscatedWeapons.NewsKey(weapon));
            }

            Headline("head_wake_up");
        }

        #endregion

        #region Showing

        private void ApplyMessage()
        {
            bool has = m_Messages.HasCurrent;
            m_UpdateFader.Visible = has;
            m_LiveChip.SetActive(has);
            if (!has)
            {
                return;
            }

            Message message = m_Messages.Current;
            if (m_ShowingMessage && m_ShownVersion == m_Messages.Version && m_UpdateMsg.text.Length > 0)
            {
                return;
            }

            m_ShowingMessage = true;
            m_ShownVersion = m_Messages.Version;
            // Three looks, one card (#3582): the channel's LIVE, its BREAKING, and the verdict on
            // what the player just did - a green CAUGHT when it worked, a yellow FALSE ALARM over
            // red when it did not.
            bool verdict = message.Tone == Tone.Verdict;
            bool hit = verdict && message.Hit;
            m_UpdateTag.text = m_Texts.Get(verdict ? (hit ? "tag_caught" : "tag_false_alarm")
                : message.Alert ? "tag_breaking" : "tag_live");
            m_UpdateTag.color = verdict || message.Alert ? (hit ? HudColors.Paper : HudColors.Ink) : HudColors.Red;
            m_UpdateTagBox.color = hit ? HudColors.GreenBox : message.Alert ? HudColors.Yellow : HudColors.Paper;
            m_UpdateMsg.text = m_Texts.Get(message.Key, message.Args);
            m_UpdateMsgBox.color = hit ? HudColors.Panel : message.Alert ? HudColors.Red : HudColors.Panel;

            // The card's height follows the wrapped text, and the text only knows how many lines it
            // takes once it has its width. Rebuilt here, with the new text, so the box is never a line
            // short - once per message, not per frame.
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)m_UpdateMsg.transform.parent.parent);
        }

        /// <summary>
        /// The score bug every frame (#3542). It is always up - that is the whole point of it - and it
        /// is where a number that moved says so, with a delta that fades again after a moment.
        /// </summary>
        private void ApplyScore()
        {
            // Above everything of the booth and the table now, so out of the way while a card or the
            // pause holds the time (#3620).
            m_FundFader.Visible = CanShowScore() && !m_Manager.Speed.IsHeld;

            // --- Lead. Positive means the player is ahead. Behind or level the row says how many
            // votes are missing to win instead (#3620) - the number the player is looking for.
            int lead = PlayerLead();
            bool need = HudRules.ShowsNeed(lead);
            if (need != m_ShowsNeed || !m_HasShownLead)
            {
                m_ShowsNeed = need;
                m_ScoreLeadLabel.text = m_Texts.Get(need ? "score_need" : "score_lead");
            }

            if (!m_HasShownLead)
            {
                m_HasShownLead = true;
                m_ShownLead = lead;
            }
            else if (lead != m_ShownLead)
            {
                int change = lead - m_ShownLead;
                int shownChange = HudRules.ScoreValue(lead) - HudRules.ScoreValue(m_ShownLead);
                m_ShownLead = lead;
                m_LeadDeltaLeft = LeadDeltaSeconds;
                // The sign is that of the number beside it (fewer missing = minus), the colour says
                // whether it was good: green whenever the lead grew.
                int sign = shownChange != 0 ? shownChange : change;
                m_ScoreLeadDelta.text = (sign > 0 ? "+" : "−") + m_Texts.Number(Mathf.Abs(change));
                m_ScoreLeadDelta.color = change > 0 ? HudColors.GreenText : HudColors.RedText;
            }

            m_ScoreLead.text = need ? m_Texts.Number(HudRules.ScoreValue(lead)) : "+" + m_Texts.Number(lead);
            m_ScoreLead.color = !need ? HudColors.GreenText : lead < 0 ? HudColors.RedText : Color.white;
            m_LeadDeltaLeft = Mathf.Max(0f, m_LeadDeltaLeft - Time.unscaledDeltaTime);
            m_ScoreLeadDeltaGroup.alpha = Mathf.MoveTowards(m_ScoreLeadDeltaGroup.alpha,
                m_LeadDeltaLeft > 0f ? 1f : 0f, Time.unscaledDeltaTime / 0.25f);

            // --- Suspicion.
            SuspicionState suspicion = m_Manager != null ? m_Manager.Suspicion : null;
            float fraction = suspicion != null ? suspicion.Fraction : 0f;
            m_ScoreSuspicion.text = suspicion != null ? m_Texts.Number(suspicion.Value) : "0";
            m_ScoreSuspicionFill.fillAmount = Mathf.MoveTowards(m_ScoreSuspicionFill.fillAmount, fraction, Time.unscaledDeltaTime);
            Color hot = fraction >= 0.65f ? HudColors.Danger : HudColors.Amber;
            m_ScoreSuspicionFill.color = hot;
            m_ScoreSuspicion.color = fraction >= 0.65f ? HudColors.RedText : Color.white;

            // --- Money.
            int shown = m_Fund.ShownRounded;
            m_FundAmount.text = m_Texts.Money(shown);
            m_FundAmount.color = shown < 0 ? HudColors.Danger : Color.white;
            m_DebtStamp.SetActive(shown < 0);

            bool deltaOn = m_Fund.DeltaVisible;
            m_DeltaGroup.alpha = Mathf.MoveTowards(m_DeltaGroup.alpha, deltaOn ? 1f : 0f, Time.unscaledDeltaTime / 0.2f);
            if (m_Fund.Current != 0)
            {
                int amount = m_Fund.DeltaShown;
                m_DeltaText.text = m_Texts.SignedMoney(m_Fund.IsIncome ? amount : -amount);
                m_DeltaText.color = m_Fund.IsIncome ? HudColors.GreenText : HudColors.RedText;
            }

            // --- Boxes still open: the night's line, and only then.
            bool night = m_Centre != null && m_Centre.IsNight;
            if (m_ScoreBoxesRow.activeSelf != night)
            {
                m_ScoreBoxesRow.SetActive(night);
                m_ScoreBox.sizeDelta = new Vector2(HudZones.ScoreWidth, night ? ScoreHeightNight : ScoreHeightDay);
            }

            if (night)
            {
                m_ScoreBoxes.text = m_Texts.Number(OpenBoxes());
            }

            // --- The player's own people, by day, and only once he has any (#3504). It shares
            // its place with the boxes row, which only shows at night.
            m_Accomplices ??= FindAnyObjectByType<PoliticalShift.Automation.AccompliceCrew>();
            // Hired, not still standing here: a complice who has used up his costumes walks home
            // and is destroyed, and the day's number has to stay on screen after he has gone.
            bool crew = !night && m_Accomplices != null && m_Accomplices.Hired > 0;
            if (m_ScoreCrewRow.activeSelf != crew)
            {
                m_ScoreCrewRow.SetActive(crew);
                m_ScoreBox.sizeDelta = new Vector2(HudZones.ScoreWidth,
                    night || crew ? ScoreHeightNight : ScoreHeightDay);
            }

            if (crew)
            {
                m_ScoreCrew.text = m_Texts.Get("score_crew_value", m_Accomplices.Working, m_Accomplices.Votes);
            }
        }

        /// <summary>The player's lead in votes: positive while he is ahead (the projection's, inverted).</summary>
        private int PlayerLead()
        {
            if (m_Manager == null)
            {
                return 0;
            }

            VoteCounter votes = m_Manager.Votes;
            int red = votes.Get(Party.Red);
            int blue = votes.Get(Party.Blue);
            if (m_Centre != null && m_Centre.IsNight)
            {
                m_Centre.Projection(out red, out blue);
            }

            return m_Manager.OpponentParty == Party.Red ? blue - red : red - blue;
        }

        /// <summary>Ballot boxes still waiting for the player - the chip that used to float in the middle.</summary>
        private int OpenBoxes()
        {
            if (m_Centre == null)
            {
                return 0;
            }

            System.Collections.Generic.IReadOnlyList<Urn> urns = m_Centre.Urns;
            int count = 0;
            for (int i = 0; i < urns.Count; i++)
            {
                Urn urn = urns[i];
                if (urn != null && urn.Place != UrnPlace.Counted && urn.Place != UrnPlace.Helper)
                {
                    count++;
                }
            }

            return count;
        }

        private void RefreshTexts()
        {
            if (m_Manager == null)
            {
                return;
            }

            GameClock clock = m_Manager.Clock;
            m_Time.text = clock.TimeOfDay.ToString();
            m_LiveText.text = m_Texts.Get("tag_live");
            bool fast = clock.Speed > 1.001f;
            m_SpeedChip.SetActive(fast);
            if (fast)
            {
                m_SpeedText.text = "×" + clock.Speed.ToString("0");
            }

            RefreshWindows();

            m_ScoreLeadLabel.text = m_Texts.Get(m_ShowsNeed ? "score_need" : "score_lead");
            m_ScoreSuspicionLabel.text = m_Texts.Get("score_suspicion");
            m_ScoreBoxesLabel.text = m_Texts.Get("score_boxes");
            m_ScoreCrewLabel.text = m_Texts.Get("score_crew");
            m_FundLabel.text = m_Texts.Get("score_money");
            m_DebtText.text = m_Texts.Get("fund_debt");
            m_ClickToPlayText.text = m_Texts.Get("click_to_play");

            DisguiseState disguise = m_Manager.Disguise;
            m_DisguiseText.text = m_Texts.Get(!disguise.IsRecognized ? "disguise_unrecognized"
                : disguise.CostumesLeft > 0 ? "disguise_change" : "disguise_no_outfits");
            m_DisguiseBox.color = disguise.IsRecognized ? HudColors.Red : HudColors.PanelSoft;
            for (int i = 0; i < m_Dots.Length; i++)
            {
                bool full = i < disguise.CostumesLeft;
                m_Dots[i].sprite = full ? HudUi.White : HudUi.Frame;
                m_Dots[i].type = full ? Image.Type.Simple : Image.Type.Sliced;
                m_Dots[i].gameObject.SetActive(i < disguise.CostumeCount);
            }

            RefreshProjection();
            m_TickerLabel.text = "+++ CTV " + m_Texts.Get("ticker_label");
        }

        private void RefreshWindows()
        {
            ElectionSchedule schedule = m_Manager.Schedule;
            float elapsed = m_Manager.Clock.ElapsedMinutes;
            if (m_Ended)
            {
                m_NowLabel.text = m_Texts.Get("now_over");
                foreach (var chip in m_NowChips)
                {
                    chip.box.gameObject.SetActive(false);
                }

                return;
            }

            m_NowLabel.text = m_Texts.Get("now_label");
            SetWindowChip(0, schedule.Voting, elapsed, "now_voting_until", "now_voting_from");
            SetWindowChip(1, schedule.Counting, elapsed, "now_counting_until", "now_counting_from");
        }

        private void SetWindowChip(int index, ScheduledWindow window, float elapsed, string openKey, string aheadKey)
        {
            var chip = m_NowChips[index];
            bool ahead = elapsed < window.StartMinute;
            bool show = window.IsOpen || ahead;
            chip.box.gameObject.SetActive(show);
            if (!show)
            {
                return;
            }

            chip.dot.color = window.IsOpen ? HudColors.OpenDot : HudColors.ClosedDot;
            chip.text.text = window.IsOpen ? m_Texts.Get(openKey, window.Window.End.ToString()) : m_Texts.Get(aheadKey, window.Window.Start.ToString());
        }

        private void RefreshProjection()
        {
            string title = m_Ended || m_ProjectionLeft > 0f
                ? m_Texts.Get(m_ProjectionKey, m_ProjectionTime)
                : m_Texts.Get("projection_title", Now);
            m_ProjectionTitle.text = title;
            m_ProjectionDesk.text = "CTV " + m_Texts.Get("election_desk");

            m_RedName.text = GameManager.CandidateNameOf(Party.Red).ToUpperInvariant();
            m_BlueName.text = GameManager.CandidateNameOf(Party.Blue).ToUpperInvariant();
            m_RedParty.text = m_Texts.Get(GameManager.PartyNameKeyOf(Party.Red));
            m_BlueParty.text = m_Texts.Get(GameManager.PartyNameKeyOf(Party.Blue));

            VoteCounter votes = m_Manager.Votes;
            int red = votes.Get(Party.Red);
            int blue = votes.Get(Party.Blue);
            if (m_Centre != null && m_Centre.IsNight)
            {
                // At night the projection is what the count would bring as it stands.
                m_Centre.Projection(out red, out blue);
            }

            int total = red + blue;
            float redShare = total > 0 ? red / (float)total : 0.5f;
            m_RedBar.fillAmount = redShare;
            m_BlueBar.fillAmount = 1f - redShare;
            m_RedPercent.text = m_Texts.Percent(redShare * 100f);
            m_BluePercent.text = m_Texts.Percent((1f - redShare) * 100f);
            m_Votes.text = m_Texts.Get("projection_votes", m_Texts.Number(red), m_Texts.Number(blue));

            int lead = m_Manager.OpponentParty == Party.Red ? red - blue : blue - red;
            m_Lead.text = lead > 0 ? m_Texts.Get("lead_opponent", m_Texts.Number(lead))
                : lead < 0 ? m_Texts.Get("lead_you", m_Texts.Number(-lead))
                : m_Texts.Get("lead_tied");
            m_Lead.color = lead > 0 ? HudColors.RedText : lead < 0 ? HudColors.GreenText : Color.white;
        }

        private void RefreshTicker()
        {
            var line = new StringBuilder();
            string separator = "     <color=" + HudColors.Hex(HudColors.Red) + ">+++</color>     ";
            foreach (Message headline in m_Headlines)
            {
                line.Append(m_Texts.Get(headline.Key, headline.Args)).Append(separator);
            }

            foreach (string joke in m_JokeKeys)
            {
                line.Append(m_Texts.Get(joke)).Append(separator);
            }

            m_Ticker.SetContent(line.ToString());
        }

        #endregion
    }
}
