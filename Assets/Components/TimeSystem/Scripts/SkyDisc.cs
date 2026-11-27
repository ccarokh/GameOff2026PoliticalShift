using UnityEngine;

namespace TimeSystem
{
    /**
     * Keeps a disc in the sky where a directional light comes from - the moon of the
     * DayNightCycle's moon light, far away from a centre point and facing it. The disc is
     * only shown while the light shines.
     *
     * The disc's front is its local -Z (like Unity's Quad); it is turned to face the
     * centre. Give it a material without fog, otherwise the haze swallows it.
     */
    public class SkyDisc : MonoBehaviour
    {
        #region Serialized Fields

        [SerializeField]
        private Light m_Light;

        [Tooltip("Renderer of the disc, hidden while the light is off.")]
        [SerializeField]
        private Renderer m_Renderer;

        [Tooltip("Point the disc circles round, e.g. the middle of the level.")]
        [SerializeField]
        private Vector3 m_Center;

        [Tooltip("Distance from the centre. Keep it inside the camera's far plane.")]
        [SerializeField, Min(1f)]
        private float m_Distance = 600f;

        #endregion

        #region Unity Lifecycle

        private void LateUpdate()
        {
            bool shown = m_Light != null && m_Light.isActiveAndEnabled && m_Light.intensity > 0.001f;
            if (m_Renderer != null && m_Renderer.enabled != shown)
                m_Renderer.enabled = shown;
            if (!shown)
                return;

            Vector3 forward = m_Light.transform.forward;
            transform.SetPositionAndRotation(DiscPosition(m_Center, forward, m_Distance), Quaternion.LookRotation(-forward));
        }

        #endregion

        #region Public Methods

        /// <summary>Where the disc of a light shining along <paramref name="lightForward"/> stands.</summary>
        public static Vector3 DiscPosition(Vector3 center, Vector3 lightForward, float distance)
        {
            return center - lightForward.normalized * distance;
        }

        #endregion
    }
}
