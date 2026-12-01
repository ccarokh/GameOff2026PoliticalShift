using UnityEngine;

namespace PoliticalShift.Menus
{
    /**
     * One camera of the main menu's live backdrop in the game scene (#3636): where the feed
     * camera stands for the camera of the broadcast with the same caption (MainMenuController.Feed,
     * e.g. FeedCounting), how wide it sees and how it moves while it is on air - a slow pan
     * (the transform's yaw plus Pan, from -Pan/2 to +Pan/2) and a slow push forward.
     *
     * The anchor looks along its blue axis like a camera. Data only: it does nothing itself.
     */
    public class MenuFeedAnchor : MonoBehaviour
    {
        [Tooltip("Menu key of the caption of the feed it films, e.g. FeedCounting.")]
        [SerializeField]
        private string m_CaptionKey = string.Empty;

        [Tooltip("Vertical field of view (degrees).")]
        [SerializeField, Range(20f, 100f)]
        private float m_FieldOfView = 60f;

        [Tooltip("How far it turns while on air, left to right (degrees).")]
        [SerializeField, Range(0f, 40f)]
        private float m_Pan = 6f;

        [Tooltip("How far it moves forward while on air (metres).")]
        [SerializeField, Range(0f, 3f)]
        private float m_Push = 0.4f;

        public string CaptionKey => m_CaptionKey;

        public float FieldOfView => m_FieldOfView;

        public float Pan => m_Pan;

        public float Push => m_Push;

        /// <summary>
        /// The feed camera's pose <paramref name="progress"/> (0..1) through its time on air:
        /// eased, so it starts and stops softly.
        /// </summary>
        public void PoseAt(float progress, out Vector3 position, out Quaternion rotation)
        {
            Pose(transform.position, transform.rotation, m_Pan, m_Push, progress, out position, out rotation);
        }

        /// <summary>The rule of PoseAt for an anchor at <paramref name="origin"/> looking along <paramref name="look"/>.</summary>
        public static void Pose(Vector3 origin, Quaternion look, float pan, float push, float progress, out Vector3 position, out Quaternion rotation)
        {
            float p = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(progress));
            float yaw = Mathf.Lerp(-pan * 0.5f, pan * 0.5f, p);
            Vector3 forward = look * Vector3.forward;
            Vector3 flat = new Vector3(forward.x, 0f, forward.z);
            position = origin + (flat.sqrMagnitude > 1e-6f ? flat.normalized : Vector3.zero) * (push * p);
            rotation = Quaternion.AngleAxis(yaw, Vector3.up) * look;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.cyan;
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawFrustum(Vector3.zero, m_FieldOfView, 4f, 0.1f, 16f / 9f);
        }
    }
}
