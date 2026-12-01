using System;
using UnityEngine;

namespace PoliticalShift.Voters
{
    /// <summary>Which leaves of an <see cref="AutomaticDoor"/> should be open.</summary>
    [Flags]
    public enum DoorSides
    {
        None = 0,
        Left = 1,
        Right = 2,
        Both = Left | Right,
    }

    /**
     * A sliding glass door with two leaves that opens for voters (VoterNpc) - and for the
     * staff walking out (StaffWalker, #3568). A voter in
     * the trigger area opens the leaf on the side it walks on; walking near the middle
     * (closer than Clearance) opens both, so no voter walks through a closed leaf.
     * Voters on both sides open both. A leaf closes again once no voter is left on its
     * side of the trigger area. It works the same way in and out.
     *
     * "Left" and "right" are just names for the two leaves: the door's lateral axis runs
     * from the left leaf to the right one, and each leaf slides away from the middle
     * along it. A leaf can be made of several parts (glass, handle) that move together.
     *
     * It never opens for the player: the player is locked in the building. An
     * invisible barrier in the doorway (a plain, non-trigger collider) keeps the
     * player inside even while the door is open; voters pass it, because their
     * NavMeshAgent doesn't collide with physics colliders and the NavMesh ignores the
     * whole door (NavMeshModifier on it).
     *
     * The trigger area is a box around the middle between the leaves (HalfWidth along
     * the door, HalfDepth out to both sides, drawn as a gizmo). It is checked against the
     * voters' positions every frame rather than with a physics trigger, because voters
     * have no Rigidbody.
     *
     * The moving parts must not be batching static, or they would stay where they were
     * drawn at the start. The door moves in scaled time, so it holds still in the pause.
     */
    public class AutomaticDoor : MonoBehaviour
    {
        [Tooltip("Parts of the left leaf (glass, handle). They slide away from the right leaf.")]
        [SerializeField]
        private Transform[] m_LeftLeaf = Array.Empty<Transform>();

        [Tooltip("Parts of the right leaf (glass, handle). They slide away from the left leaf.")]
        [SerializeField]
        private Transform[] m_RightLeaf = Array.Empty<Transform>();

        [Tooltip("How far each leaf slides open (m).")]
        [SerializeField, Min(0f)]
        private float m_SlideDistance = 0.9f;

        [Tooltip("Seconds from closed to fully open.")]
        [SerializeField, Min(0.01f)]
        private float m_OpenDuration = 0.5f;

        [Header("Trigger area")]
        [Tooltip("Half the width of the trigger area along the door, from the middle between the leaves (m).")]
        [SerializeField, Min(0f)]
        private float m_HalfWidth = 1.5f;

        [Tooltip("How far the trigger area reaches out on both sides of the door (m).")]
        [SerializeField, Min(0f)]
        private float m_HalfDepth = 3f;

        [Tooltip("A voter closer than this to the middle opens both leaves (m) - about a voter's radius.")]
        [SerializeField, Min(0f)]
        private float m_Clearance = 0.35f;

        private Vector3[] m_LeftClosed = Array.Empty<Vector3>();
        private Vector3[] m_RightClosed = Array.Empty<Vector3>();
        private Vector3 m_Center;
        private Vector3 m_Lateral = Vector3.forward;
        private Vector3 m_Normal = Vector3.right;
        private float m_LeftOpen;
        private DoorSides m_Wanted;
        private float m_RightOpen;

        /// <summary>How far each leaf is open, 0 (closed) to 1 (open).</summary>
        public float LeftOpen => m_LeftOpen;

        public float RightOpen => m_RightOpen;

        #region Public Methods

        /// <summary>
        /// The leaves someone at <paramref name="lateral"/> (along the door, from the middle,
        /// negative = left) and <paramref name="depth"/> (distance in front of or behind the
        /// door) opens: none outside the trigger area, both closer than
        /// <paramref name="clearance"/> to the middle, otherwise the leaf on its side.
        /// </summary>
        public static DoorSides SidesFor(float lateral, float depth, float halfWidth, float halfDepth, float clearance)
        {
            if (Mathf.Abs(lateral) > halfWidth || Mathf.Abs(depth) > halfDepth)
            {
                return DoorSides.None;
            }

            DoorSides sides = DoorSides.None;
            if (lateral - clearance <= 0f)
            {
                sides |= DoorSides.Left;
            }

            if (lateral + clearance >= 0f)
            {
                sides |= DoorSides.Right;
            }

            return sides;
        }

        /// <summary>The leaves opened by someone at <paramref name="position"/> (world space).</summary>
        public DoorSides SidesFor(Vector3 position)
        {
            Vector3 offset = position - m_Center;
            return SidesFor(Vector3.Dot(offset, m_Lateral), Vector3.Dot(offset, m_Normal), m_HalfWidth, m_HalfDepth, m_Clearance);
        }

        #endregion

        #region Unity Event Functions

        private void Awake()
        {
            m_LeftClosed = PositionsOf(m_LeftLeaf);
            m_RightClosed = PositionsOf(m_RightLeaf);

            Vector3 left = Average(m_LeftClosed);
            Vector3 right = Average(m_RightClosed);
            m_Center = (left + right) * 0.5f;

            Vector3 lateral = Vector3.ProjectOnPlane(right - left, Vector3.up);
            if (lateral.sqrMagnitude > 1e-6f)
            {
                m_Lateral = lateral.normalized;
            }

            m_Normal = Vector3.Cross(Vector3.up, m_Lateral);
        }

        private void Update()
        {
            DoorSides wanted = DoorSides.None;
            foreach (VoterNpc voter in VoterNpc.Active)
            {
                wanted |= SidesFor(voter.transform.position);
            }

            // The staff on their way home open it as well (#3568).
            foreach (PoliticalShift.Staff.StaffWalker walker in PoliticalShift.Staff.StaffWalker.Walking)
            {
                wanted |= SidesFor(walker.transform.position);
            }

            // It slides open or shut: the motor and the air of it, at the door (#3593).
            (bool opens, bool closes) = SoundsFor(m_Wanted, wanted, m_LeftOpen, m_RightOpen);
            m_Wanted = wanted;
            if (opens)
            {
                PoliticalShift.Sounds.Sfx.Play(PoliticalShift.Sounds.SfxSound.DoorOpen, m_Center);
            }

            if (closes)
            {
                PoliticalShift.Sounds.Sfx.Play(PoliticalShift.Sounds.SfxSound.DoorClose, m_Center);
            }

            Slide(wanted, Time.deltaTime);
        }

        /// <summary>
        /// Slides the leaves <paramref name="seconds"/> further towards <paramref name="wanted"/>,
        /// without a sound - also for the extras of the main menu's live backdrop (#3652), which
        /// open it while the door itself sleeps, and shut it again (None, a long time) before
        /// the level starts.
        /// </summary>
        public void Slide(DoorSides wanted, float seconds)
        {
            float step = Mathf.Max(0f, seconds) / m_OpenDuration;
            m_LeftOpen = Mathf.MoveTowards(m_LeftOpen, (wanted & DoorSides.Left) != 0 ? 1f : 0f, step);
            m_RightOpen = Mathf.MoveTowards(m_RightOpen, (wanted & DoorSides.Right) != 0 ? 1f : 0f, step);

            Place(m_LeftLeaf, m_LeftClosed, -m_Lateral * (m_SlideDistance * Mathf.SmoothStep(0f, 1f, m_LeftOpen)));
            Place(m_RightLeaf, m_RightClosed, m_Lateral * (m_SlideDistance * Mathf.SmoothStep(0f, 1f, m_RightOpen)));
        }

        /// <summary>The middle between the closed leaves (#3652) - also before Awake.</summary>
        public Vector3 Center => m_LeftClosed.Length > 0
            ? m_Center
            : (Average(PositionsOf(m_LeftLeaf)) + Average(PositionsOf(m_RightLeaf))) * 0.5f;

        /// <summary>
        /// Which sounds a change of the leaves the door wants from <paramref name="before"/> to
        /// <paramref name="now"/> makes (#3593): a leaf that starts to open (and isn't open yet),
        /// a leaf that starts to close (and isn't shut yet). Both leaves at once are one sound.
        /// </summary>
        public static (bool opens, bool closes) SoundsFor(DoorSides before, DoorSides now, float leftOpen, float rightOpen)
        {
            DoorSides started = now & ~before;
            DoorSides stopped = before & ~now;
            bool opens = ((started & DoorSides.Left) != 0 && leftOpen < 1f) || ((started & DoorSides.Right) != 0 && rightOpen < 1f);
            bool closes = ((stopped & DoorSides.Left) != 0 && leftOpen > 0f) || ((stopped & DoorSides.Right) != 0 && rightOpen > 0f);
            return (opens, closes);
        }

        private void OnDrawGizmosSelected()
        {
            Vector3 center = Application.isPlaying ? m_Center : Average(PositionsOf(m_LeftLeaf)) * 0.5f + Average(PositionsOf(m_RightLeaf)) * 0.5f;
            Vector3 lateral = m_Lateral;
            if (!Application.isPlaying)
            {
                Vector3 axis = Vector3.ProjectOnPlane(Average(PositionsOf(m_RightLeaf)) - Average(PositionsOf(m_LeftLeaf)), Vector3.up);
                lateral = axis.sqrMagnitude > 1e-6f ? axis.normalized : Vector3.forward;
            }

            Gizmos.color = new Color(0.2f, 0.8f, 1f, 0.8f);
            Gizmos.matrix = Matrix4x4.TRS(new Vector3(center.x, 0f, center.z), Quaternion.LookRotation(lateral), Vector3.one);
            Gizmos.DrawWireCube(new Vector3(0f, 1f, 0f), new Vector3(m_HalfDepth * 2f, 2f, m_HalfWidth * 2f));
            Gizmos.DrawLine(new Vector3(0f, 0.05f, -m_Clearance), new Vector3(0f, 0.05f, m_Clearance));
        }

        #endregion

        #region Private Methods

        private static Vector3[] PositionsOf(Transform[] parts)
        {
            var positions = new Vector3[parts.Length];
            for (int i = 0; i < parts.Length; i++)
            {
                positions[i] = parts[i] != null ? parts[i].position : Vector3.zero;
            }

            return positions;
        }

        private static Vector3 Average(Vector3[] positions)
        {
            if (positions.Length == 0)
            {
                return Vector3.zero;
            }

            Vector3 sum = Vector3.zero;
            foreach (Vector3 position in positions)
            {
                sum += position;
            }

            return sum / positions.Length;
        }

        private static void Place(Transform[] parts, Vector3[] closed, Vector3 offset)
        {
            for (int i = 0; i < parts.Length && i < closed.Length; i++)
            {
                if (parts[i] != null)
                {
                    parts[i].position = closed[i] + offset;
                }
            }
        }

        #endregion
    }
}
