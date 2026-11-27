using System.Collections.Generic;
using UnityEngine;

namespace TimeSystem
{
    /**
     * Stops the game time while something needs the player's full attention, e.g. an
     * explanation card: Time.timeScale is 0 as long as any holder holds it, and goes back to
     * what it was before once the last one lets go. The game clock, the NPCs and everything
     * else that runs with Time.deltaTime stand still; UI that runs in real time keeps going.
     *
     * Set is meant to be called every frame with the current state - while held it puts the
     * time scale back to 0 should anything else (e.g. the pause menu closing) have changed it.
     */
    public static class TimeHold
    {
        private static readonly HashSet<object> s_Holders = new();
        private static float s_ScaleBefore = 1f;

        /// <summary>Somebody holds the time right now.</summary>
        public static bool IsHeld => s_Holders.Count > 0;

        /// <summary>Holds (<paramref name="hold"/> true) or releases the time for <paramref name="holder"/>.</summary>
        public static void Set(object holder, bool hold)
        {
            if (holder == null)
            {
                return;
            }

            if (hold)
            {
                if (s_Holders.Count == 0)
                {
                    s_ScaleBefore = Time.timeScale > 0f ? Time.timeScale : 1f;
                }

                s_Holders.Add(holder);
                Time.timeScale = 0f;
                return;
            }

            if (s_Holders.Remove(holder) && s_Holders.Count == 0)
            {
                Time.timeScale = s_ScaleBefore;
            }
        }

        /// <summary>Lets go of everything (e.g. when the scene ends).</summary>
        public static void ReleaseAll()
        {
            if (s_Holders.Count == 0)
            {
                return;
            }

            s_Holders.Clear();
            Time.timeScale = s_ScaleBefore;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_Holders.Clear();
            s_ScaleBefore = 1f;
        }
    }
}
