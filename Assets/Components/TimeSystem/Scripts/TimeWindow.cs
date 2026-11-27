using System;
using UnityEngine;

namespace TimeSystem
{
    /**
     * A span of time of day, e.g. 08:00-20:00 or 20:00-06:00 (across midnight). Plain
     * data, set in the inspector.
     *
     * A window is resolved onto the timeline of a run (game minutes since its start):
     * it opens at the first time its start comes round after the run started and stays
     * open until its end. So every window is open at most once per run - with the run
     * starting at 08:00, a window 08:00-20:00 does not open again the next morning,
     * even if the run goes on past 08:00.
     *
     * The end belongs to the next span: 08:00-20:00 is open at 19:59 and closed at
     * 20:00. Start = end is an empty window (never open).
     */
    [Serializable]
    public struct TimeWindow : IEquatable<TimeWindow>
    {
        [Tooltip("Time of day the window opens (game time).")]
        [SerializeField]
        private ClockTime m_Start;

        [Tooltip("Time of day the window closes (game time). Earlier than the start = the next day.")]
        [SerializeField]
        private ClockTime m_End;

        public TimeWindow(ClockTime start, ClockTime end)
        {
            m_Start = start;
            m_End = end;
        }

        public ClockTime Start => m_Start;

        public ClockTime End => m_End;

        /// <summary>How long the window is open (game minutes, 0-1439).</summary>
        public int LengthMinutes => ClockTime.MinutesBetween(m_Start, m_End);

        public bool IsEmpty => LengthMinutes == 0;

        /// <summary>A window from full hour to full hour, e.g. FromHours(20, 6) = 20:00-06:00.</summary>
        public static TimeWindow FromHours(int startHour, int endHour)
        {
            return new TimeWindow(new ClockTime(startHour, 0), new ClockTime(endHour, 0));
        }

        /// <summary>When the window opens in a run that started at <paramref name="runStart"/> (game minutes since the start).</summary>
        public int StartOnRun(ClockTime runStart)
        {
            return ClockTime.MinutesBetween(runStart, m_Start);
        }

        /// <summary>When the window closes in a run that started at <paramref name="runStart"/> (game minutes since the start).</summary>
        public int EndOnRun(ClockTime runStart)
        {
            return StartOnRun(runStart) + LengthMinutes;
        }

        /// <summary>Whether the window is open <paramref name="elapsedMinutes"/> into a run that started at <paramref name="runStart"/>.</summary>
        public bool IsOpenAt(ClockTime runStart, float elapsedMinutes)
        {
            return !IsEmpty && elapsedMinutes >= StartOnRun(runStart) && elapsedMinutes < EndOnRun(runStart);
        }

        public bool Equals(TimeWindow other)
        {
            return m_Start == other.m_Start && m_End == other.m_End;
        }

        public override bool Equals(object obj)
        {
            return obj is TimeWindow other && Equals(other);
        }

        public override int GetHashCode()
        {
            return m_Start.TotalMinutes * ClockTime.MinutesPerDay + m_End.TotalMinutes;
        }

        /// <summary>"08:00-20:00".</summary>
        public override string ToString()
        {
            return $"{m_Start}-{m_End}";
        }
    }
}
