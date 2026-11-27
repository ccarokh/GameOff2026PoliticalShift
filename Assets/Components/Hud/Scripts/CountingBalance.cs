using System;
using System.Collections.Generic;
using UnityEngine;

namespace Hud
{
    /**
     * A balance that counts instead of jumping, for a money display:
     * - Income: the green amount shows in full for HoldBefore seconds, then counts down
     *   to 0 while the balance counts up by the same amount.
     * - Expense: the red amount counts up from 0 while the balance counts down, then
     *   stays for HoldAfter seconds so it can be read.
     * Several changes queue up and play one after the other.
     *
     * Plain C#; Tick drives it (the display decides which time to use).
     */
    public class CountingBalance
    {
        public enum Phase
        {
            Idle,
            Hold,
            Count,
            After,
        }

        /// <summary>Seconds an income after counting stays before the next change starts.</summary>
        public const float IncomeAfter = 0.25f;

        private readonly Queue<int> m_Pending = new();
        private float m_Start;
        private float m_Time;

        /// <summary>Seconds the green amount stands in full before it counts.</summary>
        public float HoldBefore { get; set; } = 0.8f;

        /// <summary>Seconds one change takes to count.</summary>
        public float CountDuration { get; set; } = 1.2f;

        /// <summary>Seconds the red amount stays after counting.</summary>
        public float HoldAfter { get; set; } = 1.2f;

        /// <summary>The balance as displayed right now (between whole numbers while counting).</summary>
        public float Shown { get; private set; }

        public int ShownRounded => Mathf.RoundToInt(Shown);

        /// <summary>The change being shown, 0 while idle.</summary>
        public int Current { get; private set; }

        public Phase CurrentPhase { get; private set; } = Phase.Idle;

        /// <summary>0 to 1 through the counting of the current change (eased).</summary>
        public float Progress { get; private set; }

        public bool IsIncome => Current > 0;

        /// <summary>Something is being shown or waiting to be.</summary>
        public bool IsBusy => CurrentPhase != Phase.Idle || m_Pending.Count > 0;

        /// <summary>Whether the coloured amount under the balance is visible.</summary>
        public bool DeltaVisible => CurrentPhase switch
        {
            Phase.Hold => true,
            Phase.Count => true,
            Phase.After => !IsIncome,
            _ => false,
        };

        /// <summary>The coloured amount, without sign: counting down for income, up for an expense.</summary>
        public int DeltaShown => IsIncome
            ? Mathf.RoundToInt(Current * (1f - Progress))
            : Mathf.RoundToInt(-Current * Progress);

        /// <summary>One change has been shown completely.</summary>
        public event Action ChangeShown;

        /// <summary>Shows <paramref name="value"/> at once and forgets everything queued (level start).</summary>
        public void SetImmediate(int value)
        {
            m_Pending.Clear();
            Shown = value;
            Current = 0;
            Progress = 0f;
            CurrentPhase = Phase.Idle;
        }

        /// <summary>Queues a change of the balance.</summary>
        public void Add(int delta)
        {
            if (delta != 0)
            {
                m_Pending.Enqueue(delta);
            }
        }

        public void Tick(float deltaTime)
        {
            if (CurrentPhase == Phase.Idle)
            {
                if (m_Pending.Count == 0)
                {
                    return;
                }

                Current = m_Pending.Dequeue();
                m_Start = Shown;
                m_Time = 0f;
                Progress = 0f;
                CurrentPhase = Current > 0 && HoldBefore > 0f ? Phase.Hold : Phase.Count;
            }

            m_Time += deltaTime;

            if (CurrentPhase == Phase.Hold)
            {
                if (m_Time < HoldBefore)
                {
                    return;
                }

                m_Time -= HoldBefore;
                CurrentPhase = Phase.Count;
            }

            if (CurrentPhase == Phase.Count)
            {
                float linear = CountDuration > 0f ? Mathf.Clamp01(m_Time / CountDuration) : 1f;
                Progress = Ease(linear);
                Shown = m_Start + Current * Progress;
                if (linear < 1f)
                {
                    return;
                }

                Shown = m_Start + Current;
                m_Time = 0f;
                CurrentPhase = Phase.After;
            }

            if (CurrentPhase == Phase.After && m_Time >= (IsIncome ? IncomeAfter : HoldAfter))
            {
                CurrentPhase = Phase.Idle;
                Current = 0;
                Progress = 0f;
                ChangeShown?.Invoke();
            }
        }

        /// <summary>Ease in and out: slow start, fast middle, slow end.</summary>
        public static float Ease(float t)
        {
            return t < 0.5f ? 2f * t * t : 1f - Mathf.Pow(-2f * t + 2f, 2f) / 2f;
        }
    }
}
