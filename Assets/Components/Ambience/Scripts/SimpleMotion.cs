using UnityEngine;

namespace Ambience
{
    /**
     * Small looping motions for scenery, relative to the pose the object starts in:
     * - Spin turns round an axis at a constant speed (wind turbine rotors, a barber pole,
     *   clouds drifting on a parent in the middle of the level).
     * - Swing swings to and fro like a pendulum (a swing, a flag, a sign on a chain).
     * - Bob moves up and down along the axis (a balloon).
     *
     * Runs on scaled time, so it stops in the pause menu. With a visibility renderer it
     * only moves while that renderer is seen by any camera.
     */
    public class SimpleMotion : MonoBehaviour
    {
        public enum Mode
        {
            Spin,
            Swing,
            Bob,
        }

        #region Serialized Fields

        [SerializeField]
        private Mode m_Mode = Mode.Spin;

        [Tooltip("Axis in local space (rotation axis, or direction of the bob).")]
        [SerializeField]
        private Vector3 m_Axis = Vector3.up;

        [Tooltip("Spin: degrees per second.")]
        [SerializeField]
        private float m_Speed = 30f;

        [Tooltip("Swing: degrees to each side. Bob: metres to each side.")]
        [SerializeField]
        private float m_Amplitude = 15f;

        [Tooltip("Swing and Bob: seconds of one full swing.")]
        [SerializeField, Min(0.05f)]
        private float m_Period = 2f;

        [Tooltip("Shifts the motion, so neighbours do not move in sync (0..1).")]
        [SerializeField, Range(0f, 1f)]
        private float m_Phase;

        [Tooltip("Optional: only move while this renderer is visible.")]
        [SerializeField]
        private Renderer m_VisibilityRenderer;

        #endregion

        #region Private Fields

        private Quaternion m_StartRotation;

        /// <summary>
        /// How far of its amplitude a swing or a bob moves right now (0 = at rest in its start pose,
        /// 1 = as set up): something else can let it swing out (a swing nobody sits on any more).
        /// </summary>
        public float AmplitudeScale { get; set; } = 1f;

        /// <summary>Which motion it makes.</summary>
        public Mode Motion => m_Mode;
        private Vector3 m_StartPosition;
        private float m_Time;

        #endregion

        #region Unity Lifecycle

        private void Awake()
        {
            m_StartRotation = transform.localRotation;
            m_StartPosition = transform.localPosition;
        }

        private void Update()
        {
            m_Time += Time.deltaTime;
            if (m_VisibilityRenderer != null && !m_VisibilityRenderer.isVisible)
                return;

            switch (m_Mode)
            {
                case Mode.Spin:
                    transform.localRotation = m_StartRotation * Quaternion.AngleAxis(SpinAngle(m_Time, m_Speed, m_Phase), m_Axis);
                    break;
                case Mode.Swing:
                    transform.localRotation = m_StartRotation * Quaternion.AngleAxis(Oscillate(m_Time, m_Amplitude * AmplitudeScale, m_Period, m_Phase), m_Axis);
                    break;
                case Mode.Bob:
                    transform.localPosition = m_StartPosition + m_Axis.normalized * Oscillate(m_Time, m_Amplitude * AmplitudeScale, m_Period, m_Phase);
                    break;
            }
        }

        #endregion

        #region Public Methods

        /// <summary>Angle of a spin after <paramref name="time"/> seconds, 0..360.</summary>
        public static float SpinAngle(float time, float speed, float phase)
        {
            return Mathf.Repeat(time * speed + phase * 360f, 360f);
        }

        /// <summary>Value of a sine swing between -amplitude and +amplitude.</summary>
        public static float Oscillate(float time, float amplitude, float period, float phase)
        {
            if (period <= 0f)
                return 0f;
            return amplitude * Mathf.Sin((time / period + phase) * Mathf.PI * 2f);
        }

        #endregion
    }
}
