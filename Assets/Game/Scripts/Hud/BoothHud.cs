using Hud;
using Player;
using PoliticalShift.BallotMiniGame;
using TimeSystem;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace PoliticalShift.Hud
{
    /**
     * The HUD of a booth visit (#3458), over the ballot mini game - built to make one
     * thing obvious: get out before the time is up, or every ballot is lost.
     *
     * - The poll worker walks along a lane at the top towards YOUR BOOTH, with the
     *   seconds left; his shadow grows on the curtain. From WarnSeconds on everything
     *   turns amber, from DangerSeconds red: the lane shakes, GET OUT NOW! shows in the
     *   middle and the screen edges pulse red.
     * - IN THE BALLOT BOX (top right): the ballots for the player's party, for the
     *   opponent (red: they cost money) and the invalid ones (grey: neutral, #3529), with
     *   the money leaving now is worth - and that it
     *   only counts after getting out in time; at its foot the booth record (most correct
     *   votes in one visit).
     * - The stack (bottom left): how many ballots the visit still hands out ("3 / 5"). With
     *   the last one in the box the visit ends by itself.
     * - The streak: a round badge between the ballot and the box - right where the eyes are -
     *   shows the multiplier that ALL own votes of the visit are paid with (×1,25 ...), a ring
     *   runs down the time to raise it. It pops on every hit; when the streak is over the
     *   multiplier it reached stays.
     * - Every vote for the player's party: "+1" (with the streak "+1 ×1,5") and paper sparks
     *   at the slot, a chime that climbs with the streak.
     * - A misprinted third candidate (#3523): a warning chip says that a cross for him makes
     *   the ballot invalid.
     * - A new record: banner, confetti and a fanfare - only celebrated, worth nothing extra.
     * - COUNTED comes with a receipt, line by line: the votes with the best multiplier
     *   ("8 × 2 = 16"), the penalty for the votes for the opponent, then the total. It stays until it is
     *   read - a click or Space skips it.
     * - The exit (bottom right): ESC / B - GET OUT & GET COUNTED with what is in the
     *   box; it grows with the danger and can be clicked.
     * - The step of the current ballot: TAKE BALLOT > MARK > FOLD > INTO THE BOX.
     * - First visit of a level: a card explains the booth; the booth time waits until
     *   it is closed (click, Space, Enter or gamepad A).
     * - The end: COUNTED (left in time) or CAUGHT (time up), with what it meant.
     *
     * VotingBooth drives it: Begin when the session starts, ShowCounted after leaving
     * in time, End when the camera moves back. The numbers come straight from the
     * BallotMiniGameController.
     */
    public class BoothHud : MonoBehaviour
    {
        private const int SortingOrder = 50;
        private const float Margin = 42f;
        private const float LaneWidth = 530f;

        private HudSettings m_Settings;
        private HudTexts m_Texts;
        private BallotMiniGameController m_Game;
        private PlayerController m_Player;
        private Party m_Party;
        private int m_Reward;
        private int m_Penalty;
        private bool m_Visited;
        private bool m_IntroOpen;

        /// <summary>The first-visit card's moment has come, but another card holds the slot (#3621).</summary>
        private bool m_IntroDue;

        /// <summary>This HUD's card in the shared card slot (#3621).</summary>
        private const string IntroCard = "booth";
        private bool m_Counted;
        private float m_LastLeft;
        private BallotSessionSummary m_Summary;
        private bool m_Record;
        private int m_PreviousRecord;
        private float m_CountedAt = -10f;
        private int m_LastStreak;
        private string m_LastStreakText = string.Empty;
        private float m_StreakPopAt = -10f;
        private float m_StreakBreakAt = -10f;
        private bool m_StreakHintShown;
        private float m_StreakHintAt = -10f;
        private HudSounds m_Sounds;

        // UI
        private RectTransform m_Canvas;
        private CanvasGroup m_Root;
        private RectTransform m_Shade;
        private Image m_ShadeHead;
        private Image m_ShadeBody;
        private RectTransform m_Approach;
        private Image m_ApproachLine;
        private Text m_Me;
        private Image m_Gap;
        private RectTransform m_Walker;
        private Image m_WalkerHead;
        private Image m_WalkerBody;
        private Text m_WalkerLabel;
        private Text m_Count;
        private Text m_CountCaption;
        private Image m_LootFrame;
        private Text m_LootLabel;
        private Text m_LootOwn;
        private Text m_LootMoney;
        private Text m_LootSub;
        private Text m_LootRisk;
        private Text m_LootRecord;
        private RectTransform m_Badge;
        private CanvasGroup m_BadgeGroup;
        private Image m_BadgeRing;
        private Image m_BadgeCore;
        private Text m_BadgeCaption;
        private Text m_BadgeValue;
        private CanvasGroup m_StreakHint;
        private Text m_StreakHintText;
        private bool m_BadgeShown;
        private RectTransform m_Receipt;
        private readonly ReceiptLine[] m_ReceiptLines = new ReceiptLine[4];
        private ReceiptLine m_ReceiptTotal;
        private Image m_ReceiptRule;
        private Text m_ReceiptSkip;
        private int m_ReceiptShownLines;
        private bool m_ResultSkipped;
        private Text m_Stack;
        private Image m_StackBox;
        private Text m_Misprint;
        private UiBurst m_Burst;
        private readonly FloatingText[] m_Floats = new FloatingText[4];
        private RectTransform m_Steps;
        private readonly Image[] m_StepBoxes = new Image[4];
        private readonly Text[] m_StepTexts = new Text[4];
        private RectTransform m_Exit;
        private Image m_ExitBox;
        private Image m_ExitFrame;
        private Image m_ExitKeyBox;
        private Text m_ExitKey;
        private Text m_ExitTitle;
        private Text m_ExitSub;
        private CanvasGroup m_Shout;
        private Text m_ShoutTitle;
        private Text m_ShoutSub;
        private RawImage m_RedEdge;
        private GameObject m_Intro;
        private Text m_IntroTitle;
        private readonly Text[] m_IntroLines = new Text[2];
        private HoldButton m_IntroGo;
        private readonly HoldToConfirm m_Confirm = new();
        private GameObject m_Result;
        private Text m_ResultStamp;
        private Image m_ResultFrame;
        private Text m_ResultText;
        private RectTransform m_RecordBanner;
        private Text m_RecordTitle;
        private Text m_RecordSub;

        /// <summary>One line of the receipt: what, how much, and when it came in.</summary>
        private sealed class ReceiptLine
        {
            public RectTransform Rect;
            public Text Label;
            public Text Amount;
            public CanvasGroup Group;
        }

        private const float BadgeSize = 150f;
        private const float ReceiptLineHeight = 44f;
        private const float ReceiptLineDelay = 0.38f;

        /// <summary>"+1 ×1,5" rising from the slot of the ballot box.</summary>
        private sealed class FloatingText
        {
            public Text Text;
            public Vector2 From;
            public float At = -10f;
        }

        private const float FloatSeconds = 1.1f;
        private static readonly Color Gold = new Color32(0xFF, 0xC9, 0x3C, 0xFF);
        private static readonly Color Orange = new Color32(0xFF, 0x96, 0x2E, 0xFF);

        /// <summary>
        /// Seconds COUNTED stays after leaving in time: long enough to read the receipt line by
        /// line - longer with more lines and for a new record.
        /// </summary>
        public float ResultSeconds => (m_Settings != null ? m_Settings.ResultSeconds : 1.4f)
                                      + ReceiptLineDelay * (m_ReceiptShownLines + 1) + 1.6f
                                      + (m_Counted && m_Record ? 1.2f : 0f);

        /// <summary>COUNTED is still up: not yet read (ResultSeconds) and not skipped (click, Space, A).</summary>
        public bool IsShowingResult => m_Counted && !m_ResultSkipped && Time.unscaledTime - m_CountedAt < ResultSeconds;

        public bool IsActive => m_Game != null;

        /// <summary>The first-visit card is open (the booth time waits).</summary>
        public bool IsIntroOpen => m_IntroOpen;

        #region Public Methods

        public void Build(HudSettings settings, HudTexts texts)
        {
            m_Settings = settings;
            m_Texts = texts;
            m_Texts.Changed += RefreshStatic;
            PoliticalShift.Savegame.SeenCards.Cleared += OnCardsCleared;
            BuildUi();
            RefreshStatic();
        }

        /// <summary>
        /// A booth session started: show the HUD for <paramref name="game"/>. On the first visit of
        /// the level the explanation card opens and the booth time waits for it.
        /// </summary>
        public void Begin(BallotMiniGameController game, PlayerController player, Party party, int reward, int penalty)
        {
            m_Game = game;
            m_Player = player;
            m_Party = party;
            m_Reward = reward;
            m_Penalty = penalty;
            m_Counted = false;
            m_Record = false;
            m_LastStreak = 0;
            m_BadgeShown = false;
            m_StreakBreakAt = m_StreakPopAt = -10f;
            game.OwnVoteCounted -= OnOwnVote;
            game.OwnVoteCounted += OnOwnVote;
            // The card shows once per player (SeenCards), not once per level - as soon as the card
            // slot is free (#3621); Update opens it. The poll worker waits for it either way.
            m_IntroDue = m_Settings.IntroOnFirstVisit && !m_Visited && !PoliticalShift.Savegame.SeenCards.IsSeen(PoliticalShift.Savegame.SeenCards.Booth);
            m_IntroOpen = false;
            m_Visited = true;

            m_Confirm.Reset();
            game.HoldTimer(m_IntroDue);
            HoldTime(m_IntroDue);
            EnsureEventSystem();
            RefreshStatic();
            m_Root.alpha = 0f;
            m_Root.blocksRaycasts = true;
        }

        /// <summary>
        /// The player left in time: show COUNTED with what <paramref name="summary"/> brought,
        /// and the celebration if it is a new <paramref name="record"/>
        /// (<paramref name="previousRecord"/> the one before).
        /// </summary>
        public void ShowCounted(BallotSessionSummary summary, bool record = false, int previousRecord = 0)
        {
            m_Summary = summary;
            m_Counted = true;
            m_Record = record;
            m_PreviousRecord = previousRecord;
            m_CountedAt = Time.unscaledTime;
            m_ResultSkipped = false;
            m_ReceiptShownLines = 0;
            if (record)
            {
                m_Sounds?.Record();
                CelebrateRecord();
            }
        }

        /// <summary>The visit is over (the camera moves back): hide.</summary>
        public void End()
        {
            if (m_Game != null)
            {
                m_Game.HoldTimer(false);
                m_Game.OwnVoteCounted -= OnOwnVote;
            }

            m_Game = null;
            m_IntroOpen = false;
            m_IntroDue = false;
            CardSlot.Release(this, IntroCard);
            HoldTime(false);
            m_Root.blocksRaycasts = false;
        }

        #endregion

        #region Unity Event Functions

        private void OnDestroy()
        {
            if (m_Texts != null)
            {
                m_Texts.Changed -= RefreshStatic;
            }

            PoliticalShift.Savegame.SeenCards.Cleared -= OnCardsCleared;

            if (m_Game != null)
            {
                m_Game.OwnVoteCounted -= OnOwnVote;
            }

            m_Sounds?.Dispose();
            HoldTime(false);
        }

        private void Update()
        {
            if (m_Root == null)
            {
                return;
            }

            float dt = Time.unscaledDeltaTime;
            m_Root.alpha = Mathf.MoveTowards(m_Root.alpha, m_Game != null ? 1f : 0f, m_Settings.FadeSeconds > 0f ? dt / m_Settings.FadeSeconds : 1f);
            if (m_Game == null)
            {
                return;
            }

            // The first-visit card, once no other card holds the slot (#3621).
            if (m_IntroDue && CardSlot.TryTake(this, IntroCard))
            {
                m_IntroDue = false;
                m_IntroOpen = true;
                PoliticalShift.Savegame.SeenCards.MarkSeen(PoliticalShift.Savegame.SeenCards.Booth);
                m_Confirm.Reset();
            }

            // The first-visit card: the game time stands still, held left mouse button or Space closes it.
            if (m_IntroOpen)
            {
                HoldTime(true);
                if (CardSlot.CanConfirm(this, IntroCard) && m_Confirm.TickFromDevices())
                {
                    m_IntroOpen = false;
                    CardSlot.Release(this, IntroCard);
                    m_Game.HoldTimer(false);
                    HoldTime(false);
                }

                m_IntroGo.Show(m_Texts.Get("intro_continue"), m_Confirm.Progress);
            }

            Refresh();
        }

        /// <summary>
        /// The player reset the tutorials in the settings: the level's own memory of the card
        /// goes too, so it opens again at the next booth and not only in the next level.
        /// </summary>
        private void OnCardsCleared()
        {
            m_Visited = false;
        }

        #endregion

        #region Time

        /// <summary>
        /// Stops (<paramref name="hold"/> true) or releases the time while the card is up - through
        /// the GameManager's GameSpeed (#3503), so the pause and sitting can't overwrite it or
        /// bring back an old time scale. Cheap to call every frame: holding twice is a no-op.
        /// Without a GameManager (e.g. the mini game's own scene) TimeHold stops the time instead.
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

        #endregion

        #region Building

        private void BuildUi()
        {
            Font font = m_Settings.Font, bold = m_Settings.BoldFont, heavy = m_Settings.HeavyFont;
            Canvas canvas = HudUi.Canvas("Booth HUD", SortingOrder, transform, true);
            m_Canvas = (RectTransform)canvas.transform;
            m_Root = canvas.gameObject.AddComponent<CanvasGroup>();
            m_Root.alpha = 0f;
            m_Root.blocksRaycasts = false;
            Transform root = canvas.transform;

            // Red screen edges in the danger phase.
            m_RedEdge = new GameObject("Danger Edge", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            m_RedEdge.rectTransform.SetParent(root, false);
            HudUi.Fill(m_RedEdge.rectTransform);
            m_RedEdge.texture = HudUi.Vignette;
            m_RedEdge.color = new Color(0.86f, 0.12f, 0.12f, 0f);
            m_RedEdge.raycastTarget = false;

            // Curtain with the poll worker's shadow.
            var curtain = new GameObject("Curtain", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            curtain.rectTransform.SetParent(root, false);
            curtain.rectTransform.anchorMin = new Vector2(0f, 1f);
            curtain.rectTransform.anchorMax = new Vector2(1f, 1f);
            curtain.rectTransform.pivot = new Vector2(0.5f, 1f);
            curtain.rectTransform.sizeDelta = new Vector2(0f, 97f);
            curtain.texture = HudUi.Stripes(
                new Color[] { new Color32(0x6E, 0x26, 0x26, 0xFF), new Color32(0x8A, 0x30, 0x30, 0xFF), new Color32(0x6E, 0x26, 0x26, 0xFF) },
                new[] { 42, 23, 19 });
            curtain.uvRect = new Rect(0f, 0f, HudUi.ReferenceResolution.x / 84f, 1f);
            curtain.raycastTarget = false;
            var mask = curtain.gameObject.AddComponent<RectMask2D>();
            mask.padding = Vector4.zero;
            m_Shade = HudUi.Rect("Shadow", curtain.rectTransform);
            m_Shade.anchorMin = m_Shade.anchorMax = new Vector2(0.5f, 0f);
            m_Shade.pivot = new Vector2(0.5f, 0f);
            m_Shade.sizeDelta = new Vector2(90f, 120f);
            m_ShadeBody = HudUi.Image("Body", m_Shade, new Color(0f, 0f, 0f, 0.55f), HudUi.Circle);
            HudUi.Place(m_ShadeBody.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, -30f), new Vector2(86f, 120f));
            m_ShadeHead = HudUi.Image("Head", m_Shade, new Color(0f, 0f, 0f, 0.55f), HudUi.Circle);
            HudUi.Place(m_ShadeHead.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, 40f), new Vector2(46f, 46f));

            // The poll worker's approach.
            Image approach = HudUi.Image("Approach", root, HudColors.PanelStrong);
            m_Approach = HudUi.Place(approach.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -50f), new Vector2(960f, 88f));
            m_ApproachLine = HudUi.Image("Edge", m_Approach, HudColors.Paper);
            m_ApproachLine.rectTransform.anchorMin = Vector2.zero;
            m_ApproachLine.rectTransform.anchorMax = new Vector2(1f, 0f);
            m_ApproachLine.rectTransform.pivot = new Vector2(0.5f, 1f);
            m_ApproachLine.rectTransform.sizeDelta = new Vector2(0f, 6f);
            m_Me = HudUi.Chip("Your Booth", m_Approach, heavy, 21, HudColors.Ink, HudColors.Paper, 10);
            var meRect = (RectTransform)m_Me.transform.parent;
            meRect.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            HudUi.Place(meRect, new Vector2(0f, 0.5f), new Vector2(17f, 0f), new Vector2(0f, 32f));

            RectTransform lane = HudUi.Rect("Lane", m_Approach);
            HudUi.Place(lane, new Vector2(0f, 0.5f), new Vector2(190f, 4f), new Vector2(LaneWidth, 30f));
            var dashes = new GameObject("Dashes", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            dashes.rectTransform.SetParent(lane, false);
            HudUi.Place(dashes.rectTransform, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(LaneWidth, 4f));
            dashes.texture = HudUi.Stripes(new[] { new Color(1f, 1f, 1f, 0.35f), Color.clear }, new[] { 12, 9 });
            dashes.uvRect = new Rect(0f, 0f, LaneWidth / 21f, 1f);
            dashes.raycastTarget = false;
            m_Gap = HudUi.Image("Distance", lane, HudColors.Paper);
            HudUi.Place(m_Gap.rectTransform, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(LaneWidth, 10f));
            m_Walker = HudUi.Rect("Poll Worker", lane);
            HudUi.Place(m_Walker, new Vector2(0f, 0.5f), new Vector2(LaneWidth, 0f), new Vector2(28f, 42f));
            m_Walker.pivot = new Vector2(0.5f, 0.5f);
            m_WalkerBody = HudUi.Image("Body", m_Walker, HudColors.Paper, HudUi.Circle);
            HudUi.Place(m_WalkerBody.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 0f), new Vector2(27f, 30f));
            m_WalkerHead = HudUi.Image("Head", m_Walker, HudColors.Paper, HudUi.Circle);
            HudUi.Place(m_WalkerHead.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, 4f), new Vector2(19f, 19f));
            m_WalkerLabel = HudUi.Text("Label", m_Walker, bold, 14, HudColors.Paper, TextAnchor.UpperCenter);
            HudUi.Place(m_WalkerLabel.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, -20f), new Vector2(140f, 18f));

            m_Count = HudUi.Text("Seconds", m_Approach, heavy, 54, HudColors.Paper, TextAnchor.UpperRight);
            HudUi.Place(m_Count.rectTransform, new Vector2(1f, 1f), new Vector2(-17f, 2f), new Vector2(160f, 60f));
            m_CountCaption = HudUi.Text("Caption", m_Approach, bold, 17, new Color(1f, 1f, 1f, 0.85f), TextAnchor.LowerRight);
            HudUi.Place(m_CountCaption.rectTransform, new Vector2(1f, 0f), new Vector2(-17f, 10f), new Vector2(200f, 20f));

            // What is in the ballot box - under the score bug, which stays up in here (#3620).
            Image loot = HudUi.Image("Ballot Box", root, HudColors.PanelStrong);
            RectTransform lootRect = HudUi.Place(loot.rectTransform, new Vector2(1f, 1f), new Vector2(-Margin, -HudZones.UnderScoreTop), new Vector2(360f, 184f));
            m_LootFrame = HudUi.Image("Frame", lootRect, new Color(1f, 0.29f, 0.24f, 0f), HudUi.Frame);
            HudUi.Fill(m_LootFrame.rectTransform);
            m_LootLabel = HudUi.Text("Label", lootRect, bold, 18, HudColors.Yellow, TextAnchor.UpperLeft);
            HudUi.Place(m_LootLabel.rectTransform, new Vector2(0f, 1f), new Vector2(17f, -10f), new Vector2(326f, 22f));
            m_LootOwn = HudUi.Text("Own", lootRect, heavy, 58, Color.white, TextAnchor.UpperLeft);
            HudUi.Place(m_LootOwn.rectTransform, new Vector2(0f, 1f), new Vector2(17f, -30f), new Vector2(110f, 62f));
            m_LootMoney = HudUi.Text("Money", lootRect, bold, 25, HudColors.GreenText, TextAnchor.LowerLeft);
            HudUi.Place(m_LootMoney.rectTransform, new Vector2(0f, 1f), new Vector2(100f, -58f), new Vector2(240f, 30f));
            m_LootSub = HudUi.Text("Split", lootRect, font, 20, new Color(1f, 1f, 1f, 0.85f), TextAnchor.UpperLeft);
            HudUi.Place(m_LootSub.rectTransform, new Vector2(0f, 1f), new Vector2(17f, -94f), new Vector2(326f, 24f));
            m_LootRisk = HudUi.Text("Risk", lootRect, bold, 18, HudColors.RedText, TextAnchor.UpperLeft);
            HudUi.Place(m_LootRisk.rectTransform, new Vector2(0f, 1f), new Vector2(17f, -122f), new Vector2(326f, 22f));
            m_LootRecord = HudUi.Text("Record", lootRect, bold, 17, new Color(1f, 1f, 1f, 0.55f), TextAnchor.UpperLeft);
            HudUi.Place(m_LootRecord.rectTransform, new Vector2(0f, 1f), new Vector2(17f, -150f), new Vector2(326f, 22f));

            // The streak badge between the ballot and the box (placed every frame): what the next
            // ballot brings, the ring the time to get it in.
            m_Badge = HudUi.Rect("Streak", root);
            m_Badge.anchorMin = m_Badge.anchorMax = new Vector2(0.5f, 0.5f);
            m_Badge.pivot = new Vector2(0.5f, 0.5f);
            m_Badge.sizeDelta = new Vector2(BadgeSize, BadgeSize);
            m_BadgeGroup = m_Badge.gameObject.AddComponent<CanvasGroup>();
            m_BadgeGroup.alpha = 0f;
            m_BadgeGroup.blocksRaycasts = false;
            Image ringBack = HudUi.Image("Ring Back", m_Badge, new Color(0f, 0f, 0f, 0.55f), HudUi.Circle);
            HudUi.Fill(ringBack.rectTransform);
            m_BadgeRing = HudUi.Image("Ring", m_Badge, HudColors.Paper, HudUi.Circle);
            HudUi.Fill(m_BadgeRing.rectTransform);
            m_BadgeRing.type = Image.Type.Filled;
            m_BadgeRing.fillMethod = Image.FillMethod.Radial360;
            m_BadgeRing.fillOrigin = (int)Image.Origin360.Top;
            m_BadgeRing.fillClockwise = false;
            m_BadgeCore = HudUi.Image("Core", m_Badge, new Color32(0x14, 0x16, 0x1C, 0xF2), HudUi.Circle);
            HudUi.Place(m_BadgeCore.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(BadgeSize - 24f, BadgeSize - 24f));
            m_BadgeCore.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            m_BadgeCore.rectTransform.anchoredPosition = Vector2.zero;
            m_BadgeCaption = HudUi.Text("Caption", m_Badge, bold, 16, new Color(1f, 1f, 1f, 0.75f), TextAnchor.MiddleCenter);
            HudUi.Place(m_BadgeCaption.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 30f), new Vector2(120f, 22f));
            m_BadgeCaption.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            m_BadgeCaption.rectTransform.anchoredPosition = new Vector2(0f, 30f);
            m_BadgeValue = HudUi.Text("Value", m_Badge, heavy, 50, Color.white, TextAnchor.MiddleCenter);
            HudUi.Place(m_BadgeValue.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(140f, 60f));
            m_BadgeValue.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            m_BadgeValue.rectTransform.anchoredPosition = new Vector2(0f, -6f);

            // Once, the first time the badge comes up: what it means (under it).
            m_StreakHintText = HudUi.Chip("Streak Hint", m_Badge, bold, 20, HudColors.Ink, HudColors.Yellow, 12, 4);
            var hintRect = (RectTransform)m_StreakHintText.transform.parent;
            hintRect.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            HudUi.Place(hintRect, new Vector2(0.5f, 0f), new Vector2(0f, -44f), new Vector2(0f, 36f));
            hintRect.pivot = new Vector2(0.5f, 0.5f);
            hintRect.anchoredPosition = new Vector2(0f, -30f);
            m_StreakHint = hintRect.gameObject.AddComponent<CanvasGroup>();
            m_StreakHint.alpha = 0f;
            m_StreakHint.blocksRaycasts = false;

            // The step of the current ballot.
            HorizontalLayoutGroup steps = HudUi.Row("Steps", root, 6f);
            m_Steps = HudUi.Place((RectTransform)steps.transform, new Vector2(0.5f, 0f), new Vector2(0f, 46f), new Vector2(0f, 36f));
            for (int i = 0; i < m_StepTexts.Length; i++)
            {
                m_StepTexts[i] = HudUi.Chip("Step " + (i + 1), steps.transform, bold, 21, Color.white, HudColors.PanelSoft, 13);
                m_StepBoxes[i] = m_StepTexts[i].transform.parent.GetComponent<Image>();
            }

            // The stack of the visit (bottom left): how many ballots are left.
            m_Stack = HudUi.Chip("Stack", root, heavy, 26, HudColors.Ink, HudColors.Paper, 15, 4);
            m_StackBox = m_Stack.transform.parent.GetComponent<Image>();
            var stackRect = (RectTransform)m_Stack.transform.parent;
            stackRect.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            HudUi.Place(stackRect, new Vector2(0f, 0f), new Vector2(Margin, 42f), new Vector2(0f, 54f));

            // The misprinted third candidate: a warning over the stack.
            m_Misprint = HudUi.Chip("Misprint", root, bold, 20, HudColors.Ink, HudColors.Yellow, 12, 4);
            var misprintRect = (RectTransform)m_Misprint.transform.parent;
            misprintRect.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            HudUi.Place(misprintRect, new Vector2(0f, 0f), new Vector2(Margin, 106f), new Vector2(0f, 38f));

            // The exit: always there, grows with the danger, clickable.
            m_ExitBox = HudUi.Image("Exit", root, HudColors.PanelStrong);
            m_Exit = m_ExitBox.rectTransform;
            HudUi.Place(m_Exit, new Vector2(1f, 0f), new Vector2(-Margin, 42f), new Vector2(0f, 74f));
            m_ExitBox.raycastTarget = true;
            var exitRow = m_Exit.gameObject.AddComponent<HorizontalLayoutGroup>();
            exitRow.childControlWidth = exitRow.childControlHeight = true;
            exitRow.childForceExpandWidth = false;
            exitRow.childForceExpandHeight = true;
            exitRow.spacing = 0f;
            m_Exit.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            var button = m_Exit.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(OnExitClicked);
            m_ExitKey = HudUi.Chip("Key", m_Exit, heavy, 26, HudColors.Ink, HudColors.Paper, 15);
            m_ExitKeyBox = m_ExitKey.transform.parent.GetComponent<Image>();
            RectTransform exitTexts = HudUi.Rect("Texts", m_Exit);
            var exitColumn = exitTexts.gameObject.AddComponent<VerticalLayoutGroup>();
            exitColumn.padding = new RectOffset(17, 17, 9, 9);
            exitColumn.childControlWidth = exitColumn.childControlHeight = true;
            exitColumn.childForceExpandWidth = false;
            exitColumn.childForceExpandHeight = false;
            exitColumn.childAlignment = TextAnchor.MiddleLeft;
            m_ExitTitle = HudUi.Text("Title", exitTexts, heavy, 31, Color.white);
            m_ExitSub = HudUi.Text("Sub", exitTexts, bold, 20, new Color(1f, 1f, 1f, 0.85f));
            m_ExitFrame = HudUi.Image("Frame", m_Exit, HudColors.Paper, HudUi.Frame);
            m_ExitFrame.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            HudUi.Fill(m_ExitFrame.rectTransform);

            // GET OUT NOW!
            RectTransform shout = HudUi.Rect("Get Out", root);
            HudUi.Place(shout, new Vector2(0.5f, 0.6f), Vector2.zero, new Vector2(1400f, 200f));
            m_Shout = shout.gameObject.AddComponent<CanvasGroup>();
            m_Shout.alpha = 0f;
            m_Shout.blocksRaycasts = false;
            m_ShoutTitle = HudUi.Text("Title", shout, heavy, 115, Color.white, TextAnchor.MiddleCenter);
            HudUi.Place(m_ShoutTitle.rectTransform, new Vector2(0.5f, 1f), Vector2.zero, new Vector2(1400f, 130f));
            var outline = m_ShoutTitle.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0.78f, 0f, 0f, 0.9f);
            outline.effectDistance = new Vector2(4f, -4f);
            m_ShoutSub = HudUi.Chip("Sub", shout, bold, 31, Color.white, HudColors.Red, 15);
            var subRect = (RectTransform)m_ShoutSub.transform.parent;
            subRect.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            HudUi.Place(subRect, new Vector2(0.5f, 0f), new Vector2(0f, 10f), new Vector2(0f, 46f));

            BuildIntro(root, font, bold, heavy);
            BuildResult(root, bold, heavy);

            // "+1" at the slot, sparks and confetti over everything.
            for (int i = 0; i < m_Floats.Length; i++)
            {
                Text text = HudUi.Text("Vote " + i, root, heavy, 46, Color.white, TextAnchor.MiddleCenter);
                text.rectTransform.anchorMin = text.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                text.rectTransform.sizeDelta = new Vector2(260f, 50f);
                var floatOutline = text.gameObject.AddComponent<Outline>();
                floatOutline.effectColor = new Color(0f, 0f, 0f, 0.85f);
                floatOutline.effectDistance = new Vector2(2f, -2f);
                text.gameObject.SetActive(false);
                m_Floats[i] = new FloatingText { Text = text };
            }

            m_Burst = UiBurst.Create("Sparks", root);
            m_Sounds = new HudSounds(gameObject);
        }

        private void BuildIntro(Transform root, Font font, Font bold, Font heavy)
        {
            Image card = HudUi.Image("Explanation", root, HudColors.Paper);
            // Two lines, not three (#3586): valid-and-green and the seized box are learnt in the
            // game itself, so the card is one row (88 px) shorter.
            RectTransform rect = HudUi.Place(card.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900f, 382f));
            m_IntroTitle = HudUi.Text("Title", rect, heavy, 46, HudColors.Ink, TextAnchor.UpperLeft);
            HudUi.Place(m_IntroTitle.rectTransform, new Vector2(0f, 1f), new Vector2(38f, -26f), new Vector2(820f, 56f));
            for (int i = 0; i < m_IntroLines.Length; i++)
            {
                bool last = i == m_IntroLines.Length - 1;
                Image number = HudUi.Image("Step " + (i + 1), rect, last ? HudColors.Red : HudColors.Ink);
                HudUi.Place(number.rectTransform, new Vector2(0f, 1f), new Vector2(38f, -110f - i * 88f), new Vector2(50f, 50f));
                Text digit = HudUi.Text("Number", number.rectTransform, heavy, 29, HudColors.Paper, TextAnchor.MiddleCenter);
                HudUi.Fill(digit.rectTransform);
                digit.text = last ? "!" : (i + 1).ToString();

                m_IntroLines[i] = HudUi.Text("Line " + (i + 1), rect, bold, 28, HudColors.Ink, TextAnchor.MiddleLeft);
                m_IntroLines[i].horizontalOverflow = HorizontalWrapMode.Wrap;
                HudUi.Place(m_IntroLines[i].rectTransform, new Vector2(0f, 1f), new Vector2(108f, -100f - i * 88f), new Vector2(760f, 72f));
            }

            // Hold to close: the same button on every card (HoldButton).
            m_IntroGo = new HoldButton(rect, heavy, 24f);
            m_Intro = card.gameObject;
            m_Intro.SetActive(false);
        }

        private void BuildResult(Transform root, Font bold, Font heavy)
        {
            RectTransform rect = HudUi.Rect("Result", root);
            HudUi.Place(rect, new Vector2(0.5f, 0.5f), new Vector2(0f, 20f), new Vector2(1200f, 260f));

            Image stamp = HudUi.Image("Stamp", rect, new Color(0f, 0f, 0f, 0.55f));
            var row = stamp.gameObject.AddComponent<HorizontalLayoutGroup>();
            row.padding = new RectOffset(38, 38, 10, 10);
            row.childControlWidth = row.childControlHeight = true;
            row.childForceExpandWidth = row.childForceExpandHeight = false;
            var fitter = stamp.gameObject.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            HudUi.Place(stamp.rectTransform, new Vector2(0.5f, 1f), Vector2.zero, Vector2.zero);
            stamp.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 6f);
            m_ResultStamp = HudUi.Text("Text", stamp.rectTransform, heavy, 86, HudColors.GreenText, TextAnchor.MiddleCenter);
            m_ResultFrame = HudUi.Image("Frame", stamp.rectTransform, HudColors.GreenText, HudUi.Frame);
            m_ResultFrame.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            HudUi.Fill(m_ResultFrame.rectTransform);

            m_ResultText = HudUi.Text("Details", rect, bold, 35, Color.white, TextAnchor.UpperCenter);
            HudUi.Place(m_ResultText.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 20f), new Vector2(1200f, 50f));
            var shadow = m_ResultText.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.9f);
            shadow.effectDistance = new Vector2(2f, -3f);

            // The receipt under COUNTED: one line per amount, then the total.
            Image receipt = HudUi.Image("Receipt", root, HudColors.Paper);
            m_Receipt = receipt.rectTransform;
            HudUi.Place(m_Receipt, new Vector2(0.5f, 0.5f), new Vector2(0f, -40f), new Vector2(600f, 300f));
            m_Receipt.pivot = new Vector2(0.5f, 1f);
            for (int i = 0; i < m_ReceiptLines.Length; i++)
            {
                m_ReceiptLines[i] = MakeReceiptLine("Line " + i, bold, 28, -18f - i * ReceiptLineHeight);
            }

            m_ReceiptRule = HudUi.Image("Rule", m_Receipt, new Color(0f, 0f, 0f, 0.25f));
            m_ReceiptRule.rectTransform.anchorMin = new Vector2(0f, 1f);
            m_ReceiptRule.rectTransform.anchorMax = new Vector2(1f, 1f);
            m_ReceiptRule.rectTransform.pivot = new Vector2(0.5f, 1f);
            m_ReceiptRule.rectTransform.sizeDelta = new Vector2(-48f, 3f);
            m_ReceiptTotal = MakeReceiptLine("Total", heavy, 40, 0f);
            m_ReceiptSkip = HudUi.Text("Skip", m_Receipt, bold, 18, new Color(1f, 1f, 1f, 0.7f), TextAnchor.UpperCenter);
            m_ReceiptSkip.rectTransform.anchorMin = m_ReceiptSkip.rectTransform.anchorMax = new Vector2(0.5f, 0f);
            m_ReceiptSkip.rectTransform.pivot = new Vector2(0.5f, 1f);
            m_ReceiptSkip.rectTransform.sizeDelta = new Vector2(600f, 26f);
            m_ReceiptSkip.rectTransform.anchoredPosition = new Vector2(0f, -10f);
            var skipShadow = m_ReceiptSkip.gameObject.AddComponent<Shadow>();
            skipShadow.effectColor = new Color(0f, 0f, 0f, 0.9f);
            skipShadow.effectDistance = new Vector2(2f, -2f);
            m_Receipt.gameObject.SetActive(false);

            // NEW RECORD! above it all.
            m_RecordBanner = HudUi.Rect("Record", rect);
            HudUi.Place(m_RecordBanner, new Vector2(0.5f, 1f), new Vector2(0f, 120f), new Vector2(1200f, 120f));
            m_RecordBanner.pivot = new Vector2(0.5f, 0.5f);
            m_RecordTitle = HudUi.Text("Title", m_RecordBanner, heavy, 92, Gold, TextAnchor.MiddleCenter);
            HudUi.Place(m_RecordTitle.rectTransform, new Vector2(0.5f, 1f), Vector2.zero, new Vector2(1200f, 96f));
            var recordOutline = m_RecordTitle.gameObject.AddComponent<Outline>();
            recordOutline.effectColor = new Color(0.45f, 0.22f, 0f, 0.95f);
            recordOutline.effectDistance = new Vector2(4f, -4f);
            m_RecordSub = HudUi.Text("Sub", m_RecordBanner, bold, 30, Color.white, TextAnchor.MiddleCenter);
            HudUi.Place(m_RecordSub.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, -18f), new Vector2(1200f, 36f));
            var recordSubShadow = m_RecordSub.gameObject.AddComponent<Shadow>();
            recordSubShadow.effectColor = new Color(0f, 0f, 0f, 0.9f);
            recordSubShadow.effectDistance = new Vector2(2f, -3f);
            m_RecordBanner.gameObject.SetActive(false);
            m_Result = rect.gameObject;
            m_Result.SetActive(false);
        }

        private ReceiptLine MakeReceiptLine(string name, Font font, int size, float y)
        {
            RectTransform rect = HudUi.Rect(name, m_Receipt);
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.sizeDelta = new Vector2(-48f, ReceiptLineHeight);
            rect.anchoredPosition = new Vector2(0f, y);
            Text label = HudUi.Text("Label", rect, font, size, HudColors.Ink, TextAnchor.MiddleLeft);
            HudUi.Fill(label.rectTransform);
            Text amount = HudUi.Text("Amount", rect, font, size, HudColors.Ink, TextAnchor.MiddleRight);
            HudUi.Fill(amount.rectTransform);
            var group = rect.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            return new ReceiptLine { Rect = rect, Label = label, Amount = amount, Group = group };
        }

        #endregion

        #region Showing

        private void RefreshStatic()
        {
            if (m_Texts == null || m_Me == null)
            {
                return;
            }

            m_Me.text = m_Texts.Get("booth_you");
            m_WalkerLabel.text = m_Texts.Get("booth_poll_worker");
            m_CountCaption.text = m_Texts.Get("booth_until_inspection");
            m_LootLabel.text = m_Texts.Get("booth_in_box");
            m_LootRisk.text = m_Texts.Get("booth_only_counts");
            m_StreakHintText.text = m_Texts.Get("booth_streak_hint", m_Game != null ? m_Game.streakWindow : BallotStreak.DefaultWindow);
            m_StepTexts[0].text = m_Texts.Get("step_take");
            // Voting Stamp: the cross is stamped, not drawn.
            m_StepTexts[1].text = m_Texts.Get(m_Game != null && m_Game.stampMarks ? "step_stamp" : "step_mark");
            m_StepTexts[2].text = m_Texts.Get("step_fold");
            m_StepTexts[3].text = m_Texts.Get("step_insert");
            m_ShoutTitle.text = m_Texts.Get("booth_shout");
            m_IntroTitle.text = m_Texts.Get("intro_title");
            m_IntroLines[0].text = m_Texts.Get("intro_1");
            m_IntroGo.Show(m_Texts.Get("intro_continue"), 0f);
        }

        private void Refresh()
        {
            string key = ExitKeyLabel();

            // After leaving, the mini game has already started a fresh round: keep the poll
            // worker where he was when the player got out.
            if (!m_Counted)
            {
                m_LastLeft = m_Game.TimeLeft;
            }

            float left = m_LastLeft;
            float duration = Mathf.Max(0.01f, m_Game.RoundDuration);
            float fraction = Mathf.Clamp01(left / duration);
            bool caught = m_Game.IsRoundFinished && !m_Counted;
            bool done = caught || m_Counted;
            BoothPhase phase = m_IntroOpen ? BoothPhase.Safe : HudRules.Phase(left, m_Settings.WarnSeconds, m_Settings.DangerSeconds);
            bool danger = phase == BoothPhase.Danger && !done;
            Color phaseColor = phase == BoothPhase.Danger ? HudColors.Danger : phase == BoothPhase.Warn ? HudColors.Amber : HudColors.Paper;
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * Mathf.PI * 4f);

            // Approach.
            m_Gap.rectTransform.sizeDelta = new Vector2(LaneWidth * fraction, 10f);
            m_Walker.anchoredPosition = new Vector2(LaneWidth * fraction, 0f);
            m_Gap.color = m_WalkerBody.color = m_WalkerHead.color = m_WalkerLabel.color = m_Count.color = m_ApproachLine.color = phaseColor;
            m_Count.text = Mathf.CeilToInt(left).ToString();
            // No sideways shake (it read as the danger going back and forth): the walker pulses in place.
            m_Walker.localScale = Vector3.one * (danger ? 1f + 0.18f * pulse : 1f);
            float approachScale = 0.55f + (1f - fraction) * 0.9f;
            m_Shade.localScale = Vector3.one * approachScale;
            m_Shade.anchoredPosition = new Vector2((fraction - 0.5f) * 1250f, 0f);
            Color shade = new(0f, 0f, 0f, 0.35f + (1f - fraction) * 0.4f);
            m_ShadeBody.color = m_ShadeHead.color = shade;

            // Ballot box.
            int own, opponent, invalid;
            if (m_Counted)
            {
                own = m_Summary.ValidFor((int)m_Party);
                opponent = m_Summary.ValidVotes - own;
                invalid = m_Summary.InvalidVotes;
            }
            else
            {
                own = m_Game.ValidFor((int)m_Party);
                opponent = m_Game.ValidVotes - own;
                invalid = m_Game.InvalidVotes;
            }

            int inBox = own + opponent + invalid;
            // The money with the streak (and after leaving the close call), like the payout.
            float units = m_Counted ? (m_Summary.RewardUnits >= 0f ? m_Summary.RewardUnits : own) : m_Game.Streak.RewardUnits;
            int money = HudRules.BoothMoney(units, opponent, m_Reward, m_Penalty);
            string ownName = GameManager.CandidateNameOf(m_Party);
            string otherName = GameManager.CandidateNameOf(m_Party == Party.Red ? Party.Blue : Party.Red);
            m_LootOwn.text = own.ToString();
            m_LootMoney.text = m_Texts.SignedMoney(money);
            m_LootMoney.color = money < 0 ? HudColors.RedText : HudColors.GreenText;
            string red = HudColors.Hex(HudColors.RedText);
            string split = m_Texts.Get("booth_for", ownName);
            if (opponent > 0)
            {
                split += " · <color=" + red + ">" + m_Texts.Get("booth_for_count", opponent, otherName) + "</color>";
            }

            if (invalid > 0)
            {
                // Neutral (#3529): no money either way - grey, not red.
                split += " · <color=" + HudColors.Hex(HudColors.Muted) + ">" + m_Texts.Get("booth_invalid", invalid) + "</color>";
            }

            m_LootSub.text = split;
            m_LootFrame.color = new Color(1f, 0.29f, 0.24f, danger ? pulse : 0f);

            RefreshRecordLine(own);
            RefreshStreak(done);
            RefreshStack(done);
            RefreshFloats();

            // Steps.
            Ballot ballot = m_Game.CurrentBallot;
            int step = ballot != null ? (int)HudRules.Step(ballot.State, ballot.HasInk) : 0;
            for (int i = 0; i < m_StepTexts.Length; i++)
            {
                bool current = i == step && !done && !m_IntroOpen;
                m_StepBoxes[i].color = current ? HudColors.Paper : HudColors.PanelSoft;
                m_StepTexts[i].color = current ? HudColors.Ink : i < step ? HudColors.GreenText : new Color(1f, 1f, 1f, 0.6f);
            }

            // Exit.
            m_ExitKey.text = key;
            m_ExitTitle.text = m_Texts.Get(danger ? "booth_exit_now" : "booth_exit");
            m_ExitSub.text = inBox > 0 ? m_Texts.Get("booth_exit_sub", inBox, m_Texts.SignedMoney(money)) : m_Texts.Get("booth_exit_empty");
            float exitScale = danger ? 1.25f + 0.07f * pulse : phase == BoothPhase.Warn ? 1.08f : 1f;
            m_Exit.localScale = Vector3.one * (done ? 1f : exitScale);
            m_ExitBox.color = danger ? HudColors.Red : HudColors.PanelStrong;
            m_ExitFrame.color = danger ? Color.white : phaseColor;
            m_ExitKeyBox.color = phase == BoothPhase.Warn && !done ? HudColors.Amber : HudColors.Paper;

            // GET OUT NOW and the red edges.
            m_Shout.alpha = danger ? 0.65f + 0.35f * pulse : 0f;
            m_ShoutSub.text = m_Texts.Get("booth_shout_sub", key);
            m_RedEdge.color = new Color(0.86f, 0.12f, 0.12f, danger ? 0.45f + 0.4f * pulse : 0f);

            // Explanation card.
            m_Intro.SetActive(m_IntroOpen);
            if (m_IntroOpen)
            {
                m_IntroLines[1].text = m_Texts.Get("intro_2", key);
            }

            // Result.
            m_Result.SetActive(done);
            bool receipt = m_Counted && inBox > 0;
            if (done)
            {
                Color color = caught ? HudColors.Danger : HudColors.GreenText;
                m_ResultStamp.color = m_ResultFrame.color = color;
                m_ResultStamp.text = m_Texts.Get(caught ? "result_caught" : "result_counted");
                m_ResultText.gameObject.SetActive(!receipt);
                if (caught)
                {
                    m_ResultText.text = m_Texts.Get("result_caught_text", inBox, m_Texts.Money(0));
                }
                else if (inBox == 0)
                {
                    m_ResultText.text = m_Texts.Get("result_empty");
                }
            }

            RefreshReceipt(receipt, own, opponent, ownName);
            RefreshBonuses(done && !caught);
        }

        /// <summary>The record at the foot of the box - gold as soon as this visit beats it.</summary>
        private void RefreshRecordLine(int own)
        {
            int best = PoliticalShift.Savegame.BoothRecord.Best;
            bool beating = !m_Counted && own > best && own > 0;
            if (beating)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * Mathf.PI * 3f);
                m_LootRecord.text = m_Texts.Get("booth_record_beat");
                m_LootRecord.color = Color.Lerp(Gold, Color.white, 0.35f * pulse);
            }
            else
            {
                m_LootRecord.text = best > 0 ? m_Texts.Get("booth_record", best) : m_Texts.Get("booth_record_none");
                m_LootRecord.color = new Color(1f, 1f, 1f, 0.55f);
            }
        }

        /// <summary>
        /// The streak badge between the ballot and the box: the multiplier that all own votes of
        /// the visit are paid with, and the ring with the time to raise it; it pops on every hit,
        /// blinks red in the last second - and when the streak breaks, the multiplier it reached
        /// stays (grey ring, it is paid at the end anyway).
        /// </summary>
        private void RefreshStreak(bool done)
        {
            BallotStreak streak = m_Game.Streak;
            float now = Time.unscaledTime;
            int count = done ? 0 : streak.Count;
            float best = streak.BestMultiplier;
            bool kept = !done && count == 0 && best > 1.001f;
            if (m_LastStreak > 0 && count == 0 && !done)
            {
                m_StreakBreakAt = now;
                if (m_LastStreak > 1)
                {
                    m_Sounds?.Break();
                }
            }

            int wasCount = m_LastStreak;
            m_LastStreak = count;
            m_Badge.anchoredPosition = BadgeOnCanvas();
            float sinceBreak = now - m_StreakBreakAt;
            bool breaking = !done && count == 0 && sinceBreak < 0.6f && m_BadgeShown;
            m_StreakHint.alpha = done ? 0f : Mathf.Clamp01(1f - (now - m_StreakHintAt - 3.2f) / 0.4f) * Mathf.Clamp01((now - m_StreakHintAt) / 0.15f);

            if (count == 0 && !breaking && !kept)
            {
                m_BadgeGroup.alpha = Mathf.MoveTowards(m_BadgeGroup.alpha, 0f, Time.unscaledDeltaTime * 6f);
                return;
            }

            if (breaking)
            {
                // Over: grey, "STREAK OVER" (only after a real streak), it shakes once.
                float t = sinceBreak / 0.6f;
                m_BadgeGroup.alpha = 1f;
                m_BadgeRing.fillAmount = 0f;
                m_BadgeCore.color = new Color(0.25f, 0.25f, 0.27f, 0.95f);
                m_BadgeValue.color = new Color(0.75f, 0.75f, 0.75f, 1f);
                m_BadgeValue.text = HudRules.Multiplier(best, HudTexts.Culture);
                m_BadgeCaption.text = m_Texts.Get("booth_streak_over");
                m_Badge.localScale = Vector3.one * Mathf.Lerp(1f, 0.88f, t * t);
                m_Badge.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(sinceBreak * 40f) * 8f * (1f - t));
                return;
            }

            m_BadgeShown = true;
            m_BadgeGroup.alpha = Mathf.MoveTowards(m_BadgeGroup.alpha, 1f, Time.unscaledDeltaTime * 10f);
            m_Badge.localRotation = Quaternion.identity;
            bool max = best >= streak.MaxMultiplier - 0.001f;
            // The badge shows what every own vote of this visit is paid with at the end.
            m_BadgeCaption.text = m_Texts.Get(max ? "booth_streak_max" : "booth_streak_all");
            m_BadgeValue.text = HudRules.Multiplier(best, HudTexts.Culture);
            Color level = LevelColor(Mathf.Max(count, streak.Best));
            float left = streak.Remaining01;
            bool hurry = count > 0 && streak.TimeLeft < 1f;
            float blink = 0.5f + 0.5f * Mathf.Sin(now * Mathf.PI * 8f);
            float pop = Mathf.Exp(-(now - m_StreakPopAt) * 10f);
            m_BadgeRing.fillAmount = left;
            m_BadgeRing.color = Color.Lerp(hurry ? Color.Lerp(HudColors.Red, level, blink * 0.4f) : level, Color.white, pop);
            m_BadgeCore.color = new Color32(0x14, 0x16, 0x1C, 0xF2);
            m_BadgeValue.color = Color.Lerp(level, Color.white, 0.25f + 0.5f * pop);
            float beat = hurry ? 1f + 0.06f * blink : 1f;
            m_Badge.localScale = Vector3.one * (1f + 0.4f * pop) * beat;

            // The first badge of the level: what it means, once.
            if (!m_StreakHintShown && wasCount == 0)
            {
                m_StreakHintShown = true;
                m_StreakHintAt = now;
            }
        }

        /// <summary>The colour of a streak step: white, yellow, orange, gold.</summary>
        private static Color LevelColor(int count) => count >= 4 ? Gold : count == 3 ? Orange : count == 2 ? HudColors.Yellow : HudColors.Paper;

        /// <summary>Where the badge sits: between the ballot and the box, a little above them.</summary>
        private Vector2 BadgeOnCanvas()
        {
            Camera cam = m_Player != null && m_Player.Camera != null ? m_Player.Camera.ViewCamera : Camera.main;
            if (cam == null || m_Game == null || m_Game.urnSlot == null)
            {
                return new Vector2(300f, 120f);
            }

            Vector3 middle = Vector3.Lerp(m_Game.transform.TransformPoint(m_Game.CenterOrigin), m_Game.urnSlot.position, 0.5f);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(m_Canvas, cam.WorldToScreenPoint(middle), null, out Vector2 local);
            return local + new Vector2(0f, 150f);
        }

        /// <summary>
        /// The receipt under COUNTED: the lines come in one after the other (with a tick), then the
        /// total. A click, Space or gamepad A skips the rest of the result.
        /// </summary>
        private void RefreshReceipt(bool show, int own, int wrong, string ownName)
        {
            m_Receipt.gameObject.SetActive(show);
            if (!show)
            {
                return;
            }

            BoothReceipt receipt = HudRules.Receipt(own, wrong, m_Summary.RewardUnits, m_Reward, m_Penalty);
            var labels = new string[4];
            var amounts = new int[4];
            var colors = new Color[4];
            int n = 0;
            // The tally of the visit: "8 votes for The Don × 2" = everything the streak is worth.
            bool multiplied = m_Summary.BestMultiplier > 1.001f && receipt.Streak != 0;
            labels[n] = multiplied
                ? m_Texts.Get("receipt_votes_streak", own, ownName, HudRules.Multiplier(m_Summary.BestMultiplier, HudTexts.Culture))
                : m_Texts.Get("receipt_votes", own, ownName);
            amounts[n] = multiplied ? receipt.Votes + receipt.Streak : receipt.Votes;
            colors[n++] = multiplied ? new Color32(0xC0, 0x5A, 0x00, 0xFF) : HudColors.Ink;

            if (wrong > 0)
            {
                labels[n] = m_Texts.Get("receipt_wrong", wrong);
                amounts[n] = -receipt.Penalty;
                colors[n++] = HudColors.Red;
            }

            float since = Time.unscaledTime - m_CountedAt;
            for (int i = 0; i < m_ReceiptLines.Length; i++)
            {
                ReceiptLine line = m_ReceiptLines[i];
                line.Rect.gameObject.SetActive(i < n);
                if (i >= n)
                {
                    continue;
                }

                float at = 0.35f + ReceiptLineDelay * i;
                float p = Mathf.Clamp01((since - at) / 0.18f);
                if (p > 0f && m_ReceiptShownLines <= i)
                {
                    m_ReceiptShownLines = i + 1;
                    m_Sounds?.Tick();
                }

                line.Group.alpha = p;
                line.Rect.anchoredPosition = new Vector2(-30f * (1f - p), -18f - i * ReceiptLineHeight);
                line.Label.text = labels[i];
                line.Label.color = colors[i];
                line.Amount.text = m_Texts.SignedMoney(amounts[i]);
                line.Amount.color = colors[i];
            }

            // The total, counting up once all lines are in.
            float totalAt = 0.35f + ReceiptLineDelay * n + 0.1f;
            float top = -18f - n * ReceiptLineHeight - 8f;
            m_ReceiptRule.rectTransform.anchoredPosition = new Vector2(0f, top);
            m_ReceiptRule.gameObject.SetActive(since > totalAt);
            float q = Mathf.Clamp01((since - totalAt) / 0.4f);
            m_ReceiptTotal.Group.alpha = Mathf.Clamp01(q * 3f);
            m_ReceiptTotal.Rect.anchoredPosition = new Vector2(0f, top - 10f);
            m_ReceiptTotal.Rect.localScale = Vector3.one * (1f + 0.25f * Mathf.Sin(q * Mathf.PI));
            m_ReceiptTotal.Label.text = m_Texts.Get("receipt_total");
            m_ReceiptTotal.Amount.text = m_Texts.SignedMoney(Mathf.RoundToInt(receipt.Total * q));
            Color totalColor = receipt.Total < 0 ? HudColors.Red : new Color32(0x2F, 0x6A, 0x48, 0xFF);
            m_ReceiptTotal.Label.color = HudColors.Ink;
            m_ReceiptTotal.Amount.color = totalColor;
            m_Receipt.sizeDelta = new Vector2(600f, -top + 10f + ReceiptLineHeight + 18f);

            // Read it or skip it.
            m_ReceiptSkip.text = m_Texts.Get("receipt_skip");
            m_ReceiptSkip.gameObject.SetActive(since > 0.8f);
            if (since > 0.6f && SkipPressed())
            {
                m_ResultSkipped = true;
            }
        }

        private static bool SkipPressed()
        {
            Pointer pointer = Pointer.current;
            Keyboard keyboard = Keyboard.current;
            Gamepad gamepad = Gamepad.current;
            return (pointer != null && pointer.press.wasPressedThisFrame)
                   || (keyboard != null && keyboard.spaceKey.wasPressedThisFrame)
                   || (gamepad != null && gamepad.buttonSouth.wasPressedThisFrame);
        }

        /// <summary>
        /// The stack of the visit ("3 / 5", bottom left) and, on a misprint day, the warning about
        /// the third candidate who is not standing at all.
        /// </summary>
        private void RefreshStack(bool done)
        {
            BallotStack stack = m_Game.Stack;
            bool show = !done && stack != null && stack.IsLimited;
            m_Stack.transform.parent.gameObject.SetActive(show);
            if (show)
            {
                int left = stack.Left;
                m_Stack.text = m_Texts.Get("booth_ballots_left", left, stack.Size);
                // The last ballot turns the chip amber: after it the visit is over.
                m_Stack.color = HudColors.Ink;
                m_StackBox.color = left <= 1 ? HudColors.Amber : HudColors.Paper;
            }

            bool misprint = !done && m_Game.misprint;
            m_Misprint.transform.parent.gameObject.SetActive(misprint);
            if (misprint)
            {
                m_Misprint.text = m_Texts.Get("booth_misprint", BallotLayout.NameOf(BallotLayout.MisprintOption));
            }
        }

        /// <summary>The record banner over COUNTED.</summary>
        private void RefreshBonuses(bool counted)
        {
            float since = Time.unscaledTime - m_CountedAt;

            // NEW RECORD!: pops in with a little overshoot and shimmers.
            bool record = counted && m_Record;
            m_RecordBanner.gameObject.SetActive(record);
            if (record)
            {
                int votes = m_Summary.ValidFor((int)m_Party);
                m_RecordTitle.text = m_Texts.Get("result_record");
                m_RecordSub.text = m_PreviousRecord > 0
                    ? m_Texts.Get("result_record_sub", votes, m_PreviousRecord)
                    : m_Texts.Get("result_record_first", votes);
                float p = Mathf.Clamp01(since / 0.35f);
                float overshoot = 1f + 0.25f * Mathf.Sin(p * Mathf.PI) * (1f - p * 0.6f);
                m_RecordBanner.localScale = Vector3.one * Mathf.Lerp(0.3f, 1f, 1f - (1f - p) * (1f - p)) * overshoot;
                float shimmer = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 9f);
                m_RecordTitle.color = Color.Lerp(Gold, Color.white, 0.4f * shimmer);
            }
        }

        /// <summary>A vote for the player's party is in the box: "+1 ×n", sparks, chime, and the first time a hint.</summary>
        private void OnOwnVote(int count, float multiplier)
        {
            m_StreakPopAt = Time.unscaledTime;
            m_Sounds?.Vote(count);
            Vector2 at = SlotOnCanvas();
            FloatingText slot = m_Floats[0];
            foreach (FloatingText f in m_Floats)
            {
                if (f.At < slot.At)
                {
                    slot = f;
                }
            }

            slot.At = Time.unscaledTime;
            slot.From = at + new Vector2(Random.Range(-18f, 18f), 30f);
            slot.Text.text = multiplier > 1.001f ? "+1 " + HudRules.Multiplier(multiplier, HudTexts.Culture) : "+1";
            slot.Text.color = count >= 4 ? Gold : count == 3 ? Orange : count == 2 ? HudColors.Yellow : Color.white;
            slot.Text.gameObject.SetActive(true);

            Color party = GameManager.PartyColorOf(m_Party);
            Color[] palette = count >= 3 ? new[] { Gold, Orange, HudColors.Paper, party } : new[] { HudColors.Paper, HudColors.Paper, party };
            m_Burst.Emit(at, 6 + 4 * Mathf.Min(count, 5), palette, 520f + 70f * Mathf.Min(count, 5), 55f, 0.75f, 11f);

            // A step up: sparks from the badge as well.
            if (count >= 2)
            {
                m_Burst.Emit(m_Badge.anchoredPosition, 10 + 4 * Mathf.Min(count, 5), new[] { LevelColor(count), Color.white }, 620f, 180f, 0.6f, 10f);
            }
        }

        /// <summary>The "+1" texts rise and fade.</summary>
        private void RefreshFloats()
        {
            float now = Time.unscaledTime;
            foreach (FloatingText f in m_Floats)
            {
                float t = (now - f.At) / FloatSeconds;
                if (t >= 1f || t < 0f)
                {
                    if (f.Text.gameObject.activeSelf)
                    {
                        f.Text.gameObject.SetActive(false);
                    }

                    continue;
                }

                float ease = 1f - (1f - t) * (1f - t);
                f.Text.rectTransform.anchoredPosition = f.From + new Vector2(0f, 120f * ease);
                f.Text.rectTransform.localScale = Vector3.one * (1f + 0.5f * Mathf.Exp(-t * 14f));
                Color c = f.Text.color;
                c.a = Mathf.Clamp01((1f - t) / 0.4f);
                f.Text.color = c;
            }
        }

        /// <summary>Confetti for a new record: from the banner and from both lower corners.</summary>
        private void CelebrateRecord()
        {
            Color party = GameManager.PartyColorOf(m_Party);
            Color[] palette = { Gold, Orange, HudColors.Paper, party, HudColors.Yellow };
            Vector2 size = m_Canvas.rect.size;
            m_Burst.Emit(new Vector2(0f, 160f), 90, palette, 1150f, 80f, 1.7f, 16f);
            m_Burst.Emit(new Vector2(-size.x * 0.45f, -size.y * 0.5f), 45, palette, 1500f, 18f, 1.9f, 15f);
            m_Burst.Emit(new Vector2(size.x * 0.45f, -size.y * 0.5f), 45, palette, 1500f, 18f, 1.9f, 15f);
        }

        /// <summary>The slot of the ballot box on the canvas.</summary>
        private Vector2 SlotOnCanvas()
        {
            Camera cam = m_Player != null && m_Player.Camera != null ? m_Player.Camera.ViewCamera : Camera.main;
            Transform slot = m_Game != null && m_Game.urnSlot != null ? m_Game.urnSlot : null;
            if (cam == null || slot == null)
            {
                return new Vector2(300f, 0f);
            }

            Vector3 screen = cam.WorldToScreenPoint(slot.position);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(m_Canvas, screen, null, out Vector2 local);
            return local;
        }

        private string ExitKeyLabel()
        {
            bool gamepad = m_Player != null && m_Player.LastUsedDevice is Gamepad;
            // Space leaves the booth, not Esc (#3491) - BallotMiniGameController.LeavePressed.
            return gamepad ? "B" : m_Texts.Get("booth_key_leave");
        }

        private void OnExitClicked()
        {
            if (m_Game != null && !m_IntroOpen)
            {
                m_Game.RequestLeave();
            }
        }

        private static void EnsureEventSystem()
        {
            if (EventSystem.current != null)
            {
                return;
            }

            var go = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            go.transform.SetParent(null);
        }

        #endregion
    }
}
