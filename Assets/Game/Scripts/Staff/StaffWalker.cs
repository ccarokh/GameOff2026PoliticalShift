using System;
using System.Collections.Generic;
using UnityEngine;

namespace PoliticalShift.Staff
{
    /**
     * Walks a member of the staff (a helper, the post guard, #3568) along a row of points: at
     * an even pace, turning smoothly into the way it goes, straight from one point to the
     * next - the points are laid so that nothing stands in between (the voters' walkways, a
     * round in the corridor). No NavMesh: the staff were part of the NavMesh build, standing
     * where they stand.
     *
     * While it walks it is in Walking, so the automatic entrance door opens for it like for a
     * voter (AutomaticDoor) and the voting room door does not lock it in (DoorSchedule). The
     * walk cycle of its avatar follows from how fast it moves (HumanLocomotion measures it).
     * Runs on scaled time, so it holds still in the pause.
     */
    public class StaffWalker : MonoBehaviour
    {
        /// <summary>How fast it turns into the way it walks (per second).</summary>
        private const float TurnRate = 8f;

        /// <summary>A point counts as reached this close (m).</summary>
        private const float Reach = 0.05f;

        private static readonly List<StaffWalker> s_Walking = new();

        private readonly List<Vector3> m_Points = new();
        private float m_Speed = 1.2f;
        private Action m_Done;

        /// <summary>The staff walking right now.</summary>
        public static IReadOnlyList<StaffWalker> Walking => s_Walking;

        public bool IsWalking => m_Points.Count > 0;

        /// <summary>The point it walks to next (its own position when it stands).</summary>
        public Vector3 NextPoint => m_Points.Count > 0 ? m_Points[0] : transform.position;

        /// <summary>
        /// Walks through <paramref name="points"/> at <paramref name="speed"/> m/s and calls
        /// <paramref name="done"/> at the last one. A walk under way is replaced.
        /// </summary>
        public void Walk(IEnumerable<Vector3> points, float speed, Action done = null)
        {
            m_Points.Clear();
            if (points != null)
            {
                m_Points.AddRange(points);
            }

            m_Speed = Mathf.Max(0.1f, speed);
            m_Done = done;
            if (m_Points.Count == 0)
            {
                Finish();
                return;
            }

            if (!s_Walking.Contains(this))
            {
                s_Walking.Add(this);
            }
        }

        /// <summary>Stops where it is (without calling the walk's done).</summary>
        public void Stop()
        {
            m_Points.Clear();
            m_Done = null;
            s_Walking.Remove(this);
        }

        private void Update()
        {
            if (m_Points.Count == 0)
            {
                return;
            }

            Vector3 target = m_Points[0];
            target.y = transform.position.y;
            Vector3 to = target - transform.position;
            float step = m_Speed * Time.deltaTime;
            if (to.magnitude <= Mathf.Max(step, Reach))
            {
                transform.position = target;
                m_Points.RemoveAt(0);
                if (m_Points.Count == 0)
                {
                    Finish();
                }

                return;
            }

            transform.position += to.normalized * step;
            Vector3 flat = new(to.x, 0f, to.z);
            if (flat.sqrMagnitude > 1e-6f)
            {
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(flat), TurnRate * Time.deltaTime);
            }
        }

        private void OnDisable()
        {
            s_Walking.Remove(this);
        }

        private void Finish()
        {
            s_Walking.Remove(this);
            Action done = m_Done;
            m_Done = null;
            done?.Invoke();
        }
    }
}
