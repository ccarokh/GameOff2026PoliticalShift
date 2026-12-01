using UnityEngine;

namespace PoliticalShift.Guard
{
    /// <summary>How a guard on a fixed post looks around (#3530). Pure C#: tested in GuardPostRulesTests.</summary>
    public static class GuardPostRules
    {
        /// <summary>
        /// Where he looks after <paramref name="seconds"/>: from <paramref name="baseYaw"/> he
        /// sweeps <paramref name="sweepHalfAngle"/> degrees to either side and back, once per
        /// <paramref name="periodSeconds"/> - slow at the ends, so he dwells a moment on each side.
        /// </summary>
        public static float LookYaw(float baseYaw, float sweepHalfAngle, float periodSeconds, float seconds)
        {
            if (periodSeconds <= 0f || sweepHalfAngle <= 0f)
            {
                return baseYaw;
            }

            return baseYaw + sweepHalfAngle * Mathf.Sin(seconds / periodSeconds * 2f * Mathf.PI);
        }
    }

    /**
     * A guard on a fixed post (#3530), e.g. in the voting room: he stands where the scene
     * put him and slowly looks around from the way he faces there. His view lies on the
     * floor (GuardSight) for as long as the election runs; a swing of the player's bat while
     * they stand in it sends him after them (#3539, GuardChaser): the taser when he grabs
     * them, back to his post when they get away.
     *
     * A fight he hears (#3577, GuardHearing) - a hit behind his back, the hammer's squeak, a
     * voter going down - turns him to it for a few seconds; then he takes up his looking round
     * where he left it. He doesn't walk over unless his post says so (Walk To Noise): then he
     * walks slowly towards it, looks around and comes back to his post, as the supervisor does.
     * Whether he sees anything is up to his view.
     */
    [RequireComponent(typeof(GuardSight))]
    public class GuardPost : MonoBehaviour
    {
        [Tooltip("His view. Empty = the one of the GuardSight next to him (or its built-in defaults).")]
        [SerializeField]
        private GuardSightSettings m_Sight;

        [Tooltip("How far (degrees) he looks to either side of the way the scene set him up.")]
        [Range(0f, 180f)]
        [SerializeField]
        private float m_SweepHalfAngle = 40f;

        [Tooltip("Seconds for one look to the left, to the right and back.")]
        [Min(0.5f)]
        [SerializeField]
        private float m_SweepSeconds = 12f;

        [Tooltip("A noise he hears makes him walk over slowly, look around and come back (#3577). Off: he only turns to it and stays at his post.")]
        [SerializeField]
        private bool m_WalkToNoise;

        private GuardSight m_View;
        private GuardChaser m_Chaser;

        /// <summary>What the player attacked with when the chase began (#3677): he takes it when he grabs them.</summary>
        private PoliticalShift.Tools.PlayerAttack m_ChaseWeapon;
        private GuardHearing m_Hearing;
        private float m_BaseYaw;
        private float m_Seconds;
        private Vector3 m_Post;
        private Quaternion m_PostFacing;

        /// <summary>His view on the floor.</summary>
        public GuardSight Sight => m_View;

        /// <summary>
        /// Off his post (#3568): he walks the night round (NightShift), which turns him itself -
        /// his view and the arrests stay as they are, only his post's looking round stops.
        /// </summary>
        public bool OnRound
        {
            get => m_OnRound;
            set
            {
                m_OnRound = value;

                // The round takes him over: a chase of the day, or the way back from one, ends here (#3539).
                if (value && m_Chaser != null)
                {
                    m_Chaser.Stop();
                }

                // ... and so does a look at a noise (#3577).
                if (value && m_Hearing != null)
                {
                    m_Hearing.Cancel();
                }
            }
        }

        private bool m_OnRound;

        /// <summary>Counts up with every arrest he makes.</summary>
        public int Catches { get; private set; }

        /// <summary>How often the player got away from his chase (#3539).</summary>
        public int Escapes { get; private set; }

        /// <summary>His chase of the player (#3539), null before Start.</summary>
        public GuardChaser Chaser => m_Chaser;

        /// <summary>What he hears of a fight (#3577), null before Start.</summary>
        public GuardHearing Hearing => m_Hearing;

        /// <summary>
        /// He listens for a fight (#3577): watching by day, at his post - not on his night round,
        /// not after the player or on his way back, not during a truce.
        /// </summary>
        public bool Listens => GuardHearingRules.Listens(IsWatching && !OnRound,
            m_Chaser != null && m_Chaser.IsBusy, PoliticalShift.Tools.PlayerWeapons.Truce);

        /// <summary>He is watching: the election runs and the game is not paused.</summary>
        public bool IsWatching
        {
            get
            {
                GameManager manager = GameManager.Instance;
                return manager != null && !manager.IsInMainMenu && !manager.IsElectionOver && !manager.IsPaused;
            }
        }

        #region Unity Event Functions

        private void Awake()
        {
            m_View = GetComponent<GuardSight>();
            if (m_Sight != null)
            {
                m_View.Settings = m_Sight;
            }

            m_BaseYaw = transform.eulerAngles.y;
            m_Post = transform.position;
            m_PostFacing = transform.rotation;
        }

        private void Start()
        {
            // He walks like a guard (#3556) - if he ever leaves his post.
            GuardWalk.Apply(this);

            // The player's weapons hit him too (#3561).
            GuardHitTarget.Apply(this, OnAttackedHimself);

            // He chases an attacker before the taser comes (#3539) - as the supervisor does.
            m_Chaser = GuardChaser.Apply(this, ChaseSettings());

            // He turns to a fight he hears (#3577) - as the supervisor does.
            m_Hearing = GuardHearing.Apply(this, HearingSettings(), () => Listens);
            m_Hearing.WalksToNoise = m_WalkToNoise;
            m_Hearing.WalkSpeed = ReturnSpeed();
        }

        private void OnEnable()
        {
            PoliticalShift.Tools.PlayerWeapons.VoterAttacked += OnPlayerAttack;
        }

        private void OnDisable()
        {
            PoliticalShift.Tools.PlayerWeapons.VoterAttacked -= OnPlayerAttack;
            if (m_View != null)
            {
                m_View.Active = false;
            }
        }

        private void Update()
        {
            bool watching = IsWatching;
            m_View.Active = watching;
            if (!watching)
            {
                return;
            }

            // On his night round, or after the player / on his way back (#3539): no looking round.
            if (OnRound || (m_Chaser != null && m_Chaser.IsBusy))
            {
                return;
            }

            // A noise has him (#3577): he looks there, then turns back to where his looking
            // round had got to - which waits for him meanwhile.
            Quaternion looking = Quaternion.Euler(0f, GuardPostRules.LookYaw(m_BaseYaw, m_SweepHalfAngle, m_SweepSeconds, m_Seconds), 0f);
            if (m_Hearing != null && m_Hearing.Steer(looking, Time.deltaTime))
            {
                return;
            }

            m_Seconds += Time.deltaTime;
            transform.rotation = Quaternion.Euler(0f, GuardPostRules.LookYaw(m_BaseYaw, m_SweepHalfAngle, m_SweepSeconds, m_Seconds), 0f);
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// The player hit somebody with a weapon (PlayerWeapons.VoterAttacked): in his view he goes
        /// after them (#3539) - whatever the hit did to the voter (#3658, GuardChaseRules.ChasesSeenAttack).
        /// </summary>
        private void OnPlayerAttack(PoliticalShift.Voters.VoterNpc victim, PoliticalShift.Voters.HitReaction reaction, Vector3 playerEye,
            PoliticalShift.Tools.PlayerAttack attack)
        {
            GameManager manager = GameManager.Instance;
            if (manager == null || manager.Player == null
                || !GuardChaseRules.ChasesSeenAttack(IsWatching, manager.IsArrested, m_View.Contains(manager.Player.transform.position)))
            {
                return;
            }

            ChaseAttacker(manager, attack);
        }

        /// <summary>
        /// The player hit him himself (#3561, GuardHitTarget): he can't miss that, so he goes
        /// after them wherever he looks - the same as a swing in his view (#3539).
        /// </summary>
        private void OnAttackedHimself(PoliticalShift.Tools.PlayerAttack attack, Vector3 playerEye)
        {
            GameManager manager = GameManager.Instance;
            if (manager == null || !GuardHitRules.Arrests(PoliticalShift.Tools.PlayerWeapons.Truce, true,
                    !manager.IsInMainMenu && !manager.IsElectionOver, manager.IsArrested))
            {
                return;
            }

            // Hit himself, he stumbles and is startled before he can grab the one next to him (#3612).
            ChaseAttacker(manager, attack, GuardChaseRules.HoldAfterAttack(attack, m_Chaser != null ? m_Chaser.Settings : null));
        }

        /// <summary>
        /// He saw an attack (or was hit himself): he calls out and runs after the player (#3539).
        /// The taser comes when he grabs them; if they get away he walks back to his post. Already
        /// after them: nothing more. On his night round he can't leave it: the taser at once, as before.
        /// He keeps <paramref name="weapon"/> in mind: when the taser lands he takes it (#3677).
        /// </summary>
        private void ChaseAttacker(GameManager manager, PoliticalShift.Tools.PlayerAttack weapon, float holdSeconds = 0f)
        {
            if (m_Chaser != null && m_Chaser.IsChasing)
            {
                return;
            }

            m_ChaseWeapon = weapon;

            // The chase has him now, not the noise (#3577).
            if (m_Hearing != null)
            {
                m_Hearing.Cancel();
            }

            if (!OnRound && m_Chaser != null && m_Chaser.Begin(OnChaseCaught, OnChaseGaveUp, holdSeconds))
            {
                return;
            }

            if (GuardPenalty.Taser(manager, weapon))
            {
                Catches++;
            }
        }

        /// <summary>He grabbed the player: the taser, then back to his post.</summary>
        private void OnChaseCaught()
        {
            if (GuardPenalty.Taser(GameManager.Instance, m_ChaseWeapon))
            {
                Catches++;
            }

            GoBack();
        }

        /// <summary>The player got away: back to his post.</summary>
        private void OnChaseGaveUp(ChaseEnd end)
        {
            Escapes++;
            GoBack();
        }

        /// <summary>Walks back to where the scene put him and takes up his looking round from there.</summary>
        private void GoBack()
        {
            m_Chaser.ReturnHome(m_Post, m_PostFacing, ReturnSpeed(), () => m_Seconds = 0f);
        }

        /// <summary>
        /// The chase values: the supervisor's day settings (one place to tune all guards), else
        /// the built-in defaults.
        /// </summary>
        private static GuardChaseSettings ChaseSettings()
        {
            var supervisor = FindFirstObjectByType<PoliticalShift.Counting.ElectionSupervisor>();
            return supervisor != null ? supervisor.DaySettings.Chase : new GuardChaseSettings();
        }

        /// <summary>What he hears (#3577): the supervisor's day settings, as for the chase, else the built-in defaults.</summary>
        private static GuardHearingSettings HearingSettings()
        {
            var supervisor = FindFirstObjectByType<PoliticalShift.Counting.ElectionSupervisor>();
            return supervisor != null ? supervisor.DaySettings.Hearing : new GuardHearingSettings();
        }

        /// <summary>He walks back at the guards' walking pace.</summary>
        private static float ReturnSpeed()
        {
            var supervisor = FindFirstObjectByType<PoliticalShift.Counting.ElectionSupervisor>();
            return supervisor != null ? supervisor.DaySettings.WalkSpeed : GuardDaySettings.DefaultWalkSpeed;
        }

        #endregion
    }
}
