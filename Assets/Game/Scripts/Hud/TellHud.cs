using Hud;
using Player;
using PoliticalShift.Automation;
using PoliticalShift.Counting;
using PoliticalShift.Health;
using UnityEngine;
using UnityEngine.UI;

namespace PoliticalShift.Hud
{
    /**
     * The one row that says the player can save somebody right now (#3582), built by the
     * ElectionHud like the other HUD parts:
     *
     *     WARN YOUR MAN  [G]  3.4 s
     *
     * Red, mildly pulsing, with the seconds left until the supervisor reaches the door counting
     * down. It shows exactly while one of the player's own people carries the red "!"
     * (CountingCentre.CanWarnAnybody) and not a moment longer, and it goes dim while the player
     * is out of the room, because the key does nothing from there.
     *
     * The one thing that makes it different from every other line of the night HUD: it stays up
     * **at the counting table**. Everything else steps aside when the camera focuses
     * (ElectionHud.CanShow, GuardSeenHud.CanShow), and rightly so - but the table is the one
     * place where the player cannot see the figure at all, which is the whole reason the warning
     * is a key and not an E at the figure. A row that hid itself there would hide exactly when it
     * is needed.
     *
     * It hangs in the slot under the alarm zone (HudZones.WarnTop) and pushes the "a guard sees
     * you" line one row down while it is up (HudZones.SeenTop with warnShown), so the two can
     * never share a pixel.
     */
    public class TellHud : MonoBehaviour
    {
        private const int SortingOrder = 46;
        private const float FadeSpeed = 10f;

        /// <summary>How fast the row slides to a new zone height, in pixels a second.</summary>
        private const float SlideSpeed = 900f;

        /// <summary>How much of the row's brightness is left while the player is out of the room.</summary>
        private const float OutOfRoomAlpha = 0.45f;

        private HudSettings m_Settings;
        private HudTexts m_Texts;
        private AccompliceCrew m_Accomplices;
        private GuardDayHudHeight m_DayHeight;
        private PlayerController m_Player;
        private PlayerHealth m_Health;

        private CanvasGroup m_Root;
        private Text m_Line;
        private RectTransform m_Chip;

        /// <summary>How tall the day lane is, so the row can hang under it. Set by the ElectionHud.</summary>
        public delegate float GuardDayHudHeight();

        /// <summary>The row is up this frame - the ElectionHud passes it on to the seen line.</summary>
        public bool IsShowing { get; private set; }

        public void Build(HudSettings settings, HudTexts texts, GuardDayHudHeight dayHeight = null)
        {
            m_Settings = settings;
            m_Texts = texts;
            m_DayHeight = dayHeight;

            Canvas canvas = HudUi.Canvas("Tell HUD", SortingOrder, transform);
            m_Root = canvas.gameObject.AddComponent<CanvasGroup>();
            m_Root.alpha = 0f;
            m_Root.interactable = false;
            m_Root.blocksRaycasts = false;

            Font font = m_Settings != null ? m_Settings.HeavyFont : null;
            m_Line = HudUi.Chip("Warn", canvas.transform, font, 24, HudColors.Paper, HudColors.Red, 16, 6);
            m_Chip = (RectTransform)m_Line.transform.parent;
            m_Chip.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            HudUi.Place(m_Chip, new Vector2(0.5f, 1f), new Vector2(0f, -HudZones.WarnTop(HudZones.AlarmHeight)),
                new Vector2(0f, HudZones.WarnHeight));
            m_Chip.pivot = new Vector2(0.5f, 1f);
        }

        private void Update()
        {
            if (m_Root == null)
            {
                return;
            }

            CountingCentre centre = CountingCentre.Instance;
            bool night = centre != null && centre.IsNight;
            bool warn = night && centre.CanWarnAnybody && CanShow();

            // By day the same row carries the check on one of the player's complices (#3504).
            // One row, two users: the night's "warn your man [G]" and the day's "a guard is
            // checking him [E]" - they can never run at the same time, since one needs the
            // counting night and the other the polling station.
            m_Accomplices ??= FindAnyObjectByType<AccompliceCrew>();
            AccompliceNpc checked_ = !night && m_Accomplices != null ? m_Accomplices.Checked : null;
            bool control = checked_ != null && CanShow();

            bool show = warn || control;
            IsShowing = show;
            if (warn)
            {
                float left = Mathf.Max(0f, centre.SupervisorArrivesIn);
                m_Line.text = m_Texts != null ? m_Texts.Get("warn_row", WarnKey.KeyName, left) : string.Empty;
            }
            else if (control)
            {
                m_Line.text = m_Texts != null ? m_Texts.Get("control_row", "E", checked_.CheckSecondsLeft) : string.Empty;
            }

            // Dim, not gone, out of the room: the player has to be able to see that he would have
            // to go in - a row that disappeared would read as "nothing to do". By day he can
            // always get there, so the day's row never dims.
            float target = 0f;
            if (show)
            {
                float pulse = 0.85f + 0.15f * Mathf.Sin(Time.unscaledTime * 8f);
                target = !warn || centre.IsPlayerInRoom ? pulse : pulse * OutOfRoomAlpha;
            }

            m_Root.alpha = Mathf.MoveTowards(m_Root.alpha, target, FadeSpeed * Time.unscaledDeltaTime);
            Follow();
        }

        /// <summary>Keeps the row under the alarm zone, like the seen line does.</summary>
        private void Follow()
        {
            if (m_Chip == null)
            {
                return;
            }

            float top = HudZones.WarnTop(ZoneHeight());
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

            return m_DayHeight != null ? m_DayHeight() : HudZones.DayLaneHeight;
        }

        /// <summary>
        /// The row may show. Deliberately WITHOUT the IsCameraFocused check every other part of
        /// the HUD makes: at the counting table the player cannot see the figure, and that is the
        /// case the warning key exists for. Only a pause, a knock-out, the end of the election and
        /// a screen fade take it away.
        /// </summary>
        private bool CanShow()
        {
            GameManager manager = GameManager.Instance;
            ResolvePlayer(manager);
            if (m_Player == null || manager == null || manager.IsPaused || manager.IsElectionOver)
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
