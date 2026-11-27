using Hud;
using Player;
using PoliticalShift.Counting;
using PoliticalShift.Health;
using PoliticalShift.Hud;
using UnityEngine;
using UnityEngine.UI;

namespace PoliticalShift.Guard
{
    /**
     * The day HUD of the election supervisor (#3526), built by the ElectionHud like the booth
     * and the counting HUD. It answers the one question the bat raises: is he around?
     *
     * A small lane at the top in the look of the counting night's lane (CountingHud): the
     * break room on the left, the corridor on the right, and he walks between them
     * (ElectionSupervisor.DayDanger) - white while he is away, amber on his way, red while
     * he stands in the hall. Next to it, what that means: "ON HIS BREAK · about 20 s" or
     * "AT THE CHECK-IN · hands off the bat". Under it the suspicion of this election, as
     * soon as there is any - the same bar the night shows.
     *
     * Caught swinging (ElectionSupervisor.DayCatches): a BREAKING line with what it cost and
     * red screen edges, the same kind of report the night gives for a catch at the table.
     *
     * It only shows while a weapon is in hand (GuardDaySettings.IndicatorOnlyWithBat) - the
     * indicator belongs to the bat, not to the whole day -, and it fades out in the pause,
     * in a booth, while knocked out and once the counting night has begun.
     */
    public class GuardDayHud : MonoBehaviour
    {
        private const int SortingOrder = 44;
        private const float Margin = 42f;
        private const float LaneWidth = 330f;
        private const float CaughtSeconds = 3.2f;

        private HudSettings m_Settings;
        private HudTexts m_Texts;

        private PlayerController m_Player;
        private PlayerHealth m_Health;

        private int m_ShownCatches;
        private float m_CaughtAt = -100f;
        private int m_CaughtSuspicion;

        // UI
        private CanvasGroup m_Root;
        private Image m_LaneEdge;
        private Text m_LaneBreak;
        private Text m_LaneCorridor;
        private Image m_Way;
        private RectTransform m_Walker;
        private Image m_WalkerBody;
        private Image m_WalkerHead;
        private Text m_State;
        private Text m_Caption;
        private CanvasGroup m_Suspicion;
        private Text m_SuspicionText;
        private Image m_SuspicionFill;
        private CanvasGroup m_Caught;
        private Text m_CaughtTag;
        private Text m_CaughtText;
        private RawImage m_RedEdge;

        #region Public Methods

        public void Build(HudSettings settings, HudTexts texts)
        {
            m_Settings = settings;
            m_Texts = texts;
            BuildUi();
        }

        /// <summary>
        /// How far this HUD reaches down from the top margin right now, 0 while it is invisible
        /// (<see cref="HudZones.DayStackHeight"/>). The "a guard sees you" line hangs under this
        /// edge, which is why it is a number and not a guess.
        /// </summary>
        public float StackHeight
        {
            get
            {
                if (m_Root == null || m_Root.alpha < 0.01f)
                {
                    return 0f;
                }

                bool caught = m_Caught != null && m_Caught.alpha > 0.01f;
                bool suspicion = m_Suspicion != null && m_Suspicion.alpha > 0.01f;
                return HudZones.DayStackHeight(suspicion, caught);
            }
        }

        #endregion

        #region Unity Event Functions

        private void Update()
        {
            if (m_Root == null)
            {
                return;
            }

            GameManager manager = GameManager.Instance;
            ElectionSupervisor supervisor = CountingCentre.Instance != null ? CountingCentre.Instance.Supervisor : null;
            ResolvePlayer(manager);

            bool caught = Time.unscaledTime - m_CaughtAt < CaughtSeconds;
            bool onDuty = supervisor != null && supervisor.IsOnDayDuty && manager != null && !manager.IsPaused && !manager.IsElectionOver;
            bool show = onDuty && CanShow() && (caught || !supervisor.DayIndicatorOnlyWithBat || BatInHand());

            float dt = Time.unscaledDeltaTime;
            float fade = m_Settings != null && m_Settings.FadeSeconds > 0f ? dt / m_Settings.FadeSeconds : 1f;
            m_Root.alpha = Mathf.MoveTowards(m_Root.alpha, show ? 1f : 0f, fade);
            m_Caught.alpha = Mathf.MoveTowards(m_Caught.alpha, show && caught ? 1f : 0f, dt * 5f);

            // The flash of being caught, like the red edges of the night (CountingHud).
            float since = Time.unscaledTime - m_CaughtAt;
            float flash = show ? Mathf.Clamp01(1f - since / 1.2f) : 0f;
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * Mathf.PI * 4f);
            m_RedEdge.color = new Color(0.86f, 0.12f, 0.12f, flash * (0.3f + 0.4f * pulse));

            if (!onDuty)
            {
                return;
            }

            if (supervisor.DayCatches != m_ShownCatches)
            {
                m_ShownCatches = supervisor.DayCatches;
                m_CaughtSuspicion = supervisor.DayCatchSuspicion;
                m_CaughtAt = Time.unscaledTime;
            }

            if (m_Root.alpha > 0.01f && m_Texts != null && m_Texts.IsReady)
            {
                Refresh(supervisor, manager, pulse);
            }
        }

        #endregion

        #region Showing

        private void Refresh(ElectionSupervisor supervisor, GameManager manager, float pulse)
        {
            GuardPhase phase = supervisor.DayPhase;
            float danger = Mathf.Clamp01(supervisor.DayDanger);
            bool watching = phase != GuardPhase.OnBreak;
            Color color = phase == GuardPhase.AtPost ? HudColors.Danger
                : watching ? HudColors.Amber
                : HudColors.Paper;

            m_LaneBreak.text = m_Texts.Get("guard_lane_break");
            m_LaneCorridor.text = m_Texts.Get("guard_lane_corridor");
            m_Way.rectTransform.sizeDelta = new Vector2(LaneWidth * danger, 8f);
            m_Walker.anchoredPosition = new Vector2(LaneWidth * danger, 0f);
            m_Way.color = m_WalkerBody.color = m_WalkerHead.color = m_LaneEdge.color = m_State.color = color;
            m_Walker.localScale = Vector3.one * (phase == GuardPhase.AtPost ? 1f + 0.16f * pulse : 1f);

            switch (phase)
            {
                case GuardPhase.AtPost:
                    m_State.text = m_Texts.Get("guard_post");
                    m_Caption.text = m_Texts.Get("guard_post_sub");
                    break;
                case GuardPhase.Walking:
                    bool back = supervisor.DayComingBack;
                    m_State.text = m_Texts.Get(back ? "guard_coming_back" : "guard_going_out");
                    m_Caption.text = m_Texts.Get(back ? "guard_coming_back_sub" : "guard_going_out_sub");
                    break;
                default:
                    // The seconds left come from his own spell; with the upgrade they are as few
                    // as ever, the next break just comes sooner - which is what the caption says.
                    int left = Mathf.CeilToInt(supervisor.DayPhaseLeft);
                    m_State.text = m_Texts.Get("guard_break");
                    m_Caption.text = supervisor.DayMoreBreaks
                        ? m_Texts.Get("guard_break_sub_coffee", left)
                        : m_Texts.Get("guard_break_sub", left);
                    break;
            }

            SuspicionState suspicion = manager.Suspicion;
            bool any = suspicion.Value > 0;
            m_Suspicion.alpha = Mathf.MoveTowards(m_Suspicion.alpha, any ? 1f : 0f, Time.unscaledDeltaTime * 4f);
            if (any)
            {
                m_SuspicionText.text = m_Texts.Get("suspicion_label", suspicion.Value, SuspicionState.Max);
                m_SuspicionFill.fillAmount = Mathf.MoveTowards(m_SuspicionFill.fillAmount, suspicion.Fraction, Time.unscaledDeltaTime);
                m_SuspicionFill.color = suspicion.Fraction >= 0.65f ? HudColors.Danger : HudColors.Amber;
            }

            m_CaughtTag.text = m_Texts.Get("tag_breaking");
            m_CaughtText.text = m_Texts.Get("guard_caught", m_CaughtSuspicion);
        }

        /// <summary>The HUD may show: there is a player, the view is theirs and they are on their feet.</summary>
        private bool CanShow()
        {
            if (m_Player == null || m_Player.IsCameraFocused)
            {
                return false;
            }

            if (m_Health != null && m_Health.IsKnockedOut)
            {
                return false;
            }

            PlayerCamera playerCamera = m_Player.Camera;
            return playerCamera == null || playerCamera.FadeAlpha < 0.5f;
        }

        /// <summary>A weapon in hand - the hammer or the water pistol (#3548).</summary>
        private bool BatInHand()
        {
            return PoliticalShift.Tools.PlayerWeapons.AnyDrawn(m_Player);
        }

        private void ResolvePlayer(GameManager manager)
        {
            PlayerController player = manager != null ? manager.Player : null;
            if (player == m_Player)
            {
                return;
            }

            m_Player = player;
            m_Health = player != null ? player.GetComponent<PlayerHealth>() : null;
        }

        #endregion

        #region Building

        private Font Regular => m_Settings != null ? m_Settings.Font : null;

        private Font Bold => m_Settings != null ? m_Settings.BoldFont : null;

        private Font Heavy => m_Settings != null ? m_Settings.HeavyFont : null;

        private void BuildUi()
        {
            Canvas canvas = HudUi.Canvas("Guard Day HUD", SortingOrder, transform);
            m_Root = canvas.gameObject.AddComponent<CanvasGroup>();
            m_Root.alpha = 0f;
            m_Root.interactable = false;
            m_Root.blocksRaycasts = false;
            Transform root = canvas.transform;

            m_RedEdge = new GameObject("Caught Edge", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            m_RedEdge.rectTransform.SetParent(root, false);
            HudUi.Fill(m_RedEdge.rectTransform);
            m_RedEdge.texture = HudUi.Vignette;
            m_RedEdge.color = new Color(0.86f, 0.12f, 0.12f, 0f);
            m_RedEdge.raycastTarget = false;

            BuildLane(root);
            BuildSuspicion(root);
            BuildCaught(root);
        }

        private void BuildLane(Transform root)
        {
            Image lane = HudUi.Image("Supervisor", root, HudColors.PanelStrong);
            RectTransform panel = HudUi.Place(lane.rectTransform, new Vector2(0.5f, 1f),
                new Vector2(0f, -Margin), new Vector2(760f, HudZones.DayLaneHeight));
            m_LaneEdge = HudUi.Image("Edge", panel, HudColors.Paper);
            m_LaneEdge.rectTransform.anchorMin = Vector2.zero;
            m_LaneEdge.rectTransform.anchorMax = new Vector2(1f, 0f);
            m_LaneEdge.rectTransform.pivot = new Vector2(0.5f, 1f);
            m_LaneEdge.rectTransform.sizeDelta = new Vector2(0f, 5f);

            m_LaneBreak = HudUi.Chip("Break Room", panel, Heavy, 16, HudColors.Ink, HudColors.Paper, 9);
            var breakRect = (RectTransform)m_LaneBreak.transform.parent;
            breakRect.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            HudUi.Place(breakRect, new Vector2(0f, 1f), new Vector2(14f, -10f), new Vector2(0f, 24f));

            RectTransform track = HudUi.Rect("Lane", panel);
            HudUi.Place(track, Vector2.zero, new Vector2(16f, 20f), new Vector2(LaneWidth, 28f));
            var dashes = new GameObject("Dashes", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            dashes.rectTransform.SetParent(track, false);
            HudUi.Place(dashes.rectTransform, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(LaneWidth, 4f));
            dashes.texture = HudUi.Stripes(new[] { new Color(1f, 1f, 1f, 0.35f), Color.clear }, new[] { 12, 9 });
            dashes.uvRect = new Rect(0f, 0f, LaneWidth / 21f, 1f);
            dashes.raycastTarget = false;

            m_Way = HudUi.Image("Way", track, HudColors.Paper);
            HudUi.Place(m_Way.rectTransform, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(0f, 8f));
            m_Walker = HudUi.Rect("Walker", track);
            HudUi.Place(m_Walker, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(22f, 34f));
            m_Walker.pivot = new Vector2(0.5f, 0.5f);
            m_WalkerBody = HudUi.Image("Body", m_Walker, HudColors.Paper, HudUi.Circle);
            HudUi.Place(m_WalkerBody.rectTransform, new Vector2(0.5f, 0f), Vector2.zero, new Vector2(21f, 23f));
            m_WalkerHead = HudUi.Image("Head", m_Walker, HudColors.Paper, HudUi.Circle);
            HudUi.Place(m_WalkerHead.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, 3f), new Vector2(15f, 15f));

            m_LaneCorridor = HudUi.Chip("Corridor", panel, Heavy, 16, HudColors.Ink, HudColors.Paper, 9);
            var corridorRect = (RectTransform)m_LaneCorridor.transform.parent;
            corridorRect.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            HudUi.Place(corridorRect, new Vector2(0f, 1f), new Vector2(LaneWidth - 72f, -10f), new Vector2(0f, 24f));

            m_State = HudUi.Text("State", panel, Heavy, 26, HudColors.Paper, TextAnchor.UpperRight);
            HudUi.Place(m_State.rectTransform, new Vector2(1f, 1f), new Vector2(-16f, -8f), new Vector2(370f, 32f));
            m_Caption = HudUi.Text("Caption", panel, Bold, 17, new Color(1f, 1f, 1f, 0.85f), TextAnchor.LowerRight);
            HudUi.Place(m_Caption.rectTransform, new Vector2(1f, 0f), new Vector2(-16f, 10f), new Vector2(370f, 22f));
        }

        private void BuildSuspicion(Transform root)
        {
            Image box = HudUi.Image("Suspicion", root, HudColors.PanelSoft);
            RectTransform rect = HudUi.Place(box.rectTransform, new Vector2(0.5f, 1f),
                new Vector2(0f, -HudZones.DaySuspicionTop), new Vector2(760f, HudZones.DaySuspicionHeight));
            m_Suspicion = box.gameObject.AddComponent<CanvasGroup>();
            m_Suspicion.alpha = 0f;
            m_Suspicion.blocksRaycasts = false;
            m_SuspicionText = HudUi.Text("Text", rect, Bold, 17, Color.white, TextAnchor.MiddleLeft);
            HudUi.Place(m_SuspicionText.rectTransform, new Vector2(0f, 0.5f), new Vector2(13f, 0f), new Vector2(240f, 22f));
            Image back = HudUi.Image("Bar", rect, new Color(1f, 1f, 1f, 0.12f));
            HudUi.Place(back.rectTransform, new Vector2(0f, 0.5f), new Vector2(250f, 0f), new Vector2(496f, 10f));
            m_SuspicionFill = HudUi.Image("Fill", back.rectTransform, HudColors.Amber);
            HudUi.Fill(m_SuspicionFill.rectTransform);
            m_SuspicionFill.type = Image.Type.Filled;
            m_SuspicionFill.fillMethod = Image.FillMethod.Horizontal;
            m_SuspicionFill.fillAmount = 0f;
        }

        private void BuildCaught(Transform root)
        {
            HorizontalLayoutGroup row = HudUi.Row("Caught", root, 0f);
            var rect = (RectTransform)row.transform;
            HudUi.Place(rect, new Vector2(0.5f, 1f), new Vector2(0f, -HudZones.DayCaughtTop),
                new Vector2(0f, HudZones.DayCaughtHeight));
            m_CaughtTag = HudUi.Chip("Tag", row.transform, Heavy, 23, HudColors.Ink, HudColors.Yellow, 12);
            m_CaughtText = HudUi.Chip("Text", row.transform, Regular, 23, Color.white, HudColors.Red, 15);
            m_Caught = row.gameObject.AddComponent<CanvasGroup>();
            m_Caught.alpha = 0f;
            m_Caught.blocksRaycasts = false;
        }

        #endregion
    }
}
