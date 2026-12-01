using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace PoliticalShift.Counting
{
    /**
     * The player's figure without collision while it sits at the counting table (#3703): the
     * helpers and the supervisor walk through it instead of bumping into it or shoving it off
     * its place. Begin switches it off, End puts back exactly what was there before - also
     * when Begin found it already off.
     *
     * Three things make the figure solid:
     * - the CharacterController for others (detectCollisions);
     * - the CharacterController's own Move every frame (gravity runs on while it sits), which
     *   pushes it out of any collider walking into it - Physics.IgnoreCollision against the
     *   colliders of the figures given to Begin;
     * - the NavMeshObstacle the voters' avoidance walks round (VoterSpawner.EnsurePlayerObstacle).
     *
     * Ray casts (the supervisor's eyes) still see the figure: none of the three touches queries.
     */
    public class PlayerPassThrough
    {
        private readonly List<Collider> m_Ignored = new();
        private CharacterController m_Controller;
        private bool m_DetectedBefore;
        private NavMeshObstacle m_Obstacle;
        private bool m_ObstacleBefore;

        /// <summary>The figure is without collision right now (between Begin and End).</summary>
        public bool IsActive { get; private set; }

        /// <summary>
        /// Takes the collision off <paramref name="player"/> (its CharacterController and
        /// NavMeshObstacle) against everything, and against the colliders of every figure in
        /// <paramref name="walkers"/> for its own movement too. A second Begin ends the first.
        /// </summary>
        public void Begin(Component player, IEnumerable<Component> walkers)
        {
            End();
            if (player == null)
            {
                return;
            }

            IsActive = true;
            if (player.TryGetComponent(out m_Controller))
            {
                m_DetectedBefore = m_Controller.detectCollisions;
                m_Controller.detectCollisions = false;
            }

            if (player.TryGetComponent(out m_Obstacle))
            {
                m_ObstacleBefore = m_Obstacle.enabled;
                m_Obstacle.enabled = false;
            }

            if (m_Controller == null || walkers == null)
            {
                return;
            }

            foreach (Component walker in walkers)
            {
                if (walker == null)
                {
                    continue;
                }

                foreach (Collider collider in walker.GetComponentsInChildren<Collider>())
                {
                    if (collider != m_Controller && collider.enabled && !collider.isTrigger
                        && !Physics.GetIgnoreCollision(m_Controller, collider))
                    {
                        Physics.IgnoreCollision(m_Controller, collider, true);
                        m_Ignored.Add(collider);
                    }
                }
            }
        }

        /// <summary>Gives the figure its collision back, as it was before Begin. Does nothing without Begin.</summary>
        public void End()
        {
            if (!IsActive)
            {
                return;
            }

            IsActive = false;
            if (m_Controller != null)
            {
                foreach (Collider collider in m_Ignored)
                {
                    if (collider != null)
                    {
                        Physics.IgnoreCollision(m_Controller, collider, false);
                    }
                }

                m_Controller.detectCollisions = m_DetectedBefore;
            }

            if (m_Obstacle != null)
            {
                m_Obstacle.enabled = m_ObstacleBefore;
            }

            m_Ignored.Clear();
            m_Controller = null;
            m_Obstacle = null;
        }
    }
}
