using System;
using Player;
using UnityEngine;
using UnityEngine.AI;

namespace Doors
{
    /// <summary>One swinging leaf of a <see cref="Door"/>.</summary>
    [Serializable]
    public class DoorLeaf
    {
        [Tooltip("Turns around its up axis to open; the leaf (mesh and collider) is its child.")]
        public Transform Hinge;

        [Tooltip("Degrees the hinge turns to open the leaf towards the inside (+Z of the door). Towards the outside it turns the other way.")]
        public float OpenAngle = 90f;
    }

    /**
     * A door that closes a room off: it is not used by the player, it is either open
     * or a barrier. Unlocked it stands open; locked (SetLocked) it is closed and its
     * leaf colliders keep the player out.
     *
     * A locked door still opens by itself, and closes again behind them:
     * - for the player coming from inside, so nobody gets locked in when the room
     *   closes while the player is in it;
     * - for NavMesh agents (NPCs), if Open For Agents is on - who may go where is their
     *   spawner's business.
     * It never closes on someone standing in the doorway.
     *
     * The door's forward (+Z) points to the inside - the room it closes off. The leaves
     * swing away from whoever opens them; an unlocked door opens to the inside. The
     * door must not cut the NavMesh: put a NavMeshModifier on it that ignores it from
     * the build (Reset adds one), so agents plan their way through the doorway.
     *
     * The doorway area (Half Width x Height x Half Depth to each side, drawn as a
     * gizmo) is where the door looks for the player and for agents. Moves in scaled
     * time, so it holds still in the pause.
     */
    public class Door : MonoBehaviour
    {
        /// <summary>Most colliders checked in the doorway at once.</summary>
        private const int MaxOverlaps = 16;

        [SerializeField]
        private DoorLeaf[] m_Leaves = Array.Empty<DoorLeaf>();

        [Tooltip("Seconds from closed to fully open.")]
        [SerializeField, Min(0.01f)]
        private float m_OpenDuration = 0.6f;

        [Tooltip("Locked (closed) when the level starts.")]
        [SerializeField]
        private bool m_StartLocked;

        [Header("Doorway area")]
        [Tooltip("A locked door opens by itself for NavMesh agents (NPCs) in the doorway area.")]
        [SerializeField]
        private bool m_OpenForAgents = true;

        [Tooltip("Half the width of the doorway area along the door (m).")]
        [SerializeField, Min(0.1f)]
        private float m_HalfWidth = 1.1f;

        [Tooltip("How far the doorway area reaches out to both sides of the door (m).")]
        [SerializeField, Min(0.1f)]
        private float m_HalfDepth = 1.6f;

        [Tooltip("Height of the doorway area (m).")]
        [SerializeField, Min(0.1f)]
        private float m_Height = 2.1f;

        private readonly Collider[] m_Overlaps = new Collider[MaxOverlaps];
        private Quaternion[] m_ClosedRotations = Array.Empty<Quaternion>();
        private float m_Open;
        private float m_SwingSign = 1f;

        /// <summary>How far the door is open, 0 (closed) to 1 (open).</summary>
        public float OpenAmount => m_Open;

        /// <summary>Half the width (m) of the doorway area along the door: who crosses within it passes through the door.</summary>
        public float HalfWidth => m_HalfWidth;

        public bool IsOpen => m_Open > 0f;

        /// <summary>Closed off: the door only opens for the player from inside and for agents.</summary>
        public bool IsLocked { get; private set; }

        /// <summary>The lock changed (argument: locked now).</summary>
        public event Action<bool> LockChanged;

        /// <summary>
        /// Any door starts to open (true) or has fallen shut (false) - for its sound (#3593). Not
        /// when a door is set open or shut at once (SetLocked immediately, the start of a level).
        /// </summary>
        public static event Action<Door, bool> Swung;

        #region Public Methods

        /// <summary>Whether someone at <paramref name="localPosition"/> (in the door's space) is inside: on its +Z side.</summary>
        public static bool IsInsideAt(Vector3 localPosition)
        {
            return localPosition.z > 0f;
        }

        /// <summary>
        /// Whether the door should be open: always while unlocked; while locked only for
        /// the player coming from inside, for an agent, or while someone still stands in
        /// the doorway of a door that is (partly) open.
        /// </summary>
        public static bool ShouldOpen(bool locked, bool playerInsideInDoorway, bool agentInDoorway, bool anyoneInDoorway, bool isOpen)
        {
            return !locked || playerInsideInDoorway || agentInDoorway || (isOpen && anyoneInDoorway);
        }

        /// <summary>
        /// What a step of the door from <paramref name="before"/> to <paramref name="after"/> open
        /// (0 shut .. 1 open) sounds like (#3593): true = it starts to open, false = it has fallen
        /// shut, null = nothing.
        /// </summary>
        public static bool? SwingSound(float before, float after)
        {
            if (before <= 0f && after > 0f)
            {
                return true;
            }

            if (before > 0f && after <= 0f)
            {
                return false;
            }

            return null;
        }

        /// <summary>
        /// Which way the leaves swing for someone opening from <paramref name="openerInside"/>:
        /// away from them - +1 towards the inside for someone outside, -1 for someone inside.
        /// </summary>
        public static float SwingSignFor(bool openerInside)
        {
            return openerInside ? -1f : 1f;
        }

        /// <summary>
        /// Locks (closes off) or unlocks (opens) the door. <paramref name="immediately"/> skips
        /// the swing - for the state at the start of a level.
        /// </summary>
        public void SetLocked(bool locked, bool immediately = false)
        {
            if (immediately)
            {
                m_Open = locked ? 0f : 1f;
                m_SwingSign = SwingSignFor(false);
                PlaceLeaves();
            }

            if (IsLocked == locked)
            {
                return;
            }

            IsLocked = locked;
            LockChanged?.Invoke(locked);
        }

        #endregion

        #region Unity Event Functions

        private void Awake()
        {
            m_ClosedRotations = new Quaternion[m_Leaves.Length];
            for (int i = 0; i < m_Leaves.Length; i++)
            {
                m_ClosedRotations[i] = m_Leaves[i] != null && m_Leaves[i].Hinge != null
                    ? m_Leaves[i].Hinge.localRotation
                    : Quaternion.identity;
            }

            IsLocked = m_StartLocked;
            if (!IsLocked)
            {
                // Open from the start, without swinging open in front of the player.
                m_Open = 1f;
                m_SwingSign = SwingSignFor(false);
                PlaceLeaves();
            }
        }

        private void Update()
        {
            ScanDoorway(out bool player, out bool playerInside, out bool agent, out bool agentInside);
            bool wantOpen = ShouldOpen(IsLocked, player && playerInside, agent, player || agent, m_Open > 0f);

            // Pick the swing direction only while closed - never flip a leaf mid-swing.
            if (wantOpen && m_Open <= 0f)
            {
                m_SwingSign = !IsLocked ? SwingSignFor(false)
                    : player && playerInside ? SwingSignFor(true)
                    : SwingSignFor(agentInside);
            }

            float before = m_Open;
            m_Open = Mathf.MoveTowards(m_Open, wantOpen ? 1f : 0f, Time.deltaTime / m_OpenDuration);
            PlaceLeaves();
            if (SwingSound(before, m_Open) is bool opening)
            {
                Swung?.Invoke(this, opening);
            }
        }

        private void Reset()
        {
            if (!TryGetComponent(out Unity.AI.Navigation.NavMeshModifier modifier))
            {
                modifier = gameObject.AddComponent<Unity.AI.Navigation.NavMeshModifier>();
            }

            modifier.ignoreFromBuild = true;
            modifier.applyToChildren = true;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = IsLocked ? new Color(1f, 0.35f, 0.25f, 0.8f) : new Color(0.3f, 1f, 0.5f, 0.8f);
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawWireCube(new Vector3(0f, m_Height * 0.5f, 0f), new Vector3(m_HalfWidth * 2f, m_Height, m_HalfDepth * 2f));
            Gizmos.DrawLine(Vector3.zero, Vector3.forward * m_HalfDepth);
        }

        #endregion

        #region Private Methods

        private void ScanDoorway(out bool player, out bool playerInside, out bool agent, out bool agentInside)
        {
            player = false;
            playerInside = false;
            agent = false;
            agentInside = false;

            Vector3 center = transform.TransformPoint(new Vector3(0f, m_Height * 0.5f, 0f));
            Vector3 halfExtents = new(m_HalfWidth, m_Height * 0.5f, m_HalfDepth);
            int count = Physics.OverlapBoxNonAlloc(center, halfExtents, m_Overlaps, transform.rotation, ~0, QueryTriggerInteraction.Collide);

            for (int i = 0; i < count; i++)
            {
                Collider hit = m_Overlaps[i];
                if (hit == null || hit.transform.IsChildOf(transform))
                {
                    continue;
                }

                if (hit is CharacterController || hit.GetComponentInParent<PlayerController>() != null)
                {
                    player = true;
                    playerInside = IsInsideAt(transform.InverseTransformPoint(hit.transform.position));
                }
                else if (m_OpenForAgents && hit.GetComponentInParent<NavMeshAgent>() is NavMeshAgent navAgent)
                {
                    if (!agent)
                    {
                        agentInside = IsInsideAt(transform.InverseTransformPoint(navAgent.transform.position));
                    }

                    agent = true;
                }
            }
        }

        private void PlaceLeaves()
        {
            float eased = Mathf.SmoothStep(0f, 1f, m_Open);
            for (int i = 0; i < m_Leaves.Length && i < m_ClosedRotations.Length; i++)
            {
                DoorLeaf leaf = m_Leaves[i];
                if (leaf != null && leaf.Hinge != null)
                {
                    leaf.Hinge.localRotation = m_ClosedRotations[i] * Quaternion.Euler(0f, leaf.OpenAngle * m_SwingSign * eased, 0f);
                }
            }
        }

        #endregion
    }
}
