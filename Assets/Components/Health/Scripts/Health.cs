using System;

namespace Vitals
{
    /**
     * Hit points, as plain C# that knows nothing about the game it is used in: a pool that
     * starts full, takes damage and tells when it is empty.
     *
     * The rules of what a hit DOES - who flees, who hits back, who is pushed - stay with
     * whoever owns the health; they only need the fraction that is left. That is the whole
     * point of keeping this separate: a voter, a guard and a crate can all have health
     * without any of them knowing about the others.
     *
     * Damage is never negative and never takes the pool below zero, so Fraction stays in
     * 0..1 and a hit on something already empty costs nothing.
     */
    public class Health
    {
        public const int DefaultMax = 100;

        public Health(int max = DefaultMax)
        {
            Max = Math.Max(1, max);
            Current = Max;
        }

        /// <summary>The full pool. At least 1.</summary>
        public int Max { get; private set; }

        /// <summary>What is left, 0 to <see cref="Max"/>.</summary>
        public int Current { get; private set; }

        /// <summary>What is left as a fraction of the full pool, 0..1.</summary>
        public float Fraction => Current / (float)Max;

        /// <summary>Nothing left.</summary>
        public bool IsEmpty => Current <= 0;

        /// <summary>Raised for every point of damage that was actually taken (the amount).</summary>
        public event Action<int> Damaged;

        /// <summary>Raised the moment the pool runs out - once, not again while it stays empty.</summary>
        public event Action Emptied;

        /// <summary>
        /// Takes <paramref name="amount"/> damage and returns what was actually taken: nothing
        /// for a negative amount or an empty pool, and at most what was left.
        /// </summary>
        public int TakeDamage(int amount)
        {
            if (amount <= 0 || IsEmpty)
            {
                return 0;
            }

            int taken = Math.Min(amount, Current);
            Current -= taken;
            Damaged?.Invoke(taken);
            if (IsEmpty)
            {
                Emptied?.Invoke();
            }

            return taken;
        }

        /// <summary>Full again, optionally with a new maximum (0 keeps the old one).</summary>
        public void Reset(int max = 0)
        {
            if (max > 0)
            {
                Max = max;
            }

            Current = Max;
        }
    }
}
