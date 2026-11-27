using System;

namespace TimeSystem
{
    /**
     * A TimeWindow that follows a running clock: knows whether it is open right now
     * and says so when it opens or closes. Each system owns the windows it cares about
     * (opening hours, a shift, ...), so windows of different systems may overlap or
     * move independently.
     *
     * The window can be changed while the run goes on (SetWindow, e.g. an upgrade that
     * keeps the polling station open longer); the base value in the settings asset
     * stays as it is. If the change opens or closes the window at the current time,
     * Opened / Closed come right away.
     *
     * Plain C#: Attach(GameClock) keeps it in step with a clock (every minute, and on
     * Restart); without a clock, Evaluate drives it - that is what the tests do.
     */
    public class ScheduledWindow
    {
        private GameClock m_Clock;
        private float m_LastElapsed;

        public ScheduledWindow(string name, TimeWindow window, ClockTime runStart)
        {
            Name = name ?? string.Empty;
            Window = window;
            RunStart = runStart;
        }

        /// <summary>For logs and debugging.</summary>
        public string Name { get; }

        /// <summary>The window as it is now (may differ from the asset after SetWindow).</summary>
        public TimeWindow Window { get; private set; }

        /// <summary>Time of day the run started at; the window is resolved onto that run.</summary>
        public ClockTime RunStart { get; private set; }

        /// <summary>Game minutes since the start of the run when the window opens.</summary>
        public int StartMinute => Window.StartOnRun(RunStart);

        /// <summary>Game minutes since the start of the run when the window closes.</summary>
        public int EndMinute => Window.EndOnRun(RunStart);

        public bool IsOpen { get; private set; }

        /// <summary>The window has not opened yet in this run (it is still ahead).</summary>
        public bool IsUpcoming => !Window.IsEmpty && CurrentElapsed < StartMinute;

        /// <summary>The window opened.</summary>
        public event Action<ScheduledWindow> Opened;

        /// <summary>The window closed.</summary>
        public event Action<ScheduledWindow> Closed;

        /// <summary>SetWindow or Reset changed the times (Opened / Closed follow if the state changed too).</summary>
        public event Action<ScheduledWindow> WindowChanged;

        #region Public Methods

        /// <summary>Whether the window is open at <paramref name="elapsedMinutes"/> of the run, without changing anything.</summary>
        public bool IsOpenAt(float elapsedMinutes)
        {
            return Window.IsOpenAt(RunStart, elapsedMinutes);
        }

        /// <summary>Brings IsOpen up to date for <paramref name="elapsedMinutes"/> of the run; raises Opened / Closed on a change.</summary>
        public void Evaluate(float elapsedMinutes)
        {
            m_LastElapsed = elapsedMinutes;
            bool open = IsOpenAt(elapsedMinutes);
            if (open == IsOpen)
            {
                return;
            }

            IsOpen = open;
            if (open)
            {
                Opened?.Invoke(this);
            }
            else
            {
                Closed?.Invoke(this);
            }
        }

        /// <summary>
        /// Changes the window during the run (e.g. an upgrade). The current time comes
        /// from the attached clock, else from the last Evaluate.
        /// </summary>
        public void SetWindow(TimeWindow window)
        {
            Window = window;
            WindowChanged?.Invoke(this);
            Evaluate(CurrentElapsed);
        }

        /// <summary>Back to <paramref name="window"/> for a new run that started at <paramref name="runStart"/>.</summary>
        public void Reset(TimeWindow window, ClockTime runStart)
        {
            Window = window;
            RunStart = runStart;
            WindowChanged?.Invoke(this);
            Evaluate(m_Clock != null ? m_Clock.ElapsedMinutes : 0f);
        }

        /// <summary>
        /// Follows <paramref name="clock"/> from now on: checked every game minute, and on
        /// a Restart against the start time of the clock's config. Replaces an earlier clock.
        /// </summary>
        public void Attach(GameClock clock)
        {
            Detach();
            m_Clock = clock;
            if (m_Clock == null)
            {
                return;
            }

            m_Clock.MinuteChanged += OnMinuteChanged;
            m_Clock.Restarted += OnRestarted;
            RunStart = m_Clock.Config.StartTime;
            Evaluate(m_Clock.ElapsedMinutes);
        }

        public void Detach()
        {
            if (m_Clock == null)
            {
                return;
            }

            m_Clock.MinuteChanged -= OnMinuteChanged;
            m_Clock.Restarted -= OnRestarted;
            m_Clock = null;
        }

        public override string ToString()
        {
            return $"{Name} {Window} ({(IsOpen ? "open" : "closed")})";
        }

        #endregion

        #region Private Methods

        private float CurrentElapsed => m_Clock != null ? m_Clock.ElapsedMinutes : m_LastElapsed;

        private void OnMinuteChanged(int minute)
        {
            Evaluate(minute);
        }

        private void OnRestarted()
        {
            RunStart = m_Clock.Config.StartTime;
            Evaluate(0f);
        }

        #endregion
    }
}
