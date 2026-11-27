using TimeSystem;
using UnityEngine;

namespace PoliticalShift.ShiftScreens
{
    /**
     * Watches the opening hours and puts the shift screens up: the day screen when the polling
     * station opens, the halftime screen when it closes (ShiftScreen). Nothing else decides when
     * they come - the windows do (ElectionSchedule.Voting), so an upgrade that moves the opening
     * hour moves the screen with it.
     *
     * The GameManager creates one of these with the HUD; it lives as long as the level does.
     */
    public sealed class ShiftScreenCue : MonoBehaviour
    {
        private ElectionSchedule m_Schedule;
        private ShiftScreen m_Screen;

        #region Unity Event Functions

        private void Start()
        {
            GameManager manager = GameManager.Instance;
            if (manager == null)
            {
                return;
            }

            m_Schedule = manager.Schedule;
            m_Schedule.Voting.Opened += OnVotingOpened;
            m_Schedule.Voting.Closed += OnVotingClosed;

            // The day usually starts with the station already open - the window opened before
            // anything could listen, so Opened will not come. Only at the very beginning of the
            // run, so loading into a running day does not put the screen up again.
            GameClock clock = m_Schedule.Clock;
            float elapsed = clock != null ? clock.ElapsedMinutes : 0f;
            if (m_Schedule.Voting.IsOpen && elapsed <= m_Schedule.Voting.StartMinute + 1f)
            {
                Show(ShiftMoment.DayStart);
            }
        }

        private void OnDestroy()
        {
            if (m_Schedule == null)
            {
                return;
            }

            m_Schedule.Voting.Opened -= OnVotingOpened;
            m_Schedule.Voting.Closed -= OnVotingClosed;
        }

        #endregion

        private void OnVotingOpened(ScheduledWindow window)
        {
            Show(ShiftMoment.DayStart);
        }

        private void OnVotingClosed(ScheduledWindow window)
        {
            // Every postal ballot in before the standing is read: the headline has to be the number
            // the night really starts from (#3620), not one the rest of the pile changes a frame later.
            PoliticalShift.Counting.CountingCentre centre = PoliticalShift.Counting.CountingCentre.Instance;
            if (centre != null)
            {
                centre.CompletePostalVotes();
            }

            Show(ShiftMoment.Halftime);
        }

        /// <summary>One screen at a time; a second cue while one is up is dropped.</summary>
        private void Show(ShiftMoment moment)
        {
            if (m_Screen != null)
            {
                return;
            }

            m_Screen = new GameObject("Shift Screen").AddComponent<ShiftScreen>();
            m_Screen.Closed += OnClosed;
            m_Screen.Show(moment);
        }

        private void OnClosed()
        {
            m_Screen = null;
        }
    }
}
