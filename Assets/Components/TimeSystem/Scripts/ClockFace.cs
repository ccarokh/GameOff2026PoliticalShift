using UnityEngine;

namespace TimeSystem
{
    /**
     * Turns the hands of a clock in the scene (a tower clock, a wall clock) to the time of
     * the GameClock, on a 12-hour dial.
     *
     * Model the hands pointing at 12 and give the face normal pointing towards the
     * viewer (in the hands' parent space): the hands then turn clockwise as seen from the
     * front. Updates only when the game minute changes enough to move a hand.
     */
    public class ClockFace : MonoBehaviour
    {
        #region Constants

        private const float ClockSearchInterval = 1f;

        #endregion

        #region Serialized Fields

        [Tooltip("The clock the time comes from. Empty = the first one in the scene.")]
        [SerializeField]
        private GameClock m_Clock;

        [SerializeField]
        private Transform m_HourHand;

        [SerializeField]
        private Transform m_MinuteHand;

        [Tooltip("Normal of the face pointing towards the viewer, in the hands' parent space.")]
        [SerializeField]
        private Vector3 m_FaceNormal = Vector3.back;

        #endregion

        #region Private Fields

        private Quaternion m_HourRest;
        private Quaternion m_MinuteRest;
        private float m_ShownMinutes = -1f;
        private float m_NextClockSearch;

        #endregion

        #region Unity Lifecycle

        private void Awake()
        {
            if (m_HourHand != null)
                m_HourRest = m_HourHand.localRotation;
            if (m_MinuteHand != null)
                m_MinuteRest = m_MinuteHand.localRotation;
        }

        private void Update()
        {
            if (m_Clock == null)
            {
                if (Time.unscaledTime < m_NextClockSearch)
                    return;
                m_NextClockSearch = Time.unscaledTime + ClockSearchInterval;
                m_Clock = FindAnyObjectByType<GameClock>();
                if (m_Clock == null)
                    return;
            }

            float minutes = m_Clock.TimeOfDayMinutes;
            if (Mathf.Abs(minutes - m_ShownMinutes) < 0.5f)
                return;

            m_ShownMinutes = minutes;
            Show(minutes);
        }

        #endregion

        #region Public Methods

        /// <summary>Turns the hands to <paramref name="timeOfDayMinutes"/> (minutes since midnight).</summary>
        public void Show(float timeOfDayMinutes)
        {
            Vector2 angles = HandAngles(timeOfDayMinutes);
            if (m_HourHand != null)
                m_HourHand.localRotation = Quaternion.AngleAxis(angles.x, m_FaceNormal) * m_HourRest;
            if (m_MinuteHand != null)
                m_MinuteHand.localRotation = Quaternion.AngleAxis(angles.y, m_FaceNormal) * m_MinuteRest;
        }

        /// <summary>
        /// Clockwise angles from 12 in degrees: x = hour hand (12-hour dial, moves on with
        /// the minutes), y = minute hand.
        /// </summary>
        public static Vector2 HandAngles(float timeOfDayMinutes)
        {
            float minutes = Mathf.Repeat(timeOfDayMinutes, 12f * 60f);
            return new Vector2(minutes / 60f * 30f, Mathf.Repeat(minutes, 60f) * 6f);
        }

        #endregion
    }
}
