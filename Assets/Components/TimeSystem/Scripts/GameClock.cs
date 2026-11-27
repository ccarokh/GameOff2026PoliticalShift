using System;
using UnityEngine;

namespace TimeSystem
{
    /**
     * The game clock: counts game minutes since the start of a run and derives the
     * time of day from them (ClockConfig: real seconds per game hour, start time).
     * It knows nothing about what the times mean - systems that care about a span of
     * the day hold their own ScheduledWindow and attach it to the clock.
     *
     * It runs with Time.deltaTime, so it stands still in the pause (Time.timeScale = 0)
     * and runs faster when the time scale goes up. Speed is an extra factor for debug
     * tools that leaves the config alone.
     *
     * Events:
     * - MinuteChanged for every whole game minute that passes - also when a large step
     *   (a long frame, fast forward, Advance) covers several minutes at once: none is
     *   skipped, they come in order.
     * - HourChanged whenever the time of day reaches a full hour.
     * - Finished once the end of the run (SetEnd) is reached; the clock stops there.
     * - Restarted after Restart.
     *
     * It does not start by itself unless Run On Start is set: whoever owns the run
     * (e.g. the GameManager) configures it and calls Restart.
     */
    public class GameClock : MonoBehaviour
    {
        [SerializeField]
        private ClockConfig m_Config = new();

        [Tooltip("Starts the clock from 0 when the object starts. Off = it waits for Restart / StartClock.")]
        [SerializeField]
        private bool m_RunOnStart;

        [Tooltip("Extra speed factor (1 = normal). Meant for debug tools; the config is not touched.")]
        [SerializeField, Min(0f)]
        private float m_Speed = 1f;

        private float m_Elapsed;
        private float m_End = float.PositiveInfinity;
        private bool m_Running;
        private bool m_Finished;
        private int m_Generation;

        public ClockConfig Config => m_Config;

        /// <summary>Game minutes since the start of the run.</summary>
        public float ElapsedMinutes => m_Elapsed;

        /// <summary>The run ends at this many game minutes; infinity = no end.</summary>
        public float EndMinute => m_End;

        public bool IsRunning => m_Running && !m_Finished;

        /// <summary>The end of the run was reached; the clock stays where it is until Restart.</summary>
        public bool IsFinished => m_Finished;

        public float Speed
        {
            get => m_Speed;
            set => m_Speed = Mathf.Max(0f, value);
        }

        /// <summary>Time of day in minutes since midnight, continuous (for smooth movement like the sun).</summary>
        public float TimeOfDayMinutes => m_Config.TimeOfDayMinutes(m_Elapsed);

        /// <summary>Time of day in hours since midnight, continuous (14:30 = 14.5).</summary>
        public float TimeOfDayHours => TimeOfDayMinutes / ClockTime.MinutesPerHour;

        /// <summary>Time of day, rounded down to the minute.</summary>
        public ClockTime TimeOfDay => ClockTime.FromMinutes(Mathf.FloorToInt(TimeOfDayMinutes));

        public int Hour => TimeOfDay.Hour;

        public int Minute => TimeOfDay.Minute;

        /// <summary>A whole game minute has passed; the argument is the elapsed minute of the run.</summary>
        public event Action<int> MinuteChanged;

        /// <summary>The time of day reached a full hour; the argument is the hour (0-23).</summary>
        public event Action<int> HourChanged;

        /// <summary>The end of the run was reached.</summary>
        public event Action Finished;

        /// <summary>The clock was set back to the start of a run.</summary>
        public event Action Restarted;

        #region Unity Event Functions

        private void Start()
        {
            if (m_RunOnStart)
            {
                Restart();
            }
        }

        private void Update()
        {
            if (IsRunning)
            {
                Advance(m_Config.ToGameMinutes(Time.deltaTime * m_Speed));
            }
        }

        #endregion

        #region Public Methods

        /// <summary>Uses another config from now on (e.g. the game's settings asset). Takes effect for the time of day at once.</summary>
        public void Configure(ClockConfig config)
        {
            m_Config = config ?? new ClockConfig();
        }

        /// <summary>Back to the start of a run (0 minutes, not finished) and running unless <paramref name="run"/> is false. Keeps the end.</summary>
        public void Restart(bool run = true)
        {
            m_Generation++;
            m_Elapsed = 0f;
            m_Finished = false;
            m_Running = run;
            Restarted?.Invoke();

            if (m_End <= 0f)
            {
                Finish();
            }
        }

        /// <summary>Lets the clock run (again). Does nothing once the run is finished.</summary>
        public void StartClock()
        {
            m_Running = true;
        }

        /// <summary>Holds the clock where it is, e.g. while the game waits for the player.</summary>
        public void StopClock()
        {
            m_Running = false;
        }

        /// <summary>
        /// Sets when the run ends (game minutes since the start). Reaching it raises
        /// Finished and stops the clock; an end that is already behind ends the run at once.
        /// </summary>
        public void SetEnd(float elapsedMinutes)
        {
            m_End = Mathf.Max(0f, elapsedMinutes);
            if (!m_Finished && m_Elapsed >= m_End)
            {
                Finish();
            }
        }

        /// <summary>The run has no end any more; the clock runs on until stopped.</summary>
        public void ClearEnd()
        {
            m_End = float.PositiveInfinity;
        }

        /// <summary>
        /// Moves the clock forward by <paramref name="gameMinutes"/>, raising the events of
        /// every whole minute and hour on the way, in order. Stops at the end of the run.
        /// Works while the clock is stopped as well (debug tools, tests).
        /// </summary>
        public void Advance(float gameMinutes)
        {
            if (m_Finished || gameMinutes <= 0f)
            {
                return;
            }

            int generation = m_Generation;
            float target = Mathf.Min(m_Elapsed + gameMinutes, m_End);
            int from = Mathf.FloorToInt(m_Elapsed);
            int to = Mathf.FloorToInt(target);

            for (int minute = from + 1; minute <= to && minute <= m_End; minute++)
            {
                m_Elapsed = minute;
                MinuteChanged?.Invoke(minute);

                int timeOfDay = ClockTime.Wrap(m_Config.StartTime.TotalMinutes + minute);
                if (generation == m_Generation && !m_Finished && timeOfDay % ClockTime.MinutesPerHour == 0)
                {
                    HourChanged?.Invoke(timeOfDay / ClockTime.MinutesPerHour);
                }

                // A listener restarted the clock or ended the run - stop here.
                if (generation != m_Generation || m_Finished)
                {
                    return;
                }
            }

            // A listener may have moved the end on the way.
            m_Elapsed = Mathf.Max(m_Elapsed, Mathf.Min(target, m_End));
            if (m_Elapsed >= m_End)
            {
                Finish();
            }
        }

        /// <summary>Moves the clock forward to <paramref name="elapsedMinutes"/> since the start (never back), like Advance.</summary>
        public void AdvanceTo(float elapsedMinutes)
        {
            Advance(elapsedMinutes - m_Elapsed);
        }

        #endregion

        #region Private Methods

        private void Finish()
        {
            m_Finished = true;
            m_Running = false;
            Finished?.Invoke();
        }

        #endregion
    }
}
