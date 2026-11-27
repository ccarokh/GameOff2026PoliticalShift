using UnityEngine;

namespace PoliticalShift.Cola
{
    /**
     * The values of the vending machine and its cans (#3571): price, how long an effect lasts
     * (one value, overridable per effect), how strong each effect is, and the weights with
     * which Red and Blue roll their effect from the pool (ColaRules.Pool order: SpeedBoost,
     * Unnoticed, SlowMotion | Hiccups, SugarCrash, Spiked). The defaults keep both halves at
     * 6 : 6 for either colour - Red leans towards the boost and the fizz, Blue towards the calm.
     *
     * Assigned on the ColaMachine; without an asset the built-in defaults are used (CreateDefault).
     */
    [CreateAssetMenu(fileName = "ColaSettings", menuName = "Political Shift/Cola Settings")]
    public class ColaSettings : ScriptableObject
    {
        [Header("Machine")]
        [Tooltip("What a can costs, from the wallet.")]
        [Min(0)]
        [SerializeField]
        private int m_CanPrice = 2;

        [Tooltip("Seconds the player drinks the can after taking it out of the tray, before its effect starts.")]
        [Min(0f)]
        [SerializeField]
        private float m_DrinkDelay = 1.2f;

        [Header("Duration")]
        [Tooltip("Real seconds an effect lasts (about two game hours at the normal clock).")]
        [Min(1f)]
        [SerializeField]
        private float m_EffectSeconds = 60f;

        [Tooltip("Per effect (pool order): real seconds instead of the one above; 0 = the one above.")]
        [SerializeField]
        private float[] m_EffectSecondsOverride = new float[6];

        [Header("Weights (pool order: Boost, Unnoticed, Slow motion | Hiccups, Sugar crash, Spiked)")]
        [SerializeField]
        private float[] m_RedWeights = { 3f, 1f, 2f, 2f, 1f, 3f };

        [SerializeField]
        private float[] m_BlueWeights = { 1f, 3f, 2f, 1f, 3f, 2f };

        [Header("Speed boost")]
        [Tooltip("Walking and sprinting speed times this.")]
        [Min(1f)]
        [SerializeField]
        private float m_BoostSpeed = 1.35f;

        [Tooltip("The cooldown between two swings or punches times this.")]
        [Range(0.1f, 1f)]
        [SerializeField]
        private float m_BoostCooldown = 0.6f;

        [Header("Unnoticed")]
        [Tooltip("The guards' view (range and width) times this.")]
        [Range(0.2f, 1f)]
        [SerializeField]
        private float m_UnnoticedView = 0.7f;

        [Tooltip("What the player's suspicion rises by, times this.")]
        [Range(0.1f, 1f)]
        [SerializeField]
        private float m_UnnoticedSuspicion = 0.5f;

        [Header("Slow motion")]
        [Tooltip("The clock runs at this times its speed; the people and everything else run on as usual.")]
        [Range(0.1f, 1f)]
        [SerializeField]
        private float m_SlowClock = 0.5f;

        [Header("Hiccups")]
        [Tooltip("The guards' view (range and width) times this.")]
        [Range(1f, 2f)]
        [SerializeField]
        private float m_HiccupView = 1.3f;

        [Tooltip("What the player's suspicion rises by, times this.")]
        [Range(1f, 3f)]
        [SerializeField]
        private float m_HiccupSuspicion = 1.5f;

        [Tooltip("Seconds between two hiccups (random in this range).")]
        [SerializeField]
        private Vector2 m_HiccupEvery = new(2.5f, 5f);

        [Header("Sugar crash")]
        [Tooltip("Walking and sprinting speed times this.")]
        [Range(0.1f, 1f)]
        [SerializeField]
        private float m_CrashSpeed = 0.6f;

        [Header("Spiked")]
        [Tooltip("How far (degrees) the view sways to the sides.")]
        [Range(0f, 10f)]
        [SerializeField]
        private float m_SpikedSway = 3f;

        [Tooltip("Share of the words on the ballots whose letters swim.")]
        [Range(0f, 1f)]
        [SerializeField]
        private float m_SpikedScramble = 0.8f;

        public int CanPrice => m_CanPrice;
        public float DrinkDelay => m_DrinkDelay;
        public float BoostSpeed => m_BoostSpeed;
        public float BoostCooldown => m_BoostCooldown;
        public float UnnoticedView => m_UnnoticedView;
        public float UnnoticedSuspicion => m_UnnoticedSuspicion;
        public float SlowClock => m_SlowClock;
        public float HiccupView => m_HiccupView;
        public float HiccupSuspicion => m_HiccupSuspicion;
        public Vector2 HiccupEvery => m_HiccupEvery;
        public float CrashSpeed => m_CrashSpeed;
        public float SpikedSway => m_SpikedSway;
        public float SpikedScramble => m_SpikedScramble;

        /// <summary>The weights of <paramref name="flavor"/> in pool order.</summary>
        public float[] WeightsOf(ColaFlavor flavor) => flavor == ColaFlavor.Red ? m_RedWeights : m_BlueWeights;

        /// <summary>Real seconds <paramref name="effect"/> lasts: its override, else the one duration.</summary>
        public float SecondsOf(ColaEffect effect)
        {
            int i = System.Array.IndexOf(ColaRules.Pool, effect);
            return i >= 0 && m_EffectSecondsOverride != null && i < m_EffectSecondsOverride.Length && m_EffectSecondsOverride[i] > 0f
                ? m_EffectSecondsOverride[i]
                : m_EffectSeconds;
        }

        /// <summary>The walking speed factor of <paramref name="effect"/> (1 = unchanged).</summary>
        public float MoveSpeedOf(ColaEffect effect) =>
            effect == ColaEffect.SpeedBoost ? m_BoostSpeed : effect == ColaEffect.SugarCrash ? m_CrashSpeed : 1f;

        /// <summary>The swing cooldown factor of <paramref name="effect"/>.</summary>
        public float CooldownOf(ColaEffect effect) => effect == ColaEffect.SpeedBoost ? m_BoostCooldown : 1f;

        /// <summary>The guards' view factor of <paramref name="effect"/>.</summary>
        public float GuardViewOf(ColaEffect effect) =>
            effect == ColaEffect.Unnoticed ? m_UnnoticedView : effect == ColaEffect.Hiccups ? m_HiccupView : 1f;

        /// <summary>The suspicion slope of <paramref name="effect"/> (never takes any away).</summary>
        public float SuspicionOf(ColaEffect effect) =>
            effect == ColaEffect.Unnoticed ? m_UnnoticedSuspicion : effect == ColaEffect.Hiccups ? m_HiccupSuspicion : 1f;

        /// <summary>The clock speed factor of <paramref name="effect"/>.</summary>
        public float ClockOf(ColaEffect effect) => effect == ColaEffect.SlowMotion ? m_SlowClock : 1f;

        public static ColaSettings CreateDefault()
        {
            var settings = CreateInstance<ColaSettings>();
            settings.name = "ColaSettings (default)";
            return settings;
        }
    }
}
