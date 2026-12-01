using UnityEngine;

namespace PoliticalShift.Guard
{
    /**
     * The tuned values of the supervisor's day patrol (#3526): how long he stands at his
     * check-in post, how long his breaks in the break room are, how fast he walks, what he
     * notices of a brawl in the corridor (GuardWatchSettings), how he chases the player after
     * an attack (GuardChaseSettings, #3539), what he hears of a fight (GuardHearingSettings,
     * #3577) and whether the day indicator only shows while the bat is in hand.
     *
     * Times are real seconds, like the booth time - but they run on the game's time scale,
     * so a day the player fast-forwards simply runs the patrol faster.
     *
     * Assigned on the ElectionSupervisor; without an asset the built-in defaults below are
     * used (CreateDefault). With the defaults a voting day of 360 real seconds (12 game
     * hours at 30 s per hour) has four to five breaks of 20 to 30 s.
     *
     * How long one spell lasts is a rule of its own (region Phase Durations): the asset's
     * range, rolled once; a break stays as rolled, the spell at his post is divided by the
     * shop's break factor (UpgradeEffects.GuardBreakFactor), so his breaks stay just as short
     * but come that much more often. Factor 1 is exactly the asset's ranges.
     */
    [CreateAssetMenu(fileName = "GuardDaySettings", menuName = "Political Shift/Guard Day Settings")]
    public class GuardDaySettings : ScriptableObject
    {
        public const float DefaultWalkSpeed = 2.3f;

        [Header("Patrol")]
        [Tooltip("Real seconds at his post before his first break of the day (random in this range).")]
        [SerializeField]
        private Vector2 m_FirstPostSeconds = new(45f, 60f);

        [Tooltip("Real seconds he stands at his check-in post between two breaks (random in this range).")]
        [SerializeField]
        private Vector2 m_PostSeconds = new(36f, 48f);

        [Tooltip("Real seconds of one break in the break room (random in this range) - the window for a brawl.")]
        [SerializeField]
        private Vector2 m_BreakSeconds = new(20f, 30f);

        [Tooltip("How fast he walks his day patrol (m/s).")]
        [Min(0.1f)]
        [SerializeField]
        private float m_WalkSpeed = DefaultWalkSpeed;

        [Tooltip("At his post he looks this far (degrees) to either side of the way the scene set him up (#3530). 0 = he stares straight ahead.")]
        [Range(0f, 180f)]
        [SerializeField]
        private float m_SweepHalfAngle = 25f;

        [Tooltip("Seconds at his post for one look to the left, to the right and back.")]
        [Min(0.5f)]
        [SerializeField]
        private float m_SweepSeconds = 14f;

        [Header("Being caught")]
        [Tooltip("What he notices of an attack in the corridor, and what one catch blocks.")]
        [SerializeField]
        private GuardWatchSettings m_Watch = new();

        [Tooltip("His view by day, drawn on the floor (#3530): a swing inside it is an arrest. Empty = the built-in view.")]
        [SerializeField]
        private GuardSightSettings m_Sight;

        [Tooltip("How he chases the player after an attack he saw (#3539) - and the guards on their posts with him.")]
        [SerializeField]
        private GuardChaseSettings m_Chase = new();

        [Tooltip("What he hears of a fight (#3577): he turns to the noise and looks - the guards on their posts with him.")]
        [SerializeField]
        private GuardHearingSettings m_Hearing = new();

        [Header("HUD")]
        [Tooltip("Show the day indicator only while the bat is in hand. Off = during the whole voting day.")]
        [SerializeField]
        private bool m_IndicatorOnlyWithBat = true;

        [Tooltip("The player reads his curses as a subtitle only this close to him (m), with no wall or closed door between (#3614). His voice carries further.")]
        [SerializeField]
        [Min(0f)]
        private float m_CurseSubtitleRadius = SupervisorCurseRules.DefaultSubtitleRadius;

        /// <summary>Real seconds at his post before the first break of the day (x to y).</summary>
        public Vector2 FirstPostSeconds => m_FirstPostSeconds;

        /// <summary>Real seconds at his post between two breaks (x to y).</summary>
        public Vector2 PostSeconds => m_PostSeconds;

        /// <summary>Real seconds of one break (x to y).</summary>
        public Vector2 BreakSeconds => m_BreakSeconds;

        public float WalkSpeed => m_WalkSpeed;

        /// <summary>How far (degrees) he looks to either side at his post (GuardPostRules.LookYaw).</summary>
        public float SweepHalfAngle => m_SweepHalfAngle;

        /// <summary>Seconds for one look around at his post.</summary>
        public float SweepSeconds => m_SweepSeconds;

        /// <summary>What he notices of an attack in the corridor. Never null.</summary>
        public GuardWatchSettings Watch => m_Watch ??= new GuardWatchSettings();

        /// <summary>How the guards chase the player after an attack (#3539). Never null.</summary>
        public GuardChaseSettings Chase => m_Chase ??= new GuardChaseSettings();

        /// <summary>What the guards hear of a fight and how they look (#3577). Never null.</summary>
        public GuardHearingSettings Hearing => m_Hearing ??= new GuardHearingSettings();

        public bool IndicatorOnlyWithBat => m_IndicatorOnlyWithBat;

        /// <summary>How close (m) the player reads his curses as a subtitle (#3614, SupervisorCurseRules.InEarshot).</summary>
        public float CurseSubtitleRadius => m_CurseSubtitleRadius;

        /// <summary>His view by day (#3530). Null = GuardSight uses its built-in defaults.</summary>
        public GuardSightSettings Sight => m_Sight;

        /// <summary>Settings with the built-in defaults, for a scene without an asset.</summary>
        public static GuardDaySettings CreateDefault()
        {
            var settings = CreateInstance<GuardDaySettings>();
            settings.name = "GuardDaySettings (defaults)";
            settings.hideFlags = HideFlags.DontSave;
            return settings;
        }

        #region Phase Durations

        /// <summary>
        /// However often his breaks are bought, a spell at his post never gets shorter than
        /// this many real seconds - he is a supervisor, not a ghost. A rolled spell that is
        /// already shorter than this stays as it is.
        /// </summary>
        public const float MinPostSeconds = 12f;

        /// <summary>
        /// Real seconds of one break: the range rolled at <paramref name="roll"/> (0 = the
        /// lower end, 1 = the upper one). The shop's break factor does not touch it - a
        /// bought break is not longer, it only comes sooner (PostSpell).
        /// </summary>
        public static float BreakSpell(Vector2 range, float roll)
        {
            return Mathf.Max(0.1f, Roll(range, roll));
        }

        /// <summary>
        /// Real seconds he stands at his check-in post: the range rolled at
        /// <paramref name="roll"/>, divided by <paramref name="breakFactor"/> - the shop's
        /// break factor (UpgradeEffects.GuardBreakFactor), so his short breaks come that much
        /// more often. Never below MinPostSeconds; factor 1 = exactly the range.
        /// </summary>
        public static float PostSpell(Vector2 range, float breakFactor, float roll)
        {
            float rolled = Roll(range, roll);
            float shortened = rolled / Mathf.Max(1f, breakFactor);
            return Mathf.Max(0.1f, Mathf.Min(rolled, Mathf.Max(shortened, MinPostSeconds)));
        }

        /// <summary>A value out of <paramref name="range"/>: its lower end at roll 0, its upper end at roll 1.</summary>
        public static float Roll(Vector2 range, float roll)
        {
            return Mathf.Lerp(Mathf.Min(range.x, range.y), Mathf.Max(range.x, range.y), Mathf.Clamp01(roll));
        }

        /// <summary>One break of this asset, rolled at <paramref name="roll"/> (see BreakSpell).</summary>
        public float BreakSecondsOf(float roll)
        {
            return BreakSpell(BreakSeconds, roll);
        }

        /// <summary>
        /// One spell at his post, rolled at <paramref name="roll"/> (see PostSpell):
        /// <paramref name="first"/> takes the longer range of the first spell of the day.
        /// </summary>
        public float PostSecondsOf(float breakFactor, float roll, bool first)
        {
            return PostSpell(first ? FirstPostSeconds : PostSeconds, breakFactor, roll);
        }

        #endregion
    }
}
