using System.Collections;
using PoliticalShift.Characters;
using UnityEngine;
using UnityEngine.AI;

namespace PoliticalShift.Voters
{
    /**
     * The shove of a humanoid voter (#3496): both arms thrust forward towards the player
     * (HumanActions.PlayPush) with a small step forward, at the moment VoterShove pushes
     * the player away. Replaces the leaning of VoterShoveGesture; a voter without a
     * skeleton still leans. VoterNpc.Create adds it to humanoid voters, VoterShove then
     * finds it as its gesture.
     */
    public class HumanShoveGesture : VoterShoveGesture
    {
        /// <summary>How long the arms stay forward (s).</summary>
        public const float PushSeconds = 0.45f;

        /// <summary>The step forward with the shove (m) and how long it takes (s).</summary>
        public const float StepDistance = 0.15f;
        public const float StepSeconds = 0.15f;

        private Coroutine m_Step;

        public override void Play(Vector3 towardsPlayer)
        {
            HumanActions actions = GetComponentInChildren<HumanActions>();
            if (actions == null)
            {
                base.Play(towardsPlayer);
                return;
            }

            actions.PlayPush(PushSeconds);
            Vector3 step = Vector3.ProjectOnPlane(towardsPlayer, Vector3.up);
            if (step.sqrMagnitude < 1e-6f || !TryGetComponent(out NavMeshAgent agent))
            {
                return;
            }

            if (m_Step != null)
            {
                StopCoroutine(m_Step);
            }

            m_Step = StartCoroutine(StepRoutine(agent, step.normalized));
        }

        private IEnumerator StepRoutine(NavMeshAgent agent, Vector3 direction)
        {
            float done = 0f;
            while (done < StepSeconds && agent != null)
            {
                float dt = Mathf.Min(Time.deltaTime, StepSeconds - done);
                done += dt;
                if (agent.enabled && agent.isOnNavMesh)
                {
                    // Move keeps the voter on the NavMesh.
                    agent.Move(direction * (StepDistance / StepSeconds * dt));
                }

                yield return null;
            }

            m_Step = null;
        }
    }
}
