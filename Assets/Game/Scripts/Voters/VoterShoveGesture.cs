using System.Collections;
using UnityEngine;

namespace PoliticalShift.Voters
{
    /**
     * The gesture of a shove (#3499): the voter's look (the "Visual" child of the
     * CharacterAppearance) leans briefly towards the player and straightens up again -
     * tipped about the feet, the root stays upright. A stand-in until the humanoid voters
     * (#3494, #3495) bring an animation: replace this component (Play is virtual) or
     * listen to VoterShove.Shoved. Added by VoterShove if the voter has none.
     */
    public class VoterShoveGesture : MonoBehaviour
    {
        [Tooltip("How far the voter leans towards the player (degrees).")]
        [SerializeField]
        private float m_LeanAngle = 16f;

        [Tooltip("Seconds for leaning in and straightening up again.")]
        [SerializeField, Min(0.05f)]
        private float m_Seconds = 0.35f;

        private Coroutine m_Running;

        /// <summary>Plays the gesture towards <paramref name="towardsPlayer"/> (world direction from the voter to the player).</summary>
        public virtual void Play(Vector3 towardsPlayer)
        {
            Transform visual = FindVisual();
            if (visual == null)
            {
                return;
            }

            Vector3 local = transform.InverseTransformDirection(towardsPlayer);
            local.y = 0f;
            if (local.sqrMagnitude < 1e-6f)
            {
                local = Vector3.forward;
            }

            // Tipping forward = rotating about the axis to the right of the direction.
            Vector3 axis = Vector3.Cross(Vector3.up, local.normalized);
            if (m_Running != null)
            {
                StopCoroutine(m_Running);
                visual.localRotation = Quaternion.identity;
            }

            m_Running = StartCoroutine(LeanRoutine(visual, axis));
        }

        private IEnumerator LeanRoutine(Transform visual, Vector3 axis)
        {
            float t = 0f;
            while (t < 1f && visual != null)
            {
                t = Mathf.Min(1f, t + Time.deltaTime / m_Seconds);
                visual.localRotation = Quaternion.AngleAxis(Mathf.Sin(t * Mathf.PI) * m_LeanAngle, axis);
                yield return null;
            }

            if (visual != null)
            {
                visual.localRotation = Quaternion.identity;
            }

            m_Running = null;
        }

        private Transform FindVisual()
        {
            // The voter's look sits in a child "Visual" (VoterNpc.FitBody); a knocked-out voter lies - never lean that.
            Transform visual = transform.Find("Visual");
            if (visual == null)
            {
                foreach (Transform child in GetComponentsInChildren<Transform>())
                {
                    if (child.name == "Visual")
                    {
                        visual = child;
                        break;
                    }
                }
            }

            return visual != null && visual.localRotation == Quaternion.identity ? visual : null;
        }
    }
}
