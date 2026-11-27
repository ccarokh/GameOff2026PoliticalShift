using UnityEngine;
using UnityEngine.AI;

namespace PoliticalShift.Voters
{
    /**
     * Keeps the body of a NavMeshAgent out of walls and door frames, and gets it going again when
     * it is stuck (#3587). The agent itself stays on the NavMesh, but the NavMesh is only cut back
     * by its baked radius and knows nothing of what it was built without - an open door leaf, for
     * one - so a wide body can still brush through them:
     *
     * - Every frame on the way, the body (a capsule of Radius from knee to shoulder height, Margin
     *   wider) is checked against the colliders around it. If it sticks in one, it is pushed out sideways
     *   (NavMeshAgent.Move, at most MaxPushSpeed), so it slides along the wall and round the
     *   corner instead of through it. Not within ArriveZone of the destination: there it walks
     *   into a booth or up to a desk on purpose.
     * - An agent that should be walking but does not get on (StuckWatch) first plans its path
     *   again; still stuck, it takes a short detour to the side - away from the wall that pushed
     *   it last - and then heads for its destination again. Whoever drives the agent must not take
     *   arriving at the detour for arriving (IsDetouring); setting another destination ends it.
     *
     * Walls are all solid colliders except: triggers, the agent's own body, other agents (their
     * avoidance handles each other), the player, loose physics objects and the automatic doors,
     * which slide out of the way by themselves.
     */
    [RequireComponent(typeof(NavMeshAgent))]
    public class AgentWallGuard : MonoBehaviour
    {
        private static readonly Collider[] s_Overlaps = new Collider[16];
        private static CapsuleCollider s_Probe;

        private readonly StuckWatch m_Watch = new();
        private NavMeshAgent m_Agent;
        private Vector3 m_LastPush;
        private Vector3 m_DetourPoint;
        private Vector3 m_DetourGoal;
        private float m_DetourLeft;

        /// <summary>Half the body's width (m). 0 = the agent's radius.</summary>
        public float Radius { get; set; }

        /// <summary>
        /// Where the agent is going in the end (m) - past the waypoints it heads for one by one.
        /// ArriveZone counts from here; null = the agent's current destination.
        /// </summary>
        public Vector3? Goal { get; set; }

        /// <summary>The agent is on a detour round something it was stuck at.</summary>
        public bool IsDetouring => m_DetourLeft > 0f;

        /// <summary>Frames the body was pushed out of a wall (for checks).</summary>
        public int Pushes { get; private set; }

        /// <summary>Times the agent was found stuck (for checks).</summary>
        public int Unsticks { get; private set; }

        #region Unity Lifecycle

        private void Awake()
        {
            m_Agent = GetComponent<NavMeshAgent>();
        }

        private void OnDisable()
        {
            m_DetourLeft = 0f;
            m_Watch.Reset();
        }

        private void LateUpdate()
        {
            if (m_Agent == null || !m_Agent.enabled || !m_Agent.isOnNavMesh || Time.deltaTime <= 0f)
            {
                return;
            }

            if (IsDetouring)
            {
                UpdateDetour();
            }

            float toGoal = Goal.HasValue ? VoterRoute.Flat(transform.position, Goal.Value) : m_Agent.remainingDistance;
            if (AgentWallGuardRules.MayPush(m_Agent.hasPath && !m_Agent.isStopped, toGoal))
            {
                PushOutOfWalls();
            }

            bool wants = AgentWallGuardRules.WantsToMove(m_Agent.hasPath, m_Agent.pathPending, m_Agent.isStopped,
                m_Agent.remainingDistance, m_Agent.stoppingDistance, m_Agent.speed);
            if (m_Watch.Tick(transform.position, Time.time, wants))
            {
                Unstick(m_Watch.Attempts);
            }
        }

        #endregion

        #region Public Methods

        /// <summary>
        /// A collider a walking body has to keep out of: solid, not part of <paramref name="self"/>,
        /// no other agent, not the player, no loose physics object, no automatic door.
        /// </summary>
        public static bool IsWall(Collider collider, Transform self)
        {
            if (collider == null || collider.isTrigger || !collider.enabled)
            {
                return false;
            }

            if (self != null && collider.transform.IsChildOf(self))
            {
                return false;
            }

            if (collider is CharacterController || collider.GetComponentInParent<NavMeshAgent>(true) != null)
            {
                return false;
            }

            if (collider.attachedRigidbody != null && !collider.attachedRigidbody.isKinematic)
            {
                return false;
            }

            return collider.GetComponentInParent<AutomaticDoor>(true) == null
                && collider.GetComponentInParent<Player.PlayerController>(true) == null;
        }

        /// <summary>
        /// The push (m) that would take a body of <paramref name="radius"/> standing at
        /// <paramref name="feet"/> out of the walls it sticks in, horizontal; zero if it is clear.
        /// </summary>
        public static Vector3 Penetration(Vector3 feet, float radius, Transform self)
        {
            if (radius <= 0f)
            {
                return Vector3.zero;
            }

            float bottom = AgentWallGuardRules.BodyBottom + radius;
            float top = Mathf.Max(bottom, AgentWallGuardRules.BodyTop - radius);
            int count = Physics.OverlapCapsuleNonAlloc(feet + Vector3.up * bottom, feet + Vector3.up * top, radius,
                s_Overlaps, ~0, QueryTriggerInteraction.Ignore);
            if (count == 0)
            {
                return Vector3.zero;
            }

            CapsuleCollider probe = Probe();
            probe.radius = radius;
            probe.height = AgentWallGuardRules.BodyTop - AgentWallGuardRules.BodyBottom;
            probe.center = new Vector3(0f, (AgentWallGuardRules.BodyBottom + AgentWallGuardRules.BodyTop) * 0.5f, 0f);

            Vector3 push = Vector3.zero;
            for (int i = 0; i < count; i++)
            {
                Collider wall = s_Overlaps[i];
                if (!IsWall(wall, self))
                {
                    continue;
                }

                if (Physics.ComputePenetration(probe, feet, Quaternion.identity, wall, wall.transform.position,
                        wall.transform.rotation, out Vector3 direction, out float distance))
                {
                    direction.y = 0f;
                    if (direction.sqrMagnitude > 1e-6f)
                    {
                        push += direction.normalized * distance;
                    }
                }
            }

            return push;
        }

        #endregion

        #region Private Methods

        private void PushOutOfWalls()
        {
            float radius = (Radius > 0f ? Radius : m_Agent.radius) + AgentWallGuardRules.Margin;
            Vector3 push = Penetration(transform.position, radius, transform);
            if (push.sqrMagnitude < 1e-6f)
            {
                return;
            }

            m_LastPush = push;
            Pushes++;
            m_Agent.Move(AgentWallGuardRules.PushStep(push, Time.deltaTime, m_Agent.speed));
        }

        private void Unstick(int attempt)
        {
            Unsticks++;
            if (attempt <= 1 || IsDetouring)
            {
                // First plan the way again: the path may have been cut off by a crowd.
                m_Agent.SetDestination(m_Agent.destination);
                return;
            }

            Vector3 heading = m_Agent.steeringTarget - transform.position;
            Vector3 side = AgentWallGuardRules.DetourDirection(heading, m_LastPush, attempt);
            Vector3 goal = m_Agent.destination;
            foreach (Vector3 direction in new[] { side, -side })
            {
                Vector3 point = transform.position + direction * AgentWallGuardRules.DetourSide;
                if (!NavMesh.SamplePosition(point, out NavMeshHit hit, 0.3f, NavMesh.AllAreas)
                    || NavMesh.Raycast(transform.position, hit.position, out NavMeshHit _, NavMesh.AllAreas)
                    || Penetration(hit.position, Radius > 0f ? Radius : m_Agent.radius, transform).sqrMagnitude > 1e-4f)
                {
                    continue;
                }

                if (m_Agent.SetDestination(hit.position))
                {
                    m_DetourGoal = goal;
                    m_DetourPoint = hit.position;
                    m_DetourLeft = AgentWallGuardRules.DetourSeconds;
                }

                return;
            }

            m_Agent.SetDestination(goal);
        }

        private void UpdateDetour()
        {
            // Someone else gave the agent a new destination: that ends the detour.
            if (VoterRoute.Flat(m_Agent.destination, m_DetourPoint) > 0.1f)
            {
                m_DetourLeft = 0f;
                return;
            }

            m_DetourLeft -= Time.deltaTime;
            if (m_DetourLeft <= 0f || VoterRoute.Flat(transform.position, m_DetourPoint) < 0.2f)
            {
                m_DetourLeft = 0f;
                m_Agent.SetDestination(m_DetourGoal);
            }
        }

        // One shared, far away trigger capsule: ComputePenetration needs a collider of the body's shape.
        private static CapsuleCollider Probe()
        {
            if (s_Probe != null)
            {
                return s_Probe;
            }

            var go = new GameObject("AgentWallGuard Probe") { hideFlags = HideFlags.HideAndDontSave };
            go.transform.position = new Vector3(0f, -10000f, 0f);
            go.layer = 2; // Ignore Raycast
            s_Probe = go.AddComponent<CapsuleCollider>();
            s_Probe.isTrigger = true;
            s_Probe.direction = 1;
            if (Application.isPlaying)
            {
                DontDestroyOnLoad(go);
            }

            return s_Probe;
        }

        #endregion
    }
}
