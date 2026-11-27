using System;

namespace PoliticalShift.GuardRoom
{
    /// <summary>What the desk phone is doing.</summary>
    public enum DeskPhonePhase
    {
        /// <summary>Quiet, waiting for the next call.</summary>
        Waiting,

        /// <summary>Ringing and blinking - can be picked up.</summary>
        Ringing,

        /// <summary>Picked up, somebody talks.</summary>
        Talking,
    }

    /**
     * The easter egg phone in the guard room (#3498) as plain C#, so the rules can be
     * tested in EditMode. DeskPhone turns it into light, sound and the call.
     *
     * - Waiting: after a random pause (PauseSeconds, real time) the phone rings.
     * - Ringing for RingSeconds; only then it can be picked up. Not picked up: back to
     *   waiting, with a new pause.
     * - Picked up (once per call): Talking until the call is over (CallFinished), then a
     *   new pause.
     * - Quiet (pause menu, end of the day): no time passes; a ringing phone stops and
     *   waits for the next call.
     *
     * Each call picks one of the lines at random, never the same twice in a row.
     */
    public class DeskPhoneState
    {
        public const float DefaultRingSeconds = 8f;
        public const float DefaultMinPause = 60f;
        public const float DefaultMaxPause = 180f;

        private readonly Func<float> m_Random;

        public DeskPhoneState(float ringSeconds = DefaultRingSeconds, float minPause = DefaultMinPause,
            float maxPause = DefaultMaxPause, Func<float> random = null)
        {
            RingSeconds = Math.Max(0.1f, ringSeconds);
            MinPause = Math.Max(0f, Math.Min(minPause, maxPause));
            MaxPause = Math.Max(MinPause, maxPause);
            var fallback = new Random();
            m_Random = random ?? (() => (float)fallback.NextDouble());
            WaitLeft = PauseFor(m_Random());
        }

        public float RingSeconds { get; }

        public float MinPause { get; }

        public float MaxPause { get; }

        public DeskPhonePhase Phase { get; private set; } = DeskPhonePhase.Waiting;

        /// <summary>Seconds until the next call rings (while waiting).</summary>
        public float WaitLeft { get; private set; }

        /// <summary>Seconds the phone has been ringing (while ringing).</summary>
        public float RingingFor { get; private set; }

        /// <summary>The line of the current or last call, -1 before the first.</summary>
        public int LastCall { get; private set; } = -1;

        public bool CanPickUp => Phase == DeskPhonePhase.Ringing;

        /// <summary>Raised when the phone starts ringing.</summary>
        public event Action StartedRinging;

        /// <summary>Raised when the phone stops ringing without being picked up (missed, or quiet).</summary>
        public event Action StoppedRinging;

        /// <summary>The pause before a call for a random <paramref name="roll"/> in [0, 1).</summary>
        public float PauseFor(float roll)
        {
            float t = Math.Max(0f, Math.Min(1f, roll));
            return MinPause + (MaxPause - MinPause) * t;
        }

        /// <summary>
        /// The line of a call for a random <paramref name="roll"/> in [0, 1) out of
        /// <paramref name="count"/>, never <paramref name="last"/> again (if there are two or more).
        /// </summary>
        public static int PickCall(float roll, int count, int last)
        {
            if (count <= 0)
            {
                return -1;
            }

            if (count == 1)
            {
                return 0;
            }

            // One less to choose from: the last one is skipped.
            int choices = last >= 0 && last < count ? count - 1 : count;
            int pick = Math.Min(choices - 1, (int)(Math.Max(0f, roll) * choices));
            return last >= 0 && last < count && pick >= last ? pick + 1 : pick;
        }

        /// <summary>
        /// Advances the phone by <paramref name="seconds"/> of real time. While
        /// <paramref name="quiet"/> (paused, the day is over) no time passes and a ringing
        /// phone stops.
        /// </summary>
        public void Tick(float seconds, bool quiet)
        {
            if (quiet)
            {
                if (Phase == DeskPhonePhase.Ringing)
                {
                    BackToWaiting();
                    StoppedRinging?.Invoke();
                }

                return;
            }

            if (seconds <= 0f)
            {
                return;
            }

            switch (Phase)
            {
                case DeskPhonePhase.Waiting:
                    WaitLeft -= seconds;
                    if (WaitLeft <= 0f)
                    {
                        Phase = DeskPhonePhase.Ringing;
                        RingingFor = 0f;
                        StartedRinging?.Invoke();
                    }

                    break;

                case DeskPhonePhase.Ringing:
                    RingingFor += seconds;
                    if (RingingFor >= RingSeconds)
                    {
                        BackToWaiting();
                        StoppedRinging?.Invoke();
                    }

                    break;
            }
        }

        /// <summary>
        /// Picks up a ringing phone: returns the line of the call (one of
        /// <paramref name="callCount"/>), -1 if it isn't ringing.
        /// </summary>
        public int PickUp(int callCount)
        {
            if (!CanPickUp)
            {
                return -1;
            }

            Phase = DeskPhonePhase.Talking;
            LastCall = PickCall(m_Random(), callCount, LastCall);
            return LastCall;
        }

        /// <summary>The call is over (said to the end or cut short): wait for the next one.</summary>
        public void CallFinished()
        {
            if (Phase == DeskPhonePhase.Talking)
            {
                BackToWaiting();
            }
        }

        /// <summary>Rings right away (debugging and tests).</summary>
        public void RingNow()
        {
            if (Phase == DeskPhonePhase.Waiting)
            {
                WaitLeft = 0f;
                Tick(0.0001f, false);
            }
        }

        private void BackToWaiting()
        {
            Phase = DeskPhonePhase.Waiting;
            RingingFor = 0f;
            WaitLeft = PauseFor(m_Random());
        }
    }
}
