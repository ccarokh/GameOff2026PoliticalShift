using System;

namespace PoliticalShift.Health
{
    /**
     * How much the player can take, as plain C# so the rules can be tested in EditMode.
     *
     * - Every hit counts (Hits); the hit that reaches HitsToKnockOut knocks the player out.
     * - ResetSeconds without a hit set the count back to 0; every hit starts them over.
     * - The knock-out is a short sequence: the view tips over and goes black (FallSeconds),
     *   then BlackedOut - the moment the player is moved back to their room and the game
     *   clock jumps ahead (PlayerHealth) - then the player wakes up (WakeSeconds) and
     *   stands up with the count at 0. No hits land during the whole sequence.
     *
     * Time comes in through Tick (real time, PlayerHealth passes 0 while the game is paused).
     * PlayerHealth turns the state into the vignette and the knock-out.
     */
    public class PlayerHealthState
    {
        public const int DefaultHitsToKnockOut = 3;
        public const float DefaultResetSeconds = 10f;

        /// <summary>Game minutes the clock jumps ahead while the player is out (#3469).</summary>
        public const float DefaultKnockOutGameMinutes = 60f;

        public const float DefaultFallSeconds = 0.8f;
        public const float DefaultWakeSeconds = 0.9f;

        public PlayerHealthState(int hitsToKnockOut = DefaultHitsToKnockOut, float resetSeconds = DefaultResetSeconds,
            float fallSeconds = DefaultFallSeconds, float wakeSeconds = DefaultWakeSeconds)
        {
            HitsToKnockOut = Math.Max(1, hitsToKnockOut);
            ResetSeconds = Math.Max(0f, resetSeconds);
            FallSeconds = Math.Max(0f, fallSeconds);
            WakeSeconds = Math.Max(0f, wakeSeconds);
        }

        public int HitsToKnockOut { get; }

        public float ResetSeconds { get; }

        /// <summary>Seconds from the knock-out hit until the screen is black (BlackedOut).</summary>
        public float FallSeconds { get; }

        /// <summary>Seconds from BlackedOut until the player stands again (StoodUp).</summary>
        public float WakeSeconds { get; }

        /// <summary>The whole knock-out sequence in seconds.</summary>
        public float KnockOutSeconds => FallSeconds + WakeSeconds;

        /// <summary>Hits since the last reset (0 to HitsToKnockOut).</summary>
        public int Hits { get; private set; }

        /// <summary>From the knock-out hit until standing up again.</summary>
        public bool IsKnockedOut { get; private set; }

        /// <summary>Knocked out and past the fall: the player has been moved, the view wakes up.</summary>
        public bool IsWaking { get; private set; }

        /// <summary>Seconds since the last hit (counts up until the reset).</summary>
        public float SinceLastHit { get; private set; }

        /// <summary>Seconds the knock-out sequence has lasted so far, 0 when not knocked out.</summary>
        public float KnockedOutFor { get; private set; }

        /// <summary>Seconds left until the player stands up, 0 when not knocked out.</summary>
        public float KnockOutLeft => IsKnockedOut ? Math.Max(0f, KnockOutSeconds - KnockedOutFor) : 0f;

        /// <summary>Raised by TakeHit for every hit that counts (also the one that knocks out).</summary>
        public event Action<int> Hit;

        /// <summary>Raised by TakeHit when the last hit knocks the player out.</summary>
        public event Action KnockedOut;

        /// <summary>Raised by Tick once the fall is over and the screen is black - move the player now.</summary>
        public event Action BlackedOut;

        /// <summary>Raised by Tick when the knock-out is over (always after BlackedOut).</summary>
        public event Action StoodUp;

        /// <summary>Raised by Tick when ResetSeconds passed without a hit (the count is back to 0).</summary>
        public event Action Recovered;

        /// <summary>
        /// 0..1 for the vignette: 0 without hits, rising with every hit, 1 at the last hit
        /// before the knock-out and during the fall; 0 again once blacked out.
        /// </summary>
        public float Severity => IsWaking ? 0f : IsKnockedOut ? 1f : SeverityFor(Hits, HitsToKnockOut);

        /// <summary>The vignette strength after <paramref name="hits"/> of <paramref name="hitsToKnockOut"/>.</summary>
        public static float SeverityFor(int hits, int hitsToKnockOut)
        {
            if (hits <= 0)
            {
                return 0f;
            }

            // The hits before the knock-out spread over 0..1, the last of them is 1.
            int warnings = Math.Max(1, hitsToKnockOut - 1);
            return Math.Min(1f, (float)hits / warnings);
        }

        /// <summary>
        /// Whether a hit lands: not while knocked out, not in a booth (the view belongs to
        /// the booth), not while paused.
        /// </summary>
        public static bool CanBeHit(bool knockedOut, bool inBooth, bool paused)
        {
            return !knockedOut && !inBooth && !paused;
        }

        /// <summary>One hit. False if it doesn't count (knocked out already).</summary>
        public bool TakeHit()
        {
            if (IsKnockedOut)
            {
                return false;
            }

            Hits = Math.Min(Hits + 1, HitsToKnockOut);
            SinceLastHit = 0f;
            Hit?.Invoke(Hits);

            if (Hits >= HitsToKnockOut)
            {
                IsKnockedOut = true;
                IsWaking = false;
                KnockedOutFor = 0f;
                KnockedOut?.Invoke();
            }

            return true;
        }

        /// <summary>
        /// Straight to the floor, however many hits the player had taken (#3539: the guard's
        /// taser). Same end as the last hit of a beating - the count is filled up so the
        /// vignette and the knock-out behave exactly as they always do. False when the player
        /// is down already.
        /// </summary>
        public bool KnockOutNow()
        {
            if (IsKnockedOut)
            {
                return false;
            }

            Hits = HitsToKnockOut;
            SinceLastHit = 0f;
            Hit?.Invoke(Hits);
            IsKnockedOut = true;
            IsWaking = false;
            KnockedOutFor = 0f;
            KnockedOut?.Invoke();
            return true;
        }

        /// <summary>Advances the timers by <paramref name="seconds"/> (0 while paused).</summary>
        public void Tick(float seconds)
        {
            if (seconds <= 0f)
            {
                return;
            }

            if (IsKnockedOut)
            {
                KnockedOutFor += seconds;

                // Even a single long step goes through the black moment before standing up.
                if (!IsWaking && KnockedOutFor >= FallSeconds)
                {
                    IsWaking = true;
                    BlackedOut?.Invoke();
                }

                if (KnockedOutFor >= KnockOutSeconds)
                {
                    IsKnockedOut = false;
                    IsWaking = false;
                    KnockedOutFor = 0f;
                    Hits = 0;
                    SinceLastHit = 0f;
                    StoodUp?.Invoke();
                }

                return;
            }

            if (Hits == 0)
            {
                return;
            }

            SinceLastHit += seconds;
            if (SinceLastHit >= ResetSeconds)
            {
                Hits = 0;
                SinceLastHit = 0f;
                Recovered?.Invoke();
            }
        }

        /// <summary>Back to no hits and standing (e.g. a restart).</summary>
        public void Reset()
        {
            Hits = 0;
            SinceLastHit = 0f;
            KnockedOutFor = 0f;
            IsKnockedOut = false;
            IsWaking = false;
        }
    }
}
