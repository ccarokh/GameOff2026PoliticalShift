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
     * A short line at the top while a guard sees the player (#3530): "THE GUARD SEES YOU",
     * red, pulsing gently - for as long as the player stands in a guard's drawn view
     * (GuardSight.SeeingPlayer) and not a moment longer. While a guard chases the player
     * (#3539) it says so instead: "THE GUARD IS AFTER YOU". Built by the ElectionHud like the
     * other HUD parts; hidden in a booth, while knocked out and during a fade.
     *
     * It hangs under the alarm zone instead of at a fixed height (#3542, HudZones.SeenTop): the
     * zone's occupant changes between the guard's day lane and the supervisor's night lane, and
     * both of them grow downward, so a fixed line ends up underneath one of them. Every one of
     * those three only shows with a weapon in the player's hand, i.e. at the same time as this one.
     */
    public class GuardSeenHud : MonoBehaviour
    {
        private const int SortingOrder = 45;
        private const float FadeSpeed = 10f;

        /// <summary>How fast the line slides to a new zone height, in pixels a second.</summary>
        private const float SlideSpeed = 900f;

        private HudSettings m_Settings;
        private HudTexts m_Texts;
        private GuardDayHud m_Day;
        private PlayerController m_Player;
        private PlayerHealth m_Health;

        private CanvasGroup m_Root;
        private Text m_Line;
        private RectTransform m_Chip;

        /// <summary>Whether the automation's warning row is up, which this line hangs under (#3582).</summary>
        public delegate bool WarnRowShown();

        private WarnRowShown m_WarnShown;

        public void Build(HudSettings settings, HudTexts texts, GuardDayHud day = null, WarnRowShown warnShown = null)
        {
            m_Settings = settings;
            m_Texts = texts;
            m_Day = day;
            m_WarnShown = warnShown;

            Canvas canvas = HudUi.Canvas("Guard Seen HUD", SortingOrder, transform);
            m_Root = canvas.gameObject.AddComponent<CanvasGroup>();
            m_Root.alpha = 0f;
            m_Root.interactable = false;
            m_Root.blocksRaycasts = false;

            Font font = m_Settings != null ? m_Settings.HeavyFont : null;
            m_Line = HudUi.Chip("Seen", canvas.transform, font, 24, HudColors.Paper, HudColors.Red, 16, 6);
            m_Chip = (RectTransform)m_Line.transform.parent;
            m_Chip.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            HudUi.Place(m_Chip, new Vector2(0.5f, 1f), new Vector2(0f, -HudZones.SeenTop(HudZones.DayLaneHeight)),
                new Vector2(0f, 40f));
            m_Chip.pivot = new Vector2(0.5f, 1f);
        }

        private void Update()
        {
            if (m_Root == null)
            {
                return;
            }

            ResolvePlayer(GameManager.Instance);
            // A guard after the player (#3539) comes first: that line shows whatever is in their hands.
            string key = GuardChaseRules.HudLine(GuardChaser.Chasing, GuardSight.SeeingPlayer, CanShow());
            bool show = key != null;
            if (show)
            {
                m_Line.text = m_Texts != null ? m_Texts.Get(key).ToUpper(HudTexts.Culture) : string.Empty;
            }

            float pulse = show ? 0.8f + 0.2f * Mathf.Sin(Time.unscaledTime * 8f) : 0f;
            m_Root.alpha = Mathf.MoveTowards(m_Root.alpha, pulse, FadeSpeed * Time.unscaledDeltaTime);
            Follow(show);
        }

        /// <summary>
        /// Keeps the line under the alarm zone. While it is out of sight it jumps to the new height,
        /// so it never slides in from the place it hung the last time; while it is up it slides, which
        /// is what the suspicion bar appearing under the day lane looks like.
        /// </summary>
        private void Follow(bool show)
        {
            if (m_Chip == null)
            {
                return;
            }

            float top = HudZones.SeenTop(ZoneHeight(), m_WarnShown != null && m_WarnShown());
            float y = m_Root.alpha < 0.01f
                ? -top
                : Mathf.MoveTowards(m_Chip.anchoredPosition.y, -top, SlideSpeed * Time.unscaledDeltaTime);
            m_Chip.anchoredPosition = new Vector2(0f, y);
        }

        /// <summary>
        /// How tall the alarm zone is this frame: at night the supervisor's lane with the same
        /// inputs the CountingHud uses, by day the guard's own lane.
        /// </summary>
        private float ZoneHeight()
        {
            CountingCentre centre = CountingCentre.Instance;
            if (centre != null && centre.IsNight)
            {
                ElectionSupervisor supervisor = centre.Supervisor;
                bool coming = supervisor != null && HudZones.SupervisorComing(supervisor.Lane);
                return HudZones.AlarmHeightFor(HudZones.Alarm(true, centre.Detection > 0.01f, coming));
            }

            return m_Day != null ? m_Day.StackHeight : HudZones.DayLaneHeight;
        }

        /// <summary>The HUD may show: there is a player, the view is theirs and they are on their feet.</summary>
        private bool CanShow()
        {
            GameManager manager = GameManager.Instance;
            if (m_Player == null || m_Player.IsCameraFocused || manager == null || manager.IsPaused || manager.IsElectionOver)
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
    }
}
