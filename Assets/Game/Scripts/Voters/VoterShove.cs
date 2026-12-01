using System.Collections;
using Gibberish;
using Player;
using PoliticalShift.Health;
using UnityEngine;
using UnityEngine.AI;

namespace PoliticalShift.Voters
{
    /**
     * A voter on its way gets past the player (#3499): who can step round, walks past; who
     * can't, shoves - a player who stays in its way after a third of a second (#3642), one
     * just crossing it only after about a second; walking into the player does not happen.
     *
     * Stepping round: the agent's own avoidance against the player's NavMeshObstacle
     * (VoterSpawner.EnsurePlayerObstacle) does not resolve a player standing right on the
     * path - head-on in a corridor the agent just pressed on into the player. So while the
     * player stands on the path ahead (VoterShoveRules.Sidestep) the voter steps sideways
     * through NavMeshAgent.Move - along the NavMesh only - away from the player, or to the
     * side with more room if the player stands dead ahead. Voters in the queue (Waiting)
     * keep their line and don't step aside.
     *
     * Never into the player: agents ignore physics (the player's CharacterController), so
     * after the agents have moved (LateUpdate) any voter overlapping the player - on its way
     * or in the queue - is moved back out and loses the part of its velocity that points into
     * the player. The agent radius is a little larger than the voter's body, so the bodies
     * keep a few centimetres apart and the camera never ends up in a head.
     *
     * Shoving: every frame it asks whether the player blocks the voter (VoterShoveRules.IsBlocking:
     * close in front and slowed down, or touching) and feeds the answer to a PlayerBlockTracker.
     * Once that says "too often" the voter shoves: the player slides ShoveDistance across the voter's
     * walking direction in ShoveSeconds - along the NavMesh only, never through a wall or
     * off the walkable floor, to the other side if the floor ends on the player's (#3642) -, the voter plays its gesture (VoterShoveGesture, replaceable
     * by an animation later) and says something indignant. Then it walks on.
     *
     * No damage (PlayerHealth stays out of it) and no shove while the player is knocked out,
     * in focus mode (booth, shop, counting table), in the pause or without control. Voters
     * standing in the queue never shove - only voters on their way, so nobody loses a place.
     * Added by VoterSpawner.SpawnVoter.
     */
    public class VoterShove : MonoBehaviour
    {
        private VoterNpc m_Voter;
        private NavMeshAgent m_Agent;
        private VoterVoice m_Voice;
        private VoterShoveGesture m_Gesture;
        private readonly PlayerBlockTracker m_Tracker = new();
        private float m_CooldownUntil;

        // The side (+1 right, -1 left) chosen for stepping round a player dead ahead, kept
        // until the player is off the path again; 0 = none chosen.
        private float m_StepSide;

        // Where the player was last frame (#3642): his real velocity, whatever moved him.
        private Vector3 m_LastPlayerPosition;
        private bool m_PlayerSeen;

        /// <summary>The rules; set by the VoterSpawner right after spawning.</summary>
        public VoterShoveSettings Settings { get; set; } = new();

        /// <summary>Raised when this voter shoves the player, with the direction of the shove.</summary>
        public event System.Action<VoterShove, Vector3> Shoved;

        #region Unity Event Functions

        private void Awake()
        {
            m_Voter = GetComponent<VoterNpc>();
            m_Agent = GetComponent<NavMeshAgent>();
            m_Voice = GetComponent<VoterVoice>();
            m_Gesture = GetComponent<VoterShoveGesture>();
            if (m_Gesture == null)
            {
                m_Gesture = gameObject.AddComponent<VoterShoveGesture>();
            }
        }

        private void Update()
        {
            // Far from the player (VoterNpc.UpdateEvery, #3563) nothing can block or touch him.
            if (m_Voter == null || m_Agent == null || Time.deltaTime <= 0f || m_Voter.UpdateEvery > 1)
            {
                m_PlayerSeen = false;
                return;
            }

            GameManager manager = GameManager.Instance;
            PlayerController player = manager != null ? manager.Player : null;
            if (player == null)
            {
                return;
            }

            bool blocked = IsBlockedBy(player, out Vector3 walkDirection, out Vector3 toPlayer);
            StepRound(player, walkDirection, toPlayer);
            if (Time.time < m_CooldownUntil)
            {
                return;
            }

            bool inWay = VoterShoveRules.StaysInTheWay(PlayerVelocity(player), walkDirection, Settings.CrossingSpeed);
            if (!m_Tracker.Update(blocked, inWay, Time.time, Settings) || !blocked || !CanShove(player, manager))
            {
                return;
            }

            m_Tracker.Reset();
            m_CooldownUntil = Time.time + Settings.CooldownSeconds;
            Shove(player, VoterShoveRules.ShoveDirection(walkDirection, toPlayer));
        }

        private void LateUpdate()
        {
            // Every voter the agent moves - also one in the queue walking up to a place the
            // player stands on: the agent would push on until it stands on its place, in the player.
            if (m_Voter == null || m_Agent == null || !m_Agent.enabled || !m_Agent.isOnNavMesh
                || m_Voter.State == VoterState.KnockedOut || m_Voter.UpdateEvery > 1)
            {
                return;
            }

            GameManager manager = GameManager.Instance;
            PlayerController player = manager != null ? manager.Player : null;
            if (player == null)
            {
                return;
            }

            // After the agents moved: never into the player.
            Vector3 away = transform.position - player.transform.position;
            away.y = 0f;
            float overlap = VoterShoveRules.Overlap(VoterShoveRules.Gap(transform.position, m_Agent.radius,
                player.transform.position, PlayerRadius(player)));
            if (overlap <= 0f || away.sqrMagnitude < 1e-6f)
            {
                return;
            }

            away.Normalize();
            m_Agent.Move(away * overlap);
            float into = Vector3.Dot(m_Agent.velocity, -away);
            if (into > 0f)
            {
                m_Agent.velocity += away * into;
            }
        }

        #endregion

        #region Private Methods

        /// <summary>On its way somewhere, with a path to follow - in the queue as well.</summary>
        private bool WantsToWalk()
        {
            return VoterStateMachine.IsMoving(m_Voter.State) && m_Agent.enabled && m_Agent.isOnNavMesh
                   && m_Agent.hasPath && !m_Agent.pathPending
                   && m_Agent.remainingDistance > m_Agent.stoppingDistance + 0.2f;
        }

        /// <summary>How fast the player really moved since the last frame (#3642) - pressing into a voter is no movement.</summary>
        private Vector3 PlayerVelocity(PlayerController player)
        {
            Vector3 position = player.transform.position;
            Vector3 velocity = m_PlayerSeen && Time.deltaTime > 0f ? (position - m_LastPlayerPosition) / Time.deltaTime : Vector3.zero;
            m_LastPlayerPosition = position;
            m_PlayerSeen = true;
            return velocity;
        }

                private static float PlayerRadius(PlayerController player)
        {
            return player.TryGetComponent(out CharacterController controller) ? controller.radius : 0.35f;
        }

        /// <summary>Steps sideways round the player standing on the path; not in the queue.</summary>
        private void StepRound(PlayerController player, Vector3 walkDirection, Vector3 toPlayer)
        {
            bool mayStep = Settings.SidestepShare > 0f && m_Voter.State != VoterState.Waiting
                           && walkDirection.sqrMagnitude > 1e-6f;
            float clearance = m_Agent.radius + PlayerRadius(player) + Settings.PassClearance;
            Vector3 step = mayStep
                ? VoterShoveRules.Sidestep(walkDirection, toPlayer, Settings.LookAhead, clearance, m_StepSide != 0f ? m_StepSide : RoomierSide(walkDirection, clearance))
                : Vector3.zero;
            if (step.sqrMagnitude < 1e-6f)
            {
                m_StepSide = 0f;
                return;
            }

            Vector3 right = new Vector3(walkDirection.z, 0f, -walkDirection.x);
            m_StepSide = Vector3.Dot(step, right) < 0f ? -1f : 1f;
            m_Agent.Move(step * (m_Agent.speed * Settings.SidestepShare * Time.deltaTime));
        }

        /// <summary>+1 if there is more walkable room to the right of the walking direction, else -1.</summary>
        private float RoomierSide(Vector3 walkDirection, float clearance)
        {
            Vector3 walk = walkDirection;
            walk.y = 0f;
            walk.Normalize();
            Vector3 right = new Vector3(walk.z, 0f, -walk.x);
            float reach = clearance * 2f;
            float RoomTo(Vector3 direction)
            {
                Vector3 from = m_Agent.nextPosition;
                return NavMesh.Raycast(from, from + direction * reach, out NavMeshHit hit, NavMesh.AllAreas) ? hit.distance : reach;
            }

            return RoomTo(right) >= RoomTo(-right) ? 1f : -1f;
        }

        private bool IsBlockedBy(PlayerController player, out Vector3 walkDirection, out Vector3 toPlayer)
        {
            toPlayer = player.transform.position - transform.position;
            walkDirection = Vector3.zero;

            // Only on the way somewhere - a voter standing in the queue keeps its place.
            if (!WantsToWalk())
            {
                return false;
            }

            walkDirection = m_Agent.desiredVelocity.sqrMagnitude > 0.01f ? m_Agent.desiredVelocity : m_Agent.steeringTarget - transform.position;
            walkDirection.y = 0f;
            float gap = VoterShoveRules.Gap(transform.position, m_Agent.radius, player.transform.position, PlayerRadius(player));
            return VoterShoveRules.IsBlocking(true, m_Agent.velocity.magnitude, m_Agent.speed, walkDirection, toPlayer, gap,
                Settings.BlockDistance, Settings.ContactDistance);
        }

        private static bool CanShove(PlayerController player, GameManager manager)
        {
            bool knockedOut = player.TryGetComponent(out PlayerHealth health) && health.IsKnockedOut;
            bool paused = manager.IsPaused || Time.timeScale <= 0f;
            return VoterShoveRules.CanShove(knockedOut, player.IsCameraFocused, paused, player.InputEnabled);
        }

        private void Shove(PlayerController player, Vector3 direction)
        {
            // To the player's side - or the other, if the floor ends there (#3642).
            Vector3 offset = VoterShoveRules.PickShove(ClampToNavMesh(player.transform.position, direction * Settings.ShoveDistance),
                ClampToNavMesh(player.transform.position, -direction * Settings.ShoveDistance), Settings.ShoveDistance);
            player.Push(offset, Settings.ShoveSeconds);

            m_Gesture.Play(player.transform.position - transform.position);
            if (m_Voice != null && m_Voice.Speaker != null)
            {
                string line = VoterVoiceRules.Pick(VoterVoiceRules.LinesFor(HitReaction.CarryOn), Random.value);
                m_Voice.Speaker.Speak(line, GibberishMood.Indignant);
            }

            Shoved?.Invoke(this, direction);
        }

        /// <summary>
        /// The part of <paramref name="offset"/> that stays on the NavMesh, a little short of
        /// its edge - so a shove never puts the player through a wall or off the floor. Shared
        /// with the voters' push (#3484, VoterNpc).
        /// </summary>
        public static Vector3 ClampToNavMesh(Vector3 from, Vector3 offset)
        {
            if (!NavMesh.SamplePosition(from, out NavMeshHit start, 1.5f, NavMesh.AllAreas))
            {
                return Vector3.zero;
            }

            Vector3 target = start.position + offset;
            if (NavMesh.Raycast(start.position, target, out NavMeshHit edge, NavMesh.AllAreas))
            {
                const float Margin = 0.15f;
                float reach = Mathf.Max(0f, edge.distance - Margin);
                return offset.normalized * reach;
            }

            return offset;
        }

        #endregion
    }
}
