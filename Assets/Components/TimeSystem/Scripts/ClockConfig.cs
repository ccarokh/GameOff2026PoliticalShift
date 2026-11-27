using System;
using UnityEngine;

namespace TimeSystem
{
    /**
     * How the game clock runs: how long a game hour lasts in real time and at which
     * time of day a run starts. Plain data - the game puts it into its own settings
     * asset and hands it to the GameClock (GameClock.Configure).
     *
     * Elapsed time is always counted in game minutes since the start of the run; the
     * time of day follows from the start time and wraps around midnight.
     */
    [Serializable]
    public class ClockConfig
    {
        public const float DefaultRealSecondsPerGameHour = 30f;

        [Tooltip("How long one game hour lasts (seconds, real time). 30 = a 22-hour run takes 11 minutes.")]
        [SerializeField, Min(0.01f)]
        private float m_RealSecondsPerGameHour = DefaultRealSecondsPerGameHour;

        [Tooltip("Time of day the clock shows when a run starts (game time).")]
        [SerializeField]
        private ClockTime m_StartTime = new(8, 0);

        public ClockConfig()
        {
        }

        public ClockConfig(float realSecondsPerGameHour, ClockTime startTime)
        {
            m_RealSecondsPerGameHour = Mathf.Max(0.01f, realSecondsPerGameHour);
            m_StartTime = startTime;
        }

        /// <summary>Seconds of real time per game hour.</summary>
        public float RealSecondsPerGameHour => Mathf.Max(0.01f, m_RealSecondsPerGameHour);

        /// <summary>Time of day at the start of a run.</summary>
        public ClockTime StartTime => m_StartTime;

        /// <summary>Game minutes that pass per second of real time (2 at 30 s per hour).</summary>
        public float GameMinutesPerRealSecond => ClockTime.MinutesPerHour / RealSecondsPerGameHour;

        /// <summary>Real seconds that <paramref name="gameMinutes"/> take.</summary>
        public float ToRealSeconds(float gameMinutes)
        {
            return gameMinutes / GameMinutesPerRealSecond;
        }

        /// <summary>Game minutes that pass in <paramref name="realSeconds"/>.</summary>
        public float ToGameMinutes(float realSeconds)
        {
            return realSeconds * GameMinutesPerRealSecond;
        }

        /// <summary>Time of day (minutes since midnight, 0 to under 1440) after <paramref name="elapsedMinutes"/> of the run.</summary>
        public float TimeOfDayMinutes(float elapsedMinutes)
        {
            return Mathf.Repeat(m_StartTime.TotalMinutes + elapsedMinutes, ClockTime.MinutesPerDay);
        }

        /// <summary>
        /// Game minutes from the start of the run until <paramref name="time"/> is reached
        /// for the first time (0 for the start time itself, the next day for an earlier time).
        /// </summary>
        public int ElapsedUntil(ClockTime time)
        {
            return ClockTime.MinutesBetween(m_StartTime, time);
        }
    }
}
