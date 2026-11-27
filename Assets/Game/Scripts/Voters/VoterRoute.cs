using System.Collections.Generic;
using UnityEngine;

namespace PoliticalShift.Voters
{
    /**
     * The walkways of the voters, as waypoint markers in the scene: voters keep to the
     * left wall in the direction they walk, so the ones coming in and the ones going out
     * never meet. Without the waypoints the NavMesh would send everybody straight down
     * the middle of the corridor.
     *
     * - EntranceToQueue: from the entrance along the left (north) side of the corridor,
     *   past the check-in desk, to the start of the passage behind the queue barrier.
     * - QueueToVoting: from the end of that passage through the left (west) half of the
     *   VOTING door into the polling room.
     * - VotingToExit: out through the right (east) half of the VOTING door and back along
     *   the south side of the corridor to the entrance.
     * - StreetToEntrance (#3563): from the sidewalk in front of the gate through the gate
     *   and along the north half of the entrance path to the entrance door - the way in of
     *   the voters who come along the sidewalk.
     * - ExitOutside: out through the left (south) half of the entrance door, along the south
     *   half of the entrance path and through the gate onto the sidewalk (#3563; before, round
     *   the corner of the building, #3502). From there each voter walks along the sidewalk to
     *   the end it came from (VoterSpawner street ends), out of sight of the building. The
     *   ones coming in use the north half and the queue outside, so the two never cross.
     *
     * ExitWalkway is the whole way out: VotingToExit followed by ExitOutside.
     *
     * Each list is the children of one marker object, in their order in the hierarchy,
     * so a walkway is changed in the scene by moving, adding or removing children.
     */
    public class VoterRoute : MonoBehaviour
    {
        [Tooltip("Parent of the waypoints from the entrance to the queue, in order.")]
        [SerializeField]
        private Transform m_EntranceToQueue;

        [Tooltip("Parent of the waypoints from the queue into the polling room, in order.")]
        [SerializeField]
        private Transform m_QueueToVoting;

        [Tooltip("Parent of the waypoints from the polling room back to the entrance, in order.")]
        [SerializeField]
        private Transform m_VotingToExit;

        [Tooltip("Parent of the waypoints from the entrance door outside to the sidewalk in front of the gate, in order.")]
        [SerializeField]
        private Transform m_ExitOutside;

        [Tooltip("Parent of the waypoints from the sidewalk in front of the gate to the entrance door outside, in order (#3563).")]
        [SerializeField]
        private Transform m_StreetToEntrance;

        public IReadOnlyList<Vector3> EntranceToQueue => PointsOf(m_EntranceToQueue);

        public IReadOnlyList<Vector3> QueueToVoting => PointsOf(m_QueueToVoting);

        public IReadOnlyList<Vector3> VotingToExit => PointsOf(m_VotingToExit);

        public IReadOnlyList<Vector3> ExitOutside => PointsOf(m_ExitOutside);

        public IReadOnlyList<Vector3> StreetToEntrance => PointsOf(m_StreetToEntrance);

        /// <summary>The whole way out of the building: VotingToExit, then ExitOutside.</summary>
        public IReadOnlyList<Vector3> ExitWalkway => Join(VotingToExit, ExitOutside);

        /// <summary>The waypoints of <paramref name="first"/> followed by those of <paramref name="second"/>.</summary>
        public static List<Vector3> Join(IReadOnlyList<Vector3> first, IReadOnlyList<Vector3> second)
        {
            var points = new List<Vector3>();
            if (first != null)
            {
                points.AddRange(first);
            }

            if (second != null)
            {
                points.AddRange(second);
            }

            return points;
        }

        /// <summary>
        /// Where a voter at <paramref name="from"/> joins <paramref name="route"/>: at the
        /// nearest waypoint, or at the one after it if the voter is already past it (closer
        /// to the next one than the nearest is). Only the horizontal distance counts.
        /// </summary>
        public static int StartIndex(Vector3 from, IReadOnlyList<Vector3> route)
        {
            if (route == null || route.Count == 0)
            {
                return 0;
            }

            int nearest = 0;
            float nearestDistance = float.MaxValue;
            for (int i = 0; i < route.Count; i++)
            {
                float distance = Flat(from, route[i]);
                if (distance < nearestDistance)
                {
                    nearestDistance = distance;
                    nearest = i;
                }
            }

            if (nearest + 1 < route.Count && Flat(from, route[nearest + 1]) <= Flat(route[nearest], route[nearest + 1]))
            {
                return nearest + 1;
            }

            return nearest;
        }

        /// <summary>Horizontal distance between two points.</summary>
        public static float Flat(Vector3 a, Vector3 b)
        {
            a.y = 0f;
            b.y = 0f;
            return Vector3.Distance(a, b);
        }

        private static List<Vector3> PointsOf(Transform parent)
        {
            var points = new List<Vector3>();
            if (parent == null)
            {
                return points;
            }

            foreach (Transform child in parent)
            {
                if (child.gameObject.activeSelf)
                {
                    points.Add(child.position);
                }
            }

            return points;
        }

        private void OnDrawGizmos()
        {
            DrawRoute(m_EntranceToQueue, new Color(0.2f, 0.9f, 0.3f));
            DrawRoute(m_QueueToVoting, new Color(0.2f, 0.6f, 1f));
            DrawRoute(m_VotingToExit, new Color(1f, 0.5f, 0.2f));
            DrawRoute(m_ExitOutside, new Color(1f, 0.25f, 0.2f));
            DrawRoute(m_StreetToEntrance, new Color(0.6f, 1f, 0.4f));
        }

        private static void DrawRoute(Transform parent, Color color)
        {
            List<Vector3> points = PointsOf(parent);
            Gizmos.color = color;
            for (int i = 0; i < points.Count; i++)
            {
                Gizmos.DrawSphere(points[i] + Vector3.up * 0.05f, 0.12f);
                if (i > 0)
                {
                    Gizmos.DrawLine(points[i - 1] + Vector3.up * 0.05f, points[i] + Vector3.up * 0.05f);
                }
            }
        }
    }
}
