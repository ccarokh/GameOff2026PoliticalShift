using System;
using Hud;
using PoliticalShift.BallotMiniGame;
using PoliticalShift.Counting;
using PoliticalShift.Savegame;
using TimeSystem;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace PoliticalShift.Hud
{
    /**
     * The HUD of the counting night (#3428), built by the ElectionHud. Like the booth HUD it
     * makes one thing obvious: the supervisor is the danger, and the lane shows him coming.
     *
     * Always at night (walking around and at the table): the supervisor's lane at the top
     * (ElectionSupervisor.Approach), the suspicion of this election and - while he sees the
     * player faking - his attention filling up. The first time the counting centre opens, a
     * card explains the night (intake, table, collection, supervisor). While a card is open the
     * game time stands still (a GameSpeed hold); it closes by holding the left mouse button for a second
     * or with Space (HoldToConfirm) - a plain click does not close it by accident.
     *
     * At the counting table (Begin / End) it is built to make the mini game readable at a
     * glance:
     * - one line under the lane always says what to do now, with what a fake is worth
     *   (+1 / +2), and the lead if the rest were counted like this;
     * - labels sit right on the table: the key and the name on each pile (A opponent,
     *   S invalid with its limit, D your pile) and the box, plus the count on each pile;
     *   the ones the line talks about light up;
     * - under the ballot what it counts for (and why it is invalid); at the mouse what a
     *   cross there would do, or how to rub ink out;
     * - on the right the record: the piles, the invalid ones against the limit, how many
     *   ballots are left and Sign [Space] (#3632). It carries one more line once the player owns the
     *   ballot printer (#3631): how many ready-made ballots are in his pocket, or that it is empty
     *   and where to get more;
     * - over the ballot, only while it can be swapped, a label in the style of the pile labels:
     *   [W] Swap · 4 in your pocket (#3632). The coach line names the swap as well, and the key row
     *   at the bottom lists W while the pocket has any;
     * - a short stamp after signing (SIGNED · +3 for you);
     * - the first time at the table a card explains sorting, faking, the invalid limit and
     *   his coming; the table waits for it.
     */
    public class CountingHud : MonoBehaviour
    {
        private const int SortingOrder = 45;
        private const float Margin = 42f;
        private const float LaneWidth = 470f;
        private const float FeedbackSeconds = 2.4f;
        private const float SignedSeconds = 1.3f;

        /// <summary>How long the verdict stamp of a warning or a catch stays (#3582) - it carries more to read than SIGNED.</summary>
        private const float ReportSeconds = 2.2f;
        private const int IntroRows = 3;

        /// <summary>The record panel, and how much taller it gets for the printed-ballots line (#3543).</summary>
        private const float RecordWidth = 360f;
        private const float RecordHeight = 352f;
        private const float SwapRowHeight = 30f;

        /// <summary>The key hints go away for good after this many signed boxes (#3542).</summary>
        private const int KeysLearntAfter = 3;
        private const string KeysLearntKey = "keys_counting_table";

        private static readonly Color Fake = new Color32(0xD4, 0xB8, 0xFF, 0xFF);
        private static readonly Color FakeBox = new Color32(0x2E, 0x24, 0x40, 0xF0);
        private static readonly Color InfoBox = new Color32(0x1D, 0x2A, 0x36, 0xF0);
        private static readonly Color ChoiceBox = new Color32(0x3A, 0x2A, 0x10, 0xF0);
        private static readonly Color OkBox = new Color32(0x16, 0x36, 0x26, 0xF0);
        private static readonly Color DangerBox = new Color32(0x4A, 0x15, 0x12, 0xF0);
        private static readonly Color InfoText = new Color32(0x9F, 0xD0, 0xFF, 0xFF);
        private static readonly Color InvalidColor = new Color32(0x6A, 0x55, 0x30, 0xF0);
        private static readonly Color RecordGreen = new Color32(0x2F, 0x6A, 0x48, 0xFF);
        private static readonly Color RecordGreenLight = new Color32(0x4F, 0xB5, 0x7A, 0xFF);
        private static readonly Color RecordAmber = new Color32(0xB0, 0x78, 0x10, 0xFF);

        /// <summary>Bought advantage, on paper: the same purple the table card uses for faking.</summary>
        private static readonly Color SwapInk = new Color32(0x7A, 0x4F, 0xD0, 0xFF);

        /// <summary>The alarm zone while he is watching: the whole lane, not a strip laid over it.</summary>
        private static readonly Color AlarmBox = new Color32(0x8D, 0x1F, 0x18, 0xF2);

        private enum Tone { Info, Choice, Fake, Warn, Ok, Danger }

        private sealed class TableLabel
        {
            public RectTransform Root;
            public Image Box;
            public Text Key;
            public Image KeyBox;
            public Text Text;
            public Text Count;
            public RectTransform CountRect;
        }

        private HudSettings m_Settings;
        private HudTexts m_Texts;
        private Func<bool> m_CanShowWalking;
        private CountingTable m_Table;
        private float m_SignedAt = -10f;
        private int m_SignedSwing;

        // The verdict on one of the player's own doings (#3582), shown on the same stamp. It
        // needs its own vessel at the table: the popup card lives in the walking HUD, which
        // fades out the moment the camera focuses (ElectionHud.CanShow), so a card would be
        // invisible in exactly the place where the warning key matters most.
        private float m_ReportAt = -10f;
        private string m_ReportTitleKey;
        private string m_ReportSubKey;
        private object[] m_ReportArgs;
        private bool m_ReportGood;
        private bool m_IntroOpen;

        /// <summary>The table card's moment has come, but another card holds the slot (#3621).</summary>
        private bool m_IntroDue;

        /// <summary>This HUD's cards in the shared card slot (#3621).</summary>
        private const string NightCard = "night";
        private const string IntroCard = "table";
        private const string WarnCard = "warn";
        private bool m_IntroSeen;
        private bool m_NightOpen;
        private bool m_NightSeen;
        private readonly HoldToConfirm m_Confirm = new();
        private readonly int[] m_LastPile = new int[3];
        private readonly float[] m_PilePop = { -10f, -10f, -10f };

        // UI
        private RectTransform m_Canvas;
        private CanvasGroup m_Root;
        private RectTransform m_Lane;
        private Image m_LaneBox;
        private Image m_LaneEdge;
        private Text m_LaneHome;
        private Text m_LaneRoom;
        private Image m_LaneGap;
        private RectTransform m_Walker;
        private Image m_WalkerHead;
        private Image m_WalkerBody;
        private Text m_LaneState;
        private Text m_LaneCaption;
        private CanvasGroup m_Detect;
        private Image m_DetectFill;
        private Text m_DetectText;
        private RawImage m_RedEdge;

        private CanvasGroup m_TableGroup;
        private Image m_CoachBox;
        private Text m_Coach;
        private Text m_RecordTitle;
        private readonly Text[] m_RecordRows = new Text[3];
        private readonly Image[] m_RecordDots = new Image[3];
        private readonly Text[] m_RecordCounts = new Text[3];
        private Text m_RecordCountedLabel;
        private Text m_RecordCounted;
        private Image m_RecordBar;
        private Text m_RecordStatus;
        private Text m_RecordHint;
        private RectTransform m_RecordRect;
        private Text m_SwapRow;
        private Image m_SignBox;
        private Text m_SignText;
        private readonly TableLabel[] m_Piles = new TableLabel[3];
        private TableLabel m_UrnLabel;

        /// <summary>[W] Swap · n in your pocket - over the ballot, only while a swap is possible (#3632).</summary>
        private TableLabel m_SwapLabel;
        private RectTransform m_CountsAsRect;
        private Text m_CountsAs;
        private Image m_CountsAsBox;
        private RectTransform m_HintRect;
        private Text m_Hint;
        private Image m_HintBox;
        private CanvasGroup m_Feedback;
        private Text m_FeedbackText;
        private Image m_FeedbackBox;
        private Text m_Flow;
        private GameObject m_KeysBar;
        private Text m_Keys2;

        /// <summary>Signed boxes this level, counted until the key hints are marked as learnt.</summary>
        private int m_SignedCount;
        private GameObject m_Signed;
        private Text m_SignedTitle;
        private Text m_SignedSub;
        private Image m_SignedFrame;
        private GameObject m_Intro;
        private Text m_IntroTitle;
        private readonly Text[] m_IntroHeads = new Text[IntroRows];
        private readonly Text[] m_IntroLines = new Text[IntroRows];
        private HoldButton m_IntroGo;
        private GameObject m_Night;
        // The card that explains the warning (#3582), shown once per player the first time his
        // own loud counter actually starts rewriting a box - not when he buys him, because the
        // shop is the wrong place to learn a key that is only ever pressed in the counting room.
        private const int WarnRows = 2;
        private const string WarnCardKey = "card_warn_own_man";
        private GameObject m_WarnCard;
        private Text m_WarnTitle;
        private readonly Text[] m_WarnHeads = new Text[WarnRows];
        private readonly Text[] m_WarnLines = new Text[WarnRows];
        private HoldButton m_WarnGo;
        private bool m_WarnCardOpen;
        private bool m_WarnCardSeen;

        private const int NightRows = 3;
        private Text m_NightTitle;
        private readonly Text[] m_NightHeads = new Text[NightRows];
        private readonly Text[] m_NightLines = new Text[NightRows];
        private HoldButton m_NightGo;

        public bool IsAtTable => m_Table != null;

        #region Public Methods

        public void Build(HudSettings settings, HudTexts texts, Func<bool> canShowWalking)
        {
            m_Settings = settings;
            m_Texts = texts;
            m_CanShowWalking = canShowWalking;
            m_NightSeen = PoliticalShift.Savegame.SeenCards.IsSeen(PoliticalShift.Savegame.SeenCards.CountingNight);
            m_WarnCardSeen = PoliticalShift.Savegame.SeenCards.IsSeen(WarnCardKey);
            PoliticalShift.Savegame.SeenCards.Cleared += OnCardsCleared;
            BuildUi();
        }

        /// <summary>A counting session at <paramref name="table"/> started. The first time, the explanation card opens.</summary>
        public void Begin(CountingTable table)
        {
            m_Table = table;
            m_SignedAt = -10f;
            for (int i = 0; i < 3; i++)
            {
                m_LastPile[i] = 0;
                m_PilePop[i] = -10f;
            }

            // The card shows once per player (SeenCards), not once per level - as soon as the card
            // slot is free (#3621); Update opens it.
            m_IntroDue = !m_IntroSeen && !PoliticalShift.Savegame.SeenCards.IsSeen(PoliticalShift.Savegame.SeenCards.CountingTable);
            m_IntroSeen = true;
            m_IntroOpen = false;

            m_Confirm.Reset();
            EnsureEventSystem();
        }

        /// <summary>
        /// The record was signed: the stamp with what the box brought (lead for the player) -
        /// or that it will be recounted (<paramref name="recount"/>: too many invalid ballots).
        /// </summary>
        public void ShowSigned(int swing)
        {
            m_SignedSwing = swing;
            m_SignedAt = Time.unscaledTime;

            // Two rows of key hints stood at the bottom of every night of the whole campaign. After the
            // third signed box the player knows them; they are remembered as learnt and stay away (#3542).
            if (!SeenCards.IsSeen(KeysLearntKey) && ++m_SignedCount >= KeysLearntAfter)
            {
                SeenCards.MarkSeen(KeysLearntKey);
            }
        }

        /// <summary>
        /// What one of the player's own doings came to, on the stamp (#3582): "WARNED · he waits
        /// it out" when the warning landed, "EXPOSED · 22 lead taken back" when it did not.
        /// Green for a hit, red for a miss - the same colour language the SIGNED stamp uses for a
        /// box that gained or lost.
        ///
        /// Called next to ElectionHud.Report, which puts the same verdict on the popup card.
        /// Neither has to ask where the player is: the card is only visible while he walks and
        /// this stamp only while he sits at the table, so between them exactly one shows.
        /// </summary>
        public void ShowReport(bool good, string titleKey, string subKey, params object[] args)
        {
            m_ReportGood = good;
            m_ReportTitleKey = titleKey;
            m_ReportSubKey = subKey;
            m_ReportArgs = args;
            m_ReportAt = Time.unscaledTime;
        }

        public void End()
        {
            if (m_Table != null && m_Table.MiniGame != null)
            {
                m_Table.MiniGame.InputBlocked = false;
            }

            m_Table = null;
            m_IntroOpen = false;
            m_IntroDue = false;
            CardSlot.Release(this, IntroCard);
            HoldTime(m_NightOpen);
            m_SignedAt = -10f;
            m_ReportAt = -10f;
            m_Signed.SetActive(false);
            m_Intro.SetActive(false);
        }

        #endregion

        #region Unity Event Functions

        private void OnDestroy()
        {
            PoliticalShift.Savegame.SeenCards.Cleared -= OnCardsCleared;
            HoldTime(false);
        }

        /// <summary>
        /// The player reset the tutorials in the settings: what this HUD remembered for the
        /// level goes too, so the cards open again in the running night.
        /// </summary>
        private void OnCardsCleared()
        {
            m_IntroSeen = false;
            m_NightSeen = false;
            m_WarnCardSeen = false;

            // The key hint hides again only after three more records, as it did at the start.
            m_SignedCount = 0;
        }

        private void Update()
        {
            if (m_Root == null)
            {
                return;
            }

            CountingCentre centre = CountingCentre.Instance;
            GameManager manager = GameManager.Instance;
            bool night = centre != null && centre.IsNight && manager != null && !manager.IsElectionOver && !manager.IsPaused;
            bool signing = Time.unscaledTime - m_SignedAt < SignedSeconds;
            bool reporting = Time.unscaledTime - m_ReportAt < ReportSeconds && m_ReportAt > m_SignedAt;
            bool stamping = signing || reporting;
            bool atTable = night && m_Table != null && (m_Table.IsInSession || stamping);
            bool walking = night && m_Table == null && m_CanShowWalking != null && m_CanShowWalking();
            float dt = Time.unscaledDeltaTime;
            float fade = m_Settings.FadeSeconds > 0f ? dt / m_Settings.FadeSeconds : 1f;
            m_Root.alpha = Mathf.MoveTowards(m_Root.alpha, atTable || walking || m_NightOpen || m_WarnCardOpen ? 1f : 0f, fade);
            m_Root.blocksRaycasts = atTable || m_NightOpen || m_WarnCardOpen;
            m_TableGroup.alpha = Mathf.MoveTowards(m_TableGroup.alpha, atTable ? 1f : 0f, fade);

            // Stamp and table card only while at the table (RefreshTable no longer runs after it).
            m_Signed.SetActive(atTable && stamping);
            m_Intro.SetActive(atTable && m_IntroOpen);

            // The table's card, the first time, once no other card holds the slot (#3621).
            if (m_IntroDue && m_Table != null && m_Texts.IsReady && CardSlot.TryTake(this, IntroCard))
            {
                m_IntroDue = false;
                m_IntroOpen = true;
                PoliticalShift.Savegame.SeenCards.MarkSeen(PoliticalShift.Savegame.SeenCards.CountingTable);
                m_Confirm.Reset();
            }

            // An open card stops the game time (also while the pause menu lies over it).
            HoldTime(m_NightOpen || m_WarnCardOpen || (m_Table != null && (m_IntroOpen || m_IntroDue)));

            // The night's card, once, when the counting centre is open and the player walks around -
            // and no other card is up (#3621); it waits for the next frame otherwise.
            if (walking && !m_NightSeen && m_Texts.IsReady && CardSlot.TryTake(this, NightCard))
            {
                OpenNight();
            }

            // The warning card, once, the moment his own loud counter first rewrites a box
            // (#3582) - at the table as well as walking, because that is where it can happen.
            if (!m_WarnCardSeen && !m_NightOpen && m_Texts.IsReady && OwnManIsFaking() && CardSlot.TryTake(this, WarnCard))
            {
                OpenWarnCard();
            }

            UpdateNight();
            UpdateWarnCard();
            if (!night || !m_Texts.IsReady)
            {
                return;
            }

            RefreshLane(centre);
            if (atTable)
            {
                RefreshTable(centre, manager, signing);
            }
        }

        #endregion

        #region Building

        private Font FontRegular => m_Settings.Font;

        private Font Bold => m_Settings.BoldFont;

        private Font Heavy => m_Settings.HeavyFont;

        private void BuildUi()
        {
            Canvas canvas = HudUi.Canvas("Counting HUD", SortingOrder, transform, true);
            m_Canvas = (RectTransform)canvas.transform;
            m_Root = canvas.gameObject.AddComponent<CanvasGroup>();
            m_Root.alpha = 0f;
            m_Root.interactable = true;
            m_Root.blocksRaycasts = false;
            Transform root = canvas.transform;

            // Red screen edges while he sees the player faking.
            m_RedEdge = new GameObject("Seen Edge", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            m_RedEdge.rectTransform.SetParent(root, false);
            HudUi.Fill(m_RedEdge.rectTransform);
            m_RedEdge.texture = HudUi.Vignette;
            m_RedEdge.color = new Color(0.86f, 0.12f, 0.12f, 0f);
            m_RedEdge.raycastTarget = false;

            BuildTable(root);
            BuildLane(root);

            // The boxes still waiting used to be a chip floating in the middle of the screen, on the
            // very same coordinates as the catch warning. It is a line of the score bug now (#3542).
            BuildSigned(root);
            BuildIntro(root);
            BuildNight(root);
            BuildWarnCard(root);
        }

        private void BuildLane(Transform root)
        {
            Image lane = HudUi.Image("Supervisor", root, HudColors.PanelStrong);
            lane.raycastTarget = false;
            m_LaneBox = lane;
            m_Lane = HudUi.Place(lane.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -HudZones.Margin),
                new Vector2(HudZones.AlarmWidth, HudZones.AlarmHeight));
            m_LaneEdge = HudUi.Image("Edge", m_Lane, HudColors.Paper);
            m_LaneEdge.rectTransform.anchorMin = Vector2.zero;
            m_LaneEdge.rectTransform.anchorMax = new Vector2(1f, 0f);
            m_LaneEdge.rectTransform.pivot = new Vector2(0.5f, 1f);
            m_LaneEdge.rectTransform.sizeDelta = new Vector2(0f, 5f);

            m_LaneHome = HudUi.Chip("Guard Room", m_Lane, Heavy, 17, HudColors.Ink, HudColors.Paper, 9);
            var homeRect = (RectTransform)m_LaneHome.transform.parent;
            homeRect.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            HudUi.Place(homeRect, new Vector2(0f, 1f), new Vector2(15f, -12f), new Vector2(0f, 26f));

            RectTransform track = HudUi.Rect("Lane", m_Lane);
            HudUi.Place(track, new Vector2(0f, 0f), new Vector2(18f, 22f), new Vector2(LaneWidth, 30f));
            var dashes = new GameObject("Dashes", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            dashes.rectTransform.SetParent(track, false);
            HudUi.Place(dashes.rectTransform, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(LaneWidth, 4f));
            dashes.texture = HudUi.Stripes(new[] { new Color(1f, 1f, 1f, 0.35f), Color.clear }, new[] { 12, 9 });
            dashes.uvRect = new Rect(0f, 0f, LaneWidth / 21f, 1f);
            dashes.raycastTarget = false;
            m_LaneGap = HudUi.Image("Way", track, HudColors.Paper);
            HudUi.Place(m_LaneGap.rectTransform, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(0f, 8f));
            m_Walker = HudUi.Rect("Walker", track);
            HudUi.Place(m_Walker, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(24f, 36f));
            m_Walker.pivot = new Vector2(0.5f, 0.5f);
            m_WalkerBody = HudUi.Image("Body", m_Walker, HudColors.Paper, HudUi.Circle);
            HudUi.Place(m_WalkerBody.rectTransform, new Vector2(0.5f, 0f), Vector2.zero, new Vector2(23f, 25f));
            m_WalkerHead = HudUi.Image("Head", m_Walker, HudColors.Paper, HudUi.Circle);
            HudUi.Place(m_WalkerHead.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, 4f), new Vector2(16f, 16f));

            m_LaneRoom = HudUi.Chip("Counting Room", m_Lane, Heavy, 17, HudColors.Ink, HudColors.Paper, 9);
            var roomRect = (RectTransform)m_LaneRoom.transform.parent;
            roomRect.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            HudUi.Place(roomRect, new Vector2(0f, 1f), new Vector2(LaneWidth - 110f, -12f), new Vector2(0f, 26f));

            m_LaneState = HudUi.Text("State", m_Lane, Heavy, 30, HudColors.Paper, TextAnchor.UpperRight);
            HudUi.Place(m_LaneState.rectTransform, new Vector2(1f, 1f), new Vector2(-17f, -8f), new Vector2(390f, 38f));
            m_LaneCaption = HudUi.Text("Caption", m_Lane, Bold, 18, new Color(1f, 1f, 1f, 0.85f), TextAnchor.LowerRight);
            HudUi.Place(m_LaneCaption.rectTransform, new Vector2(1f, 0f), new Vector2(-17f, 10f), new Vector2(390f, 24f));

            // Suspicion used to sit in a band of its own right under the lane, where every popup ran
            // straight through it - measured, 100 % of the time it was up. It lives in the score bug now
            // (ElectionHud), which no popup can reach.
            //
            // Being watched is not a second element any more either: it is this zone's worst state, so it
            // grows the lane DOWNWARD into the empty middle of the screen instead of being drawn on top of
            // whatever already stood below (#3542).
            RectTransform detect = HudUi.Rect("Watching", m_Lane);
            HudUi.Place(detect, new Vector2(0f, 1f), new Vector2(0f, -HudZones.AlarmHeight),
                new Vector2(HudZones.AlarmWidth, HudZones.AlarmAlertHeight - HudZones.AlarmHeight));
            m_Detect = detect.gameObject.AddComponent<CanvasGroup>();
            m_Detect.alpha = 0f;
            m_Detect.blocksRaycasts = false;
            Image detectBox = HudUi.Image("Box", detect, HudColors.Red);
            HudUi.Fill(detectBox.rectTransform);
            m_DetectFill = HudUi.Image("Fill", detect, new Color(1f, 1f, 1f, 0.28f));
            HudUi.Fill(m_DetectFill.rectTransform);
            m_DetectFill.type = Image.Type.Filled;
            m_DetectFill.fillMethod = Image.FillMethod.Horizontal;
            m_DetectText = HudUi.Text("Text", detect, Heavy, 26, Color.white, TextAnchor.MiddleCenter);
            HudUi.Fill(m_DetectText.rectTransform);
        }

        private void BuildTable(Transform root)
        {
            RectTransform group = HudUi.Rect("Table", root);
            HudUi.Fill(group);
            m_TableGroup = group.gameObject.AddComponent<CanvasGroup>();
            m_TableGroup.alpha = 0f;

            // Labels on the table (positioned every frame over their objects).
            for (int i = 0; i < 3; i++)
            {
                m_Piles[i] = MakeLabel("Pile " + i, group, true);
            }

            m_UrnLabel = MakeLabel("Ballot Box", group, false);
            m_SwapLabel = MakeLabel("Swap", group, false);

            // What the ballot counts for (under it).
            m_CountsAs = HudUi.Chip("Counts As", group, Heavy, 25, Color.white, HudColors.PanelStrong, 18, 4);
            m_CountsAsRect = (RectTransform)m_CountsAs.transform.parent;
            m_CountsAsRect.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            m_CountsAsRect.anchorMin = m_CountsAsRect.anchorMax = new Vector2(0.5f, 0.5f);
            m_CountsAsRect.pivot = new Vector2(0.5f, 0.5f);
            m_CountsAsRect.sizeDelta = new Vector2(0f, 42f);
            m_CountsAsBox = m_CountsAsRect.GetComponent<Image>();
            m_CountsAsBox.raycastTarget = false;

            // The line: what to do now, and the lead.
            m_CoachBox = HudUi.Image("Coach", group, InfoBox);
            m_CoachBox.raycastTarget = false;
            // Narrower than it was: the lead moved out of its right end into the score bug, so the box
            // is now only the instruction and can sit under the alarm zone instead of beside it.
            RectTransform coach = HudUi.Place(m_CoachBox.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -HudZones.AlarmHeight - HudZones.Margin - 14f), new Vector2(960f, 62f));
            Image coachFrame = HudUi.Image("Frame", coach, new Color(1f, 1f, 1f, 0.35f), HudUi.Frame);
            HudUi.Fill(coachFrame.rectTransform);
            coachFrame.raycastTarget = false;
            m_Coach = HudUi.Text("Text", coach, Bold, 21, InfoText, TextAnchor.MiddleLeft);
            m_Coach.horizontalOverflow = HorizontalWrapMode.Wrap;
            m_Coach.lineSpacing = 0.95f;
            HudUi.Place(m_Coach.rectTransform, new Vector2(0f, 0.5f), new Vector2(22f, 0f), new Vector2(916f, 58f));
            m_Coach.alignment = TextAnchor.MiddleCenter;
            // Two lines with long names reached the frame (#3626): the line shrinks until it fits.
            m_Coach.verticalOverflow = VerticalWrapMode.Truncate;
            m_Coach.resizeTextForBestFit = true;
            m_Coach.resizeTextMinSize = 15;
            m_Coach.resizeTextMaxSize = 21;

            BuildRecord(group);

            // Mouse hint (at the cursor).
            m_Hint = HudUi.Chip("Hint", group, Bold, 18, Color.white, new Color32(0x2F, 0x3D, 0x8A, 0xF0), 10, 3);
            m_HintRect = (RectTransform)m_Hint.transform.parent;
            m_HintRect.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            m_HintRect.anchorMin = m_HintRect.anchorMax = new Vector2(0.5f, 0.5f);
            m_HintRect.pivot = new Vector2(0f, 0f);
            m_HintRect.sizeDelta = new Vector2(0f, 32f);
            m_HintBox = m_HintRect.GetComponent<Image>();
            m_HintBox.raycastTarget = false;

            // What just happened.
            m_FeedbackText = HudUi.Chip("Feedback", group, Bold, 22, Color.white, HudColors.Red, 16, 3);
            var feedbackRect = (RectTransform)m_FeedbackText.transform.parent;
            feedbackRect.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            HudUi.Place(feedbackRect, new Vector2(0.5f, 0f), new Vector2(0f, 96f), new Vector2(0f, 40f));
            m_FeedbackBox = feedbackRect.GetComponent<Image>();
            m_FeedbackBox.raycastTarget = false;
            m_Feedback = feedbackRect.gameObject.AddComponent<CanvasGroup>();
            m_Feedback.alpha = 0f;
            m_Feedback.blocksRaycasts = false;
            m_Flow = HudUi.Text("Flow", group, Heavy, 26, HudColors.GreenText, TextAnchor.MiddleCenter);
            HudUi.Place(m_Flow.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 96f), new Vector2(500f, 40f));

            // The keys.
            Image keys = HudUi.Image("Keys", group, HudColors.PanelSoft);
            keys.raycastTarget = false;
            m_KeysBar = keys.gameObject;
            RectTransform keysRect = keys.rectTransform;
            keysRect.anchorMin = new Vector2(0f, 0f);
            keysRect.anchorMax = new Vector2(1f, 0f);
            keysRect.pivot = new Vector2(0.5f, 0f);
            // One row, not two (#3586): what the mouse does stands on the explanation card, so
            // the bar is half as tall and carries the keys alone.
            keysRect.sizeDelta = new Vector2(0f, 38f);
            keysRect.anchoredPosition = Vector2.zero;
            m_Keys2 = HudUi.Text("Keys", keysRect, FontRegular, 18, new Color(1f, 1f, 1f, 0.75f), TextAnchor.MiddleCenter);
            HudUi.Place(m_Keys2.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1800f, 26f));
        }

        private void BuildRecord(Transform group)
        {
            Image record = HudUi.Image("Record", group, HudColors.Paper);
            record.raycastTarget = false;
            // Under the score bug, which stays up at the table (#3620): how many votes are missing is
            // the number every box is opened for.
            RectTransform rect = HudUi.Place(record.rectTransform, new Vector2(1f, 1f), new Vector2(-Margin, -HudZones.UnderScoreTop), new Vector2(RecordWidth, RecordHeight));
            m_RecordRect = rect;
            m_RecordTitle = HudUi.Text("Title", rect, Heavy, 22, HudColors.Red, TextAnchor.UpperLeft);
            HudUi.Place(m_RecordTitle.rectTransform, new Vector2(0f, 1f), new Vector2(18f, -14f), new Vector2(330f, 28f));
            for (int i = 0; i < 3; i++)
            {
                m_RecordDots[i] = HudUi.Image("Dot " + i, rect, HudColors.Ink);
                HudUi.Place(m_RecordDots[i].rectTransform, new Vector2(0f, 1f), new Vector2(18f, -58f - i * 32f), new Vector2(10f, 16f));
                m_RecordRows[i] = HudUi.Text("Row " + i, rect, Bold, 22, HudColors.Ink, TextAnchor.MiddleLeft);
                m_RecordRows[i].supportRichText = true;
                HudUi.Place(m_RecordRows[i].rectTransform, new Vector2(0f, 1f), new Vector2(36f, -50f - i * 32f), new Vector2(240f, 30f));
                m_RecordCounts[i] = HudUi.Text("Count " + i, rect, Heavy, 24, HudColors.Ink, TextAnchor.MiddleRight);
                HudUi.Place(m_RecordCounts[i].rectTransform, new Vector2(1f, 1f), new Vector2(-18f, -50f - i * 32f), new Vector2(80f, 30f));
            }

            Image line = HudUi.Image("Line", rect, new Color(0f, 0f, 0f, 0.2f));
            HudUi.Place(line.rectTransform, new Vector2(0f, 1f), new Vector2(18f, -150f), new Vector2(324f, 2f));
            m_RecordCountedLabel = HudUi.Text("Counted Label", rect, Bold, 18, new Color32(0x6B, 0x64, 0x55, 0xFF), TextAnchor.MiddleLeft);
            HudUi.Place(m_RecordCountedLabel.rectTransform, new Vector2(0f, 1f), new Vector2(18f, -158f), new Vector2(160f, 34f));
            m_RecordCounted = HudUi.Text("Counted", rect, Heavy, 34, HudColors.Ink, TextAnchor.MiddleRight);
            HudUi.Place(m_RecordCounted.rectTransform, new Vector2(1f, 1f), new Vector2(-18f, -156f), new Vector2(180f, 38f));
            Image bar = HudUi.Image("Bar", rect, new Color32(0xD4, 0xCC, 0xB8, 0xFF));
            HudUi.Place(bar.rectTransform, new Vector2(0f, 1f), new Vector2(18f, -200f), new Vector2(324f, 14f));
            m_RecordBar = HudUi.Image("Fill", bar.rectTransform, new Color32(0xC9, 0xA0, 0x3A, 0xFF));
            HudUi.Fill(m_RecordBar.rectTransform);
            m_RecordBar.type = Image.Type.Filled;
            m_RecordBar.fillMethod = Image.FillMethod.Horizontal;
            m_RecordStatus = HudUi.Text("Status", rect, Bold, 20, HudColors.Ink, TextAnchor.MiddleLeft);
            HudUi.Place(m_RecordStatus.rectTransform, new Vector2(0f, 1f), new Vector2(18f, -224f), new Vector2(324f, 28f));
            m_RecordHint = HudUi.Text("Hint", rect, FontRegular, 16, new Color32(0x8A, 0x81, 0x6C, 0xFF), TextAnchor.UpperLeft);
            m_RecordHint.horizontalOverflow = HorizontalWrapMode.Wrap;
            HudUi.Place(m_RecordHint.rectTransform, new Vector2(0f, 1f), new Vector2(18f, -254f), new Vector2(324f, 40f));

            // What the player brought with him: the printed ballots (#3543). It belongs on the
            // record at the table, not into a floating element of its own - and the panel grows by
            // its height, so the Sign button (anchored to the bottom) keeps its distance.
            m_SwapRow = HudUi.Text("Swap Sheets", rect, Bold, 19, SwapInk, TextAnchor.MiddleLeft);
            HudUi.Place(m_SwapRow.rectTransform, new Vector2(0f, 1f), new Vector2(18f, -296f), new Vector2(324f, 26f));
            m_SwapRow.gameObject.SetActive(false);

            m_SignBox = HudUi.Image("Sign", rect, new Color32(0xC8, 0xBF, 0xAA, 0xFF));
            RectTransform sign = HudUi.Place(m_SignBox.rectTransform, new Vector2(0f, 0f), new Vector2(14f, 12f), new Vector2(332f, 44f));
            m_SignBox.raycastTarget = true;
            var signButton = sign.gameObject.AddComponent<Button>();
            signButton.transition = Selectable.Transition.None;
            signButton.onClick.AddListener(() => m_Table?.MiniGame?.Sign());
            m_SignText = HudUi.Text("Text", sign, Heavy, 21, Color.white, TextAnchor.MiddleCenter);
            HudUi.Fill(m_SignText.rectTransform);
        }

        private TableLabel MakeLabel(string name, Transform parent, bool withCount)
        {
            var label = new TableLabel();
            HorizontalLayoutGroup row = HudUi.Row(name, parent, 8f, new RectOffset(6, 12, 4, 4), HudColors.PanelStrong, true, TextAnchor.MiddleLeft);
            row.childForceExpandHeight = false;
            label.Root = (RectTransform)row.transform;
            label.Root.anchorMin = label.Root.anchorMax = new Vector2(0.5f, 0.5f);
            label.Root.pivot = new Vector2(0.5f, 0f);
            label.Root.sizeDelta = new Vector2(0f, 38f);
            label.Box = row.GetComponent<Image>();
            label.Box.raycastTarget = false;
            label.Key = HudUi.Chip("Key", row.transform, Heavy, 18, HudColors.Ink, HudColors.Paper, 8);
            label.KeyBox = label.Key.transform.parent.GetComponent<Image>();
            label.KeyBox.raycastTarget = false;
            label.Text = HudUi.Text("Text", row.transform, Bold, 19, Color.white, TextAnchor.MiddleLeft);
            label.Text.supportRichText = true;
            if (withCount)
            {
                label.Count = HudUi.Text(name + " Count", parent, Heavy, 46, Color.white, TextAnchor.MiddleCenter);
                label.CountRect = label.Count.rectTransform;
                label.CountRect.anchorMin = label.CountRect.anchorMax = new Vector2(0.5f, 0.5f);
                label.CountRect.sizeDelta = new Vector2(160f, 60f);
                var outline = label.Count.gameObject.AddComponent<Outline>();
                outline.effectColor = new Color(0f, 0f, 0f, 0.85f);
                outline.effectDistance = new Vector2(2f, -2f);
            }

            return label;
        }

        private void BuildSigned(Transform root)
        {
            RectTransform rect = HudUi.Rect("Signed", root);
            HudUi.Place(rect, new Vector2(0.5f, 0.5f), new Vector2(0f, 40f), new Vector2(640f, 170f));
            rect.localRotation = Quaternion.Euler(0f, 0f, 5f);
            Image box = HudUi.Image("Box", rect, new Color(0f, 0f, 0f, 0.7f));
            HudUi.Fill(box.rectTransform);
            m_SignedFrame = HudUi.Image("Frame", rect, HudColors.GreenText, HudUi.Frame);
            HudUi.Fill(m_SignedFrame.rectTransform);
            m_SignedTitle = HudUi.Text("Title", rect, Heavy, 70, HudColors.GreenText, TextAnchor.MiddleCenter);
            HudUi.Place(m_SignedTitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(620f, 86f));
            m_SignedSub = HudUi.Text("Sub", rect, Bold, 32, Color.white, TextAnchor.MiddleCenter);
            HudUi.Place(m_SignedSub.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 18f), new Vector2(620f, 44f));
            m_Signed = rect.gameObject;
            m_Signed.SetActive(false);
        }

        private GameObject BuildCard(Transform root, string name, int rows, Color[] colors, Text[] heads, Text[] lines, out Text title, out HoldButton go)
        {
            Image shade = HudUi.Image(name, root, new Color(0.03f, 0.04f, 0.05f, 0.82f));
            HudUi.Fill(shade.rectTransform);
            shade.raycastTarget = true;
            Image card = HudUi.Image("Card", shade.rectTransform, HudColors.Paper);
            // No sub line under the title any more (#3586): the rows start 52 px higher and
            // the card is 52 px shorter than it used to be.
            float height = 118f + rows * 104f + 80f;
            RectTransform rect = HudUi.Place(card.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(980f, height));
            title = HudUi.Text("Title", rect, Heavy, 48, HudColors.Ink, TextAnchor.UpperLeft);
            HudUi.Place(title.rectTransform, new Vector2(0f, 1f), new Vector2(44f, -30f), new Vector2(900f, 60f));
            for (int i = 0; i < rows; i++)
            {
                float y = -108f - i * 104f;
                Color col = colors != null && i < colors.Length ? colors[i] : i == rows - 1 ? HudColors.Red : HudColors.Ink;
                Image number = HudUi.Image("Step " + (i + 1), rect, col);
                HudUi.Place(number.rectTransform, new Vector2(0f, 1f), new Vector2(44f, y), new Vector2(60f, 60f));
                Text digit = HudUi.Text("Number", number.rectTransform, Heavy, 32, HudColors.Paper, TextAnchor.MiddleCenter);
                HudUi.Fill(digit.rectTransform);
                digit.text = i == rows - 1 ? "!" : (i + 1).ToString();
                heads[i] = HudUi.Text("Head " + (i + 1), rect, Heavy, 26, col, TextAnchor.UpperLeft);
                HudUi.Place(heads[i].rectTransform, new Vector2(0f, 1f), new Vector2(126f, y + 2f), new Vector2(800f, 32f));
                lines[i] = HudUi.Text("Line " + (i + 1), rect, FontRegular, 21, HudColors.Ink, TextAnchor.UpperLeft);
                lines[i].horizontalOverflow = HorizontalWrapMode.Wrap;
                HudUi.Place(lines[i].rectTransform, new Vector2(0f, 1f), new Vector2(126f, y - 32f), new Vector2(810f, 60f));
            }

            // Hold to close: the same button on every card (HoldButton).
            go = new HoldButton(rect, Heavy, 26f);
            shade.gameObject.SetActive(false);
            return shade.gameObject;
        }

        private void BuildIntro(Transform root)
        {
            // Sort, fake, he's coming. The row about the clock said what +1 and +2 already say.
            Color[] colors = { HudColors.Ink, new Color32(0x7A, 0x4F, 0xD0, 0xFF), HudColors.Red };
            m_Intro = BuildCard(root, "Table Explanation", IntroRows, colors, m_IntroHeads, m_IntroLines, out m_IntroTitle, out m_IntroGo);
        }

        private void BuildNight(Transform root)
        {
            m_Night = BuildCard(root, "Night Explanation", NightRows, null, m_NightHeads, m_NightLines, out m_NightTitle, out m_NightGo);
        }

        private void BuildWarnCard(Transform root)
        {
            // Your man, then the sign and the key in one row - red, like the warning itself (#3582).
            Color[] colors = { HudColors.Ink, HudColors.Red };
            m_WarnCard = BuildCard(root, "Warning Explanation", WarnRows, colors, m_WarnHeads, m_WarnLines,
                out m_WarnTitle, out m_WarnGo);
        }

        /// <summary>
        /// The card about warning (#3582), the first time the player's own loud counter starts
        /// rewriting a box. Everything stands still while it is open, and it closes by holding
        /// the left mouse button for a second or with Space, like every other card.
        /// </summary>
        private void OpenWarnCard()
        {
            m_WarnCardSeen = true;
            PoliticalShift.Savegame.SeenCards.MarkSeen(WarnCardKey);
            m_WarnCardOpen = true;
            m_Confirm.Reset();
            HoldTime(true);
            m_WarnTitle.text = m_Texts.Get("warn_card_title");
            for (int i = 0; i < WarnRows; i++)
            {
                // The key is named in the row's own title now, so it needs the name too.
                m_WarnHeads[i].text = m_Texts.Get("warn_card_" + (i + 1) + "_head", Automation.WarnKey.KeyName);
                m_WarnLines[i].text = m_Texts.Get("warn_card_" + (i + 1), Automation.WarnKey.KeyName);
            }

            m_WarnGo.Show(m_Texts.Get("night_go"), 0f);
            EnsureEventSystem();
        }

        private void UpdateWarnCard()
        {
            m_WarnCard.SetActive(m_WarnCardOpen);
            if (!m_WarnCardOpen)
            {
                return;
            }

            if (CardSlot.CanConfirm(this, WarnCard) && m_Confirm.TickFromDevices())
            {
                m_WarnCardOpen = false;
                CardSlot.Release(this, WarnCard);
                HoldTime(m_NightOpen || (m_Table != null && m_IntroOpen));
            }

            m_WarnGo.Show(m_Texts.Get("night_go"), m_Confirm.Progress);
        }

        /// <summary>
        /// His own loud counter is rewriting a box right now - the moment the card is worth
        /// showing. Asked only while the card has not been seen, so it costs nothing afterwards.
        /// </summary>
        private bool OwnManIsFaking()
        {
            CountingCentre centre = CountingCentre.Instance;
            if (centre == null || !centre.IsNight)
            {
                return false;
            }

            foreach (CountingHelper helper in centre.Helpers)
            {
                if (helper != null && helper.IsFakingNow)
                {
                    return true;
                }
            }

            return false;
        }

        #endregion

        #region Showing

        private void RefreshLane(CountingCentre centre)
        {
            ElectionSupervisor supervisor = centre.Supervisor;
            SupervisorLane lane = supervisor != null ? supervisor.Lane : SupervisorLane.Home;
            float approach = supervisor != null ? supervisor.Approach : 0f;
            bool coming = lane == SupervisorLane.Coming;
            bool inView = lane == SupervisorLane.Door || lane == SupervisorLane.Room;
            Color color = inView ? HudColors.Danger : coming ? HudColors.Amber : HudColors.Paper;
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * Mathf.PI * 4f);

            m_LaneHome.text = m_Texts.Get("lane_guard_room");
            m_LaneRoom.text = m_Texts.Get("lane_counting_room");
            m_LaneGap.rectTransform.sizeDelta = new Vector2(LaneWidth * approach, 8f);
            m_Walker.anchoredPosition = new Vector2(LaneWidth * approach, 0f);
            m_LaneGap.color = m_WalkerBody.color = m_WalkerHead.color = m_LaneEdge.color = m_LaneState.color = color;
            // No sideways shake (it read as the danger going back and forth): the walker pulses in place.
            m_Walker.localScale = Vector3.one * (inView ? 1f + 0.18f * pulse : 1f);

            switch (lane)
            {
                case SupervisorLane.Home:
                    m_LaneState.text = m_Texts.Get("lane_home");
                    m_LaneCaption.text = m_Texts.Get("lane_home_next", Mathf.CeilToInt(supervisor != null ? supervisor.NextVisitIn : 0f));
                    break;
                case SupervisorLane.Coming:
                    m_LaneState.text = m_Texts.Get("lane_coming");
                    m_LaneCaption.text = m_Texts.Get("lane_coming_look");
                    break;
                case SupervisorLane.Door:
                    m_LaneState.text = m_Texts.Get("lane_door");
                    m_LaneCaption.text = m_Texts.Get("lane_hands_off");
                    break;
                case SupervisorLane.Room:
                    m_LaneState.text = m_Texts.Get("lane_room");
                    m_LaneCaption.text = m_Texts.Get("lane_hands_off");
                    break;
                default:
                    m_LaneState.text = m_Texts.Get("lane_returning");
                    m_LaneCaption.text = m_Texts.Get("lane_returning_sub");
                    break;
            }

            // One zone, one occupant, worst first (HudZones.Alarm). Being watched takes the whole lane:
            // it turns red and grows downward to carry the attention bar.
            float detection = centre.Detection;
            bool watching = detection > 0.01f;
            HudAlarm alarm = HudZones.Alarm(true, watching, coming);
            m_Lane.sizeDelta = new Vector2(HudZones.AlarmWidth, HudZones.AlarmHeightFor(alarm));
            m_LaneBox.color = alarm == HudAlarm.Watching ? AlarmBox : HudColors.PanelStrong;

            m_Detect.alpha = Mathf.MoveTowards(m_Detect.alpha, watching ? 1f : 0f, Time.unscaledDeltaTime * 6f);
            m_DetectFill.fillAmount = detection;
            m_DetectText.text = m_Texts.Get("detect");
            m_RedEdge.color = new Color(0.86f, 0.12f, 0.12f, watching ? 0.35f + 0.45f * pulse * detection : 0f);
        }

        private bool Danger(CountingCentre centre)
        {
            ElectionSupervisor supervisor = centre.Supervisor;
            if (supervisor == null)
            {
                return false;
            }

            return HudZones.SupervisorComing(supervisor.Lane);
        }

        private void RefreshTable(CountingCentre centre, GameManager manager, bool signing)
        {
            CountingMiniGameController game = m_Table.MiniGame;
            Urn urn = m_Table.CurrentUrn;
            CountingBatch batch = game.Batch;
            game.InputBlocked = m_IntroOpen || m_IntroDue || signing;

            // The stamp: the verdict on a warning or a catch (#3582) when one came in after the
            // last signature, otherwise the one after signing.
            if (Time.unscaledTime - m_ReportAt < ReportSeconds && m_ReportAt > m_SignedAt)
            {
                float p = Mathf.Clamp01((Time.unscaledTime - m_ReportAt) / 0.22f);
                m_Signed.transform.localScale = Vector3.one * Mathf.Lerp(2f, 1f, p);
                m_SignedTitle.color = m_SignedFrame.color = m_ReportGood ? HudColors.GreenText : HudColors.RedText;
                m_SignedTitle.text = m_Texts.Get(m_ReportTitleKey);
                m_SignedSub.text = m_Texts.Get(m_ReportSubKey, m_ReportArgs);
            }
            else if (signing)
            {
                float p = Mathf.Clamp01((Time.unscaledTime - m_SignedAt) / 0.22f);
                m_Signed.transform.localScale = Vector3.one * Mathf.Lerp(2f, 1f, p);
                Color col = m_SignedSwing > 0 ? HudColors.GreenText : m_SignedSwing < 0 ? HudColors.RedText : Color.white;
                m_SignedTitle.color = m_SignedFrame.color = col;
                m_SignedTitle.text = m_Texts.Get("ct_signed");
                m_SignedSub.text = m_SignedSwing > 0 ? m_Texts.Get("ct_signed_gain", m_SignedSwing)
                    : m_SignedSwing < 0 ? m_Texts.Get("ct_signed_loss", m_SignedSwing) : m_Texts.Get("ct_signed_honest");
            }

            // The explanation card, the first time: held left mouse button or Space closes it.
            if (m_IntroOpen)
            {
                FillIntro(manager);
                if (CardSlot.CanConfirm(this, IntroCard) && m_Confirm.TickFromDevices())
                {
                    m_IntroOpen = false;
                    CardSlot.Release(this, IntroCard);
                    game.InputBlocked = true; // this frame's Space / click is the card's, not the table's
                }

                m_IntroGo.Show(m_Texts.Get("ct_intro_go"), m_Confirm.Progress);
            }

            if (batch == null || urn == null || !game.IsSessionActive)
            {
                SetLabelsVisible(false);
                m_CountsAsRect.gameObject.SetActive(false);
                m_HintRect.gameObject.SetActive(false);
                return;
            }

            Party own = manager.PlayerParty;
            Party other = manager.OpponentParty;
            Camera cam = manager.Player != null ? manager.Player.Camera.ViewCamera : Camera.main;
            bool danger = Danger(centre);
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * Mathf.PI * 4f);
            int counted = batch.Counted, target = batch.Target;
            bool urnEmpty = batch.Remaining == 0 && game.CurrentBallot == null;

            // The line.
            string coach = CoachText(game, own, other, danger, out Tone tone, out string highlight);
            m_Coach.text = coach;
            m_CoachBox.color = tone switch
            {
                Tone.Danger => DangerBox,
                Tone.Choice => ChoiceBox,
                Tone.Fake => FakeBox,
                Tone.Warn => ChoiceBox,
                Tone.Ok => OkBox,
                _ => InfoBox,
            };
            m_Coach.color = tone switch
            {
                Tone.Danger => HudColors.RedText,
                Tone.Choice => HudColors.Yellow,
                Tone.Fake => Fake,
                Tone.Warn => HudColors.Amber,
                Tone.Ok => HudColors.GreenText,
                _ => InfoText,
            };

            // The lead used to sit at the right end of this box, behind the instruction text, and its
            // delta rewrote itself every 0.8 s on average - measured over 560 episodes. It is a line of
            // the score bug now, where it stands still and is never covered (#3542).

            // The record. Nothing on it is a warning any more - no pile has a ceiling (#3574).
            bool ready = urnEmpty && batch.CanClose;
            m_RecordTitle.text = m_Texts.Get("ct_title", urn.Id);
            SetRecordRow(0, PartyColor(own), GameManager.CandidateNameOf(own), batch.Pile((int)own).ToString(), HudColors.Ink);
            SetRecordRow(1, PartyColor(other), GameManager.CandidateNameOf(other), batch.Pile((int)other).ToString(), HudColors.Ink);
            SetRecordRow(2, InvalidColor, m_Texts.Get("ct_invalid"), batch.InvalidPile.ToString(), HudColors.Ink);
            m_RecordCountedLabel.text = m_Texts.Get("ct_counted_label");
            m_RecordCounted.text = counted + " / " + target;
            m_RecordBar.fillAmount = target > 0 ? Mathf.Clamp01(counted / (float)target) : 0f;
            m_RecordBar.color = ready ? RecordGreen : new Color32(0xC9, 0xA0, 0x3A, 0xFF);
            int open = batch.Remaining + (game.CurrentBallot != null ? 1 : 0);
            m_RecordStatus.text = !urnEmpty ? m_Texts.Get("ct_status_open", open) : m_Texts.Get("ct_status_ok");
            m_RecordStatus.color = ready ? RecordGreen : HudColors.Ink;
            m_RecordHint.text = m_Texts.Get("ct_record_hint");

            // The pocket (#3631): once there is a printer, or while he still carries some - empty, the
            // line says where more come from.
            int sheets = m_Table.SwapSheets;
            bool pocketRow = sheets > 0 || manager.PrinterLevel > 0;
            m_SwapRow.gameObject.SetActive(pocketRow);
            m_RecordRect.sizeDelta = new Vector2(RecordWidth, pocketRow ? RecordHeight + SwapRowHeight : RecordHeight);
            if (pocketRow)
            {
                m_SwapRow.text = sheets > 0 ? m_Texts.Get("ct_pocket", sheets, manager.PocketSize) : m_Texts.Get("ct_pocket_empty");
            }

            Color signColor = ready ? (highlight == "sign" ? Color.Lerp(RecordGreen, RecordGreenLight, pulse) : RecordGreen) : new Color32(0xC8, 0xBF, 0xAA, 0xFF);
            m_SignBox.color = signColor;
            m_SignText.text = m_Texts.Get("ct_sign_button");
            m_SignText.color = ready ? Color.white : new Color32(0x8A, 0x82, 0x70, 0xFF);

            // Labels on the table.
            SetLabelsVisible(cam != null);
            if (cam != null)
            {
                RefreshLabels(game, cam, own, other, highlight, pulse, urn);
            }

            // What the ballot counts for.
            Ballot ballot = game.CurrentBallot;
            bool ballotShown = ballot != null && cam != null && game.CurrentReady;
            m_CountsAsRect.gameObject.SetActive(ballotShown);
            if (ballotShown)
            {
                int vote = game.CurrentVote;
                m_CountsAs.text = vote >= 0 ? m_Texts.Get("ct_counts_for", GameManager.CandidateNameOf((Party)vote)) : m_Texts.Get("ct_counts_invalid", InvalidReason(game));
                m_CountsAsBox.color = vote < 0 ? InvalidColor : PartyColor((Party)vote);
                m_CountsAsRect.anchoredPosition = ToCanvas(cam, ToWorld(game, ballot, -0.3f));
            }

            RefreshSwapLabel(game, cam, own, sheets, danger, pulse);
            RefreshHint(game, own, other);

            // What just happened, or the flow.
            float since = game.Elapsed(game.LastFeedbackTime);
            string feedback = FeedbackText(game, out bool good);
            bool showFeedback = since < FeedbackSeconds && feedback.Length > 0;
            m_Feedback.alpha = showFeedback ? Mathf.Clamp01((FeedbackSeconds - since) / 0.3f) : 0f;
            if (showFeedback)
            {
                m_FeedbackText.text = feedback;
                m_FeedbackBox.color = good ? HudColors.GreenBox : HudColors.Red;
            }

            bool flowing = !showFeedback && game.Streak >= 3 && game.Elapsed(game.LastFiledTime) < 2.5f;
            m_Flow.text = flowing ? m_Texts.Get("ct_flow", game.Streak) : string.Empty;
            m_Flow.fontSize = 26 + Mathf.Min(game.Streak, 10);

            bool keys = !SeenCards.IsSeen(KeysLearntKey);
            if (m_KeysBar.activeSelf != keys)
            {
                m_KeysBar.SetActive(keys);
            }

            if (keys)
            {
                // [W] goes into the key row that goes away after the third signed box, and only while
                // there is a ballot left to swap in - the label over the ballot stays after that.
                m_Keys2.text = sheets > 0
                    ? m_Texts.Get("ct_keys2") + "  " + m_Texts.Get("ct_keys_swap")
                    : m_Texts.Get("ct_keys2");
            }
        }

        /// <summary>The point under (<paramref name="along"/> &lt; 0) or over the ballot, in world space.</summary>
        private static Vector3 ToWorld(CountingMiniGameController game, Ballot ballot, float along)
        {
            // The ballot lives in the mini game's local space.
            Vector3 local = ballot.VisibleCenter;
            local.z += along * game.paper.height;
            return game.transform.TransformPoint(local);
        }

        private void RefreshLabels(CountingMiniGameController game, Camera cam, Party own, Party other, string highlight, float pulse, Urn urn)
        {
            CountingBatch batch = game.Batch;
            // A (left) opponent, S invalid, D your pile.
            int[] options = { (int)other, CountingBatch.Invalid, (int)own };
            string[] keys = { "A", "S", "D" };
            string[] names = { "pileOpp", "pileX", "pileOwn" };
            for (int i = 0; i < 3; i++)
            {
                DropZone zone = game.TrayFor(options[i]);
                TableLabel label = m_Piles[i];
                if (zone == null)
                {
                    label.Root.gameObject.SetActive(false);
                    label.Count.gameObject.SetActive(false);
                    continue;
                }

                bool lit = highlight == names[i];
                bool ownPile = i == 2;
                Color box = options[i] < 0 ? InvalidColor : PartyColor((Party)options[i]);
                string title = options[i] < 0 ? m_Texts.Get("ct_pile_invalid") : GameManager.CandidateNameOf((Party)options[i]);
                if (ownPile)
                {
                    title = "<color=" + HudColors.Hex(HudColors.Yellow) + ">★ " + m_Texts.Get("ct_pile_own") + "</color>  " + title;
                }

                PlaceLabel(label, cam, game, zone.transform, zone.size.y * 0.5f, keys[i], title, lit, pulse, box);

                int count = batch.Pile(options[i]);
                if (count != m_LastPile[i])
                {
                    m_LastPile[i] = count;
                    m_PilePop[i] = Time.unscaledTime;
                }

                float pop = Mathf.Clamp01(1f - (Time.unscaledTime - m_PilePop[i]) / 0.3f);
                label.Count.gameObject.SetActive(true);
                label.Count.text = count.ToString();
                label.CountRect.anchoredPosition = ToCanvas(cam, zone.transform.position);
                label.CountRect.localScale = Vector3.one * (1f + 0.4f * pop);
            }

            if (game.urnSpot != null)
            {
                PlaceLabel(m_UrnLabel, cam, game, game.urnSpot, 0.62f, null, m_Texts.Get("ct_urn_label", urn.Id, batch.Remaining), false, pulse, HudColors.PanelStrong);
            }
        }

        private void PlaceLabel(TableLabel label, Camera cam, CountingMiniGameController game, Transform anchor, float farEdge, string key, string text, bool lit, float pulse, Color box)
        {
            label.Root.gameObject.SetActive(true);
            Vector3 local = game.transform.InverseTransformPoint(anchor.position);
            local.z += farEdge;
            label.Root.anchoredPosition = ToCanvas(cam, game.transform.TransformPoint(local)) + new Vector2(0f, 6f);
            label.Key.transform.parent.gameObject.SetActive(!string.IsNullOrEmpty(key));
            label.Key.text = key ?? string.Empty;
            label.KeyBox.color = lit ? Color.Lerp(HudColors.Paper, HudColors.Yellow, 0.5f + 0.5f * pulse) : HudColors.Paper;
            label.Text.text = text;
            label.Box.color = lit ? Color.Lerp(box, new Color(0.94f, 0.76f, 0.29f, 0.95f), 0.35f + 0.35f * pulse) : box;
            label.Root.localScale = Vector3.one * (lit ? 1.06f + 0.04f * pulse : 1f);
        }

        /// <summary>
        /// [W] Swap · n in your pocket, over the ballot (#3632): only while the ballot on the table can
        /// be swapped - an opponent's, an invalid or a blank one, lying still, hands free - and not
        /// while the supervisor is coming (a swap is a hand movement he must not see).
        /// </summary>
        private void RefreshSwapLabel(CountingMiniGameController game, Camera cam, Party own, int sheets, bool danger, float pulse)
        {
            Ballot ballot = game.CurrentBallot;
            bool show = cam != null && ballot != null && game.CurrentReady && !danger
                        && !game.IsPainting && !game.IsErasing && !game.IsDragging
                        && CountingMiniGameController.CanSwap(sheets, game.CurrentVote, (int)own);
            m_SwapLabel.Root.gameObject.SetActive(show);
            if (!show)
            {
                return;
            }

            m_SwapLabel.Key.transform.parent.gameObject.SetActive(true);
            m_SwapLabel.Key.text = CountingMiniGameController.SwapKey.ToString();
            m_SwapLabel.KeyBox.color = Color.Lerp(HudColors.Paper, HudColors.Yellow, 0.35f + 0.35f * pulse);
            m_SwapLabel.Text.text = m_Texts.Get("ct_swap_label", sheets);
            m_SwapLabel.Box.color = SwapInk;
            m_SwapLabel.Root.localScale = Vector3.one;
            m_SwapLabel.Root.anchoredPosition = ToCanvas(cam, ToWorld(game, ballot, 0.56f)) + new Vector2(0f, 6f);
        }

        private void SetLabelsVisible(bool on)
        {
            foreach (TableLabel label in m_Piles)
            {
                label.Root.gameObject.SetActive(on);
                label.Count.gameObject.SetActive(on);
            }

            m_UrnLabel.Root.gameObject.SetActive(on);
            if (!on)
            {
                m_SwapLabel.Root.gameObject.SetActive(false);
            }
        }

        private void RefreshHint(CountingMiniGameController game, Party own, Party other)
        {
            Ballot ballot = game.CurrentBallot;
            Pointer pointer = Pointer.current;
            if (ballot == null || pointer == null || m_IntroOpen || game.IsPainting || (game.Hover == CountingHover.None && !game.IsErasing))
            {
                m_HintRect.gameObject.SetActive(false);
                return;
            }

            string text;
            Color box = new Color32(0x2F, 0x3D, 0x8A, 0xF0);
            int option = game.HoverOption;
            if (game.IsErasing)
            {
                // Tempo des Radierers: grün sauber, gelb knapp, rot verschmiert.
                float speed = game.EraseSpeed01;
                bool smearing = game.Elapsed(game.LastSmearTime) < 0.25f;
                text = m_Texts.Get(smearing ? "ct_erase_fast" : speed > 0.7f ? "ct_erase_edge" : "ct_erase_ok");                box = smearing ? new Color(0.78f, 0.2f, 0.16f, 0.95f) : speed > 0.7f ? new Color(0.85f, 0.55f, 0.1f, 0.95f) : new Color(0.13f, 0.5f, 0.3f, 0.95f);
            }
            else if (game.Hover == CountingHover.Edge)
            {
                text = m_Texts.Get("ct_hint_grab");
            }
            else if (game.Hover == CountingHover.Paper)
            {
                text = m_Texts.Get("ct_hint_scribble");
            }
            else if (ballot.HasOwnInk(option))
            {
                text = m_Texts.Get("ct_hint_erase");
            }
            else if (game.IsMarked(option))
            {
                text = m_Texts.Get(option == (int)other ? "ct_hint_erase_voter" : "ct_hint_erase_careful");
                box = option == (int)own ? new Color(0.7f, 0.23f, 0.18f, 0.95f) : (Color)new Color32(0x6B, 0x3A, 0x5A, 0xF0);
            }
            else if (game.ExpectedVoteWithCross(option) == CountingBatch.Invalid)
            {
                bool warn = game.CurrentVote == (int)own;
                text = m_Texts.Get(warn ? "ct_hint_own_warn" : "ct_hint_second_cross");
                if (warn)
                {
                    box = new Color(0.7f, 0.23f, 0.18f, 0.95f);
                }
            }
            else
            {
                // Hovering a free row used to say "a cross here counts for X" - the third place the same
                // decision was explained, after the coach line and the chip under the ballot itself
                // (#3542). The chip already says it, right where the ballot is. Everything above this
                // branch stays: grabbing, scribbling, erasing and the warnings say what the chip cannot.
                m_HintRect.gameObject.SetActive(false);
                return;
            }

            m_HintRect.gameObject.SetActive(true);
            m_Hint.text = text;
            m_HintBox.color = box;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(m_Canvas, pointer.position.ReadValue(), null, out Vector2 local);
            m_HintRect.anchoredPosition = local + new Vector2(22f, 18f);
        }

        private string CoachText(CountingMiniGameController game, Party own, Party other, bool danger, out Tone tone, out string highlight)
        {
            highlight = null;
            Ballot ballot = game.CurrentBallot;
            CountingBatch batch = game.Batch;
            string ownName = GameManager.CandidateNameOf(own), otherName = GameManager.CandidateNameOf(other);
            if (danger)
            {
                // He only sees the hands: sorting is fine, drawing and erasing are not.
                tone = Tone.Danger;
                return m_Texts.Get("ct_coach_steps");
            }

            if (ballot != null)
            {
                int vote = game.CurrentVote;
                int original = game.CurrentOriginal;
                bool touched = game.CurrentTouched;
                bool canSwap = CountingMiniGameController.CanSwap(m_Table.SwapSheets, vote, (int)own);
                if (vote == (int)other && !touched)
                {
                    tone = Tone.Choice;
                    highlight = "pileOpp";
                    // With ballots in the pocket the quickest fake is the swap (#3632).
                    return canSwap ? m_Texts.Get("ct_coach_opp_swap", otherName, ownName) : m_Texts.Get("ct_coach_opp", otherName, ownName);
                }

                if (vote == (int)other)
                {
                    tone = Tone.Fake;
                    return m_Texts.Get("ct_coach_opp_unfinished", otherName);
                }

                if (vote == (int)own)
                {
                    tone = original == (int)own ? Tone.Info : Tone.Fake;
                    highlight = "pileOwn";
                    return original == (int)own ? m_Texts.Get("ct_coach_own") : m_Texts.Get("ct_coach_own_faked", Gain(original, vote, own, other));
                }

                // Invalid from here on.
                if (!touched)
                {
                    tone = Tone.Info;
                    highlight = "pileX";
                    return canSwap ? m_Texts.Get("ct_coach_spoiled_swap", InvalidReason(game), ownName)
                        : m_Texts.Get("ct_coach_spoiled", InvalidReason(game), ownName);
                }

                if (original == (int)own)
                {
                    tone = Tone.Warn;
                    return m_Texts.Get("ct_coach_oops");
                }

                // A cross for the misprinted candidate: nothing can save this one, it stays invalid.
                if (game.CurrentVerdict == BallotVerdict.Misprint)
                {
                    tone = Tone.Warn;
                    highlight = "pileX";
                    return m_Texts.Get("ct_coach_misprint", BallotLayout.NameOf(BallotLayout.MisprintOption));
                }

                bool anyMarked = game.IsMarked(0) || game.IsMarked(1);
                if (!anyMarked && !game.CurrentSmeared)
                {
                    // The voter's cross is gone: one more cross for you.
                    tone = Tone.Fake;
                    return m_Texts.Get("ct_coach_erased", ownName, Gain(original, (int)own, own, other), Gain(original, CountingBatch.Invalid, own, other));
                }

                tone = Tone.Fake;
                highlight = "pileX";
                return m_Texts.Get("ct_coach_faked", Gain(original, CountingBatch.Invalid, own, other));
            }

            if (batch.Remaining > 0)
            {
                tone = Tone.Info;
                return m_Texts.Get("ct_coach_wait");
            }

            highlight = "sign";
            tone = Tone.Ok;
            return m_Texts.Get("ct_coach_ready");
        }

        /// <summary>"+2" etc.: what turning a ballot from <paramref name="from"/> into <paramref name="to"/> does to the player's lead.</summary>
        private static string Gain(int from, int to, Party own, Party other)
        {
            int value(int vote) => vote == (int)own ? 1 : vote == (int)other ? -1 : 0;
            int gain = value(to) - value(from);
            return (gain > 0 ? "+" : "") + gain;
        }

        /// <summary>Why the ballot on the table is invalid, in a few words.</summary>
        private string InvalidReason(CountingMiniGameController game)
        {
            if (game.CurrentSmeared)
            {
                return m_Texts.Get("ct_why_smeared");
            }

            return game.CurrentVerdict switch
            {
                BallotVerdict.Misprint => m_Texts.Get("ct_why_misprint"),
                BallotVerdict.NoMark => m_Texts.Get("ct_why_nomark"),
                BallotVerdict.MultipleMarks => m_Texts.Get("ct_why_multiple"),
                BallotVerdict.Scribble => m_Texts.Get("ct_why_scribble"),
                _ => m_Texts.Get("ct_why_notcross"),
            };
        }

        private string FeedbackText(CountingMiniGameController game, out bool good)
        {
            good = false;
            switch (game.LastFeedback)
            {
                case CountingFeedback.WrongTray:
                    int vote = game.CurrentVote;
                    return vote >= 0 ? m_Texts.Get("fb_wrong", GameManager.CandidateNameOf((Party)vote)) : m_Texts.Get("fb_wrong_invalid");
                case CountingFeedback.CannotSign:
                    return m_Texts.Get("fb_cannot_sign");
                case CountingFeedback.Undone:
                    good = true;
                    return m_Texts.Get("fb_undone");
                case CountingFeedback.NothingToUndo:
                    return m_Texts.Get("fb_nothing_undo");
                case CountingFeedback.VoterInk:
                    return m_Texts.Get("fb_voter_ink");
                case CountingFeedback.CrossUnfinished:
                    return m_Texts.Get("fb_cross_unfinished");
                case CountingFeedback.Smeared:
                    return m_Texts.Get("fb_smeared");
                case CountingFeedback.Swapped:
                    good = true;
                    return m_Texts.Get("fb_swapped");
                case CountingFeedback.SwapPointless:
                    return m_Texts.Get("fb_swap_pointless");
                default:
                    return string.Empty;
            }
        }

        private void SetRecordRow(int i, Color color, string name, string count, Color countColor)
        {
            m_RecordDots[i].color = color;
            m_RecordRows[i].text = name;
            m_RecordCounts[i].text = count;
            m_RecordCounts[i].color = countColor;
        }

        private void FillIntro(GameManager manager)
        {
            string ownName = GameManager.CandidateNameOf(manager.PlayerParty);
            m_IntroTitle.text = m_Texts.Get("ct_intro_title");
            for (int i = 0; i < IntroRows; i++)
            {
                m_IntroHeads[i].text = m_Texts.Get("ct_intro_" + (i + 1) + "_head");
                m_IntroLines[i].text = m_Texts.Get("ct_intro_" + (i + 1), ownName);
            }

        }

        private void OpenNight()
        {
            m_NightSeen = true;
            PoliticalShift.Savegame.SeenCards.MarkSeen(PoliticalShift.Savegame.SeenCards.CountingNight);
            m_NightOpen = true;
            m_Confirm.Reset();
            HoldTime(true);
            m_NightTitle.text = m_Texts.Get("night_title");
            for (int i = 0; i < NightRows; i++)
            {
                m_NightHeads[i].text = m_Texts.Get("night_" + (i + 1) + "_head");
                m_NightLines[i].text = m_Texts.Get("night_" + (i + 1));
            }

            m_NightGo.Show(m_Texts.Get("night_go"), 0f);
            EnsureEventSystem();
        }

        /// <summary>
        /// Stops (<paramref name="hold"/> true) or releases the time while a card is up - through
        /// the GameManager's GameSpeed (#3503), so the pause and sitting can't overwrite it or
        /// bring back an old time scale. Cheap to call every frame: holding twice is a no-op.
        /// Without a GameManager (e.g. a test scene) TimeHold stops the time instead.
        /// </summary>
        private void HoldTime(bool hold)
        {
            GameManager manager = GameManager.Instance;
            if (manager == null)
            {
                TimeHold.Set(this, hold);
                return;
            }

            if (hold)
            {
                manager.Speed.Hold(this);
            }
            else
            {
                manager.Speed.Release(this);
            }
        }

        private void UpdateNight()
        {
            m_Night.SetActive(m_NightOpen);
            if (!m_NightOpen)
            {
                return;
            }

            if (CardSlot.CanConfirm(this, NightCard) && m_Confirm.TickFromDevices())
            {
                m_NightOpen = false;
                CardSlot.Release(this, NightCard);
                HoldTime(m_Table != null && m_IntroOpen);
            }

            m_NightGo.Show(m_Texts.Get("night_go"), m_Confirm.Progress);
        }

        private Vector2 ToCanvas(Camera cam, Vector3 world)
        {
            Vector3 screen = cam.WorldToScreenPoint(world);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(m_Canvas, screen, null, out Vector2 local);
            return local;
        }

        /// <summary>The party's colour - the running duel's (#3512), else the place's red or blue.</summary>
        private static Color PartyColor(Party party) => GameManager.PartyColorOf(party);

        private static void EnsureEventSystem()
        {
            if (EventSystem.current != null)
            {
                return;
            }

            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        }

        #endregion
    }
}
