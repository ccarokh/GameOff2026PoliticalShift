using System.Collections.Generic;
using Player;
using PoliticalShift.Characters;
using PoliticalShift.Counting;
using PoliticalShift.Shop;
using PoliticalShift.Tools;
using UnityEngine;

namespace PoliticalShift.Voters
{
    /**
     * The voter with the blaster and his dart battle (FlashmobRules). The VoterSpawner adds it
     * and asks it for every new voter.
     *
     * - Once the player owns a dart blaster, a new voter is the voter with the blaster by
     *   Chance (BlasterVoter): long black coat with sunglasses, a blaster in his hands - at
     *   most one at a time.
     * - The player's dart hits him: every voter within Radius that is free to and in sight of
     *   him (the same room, not behind a wall or the glass door) joins in. They
     *   stop where they are, pull out a blaster (VoterBlaster) and shoot foam darts at each
     *   other and at the player, starting a moment apart.
     * - Meanwhile there is a truce (PlayerWeapons.Truce): no dart nerfs anybody, nothing counts
     *   as an attack, no guard turns stern - and the clock runs on.
     * - The election supervisor leaves his patrol (ElectionSupervisor.BeginErrand), walks from
     *   one to the next - the nearest first, the player too - and takes each blaster: a short
     *   stop, a gesture, gone. Voters carry on where they were. The player's blaster stays
     *   taken for the rest of the day (PlayerTools.DartBlasterTaken).
     * - When the last one is disarmed the battle is over and the supervisor goes back to his
     *   post. Without a supervisor on duty the blasters are put away by themselves after a while.
     */
    public class Flashmob : MonoBehaviour
    {
        /// <summary>Key of the ticker headline when it starts (Hud table).</summary>
        public const string HeadlineKey = "head_foam_battle";

        /// <summary>Key of the hint when the player's blaster is taken (Hud table).</summary>
        public const string TakenHintKey = "dartblaster_taken";

        private const float GuardDelay = 3.5f;
        private const float DisarmSeconds = 0.8f;
        private const float StopDistance = 1.1f;
        private const float UnguardedSeconds = 12f;
        private const float UnguardedStep = 0.5f;
        private const float LongestBattle = 120f;
        private const float PlayerTargetShare = 0.3f;

        private readonly List<VoterBlaster> m_Shooters = new();
        private readonly List<Vector3> m_Points = new();
        private ElectionSupervisor m_Guard;
        private HumanActions m_GuardActions;
        private bool m_GuardOnIt;
        private bool m_PlayerArmed;
        private float m_Elapsed;
        private float m_DisarmLeft;
        private VoterBlaster m_Target;
        private bool m_TargetIsPlayer;
        private float m_NextUnguarded;

        private static int? s_TakenOnElection;

        /// <summary>
        /// The player's blaster was taken today (the election being played) - it stays taken for
        /// the rest of this day, also in a level started again; the next day it is back.
        /// </summary>
        public static bool PlayerBlasterTaken =>
            FlashmobRules.IsBlasterTaken(s_TakenOnElection, GameManager.Instance != null ? GameManager.Instance.Election : 0);

        /// <summary>Chance of a new voter to be the voter with the blaster (once the player owns one).</summary>
        public float Chance { get; set; } = FlashmobRules.DefaultChance;

        /// <summary>Voters within this many metres of him join the battle.</summary>
        public float Radius { get; set; } = FlashmobRules.DefaultRadius;

        /// <summary>The voter with the blaster right now, null if there is none.</summary>
        public VoterNpc BlasterVoterNow { get; private set; }

        /// <summary>The battle runs.</summary>
        public bool IsRunning { get; private set; }

        /// <summary>Voters armed in the battle right now.</summary>
        public int ArmedVoters
        {
            get
            {
                int armed = 0;
                foreach (VoterBlaster shooter in m_Shooters)
                {
                    if (shooter != null && !shooter.IsDisarmed)
                    {
                        armed++;
                    }
                }

                return armed;
            }
        }

        /// <summary>The player still has his blaster in this battle.</summary>
        public bool PlayerArmed => m_PlayerArmed;

        /// <summary>Everybody in the battle (voters and the player) who still has a blaster.</summary>
        public int StillArmed => ArmedVoters + (m_PlayerArmed ? 1 : 0);

        /// <summary>The voters who joined (disarmed ones included).</summary>
        public IReadOnlyList<VoterBlaster> Shooters => m_Shooters;

        #region Public Methods

        /// <summary>Whether the next voter is the voter with the blaster (rolls the chance).</summary>
        public bool RollBlasterVoter()
        {
            return FlashmobRules.IsBlasterVoter(PlayerOwnsBlaster, BlasterVoterNow != null, IsRunning, Random.value, Chance);
        }

        /// <summary>Makes <paramref name="voter"/> (already in the long coat) the voter with the blaster.</summary>
        public void Adopt(VoterNpc voter)
        {
            // Without hands to see the blaster would float beside him (#3536): no blaster voter then.
            if (voter == null || !voter.ShowsHands)
            {
                return;
            }

            BlasterVoterNow = voter;
            if (!voter.TryGetComponent(out VoterBlaster _))
            {
                voter.gameObject.AddComponent<VoterBlaster>();
            }

            voter.gameObject.AddComponent<BlasterVoter>().Owner = this;
        }

        /// <summary>Starts the battle around <paramref name="origin"/>; false if one runs already.</summary>
        public bool Begin(VoterNpc origin)
        {
            if (IsRunning || origin == null)
            {
                return false;
            }

            IsRunning = true;
            m_Elapsed = 0f;
            m_Shooters.Clear();
            PlayerWeapons.Truce = true;

            Join(origin, 0f);
            foreach (VoterNpc voter in FindObjectsByType<VoterNpc>(FindObjectsSortMode.None))
            {
                // A voter without hands to see has no blaster to pull out (#3536).
                if (voter != origin && voter.ShowsHands && FlashmobRules.InRadius(origin.transform.position, voter.transform.position, Radius)
                    && FlashmobRules.CanJoin(voter.State, voter.IsNerfed || voter.IsWet) && InSight(origin, voter))
                {
                    // Staggered: one after the other pulls out a blaster.
                    Join(voter, 0.3f + m_Shooters.Count * 0.12f + Random.value * 0.6f);
                }
            }

            PlayerController player = Player;
            m_PlayerArmed = player != null && player.TryGetComponent(out PlayerTools tools) && tools.Holds(player.GetComponent<PlayerDartBlaster>());

            m_Guard = FindFirstObjectByType<ElectionSupervisor>();
            m_GuardOnIt = m_Guard != null && m_Guard.BeginErrand();
            m_GuardActions = m_GuardOnIt ? m_Guard.GetComponentInChildren<HumanActions>() : null;
            m_Target = null;
            m_TargetIsPlayer = false;
            m_DisarmLeft = 0f;
            m_NextUnguarded = UnguardedSeconds;

            if (PoliticalShift.Hud.ElectionHud.Instance != null)
            {
                PoliticalShift.Hud.ElectionHud.Instance.ShowHeadline(HeadlineKey);
            }

            return true;
        }

        #endregion

        #region Unity Event Functions

        private void Update()
        {
            if (!IsRunning)
            {
                return;
            }

            m_Elapsed += Time.deltaTime;
            if (m_Elapsed >= LongestBattle)
            {
                DisarmEverybody();
            }
            else if (m_GuardOnIt && m_Guard != null && m_Guard.IsOnErrand)
            {
                UpdateGuard();
            }
            else if (m_Elapsed >= m_NextUnguarded)
            {
                // Nobody to collect them: one after the other puts his blaster away.
                m_NextUnguarded = m_Elapsed + UnguardedStep;
                DisarmNearest(transform.position);
            }

            if (FlashmobRules.IsOver(StillArmed))
            {
                End();
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_TakenOnElection = null;
        }

        private void OnDestroy()
        {
            if (IsRunning)
            {
                PlayerWeapons.Truce = false;
            }
        }

        #endregion

        #region Private Methods

        private static PlayerController Player => GameManager.Instance != null ? GameManager.Instance.Player : null;

        private static bool PlayerOwnsBlaster
        {
            get
            {
                GameManager manager = GameManager.Instance;
                return manager != null && UpgradeEffects.Has(manager.Shop, ShopEffect.DartBlaster);
            }
        }

        /// <summary>Nothing but people between the two heads: the same room, not behind a wall or the glass door.</summary>
        private static bool InSight(VoterNpc origin, VoterNpc voter)
        {
            Vector3 from = origin.transform.position + Vector3.up * origin.Size.y * 0.8f;
            Vector3 to = voter.transform.position + Vector3.up * voter.Size.y * 0.8f;
            foreach (RaycastHit hit in Physics.RaycastAll(from, to - from, Vector3.Distance(from, to), ~0, QueryTriggerInteraction.Ignore))
            {
                Collider other = hit.collider;
                if (other.GetComponentInParent<VoterNpc>() == null && other.GetComponentInParent<PlayerController>() == null
                    && other.GetComponentInParent<FoamDart>() == null
                    && other.GetComponentInParent<PoliticalShift.Guard.GuardHitTarget>() == null)
                {
                    return false;
                }
            }

            return true;
        }

        private void Join(VoterNpc voter, float delay)
        {
            voter.SetHeld(true);
            if (!voter.TryGetComponent(out VoterBlaster blaster))
            {
                blaster = voter.gameObject.AddComponent<VoterBlaster>();
            }

            m_Shooters.Add(blaster);
            blaster.StartShooting(delay, () => PickTarget(blaster));
        }

        /// <summary>Somebody else in the battle (or the player) to shoot at, chest high; null if nobody is left.</summary>
        private Vector3? PickTarget(VoterBlaster shooter)
        {
            PlayerController player = Player;
            if (player != null && Random.value < PlayerTargetShare && player.Camera != null)
            {
                return player.Camera.transform.position + Vector3.down * 0.35f;
            }

            int count = m_Shooters.Count;
            for (int tries = 0; tries < count; tries++)
            {
                VoterBlaster other = m_Shooters[Random.Range(0, count)];
                if (other != null && other != shooter && other.Voter != null)
                {
                    return other.Voter.transform.position + Vector3.up * other.Voter.Size.y * 0.6f;
                }
            }

            return player != null && player.Camera != null ? player.Camera.transform.position + Vector3.down * 0.35f : null;
        }

        private void UpdateGuard()
        {
            if (m_Elapsed < GuardDelay)
            {
                return;
            }

            if (m_DisarmLeft > 0f)
            {
                m_DisarmLeft -= Time.deltaTime;
                m_Guard.ErrandFace(TargetPosition());
                if (m_DisarmLeft <= 0f)
                {
                    DisarmTarget();
                }

                return;
            }

            if (m_Target == null && !m_TargetIsPlayer && !PickNextTarget(m_Guard.transform.position))
            {
                return;
            }

            if (m_Guard.ErrandWalk(TargetPosition(), StopDistance))
            {
                m_DisarmLeft = DisarmSeconds;
                if (m_GuardActions != null)
                {
                    m_GuardActions.PlayPush(DisarmSeconds);
                }
            }
        }

        /// <summary>The nearest one still armed becomes the guard's next stop.</summary>
        private bool PickNextTarget(Vector3 from)
        {
            m_Points.Clear();
            var armed = new List<VoterBlaster>();
            foreach (VoterBlaster shooter in m_Shooters)
            {
                if (shooter != null && !shooter.IsDisarmed)
                {
                    armed.Add(shooter);
                    m_Points.Add(shooter.transform.position);
                }
            }

            PlayerController player = Player;
            if (m_PlayerArmed && player != null)
            {
                m_Points.Add(player.transform.position);
            }

            int next = FlashmobRules.Nearest(from, m_Points);
            if (next < 0)
            {
                return false;
            }

            m_TargetIsPlayer = next >= armed.Count;
            m_Target = m_TargetIsPlayer ? null : armed[next];
            return true;
        }

        private Vector3 TargetPosition()
        {
            if (m_TargetIsPlayer)
            {
                PlayerController player = Player;
                return player != null ? player.transform.position : transform.position;
            }

            return m_Target != null ? m_Target.transform.position : transform.position;
        }

        private void DisarmTarget()
        {
            if (m_TargetIsPlayer)
            {
                DisarmPlayer();
            }
            else if (m_Target != null)
            {
                m_Target.Disarm();
            }

            m_Target = null;
            m_TargetIsPlayer = false;
        }

        private void DisarmNearest(Vector3 from)
        {
            if (PickNextTarget(from))
            {
                DisarmTarget();
            }
        }

        private void DisarmPlayer()
        {
            m_PlayerArmed = false;
            s_TakenOnElection = GameManager.Instance != null ? GameManager.Instance.Election : 0;
            PlayerController player = Player;
            if (player != null && player.TryGetComponent(out PlayerTools tools))
            {
                tools.DartBlasterTaken = true;
                tools.ShowHint(TakenHintKey);
            }
        }

        private void DisarmEverybody()
        {
            foreach (VoterBlaster shooter in m_Shooters)
            {
                if (shooter != null)
                {
                    shooter.Disarm();
                }
            }

            if (m_PlayerArmed)
            {
                DisarmPlayer();
            }
        }

        private void End()
        {
            IsRunning = false;
            PlayerWeapons.Truce = false;
            if (m_GuardOnIt && m_Guard != null)
            {
                m_Guard.EndErrand();
            }

            // He was the voter with the blaster - now a voter like any other (in a long coat).
            if (BlasterVoterNow != null && BlasterVoterNow.TryGetComponent(out BlasterVoter mark))
            {
                Destroy(mark);
            }

            BlasterVoterNow = null;
            m_Shooters.Clear();
        }

        #endregion
    }
}
