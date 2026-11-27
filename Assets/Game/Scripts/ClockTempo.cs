using System.Collections.Generic;
using TimeSystem;
using UnityEngine;

namespace PoliticalShift
{
    /**
     * The one regulator of how fast the game clock runs (#3571), for everything that wants the
     * day to pass slower or faster without a jump in time: a can of cola's slow motion slows it,
     * the time-lapse after being caught (#3539) is meant to speed it up through the same door.
     * Each source sets its own factor; the clock runs at its base speed times all of them, and
     * goes back to the base when the last one is gone. Because the clock only turns slower or
     * faster, everything that hangs on it (hourly statistics, opening hours, the voters' flow)
     * stays consistent - and everything that runs on real time (the people walking, the guards'
     * rounds) runs on as usual.
     *
     * The base is the clock's speed from before the first factor (the debug fast-forward sets it
     * directly; while a factor is on it may be overwritten - it is a debug key).
     */
    public static class ClockTempo
    {
        private static readonly Dictionary<string, float> s_Factors = new();
        private static float s_Base = -1f;
        private static GameClock s_Clock;

        /// <summary>The product of <paramref name="factors"/> (none = 1; negatives count as 0).</summary>
        public static float Product(IEnumerable<float> factors)
        {
            float product = 1f;
            foreach (float factor in factors)
            {
                product *= Mathf.Max(0f, factor);
            }

            return product;
        }

        /// <summary>The factors on right now times each other (1 = normal speed).</summary>
        public static float Factor => Product(s_Factors.Values);

        /// <summary>
        /// Sets <paramref name="source"/>'s factor on <paramref name="clock"/> - 1 (or less than
        /// 0.0001 off it) removes it - and applies all factors.
        /// </summary>
        public static void Set(GameClock clock, string source, float factor)
        {
            if (clock == null || string.IsNullOrEmpty(source))
            {
                return;
            }

            if (s_Clock != clock)
            {
                // A new clock (a new level): factors of the old one don't carry over.
                s_Factors.Clear();
                s_Base = -1f;
                s_Clock = clock;
            }

            if (s_Factors.Count == 0)
            {
                s_Base = clock.Speed;
            }

            if (Mathf.Abs(factor - 1f) < 0.0001f)
            {
                s_Factors.Remove(source);
            }
            else
            {
                s_Factors[source] = factor;
            }

            clock.Speed = s_Base * Factor;
            if (s_Factors.Count == 0)
            {
                s_Base = -1f;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_Factors.Clear();
            s_Base = -1f;
            s_Clock = null;
        }
    }
}
