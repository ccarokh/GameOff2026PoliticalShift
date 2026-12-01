using Hud;
using PoliticalShift.Hud;
using UnityEngine;
using UnityEngine.UI;

namespace PoliticalShift.Shifts
{
    /**
     * The HUD parts of the punch clock (#3521) - its own class on purpose, the corridor HUD
     * (ElectionHud) stays as it is:
     *
     * - the title card of a shift: "DAY SHIFT" after punching in, "NIGHT SHIFT" when the
     *   counting opens (with or without a fast forward). It stands a moment and fades;
     *   it does not stop the game.
     * - the objective line at the bottom while there is nothing left to do ("Nothing left to
     *   do - punch out to end the shift"), and before the shift what to do first ("Punch in
     *   at the clock - then the door opens", #3532). On shift the day guide (#3692) speaks
     *   there until it was followed once: "Vote in a free booth", "change clothes at the mirror".
     * - the fast forward banner ("FAST FORWARD x8") with the key that brings the view back.
     * - the one-time info card that explains the clock the first time ever. Like every card
     *   in this game it stops the game time (a GameSpeed hold) and closes by holding the left
     *   mouse button for a second or with Space (HoldToConfirm, HoldButton).
     *
     * All texts come from the string table "Hud" (HudTexts). The punch clock builds the HUD
     * on first use (Ensure); it lives and dies with the level.
     */
    public class ShiftHud : MonoBehaviour
    {
        private const int SortingOrder = 40;
        private const int CardRows = 3;

        /// <summary>Seconds the parts of this HUD take to fade in or out (real time).</summary>
        private const float FadeSeconds = 0.25f;

        private HudSettings m_Settings;
        private HudTexts m_Texts;
        private HoldToConfirm m_Confirm = new();

        private float m_TitleUntil = -1f;
        private string m_TitleKey = string.Empty;
        private string m_SubKey = string.Empty;
        private string m_SubArg = string.Empty;
        private bool m_CardOpen;
        private int m_CardClosedFrame = -1;
        private bool m_Held;

        // UI
        private CanvasGroup m_TitleGroup;
        private Text m_Title;
        private Text m_Sub;
        private CanvasGroup m_LineGroup;
        private Text m_Line;
        private Image m_CutCover;
        private CanvasGroup m_FastGroup;
        private Text m_FastLabel;
        private Text m_FastHint;
        private GameObject m_Card;
        private Text m_CardTitle;
        private readonly Text[] m_CardHeads = new Text[CardRows];
        private readonly Text[] m_CardLines = new Text[CardRows];
        private HoldButton m_CardGo;

        public static ShiftHud Instance { get; private set; }

        /// <summary>Show the "nothing left to do" line at the bottom.</summary>
        public bool ShowObjective { get; set; }

        /// <summary>Which shift the objective line talks about.</summary>
        public ShiftKind ObjectiveKind { get; set; } = ShiftKind.Day;

        /// <summary>The line asks the player to punch in first (before the shift, #3532) - wins over the objective.</summary>
        public bool ShowPunchIn { get; set; }

        /// <summary>Before punching in, the time card still hangs on the whiteboard (#3669): the line sends him there first.</summary>
        public bool NeedsTimeCard { get; set; }

        /// <summary>Before the shift of the second election, nothing bought yet (#3691): the line sends the player to the computer.</summary>
        public bool NeedsFirstUpgrade { get; set; }

        /// <summary>The day guide's step (#3692, DayGuide): the line sends the player to the booths or the mirror.</summary>
        public DayGuideStep Guide { get; set; }

        /// <summary>How black the picture is at a camera cut of the fast forward (0..1, #3667). The HUD stays on top.</summary>
        public float CutFade { get; set; }

        /// <summary>
        /// The hint of the clock while the player looks at it ("[E] Punch in", with the hold bar
        /// while punching out), empty otherwise. It takes the place of the text in the yellow box:
        /// the box stays where it is and only swaps its content, so the hint of the overlay and the
        /// box can no longer lie on top of each other (#3521). Set by the PunchClock every frame.
        /// </summary>
        public string PromptLine { get; set; } = string.Empty;

        /// <summary>Show the fast forward banner.</summary>
        public bool ShowFastForward { get; set; }

        /// <summary>The speed shown in the banner.</summary>
        public float Factor { get; set; } = ShiftSettings.DefaultFastForwardFactor;

        /// <summary>The player plays on a gamepad: the banner names B instead of Space.</summary>
        public bool Gamepad { get; set; }

        /// <summary>The info card is up - the game waits for the player.</summary>
        public bool IsCardOpen => m_CardOpen;

        /// <summary>
        /// A card is open or was closed this very frame: the press belongs to the card, not to
        /// the punch clock (the same Space closes the card and cancels a fast forward).
        /// </summary>
        public bool CardTakesKeys => m_CardOpen || m_CardClosedFrame == Time.frameCount;

        /// <summary>The texts are loaded - before that a card would open empty.</summary>
        public bool TextsReady => m_Texts != null && m_Texts.IsReady;

        #region Public Methods

        /// <summary>The HUD of the running level, built on first use.</summary>
        public static ShiftHud Ensure()
        {
            if (Instance != null)
            {
                return Instance;
            }

            return new GameObject("Shift HUD").AddComponent<ShiftHud>();
        }

        /// <summary>
        /// Shows the title card of a shift: "DAY SHIFT" until <paramref name="untilTime"/> (the
        /// end of the window), "NIGHT SHIFT" for the counting.
        /// </summary>
        public void ShowTitle(ShiftKind kind, string untilTime)
        {
            m_TitleKey = kind == ShiftKind.Day ? "shift_day_title" : "shift_night_title";
            m_SubKey = kind == ShiftKind.Day ? "shift_day_sub" : "shift_night_sub";
            m_SubArg = untilTime ?? string.Empty;
            m_TitleUntil = Time.unscaledTime + Settings().TitleSeconds;
            RefreshTitle();
        }

        /// <summary>This HUD's card in the shared card slot (#3621).</summary>
        private const string ClockCard = "punch_clock";

        /// <summary>
        /// Opens the one-time card that explains the clock. Does nothing while a card is
        /// already up - this one or any other HUD's (CardSlot, #3621) - or the texts are not
        /// loaded yet; the clock simply asks again.
        /// </summary>
        public bool OpenCard(float holdSeconds)
        {
            if (m_CardOpen || !TextsReady || !PoliticalShift.Hud.CardSlot.TryTake(this, ClockCard))
            {
                return false;
            }

            m_CardOpen = true;
            m_Confirm = new HoldToConfirm(holdSeconds);
            FillCard();
            HoldTime(true);
            return true;
        }

        #endregion

        #region Unity Event Functions

        private void Awake()
        {
            Instance = this;
            m_Texts = new HudTexts();
            m_Texts.Changed += OnTextsChanged;
            Build();
        }

        private void OnDestroy()
        {
            HoldTime(false);
            if (m_Texts != null)
            {
                m_Texts.Changed -= OnTextsChanged;
                m_Texts.Dispose();
            }

            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void Update()
        {
            GameManager manager = GameManager.Instance;
            // Also under the day's end stamp and while the TV switches (#3688): the night's title
            // card comes with the counting at the very moment the stamp does.
            bool quiet = manager == null || manager.IsPaused || manager.IsElectionOver
                         || PoliticalShift.ShiftScreens.ShiftScreenCue.IsDayEnding || global::Hud.TvSwitch.IsBusy;
            float dt = Time.unscaledDeltaTime;
            float fade = dt / FadeSeconds;

            // The title card: stands, then fades out on its own.
            bool title = !quiet && Time.unscaledTime < m_TitleUntil;
            m_TitleGroup.alpha = Mathf.MoveTowards(m_TitleGroup.alpha, title ? 1f : 0f, fade);
            if (title)
            {
                RefreshTitle();
            }

            // The hint of whatever the player looks at (#3627): every one of them stands in this box
            // now, not only the clock's - the overlay only draws the crosshair. The clock writes its
            // own (PromptLine, with the hold bar); for everything else the interactor's line is read.
            string prompt = PromptLine.Length > 0 ? PromptLine : InteractorPrompt(manager);
            bool busy = quiet || m_CardOpen || ShowFastForward || PoliticalShift.Shop.ShopScreen.IsAnyOpen; // no line over the shop (#3699)
            ShiftLine kind = busy ? ShiftLine.None
                : ShiftRules.LineKind(prompt.Length > 0, ShowPunchIn, Guide != DayGuideStep.None, ShowObjective);
            m_LineGroup.alpha = Mathf.MoveTowards(m_LineGroup.alpha, kind != ShiftLine.None ? 1f : 0f, fade);
            if (kind == ShiftLine.Prompt)
            {
                m_Line.text = prompt;
            }
            else if (kind == ShiftLine.Guide)
            {
                m_Line.text = m_Texts.Get(Guide == DayGuideStep.Vote ? "guide_vote" : "guide_change");
            }
            else if (kind != ShiftLine.None)
            {
                m_Line.text = m_Texts.Get(kind == ShiftLine.PunchIn
                        ? NeedsTimeCard ? "shift_objective_time_card" : NeedsFirstUpgrade ? "shift_objective_upgrade" : "shift_objective_punch_in"
                    : ObjectiveKind == ShiftKind.Day ? "shift_objective_day" : "shift_objective_night");
            }

            float cut = ShowFastForward ? Mathf.Clamp01(CutFade) : 0f;
            m_CutCover.enabled = cut > 0f;
            m_CutCover.color = new Color(0f, 0f, 0f, cut);

            bool fast = ShowFastForward && !quiet;
            m_FastGroup.alpha = Mathf.MoveTowards(m_FastGroup.alpha, fast ? 1f : 0f, fade);
            if (fast)
            {
                m_FastLabel.text = m_Texts.Get("shift_fast_forward", ShiftRules.FactorLabel(Factor));
                m_FastHint.text = m_Texts.Get(Gamepad ? "shift_fast_cancel_pad" : "shift_fast_cancel");
            }

            UpdateCard();
        }

        #endregion

        #region Building

        /// <summary>Fonts of the Capsule TV look (the HUD settings of the GameManager).</summary>
        private HudSettings Look => m_Settings ??= GameManager.Instance != null ? GameManager.Instance.HudSettings : HudSettings.CreateDefault();

        private Font FontRegular => Look.Font;

        private Font Bold => Look.BoldFont;

        private Font Heavy => Look.HeavyFont;

        private static ShiftSettings Settings()
        {
            PunchClock clock = PunchClock.Instance;
            return clock != null ? clock.Settings : ShiftSettings.Default;
        }

        private void Build()
        {
            Canvas canvas = HudUi.Canvas("Shift HUD", SortingOrder, transform);
            Transform root = canvas.transform;

            // First, so everything of this HUD stays on top of the dip to black (#3667).
            m_CutCover = HudUi.Image("Cut", root, Color.black);
            HudUi.Fill(m_CutCover.rectTransform);
            m_CutCover.enabled = false;

            BuildTitle(root);
            BuildLine(root);
            BuildFastForward(root);
            BuildCard(root);
        }

        private void BuildTitle(Transform root)
        {
            Image band = HudUi.Image("Shift Title", root, HudColors.PanelStrong);
            RectTransform rect = band.rectTransform;
            rect.anchorMin = new Vector2(0f, 0.5f);
            rect.anchorMax = new Vector2(1f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(0f, 190f);
            rect.anchoredPosition = new Vector2(0f, 60f);

            Image edge = HudUi.Image("Edge", rect, HudColors.Red);
            edge.rectTransform.anchorMin = new Vector2(0f, 0f);
            edge.rectTransform.anchorMax = new Vector2(1f, 0f);
            edge.rectTransform.pivot = new Vector2(0.5f, 0f);
            edge.rectTransform.sizeDelta = new Vector2(0f, 5f);
            edge.rectTransform.anchoredPosition = Vector2.zero;

            m_Title = HudUi.Text("Title", rect, Heavy, 86, HudColors.Paper, TextAnchor.MiddleCenter);
            HudUi.Place(m_Title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -18f), new Vector2(1400f, 104f));
            m_Sub = HudUi.Text("Sub", rect, Bold, 30, HudColors.Yellow, TextAnchor.MiddleCenter);
            HudUi.Place(m_Sub.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 26f), new Vector2(1400f, 40f));

            m_TitleGroup = band.gameObject.AddComponent<CanvasGroup>();
            m_TitleGroup.alpha = 0f;
            m_TitleGroup.interactable = false;
            m_TitleGroup.blocksRaycasts = false;
        }

        private void BuildLine(Transform root)
        {
            m_Line = HudUi.Chip("Shift Objective", root, Bold, 25, HudColors.Ink, HudColors.Yellow, 20, 5);
            var rect = (RectTransform)m_Line.transform.parent;
            rect.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            HudUi.Place(rect, new Vector2(0.5f, 0f), new Vector2(0f, 200f), new Vector2(0f, 46f));
            m_LineGroup = rect.gameObject.AddComponent<CanvasGroup>();
            m_LineGroup.alpha = 0f;
            m_LineGroup.blocksRaycasts = false;
        }

        private void BuildFastForward(Transform root)
        {
            RectTransform group = HudUi.Rect("Fast Forward", root);
            HudUi.Place(group, new Vector2(0.5f, 0f), new Vector2(0f, 190f), new Vector2(900f, 110f));
            m_FastGroup = group.gameObject.AddComponent<CanvasGroup>();
            m_FastGroup.alpha = 0f;
            m_FastGroup.blocksRaycasts = false;

            m_FastLabel = HudUi.Chip("Label", group, Heavy, 34, HudColors.Ink, HudColors.Yellow, 22, 6);
            var labelRect = (RectTransform)m_FastLabel.transform.parent;
            labelRect.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            HudUi.Place(labelRect, new Vector2(0.5f, 1f), new Vector2(0f, 0f), new Vector2(0f, 56f));

            m_FastHint = HudUi.Text("Hint", group, Bold, 24, HudColors.Muted, TextAnchor.MiddleCenter);
            HudUi.Place(m_FastHint.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 4f), new Vector2(880f, 34f));
        }

        private void BuildCard(Transform root)
        {
            Image shade = HudUi.Image("Punch Clock Card", root, new Color(0.03f, 0.04f, 0.05f, 0.82f));
            HudUi.Fill(shade.rectTransform);
            Image card = HudUi.Image("Card", shade.rectTransform, HudColors.Paper);
            // No sub line under the title any more (#3586): the rows start 52 px higher and
            // the card is 52 px shorter than it used to be.
            float height = 118f + CardRows * 104f + 80f;
            RectTransform rect = HudUi.Place(card.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(980f, height));

            m_CardTitle = HudUi.Text("Title", rect, Heavy, 48, HudColors.Ink, TextAnchor.UpperLeft);
            HudUi.Place(m_CardTitle.rectTransform, new Vector2(0f, 1f), new Vector2(44f, -30f), new Vector2(900f, 60f));

            Color[] colors = { HudColors.Ink, new Color32(0x1C, 0x6A, 0x4A, 0xFF), HudColors.Red };
            for (int i = 0; i < CardRows; i++)
            {
                float y = -108f - i * 104f;
                Color color = colors[i];
                Image number = HudUi.Image("Step " + (i + 1), rect, color);
                HudUi.Place(number.rectTransform, new Vector2(0f, 1f), new Vector2(44f, y), new Vector2(60f, 60f));
                Text digit = HudUi.Text("Number", number.rectTransform, Heavy, 32, HudColors.Paper, TextAnchor.MiddleCenter);
                HudUi.Fill(digit.rectTransform);
                digit.text = i == CardRows - 1 ? "!" : (i + 1).ToString();
                m_CardHeads[i] = HudUi.Text("Head " + (i + 1), rect, Heavy, 26, color, TextAnchor.UpperLeft);
                HudUi.Place(m_CardHeads[i].rectTransform, new Vector2(0f, 1f), new Vector2(126f, y + 2f), new Vector2(800f, 32f));
                m_CardLines[i] = HudUi.Text("Line " + (i + 1), rect, FontRegular, 21, HudColors.Ink, TextAnchor.UpperLeft);
                m_CardLines[i].horizontalOverflow = HorizontalWrapMode.Wrap;
                HudUi.Place(m_CardLines[i].rectTransform, new Vector2(0f, 1f), new Vector2(126f, y - 32f), new Vector2(810f, 60f));
            }

            m_CardGo = new HoldButton(rect, Heavy, 26f);
            m_Card = shade.gameObject;
            m_Card.SetActive(false);
        }

        #endregion

        #region Showing

        private void RefreshTitle()
        {
            m_Title.text = m_Texts.Get(m_TitleKey);
            m_Sub.text = m_Texts.Get(m_SubKey, m_SubArg);
        }

        private void FillCard()
        {
            m_CardTitle.text = m_Texts.Get("shift_card_title");
            for (int i = 0; i < CardRows; i++)
            {
                m_CardHeads[i].text = m_Texts.Get("shift_card_" + (i + 1) + "_head");
                m_CardLines[i].text = m_Texts.Get("shift_card_" + (i + 1));
            }

            m_CardGo.Show(m_Texts.Get("shift_card_go"), 0f);
        }

        private void UpdateCard()
        {
            m_Card.SetActive(m_CardOpen);

            // Every frame: an open card holds the time even if something else reset the speed.
            HoldTime(m_CardOpen);
            if (!m_CardOpen)
            {
                return;
            }

            if (PoliticalShift.Hud.CardSlot.CanConfirm(this, ClockCard) && m_Confirm.TickFromDevices())
            {
                m_CardOpen = false;
                m_CardClosedFrame = Time.frameCount;
                m_Card.SetActive(false);
                PoliticalShift.Hud.CardSlot.Release(this, ClockCard);
                HoldTime(false);
                return;
            }

            m_CardGo.Show(m_Texts.Get("shift_card_go"), m_Confirm.Progress);
        }

        /// <summary>
        /// Stops (<paramref name="hold"/> true) or releases the game time while the card is up -
        /// through the GameManager's GameSpeed (#3503), so the pause and the fast forward can't
        /// overwrite it. Without a GameManager (a test scene) TimeHold stops the time instead.
        /// </summary>
        private void HoldTime(bool hold)
        {
            GameManager manager = GameManager.Instance;
            if (manager == null)
            {
                if (hold != m_Held)
                {
                    m_Held = hold;
                    TimeSystem.TimeHold.Set(this, hold);
                }

                return;
            }

            m_Held = hold;
            if (hold)
            {
                manager.Speed.Hold(this);
            }
            else
            {
                manager.Speed.Release(this);
            }
        }

        /// <summary>The hint of what the player looks at right now, "[E] Change clothes" - empty if nothing.</summary>
        private static string InteractorPrompt(GameManager manager)
        {
            Player.PlayerController player = manager != null ? manager.Player : null;
            Player.PlayerInteractor interactor = player != null ? player.Interactor : null;
            return interactor != null && !player.IsCameraFocused ? interactor.CurrentPrompt ?? string.Empty : string.Empty;
        }

        private void OnTextsChanged()
        {
            RefreshTitle();
            if (m_CardOpen)
            {
                FillCard();
            }
        }

        #endregion
    }
}
