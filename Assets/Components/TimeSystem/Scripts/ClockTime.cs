using System;
using UnityEngine;

namespace TimeSystem
{
    /**
     * A time of day on the game clock (hours and minutes, 00:00-23:59). Used for
     * everything that is set as a clock time in the inspector: when the clock starts,
     * when a time window opens and closes, sunrise and sunset.
     */
    [Serializable]
    public struct ClockTime : IEquatable<ClockTime>
    {
        public const int MinutesPerHour = 60;
        public const int MinutesPerDay = 24 * MinutesPerHour;

        [Tooltip("Hour of the day (0-23, game time).")]
        [SerializeField, Range(0, 23)]
        private int m_Hour;

        [Tooltip("Minute of the hour (0-59, game time).")]
        [SerializeField, Range(0, 59)]
        private int m_Minute;

        /// <summary>A time of day; values outside 00:00-23:59 wrap around (25:00 = 01:00).</summary>
        public ClockTime(int hour, int minute)
        {
            int total = Wrap(hour * MinutesPerHour + minute);
            m_Hour = total / MinutesPerHour;
            m_Minute = total % MinutesPerHour;
        }

        public int Hour => m_Hour;

        public int Minute => m_Minute;

        /// <summary>Minutes since midnight (0-1439).</summary>
        public int TotalMinutes => Wrap(m_Hour * MinutesPerHour + m_Minute);

        /// <summary>Hours since midnight as a fraction (07:45 = 7.75).</summary>
        public float TotalHours => TotalMinutes / (float)MinutesPerHour;

        /// <summary>The time of day <paramref name="minutes"/> after midnight; wraps around the day.</summary>
        public static ClockTime FromMinutes(int minutes)
        {
            return new ClockTime(0, minutes);
        }

        /// <summary>Minutes from <paramref name="from"/> forward to <paramref name="to"/> (0-1439), across midnight if needed.</summary>
        public static int MinutesBetween(ClockTime from, ClockTime to)
        {
            return Wrap(to.TotalMinutes - from.TotalMinutes);
        }

        /// <summary>Wraps any number of minutes into one day (0-1439), also negative ones.</summary>
        public static int Wrap(int minutes)
        {
            int wrapped = minutes % MinutesPerDay;
            return wrapped < 0 ? wrapped + MinutesPerDay : wrapped;
        }

        public bool Equals(ClockTime other)
        {
            return TotalMinutes == other.TotalMinutes;
        }

        public override bool Equals(object obj)
        {
            return obj is ClockTime other && Equals(other);
        }

        public override int GetHashCode()
        {
            return TotalMinutes;
        }

        public static bool operator ==(ClockTime a, ClockTime b) => a.Equals(b);

        public static bool operator !=(ClockTime a, ClockTime b) => !a.Equals(b);

        /// <summary>"08:00".</summary>
        public override string ToString()
        {
            return $"{Hour:00}:{Minute:00}";
        }
    }
}
