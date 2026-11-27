using UnityEngine;

namespace PoliticalShift.Hud
{
    /**
     * Fonts and timings of the HUD (#3457, #3458): the Capsule TV look in the corridor
     * and the booth HUD. The GameManager holds the asset (GameManager.HudSettings);
     * without one the built-in defaults below apply and the legacy font is used.
     */
    [CreateAssetMenu(fileName = "HudSettings", menuName = "Political Shift/HUD Settings")]
    public class HudSettings : ScriptableObject
    {
        [Header("Fonts")]
        [Tooltip("Body text: messages, ticker, labels (Barlow Condensed SemiBold).")]
        [SerializeField]
        private Font m_Font;

        [Tooltip("Emphasis: clock, chips, names (Barlow Condensed Bold).")]
        [SerializeField]
        private Font m_BoldFont;

        [Tooltip("Big numbers and logo (Barlow Condensed ExtraBold).")]
        [SerializeField]
        private Font m_HeavyFont;

        [Header("Corridor")]
        [Tooltip("The projection shows by itself every this many game hours (game time).")]
        [SerializeField, Min(1)]
        private int m_ProjectionEveryHours = 2;

        [Tooltip("How long the projection shows by itself (seconds, real time).")]
        [SerializeField, Min(0.5f)]
        private float m_ProjectionSeconds = 3f;

        [Tooltip("How long each LIVE / BREAKING line shows (seconds, real time).")]
        [SerializeField, Min(0.5f)]
        private float m_MessageSeconds = 4f;

        [Tooltip("Warning before the polling station closes (game minutes before the closing; 0 = none).")]
        [SerializeField, Min(0)]
        private int m_PreWarnMinutes = 60;

        [Tooltip("A press of the HUD button counts as held from this long on (seconds, real time).")]
        [SerializeField, Range(0.1f, 1f)]
        private float m_HoldSeconds = 0.3f;

        [Tooltip("How fast the ticker scrolls (canvas units per second at 1920 x 1080).")]
        [SerializeField, Min(10f)]
        private float m_TickerSpeed = 115f;

        [Tooltip("How long elements take to fade in or out (seconds, real time).")]
        [SerializeField, Range(0f, 1f)]
        private float m_FadeSeconds = 0.25f;

        [Tooltip("How long the name of a tool shows above the slot bar after taking it (seconds, real time).")]
        [SerializeField, Min(0f)]
        private float m_ToolNameSeconds = 1.4f;

        [Header("Campaign fund")]
        [Tooltip("The green amount of an income stands this long before it counts (seconds, real time).")]
        [SerializeField, Min(0f)]
        private float m_IncomeHoldSeconds = 0.8f;

        [Tooltip("How long one change of the balance counts (seconds, real time).")]
        [SerializeField, Min(0.1f)]
        private float m_CountSeconds = 1.2f;

        [Tooltip("The red amount of an expense stays this long after counting (seconds, real time).")]
        [SerializeField, Min(0f)]
        private float m_ExpenseHoldSeconds = 1.2f;

        [Tooltip("The fund stays visible this long after counting (seconds, real time).")]
        [SerializeField, Min(0f)]
        private float m_FundAfterSeconds = 3f;

        [Header("Booth")]
        [Tooltip("Remaining booth time from which the HUD warns (seconds, real time).")]
        [SerializeField, Min(0f)]
        private float m_WarnSeconds = 5f;

        [Tooltip("Remaining booth time from which it shouts GET OUT NOW (seconds, real time).")]
        [SerializeField, Min(0f)]
        private float m_DangerSeconds = 3f;

        [Tooltip("How long COUNTED shows after leaving in time, before the camera moves back (seconds, real time).")]
        [SerializeField, Min(0f)]
        private float m_ResultSeconds = 1.4f;

        [Tooltip("Explain the booth on the first visit of a level; the booth time waits until it is closed.")]
        [SerializeField]
        private bool m_IntroOnFirstVisit = true;

        public Font Font => m_Font;

        public Font BoldFont => m_BoldFont != null ? m_BoldFont : m_Font;

        public Font HeavyFont => m_HeavyFont != null ? m_HeavyFont : BoldFont;

        public int ProjectionEveryHours => m_ProjectionEveryHours;

        public float ProjectionSeconds => m_ProjectionSeconds;

        public float MessageSeconds => m_MessageSeconds;

        public int PreWarnMinutes => m_PreWarnMinutes;

        public float HoldSeconds => m_HoldSeconds;

        public float TickerSpeed => m_TickerSpeed;

        public float FadeSeconds => m_FadeSeconds;

        public float ToolNameSeconds => m_ToolNameSeconds;

        public float IncomeHoldSeconds => m_IncomeHoldSeconds;

        public float CountSeconds => m_CountSeconds;

        public float ExpenseHoldSeconds => m_ExpenseHoldSeconds;

        public float FundAfterSeconds => m_FundAfterSeconds;

        public float WarnSeconds => m_WarnSeconds;

        public float DangerSeconds => m_DangerSeconds;

        public float ResultSeconds => m_ResultSeconds;

        public bool IntroOnFirstVisit => m_IntroOnFirstVisit;

        /// <summary>Settings with the built-in defaults, for a GameManager without an asset.</summary>
        public static HudSettings CreateDefault()
        {
            var settings = CreateInstance<HudSettings>();
            settings.name = "HudSettings (defaults)";
            settings.hideFlags = HideFlags.DontSave;
            return settings;
        }
    }
}
