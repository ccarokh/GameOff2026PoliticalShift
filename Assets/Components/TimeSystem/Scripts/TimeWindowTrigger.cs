using UnityEngine;
using UnityEngine.Events;

namespace TimeSystem
{
    /**
     * Wires a time window to the scene without code: On Opened / On Closed fire when
     * the window opens or closes on the game clock - e.g. switch a sign, open a gate.
     * When it is enabled, the event of the current state fires once, so the scene
     * starts out right.
     *
     * The clock is the one assigned, else the first GameClock found (also one that
     * lives across scenes). The window can be changed at runtime through Window.
     */
    public class TimeWindowTrigger : MonoBehaviour
    {
        [Tooltip("The clock to follow. Empty = the first GameClock found.")]
        [SerializeField]
        private GameClock m_Clock;

        [Tooltip("When the window is open (game time).")]
        [SerializeField]
        private TimeWindow m_Window = TimeWindow.FromHours(8, 20);

        [SerializeField]
        private UnityEvent m_OnOpened = new();

        [SerializeField]
        private UnityEvent m_OnClosed = new();

        private ScheduledWindow m_Scheduled;

        /// <summary>The running window (null while disabled or without a clock).</summary>
        public ScheduledWindow Window => m_Scheduled;

        #region Unity Event Functions

        private void OnEnable()
        {
            if (m_Clock == null)
            {
                m_Clock = FindAnyObjectByType<GameClock>();
            }

            if (m_Clock == null)
            {
                Debug.LogWarning($"[{nameof(TimeWindowTrigger)}] No GameClock found - {name} does nothing.", this);
                return;
            }

            m_Scheduled = new ScheduledWindow(name, m_Window, m_Clock.Config.StartTime);
            m_Scheduled.Opened += OnOpened;
            m_Scheduled.Closed += OnClosed;
            m_Scheduled.Attach(m_Clock);

            if (m_Scheduled.IsOpen)
            {
                m_OnOpened.Invoke();
            }
            else
            {
                m_OnClosed.Invoke();
            }
        }

        private void OnDisable()
        {
            if (m_Scheduled == null)
            {
                return;
            }

            m_Scheduled.Detach();
            m_Scheduled.Opened -= OnOpened;
            m_Scheduled.Closed -= OnClosed;
            m_Scheduled = null;
        }

        #endregion

        #region Private Methods

        private void OnOpened(ScheduledWindow window)
        {
            m_OnOpened.Invoke();
        }

        private void OnClosed(ScheduledWindow window)
        {
            m_OnClosed.Invoke();
        }

        #endregion
    }
}
