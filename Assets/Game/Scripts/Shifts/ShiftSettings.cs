using UnityEngine;

namespace PoliticalShift.Shifts
{
    /**
     * The tuned numbers of the punch clock (#3521): how fast the fast forward runs, how long
     * the hold on the clock takes and how long the title and info cards stand. The punch clock
     * of the scene holds the asset; without one the built-in defaults below apply, so the
     * clock works before anybody made an asset.
     */
    [CreateAssetMenu(fileName = "ShiftSettings", menuName = "Political Shift/Shift Settings")]
    public class ShiftSettings : ScriptableObject
    {
        /// <summary>x4 is known to be stable, x8 is what the designer asked for (#3521.2).</summary>
        public const float DefaultFastForwardFactor = 8f;
        public const int DefaultShiftWage = 15;

        public const float DefaultHoldSeconds = 1f;
        public const float DefaultCardHoldSeconds = 1f;
        public const float DefaultTitleSeconds = 1.8f;
        public const float DefaultAlertDelaySeconds = 1f;
        public const float DefaultLampPeriod = 1.1f;
        public const float DefaultLampOnFraction = 0.55f;
        public const float DefaultCutEveryMinMinutes = 120f;
        public const float DefaultCutEveryMaxMinutes = 180f;
        public const float DefaultCutFadeSeconds = 0.3f;

        private static ShiftSettings s_Default;

        [Header("Fast forward")]
        [Tooltip("Money paid for working a shift, handed over at the clock when the player punches out. A flat wage is worth far more to somebody who earns little: measured 19.11.2026, a beginner took home about 30 EUR a day and a skilled player about 204.")]
        [Min(0)]
        [SerializeField]
        private int m_ShiftWage = DefaultShiftWage;

        [Tooltip("How many times faster the whole game runs after punching out.")]
        [SerializeField, Range(1f, 16f)]
        private float m_FastForwardFactor = DefaultFastForwardFactor;

        [Tooltip("Seconds the player holds the button on the clock to punch out (real time).")]
        [SerializeField, Range(0.2f, 3f)]
        private float m_HoldSeconds = DefaultHoldSeconds;

        [Tooltip("Shortest time between two camera cuts during the fast forward (game minutes, #3667).")]
        [SerializeField, Min(10f)]
        private float m_CutEveryMinMinutes = DefaultCutEveryMinMinutes;

        [Tooltip("Longest time between two camera cuts during the fast forward (game minutes, #3667).")]
        [SerializeField, Min(10f)]
        private float m_CutEveryMaxMinutes = DefaultCutEveryMaxMinutes;

        [Tooltip("Seconds of the dip to black and of the way back at a camera cut (real time, #3667).")]
        [SerializeField, Range(0.05f, 1f)]
        private float m_CutFadeSeconds = DefaultCutFadeSeconds;

        [Header("Cards")]
        [Tooltip("How long the DAY SHIFT / NIGHT SHIFT title card stands (seconds, real time).")]
        [SerializeField, Min(0.2f)]
        private float m_TitleSeconds = DefaultTitleSeconds;

        [Tooltip("Seconds the left mouse button is held to close the info card (Space closes it at once).")]
        [SerializeField, Range(0.2f, 3f)]
        private float m_CardHoldSeconds = DefaultCardHoldSeconds;

        [Header("Nothing left to do")]
        [Tooltip("How long nothing may be left to do before the HUD says so (seconds, real time) - keeps it quiet during short gaps.")]
        [SerializeField, Min(0f)]
        private float m_AlertDelaySeconds = DefaultAlertDelaySeconds;

        [Tooltip("Seconds of one on/off cycle of the lamp on the clock.")]
        [SerializeField, Min(0.1f)]
        private float m_LampPeriod = DefaultLampPeriod;

        [Tooltip("Part of the cycle the lamp is on (0..1).")]
        [SerializeField, Range(0f, 1f)]
        private float m_LampOnFraction = DefaultLampOnFraction;

        /// <summary>Money for working a shift, paid at the clock when punching out (#3488).</summary>
        public int ShiftWage => Mathf.Max(0, m_ShiftWage);

        public float FastForwardFactor => Mathf.Max(1f, m_FastForwardFactor);

        public float HoldSeconds => Mathf.Max(0.05f, m_HoldSeconds);

        /// <summary>Shortest gap between two camera cuts of the fast forward (game minutes, #3667).</summary>
        public float CutEveryMinMinutes => Mathf.Max(10f, m_CutEveryMinMinutes);

        /// <summary>Longest gap between two camera cuts (game minutes), never below the shortest.</summary>
        public float CutEveryMaxMinutes => Mathf.Max(CutEveryMinMinutes, m_CutEveryMaxMinutes);

        /// <summary>Seconds of the dip to black and of the way back at a cut (real time).</summary>
        public float CutFadeSeconds => Mathf.Clamp(m_CutFadeSeconds, 0.05f, 1f);

        public float TitleSeconds => Mathf.Max(0.1f, m_TitleSeconds);

        public float CardHoldSeconds => Mathf.Max(0.05f, m_CardHoldSeconds);

        public float AlertDelaySeconds => Mathf.Max(0f, m_AlertDelaySeconds);

        public float LampPeriod => Mathf.Max(0.1f, m_LampPeriod);

        public float LampOnFraction => Mathf.Clamp01(m_LampOnFraction);

        /// <summary>The built-in defaults, for a scene without an asset. Never null.</summary>
        public static ShiftSettings Default => s_Default != null ? s_Default : s_Default = CreateDefault();

        /// <summary>Settings with the built-in defaults (like HudSettings.CreateDefault).</summary>
        public static ShiftSettings CreateDefault()
        {
            var settings = CreateInstance<ShiftSettings>();
            settings.name = "ShiftSettings (defaults)";
            settings.hideFlags = HideFlags.DontSave;
            return settings;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_Default = null;
        }
    }
}
