using System;
using System.Collections.Generic;
using UnityEngine;

namespace PoliticalShift
{
    /**
     * The one rule for Time.timeScale (#3503), owned by the GameManager (GameManager.Speed),
     * which writes the result to Time.timeScale whenever it changes. Nothing else sets the
     * time scale, so the things that touch it can't overwrite each other:
     *
     *  - Holds stop the time: the pause and modal cards (the counting-night card) each hold
     *    with a key of their own; the time stands while anybody holds it, and comes back as
     *    it was when the last one lets go - a pause never loses the sitting factor.
     *  - The factor speeds the game up, e.g. 3 while the player sits (Seat). It lives on
     *    beneath a hold, and resetting it (standing up) during a pause leaves 1 behind.
     *  - The debug x10 of the clock (GameClock.Speed, #3452) wins over the factor: while it
     *    is on, the time scale stays 1 - the clock then runs x10, never x30.
     *
     * Plain C#: tested in GameSpeedTests.
     */
    public sealed class GameSpeed
    {
        public const float NormalFactor = 1f;

        private readonly HashSet<object> m_Holds = new();

        /// <summary>The speed-up while nothing holds the time (1 = normal).</summary>
        public float Factor { get; private set; } = NormalFactor;

        /// <summary>Somebody stops the time (pause, card).</summary>
        public bool IsHeld => m_Holds.Count > 0;

        /// <summary>Raised whenever the time scale may have to change.</summary>
        public event Action Changed;

        /// <summary>Stops the time until <paramref name="holder"/> lets go again (Release).</summary>
        public void Hold(object holder)
        {
            if (holder != null && m_Holds.Add(holder))
            {
                Changed?.Invoke();
            }
        }

        public void Release(object holder)
        {
            if (holder != null && m_Holds.Remove(holder))
            {
                Changed?.Invoke();
            }
        }

        public bool IsHeldBy(object holder)
        {
            return holder != null && m_Holds.Contains(holder);
        }

        /// <summary>Speeds the game up by <paramref name="factor"/> (at least 1).</summary>
        public void SetFactor(float factor)
        {
            factor = Mathf.Max(NormalFactor, factor);
            if (Mathf.Approximately(factor, Factor))
            {
                return;
            }

            Factor = factor;
            Changed?.Invoke();
        }

        /// <summary>Back to normal speed - the holds stay.</summary>
        public void ResetFactor()
        {
            SetFactor(NormalFactor);
        }

        /// <summary>No holds, normal speed - e.g. when a level is loaded.</summary>
        public void Reset()
        {
            bool changed = m_Holds.Count > 0 || !Mathf.Approximately(Factor, NormalFactor);
            m_Holds.Clear();
            Factor = NormalFactor;
            if (changed)
            {
                Changed?.Invoke();
            }
        }

        /// <summary>
        /// The time scale: 0 while held, else the factor - unless the clock runs at its debug
        /// speed (<paramref name="clockSpeed"/> above 1), which wins over the factor.
        /// </summary>
        public float TimeScale(float clockSpeed)
        {
            if (IsHeld)
            {
                return 0f;
            }

            return clockSpeed > NormalFactor + 0.001f ? NormalFactor : Factor;
        }
    }
}
