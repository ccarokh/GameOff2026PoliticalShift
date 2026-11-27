using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ambience
{
    /**
     * Drives an object along a path again and again, like a car or a train passing by:
     * from the first to the last point at a constant speed, facing where it goes, then a
     * pause and the next run from the start.
     *
     * The points are the children of a path object (in their order). While it pauses the
     * object can be hidden (renderers and lights off), so it never stands around at the
     * end of the road. Runs on scaled time, so traffic stops in the pause menu.
     */
    public class PathMover : MonoBehaviour
    {
        #region Serialized Fields

        [Tooltip("Parent whose children are the points of the path, in order.")]
        [SerializeField]
        private Transform m_Path;

        [Tooltip("Metres per second.")]
        [SerializeField, Min(0.1f)]
        private float m_Speed = 8f;

        [Tooltip("Seconds of rest between two runs (random between x and y).")]
        [SerializeField]
        private Vector2 m_Pause = new Vector2(4f, 12f);

        [Tooltip("Seconds before the first run.")]
        [SerializeField, Min(0f)]
        private float m_StartDelay;

        [Tooltip("Hide renderers and lights while resting.")]
        [SerializeField]
        private bool m_HideWhilePaused = true;

        [Tooltip("Gives the pauses. Different movers on one road should differ.")]
        [SerializeField]
        private int m_Seed = 1;

        #endregion

        #region Private Fields

        private readonly List<Vector3> m_Points = new List<Vector3>();
        private Renderer[] m_Renderers = Array.Empty<Renderer>();
        private Light[] m_Lights = Array.Empty<Light>();
        private System.Random m_Random;
        private float m_Length;
        private float m_Distance;
        private float m_Wait;
        private bool m_Visible = true;

        #endregion

        #region Properties

        /// <summary>Length of the path in metres.</summary>
        public float Length => m_Length;

        /// <summary>Whether the mover is on its way (not resting).</summary>
        public bool IsMoving => m_Wait <= 0f;

        #endregion

        #region Unity Lifecycle

        private void Awake()
        {
            m_Random = new System.Random(m_Seed);
            m_Renderers = GetComponentsInChildren<Renderer>(true);
            m_Lights = GetComponentsInChildren<Light>(true);
            CollectPoints();
        }

        private void OnEnable()
        {
            m_Distance = 0f;
            m_Wait = m_StartDelay;
            SetVisible(m_Wait <= 0f || !m_HideWhilePaused);
        }

        private void Update()
        {
            if (m_Points.Count < 2)
                return;

            if (m_Wait > 0f)
            {
                m_Wait -= Time.deltaTime;
                if (m_Wait > 0f)
                    return;
                m_Distance = 0f;
                SetVisible(true);
            }

            m_Distance += m_Speed * Time.deltaTime;
            if (m_Distance >= m_Length)
            {
                m_Distance = m_Length;
                m_Wait = Mathf.Lerp(m_Pause.x, m_Pause.y, (float)m_Random.NextDouble());
                if (m_HideWhilePaused)
                    SetVisible(false);
            }

            Vector3 position = PositionAt(m_Points, m_Distance, out Vector3 direction);
            if (direction.sqrMagnitude > 1e-6f)
                transform.SetPositionAndRotation(position, Quaternion.LookRotation(direction, Vector3.up));
            else
                transform.position = position;
        }

        #endregion

        #region Public Methods

        /// <summary>Reads the path's children again (after the path was changed).</summary>
        public void CollectPoints()
        {
            m_Points.Clear();
            if (m_Path != null)
            {
                foreach (Transform point in m_Path)
                    m_Points.Add(point.position);
            }

            m_Length = LengthOf(m_Points);
        }

        /// <summary>Length of the polyline through <paramref name="points"/>.</summary>
        public static float LengthOf(IReadOnlyList<Vector3> points)
        {
            float length = 0f;
            for (int i = 1; i < points.Count; i++)
                length += Vector3.Distance(points[i - 1], points[i]);
            return length;
        }

        /// <summary>
        /// The point <paramref name="distance"/> metres along the polyline (clamped to its
        /// ends) and the direction of the segment it lies on.
        /// </summary>
        public static Vector3 PositionAt(IReadOnlyList<Vector3> points, float distance, out Vector3 direction)
        {
            direction = Vector3.zero;
            if (points == null || points.Count == 0)
                return Vector3.zero;
            if (points.Count == 1)
                return points[0];

            float left = Mathf.Max(0f, distance);
            for (int i = 1; i < points.Count; i++)
            {
                Vector3 from = points[i - 1];
                Vector3 to = points[i];
                float segment = Vector3.Distance(from, to);
                if (segment <= 1e-6f)
                    continue;

                direction = (to - from) / segment;
                if (left <= segment || i == points.Count - 1)
                    return from + direction * Mathf.Min(left, segment);
                left -= segment;
            }

            return points[points.Count - 1];
        }

        #endregion

        #region Private Methods

        private void SetVisible(bool visible)
        {
            if (m_Visible == visible)
                return;
            m_Visible = visible;

            foreach (Renderer target in m_Renderers)
            {
                if (target != null)
                    target.enabled = visible;
            }

            foreach (Light target in m_Lights)
            {
                if (target != null)
                    target.enabled = visible;
            }
        }

        #endregion
    }
}
