using System.Collections.Generic;
using TimeSystem;

namespace PoliticalShift.DebugTools
{
    /**
     * The rules of the clock debug keys (ClockDebugKeys, #3452) as plain C#, so they can
     * be tested in EditMode: where "jump to the next window change" goes, and the fast
     * speed toggle.
     */
    public static class ClockDebugRules
    {
        /// <summary>One press of the "an hour ahead" key, in game minutes.</summary>
        public const float HourMinutes = 60f;

        /// <summary>The clock speed of the fast toggle.</summary>
        public const float FastSpeed = 10f;

        /// <summary>
        /// The first of <paramref name="edges"/> (game minutes of the run) strictly after
        /// <paramref name="elapsedMinutes"/>; NaN if there is none (the day is over).
        /// </summary>
        public static float NextEdge(float elapsedMinutes, IEnumerable<float> edges)
        {
            float next = float.NaN;
            if (edges == null)
            {
                return next;
            }

            foreach (float edge in edges)
            {
                // Standing right on an edge (just jumped there): the next one, not this one again.
                if (edge > elapsedMinutes + 0.001f && (float.IsNaN(next) || edge < next))
                {
                    next = edge;
                }
            }

            return next;
        }

        /// <summary>
        /// The next moment a window of <paramref name="windows"/> opens or closes after
        /// <paramref name="elapsedMinutes"/>, or the end of the run (<paramref name="runEnd"/>)
        /// if that comes first. Empty windows don't count. NaN if nothing is left.
        /// </summary>
        public static float NextWindowChange(float elapsedMinutes, IEnumerable<ScheduledWindow> windows, float runEnd)
        {
            var edges = new List<float>();
            if (windows != null)
            {
                foreach (ScheduledWindow window in windows)
                {
                    if (window == null || window.Window.IsEmpty)
                    {
                        continue;
                    }

                    edges.Add(window.StartMinute);
                    edges.Add(window.EndMinute);
                }
            }

            if (!float.IsInfinity(runEnd) && !float.IsNaN(runEnd))
            {
                edges.Add(runEnd);
            }

            float next = NextEdge(elapsedMinutes, edges);
            return !float.IsNaN(next) && next > runEnd ? float.NaN : next;
        }

        /// <summary>Normal speed becomes fast, anything faster than normal back to normal.</summary>
        public static float ToggleSpeed(float speed)
        {
            return speed > 1f + 0.001f ? 1f : FastSpeed;
        }

        /// <summary>Whether the keys may act: a level is running (not the menu), not paused, the day not over.</summary>
        public static bool CanUse(bool inLevel, bool paused, bool clockFinished)
        {
            return inLevel && !paused && !clockFinished;
        }
    }
}
