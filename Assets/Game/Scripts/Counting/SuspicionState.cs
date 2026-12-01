using System;

namespace PoliticalShift.Counting
{
    /**
     * How suspicious the election supervisor is of the player during one election: 0 to
     * Max. Every time the player is caught - in a booth or faking in the counting room -
     * it goes up (Add); at Max the player is arrested and the election is lost. Every
     * election starts at 0 (Reset).
     *
     * It goes down in exactly one place (Remove, #3543): reporting the opponent's forger in
     * the counting room. That is the counter-move to the risk the bought poll workers carry -
     * their chance of being caught grows with this value, so a player who hands the forger in
     * keeps his own people safe. Once Max is reached nothing takes it back: the arrest stands.
     *
     * Plain C# state, owned by the GameManager (GameManager.Instance.Suspicion).
     */
    public class SuspicionState
    {
        public const int Max = 100;

        /// <summary>Raised whenever the value changes.</summary>
        public event Action Changed;

        /// <summary>Raised once when the value reaches Max.</summary>
        public event Action Maxed;

        /// <summary>Raised when the value goes up but not to Max (#3594): the warning tone; the arrest has its own sound.</summary>
        public event Action Risen;

        public int Value { get; private set; }

        public bool IsMaxed => Value >= Max;

        /// <summary>0 to 1 of the way to Max.</summary>
        public float Fraction => Value / (float)Max;

        /// <summary>
        /// What every rise is multiplied by (#3571): below 1 the suspicion rises slower, above 1
        /// faster - a can of cola. Only the slope changes: a rise stays at least 1, nothing is
        /// ever taken away by it.
        /// </summary>
        public float Rate { get; set; } = 1f;

        /// <summary>What a rise of <paramref name="amount"/> adds at <paramref name="rate"/>: at least 1 for any rise at all.</summary>
        public static int Scaled(int amount, float rate)
        {
            if (amount <= 0)
            {
                return 0;
            }

            return Math.Max(1, (int)Math.Round(amount * Math.Max(0f, rate), MidpointRounding.AwayFromZero));
        }

        /// <summary>Adds <paramref name="amount"/> (times Rate, capped at Max); raises Maxed when it gets there.</summary>
        public void Add(int amount)
        {
            amount = Scaled(amount, Rate);
            if (amount <= 0 || IsMaxed)
            {
                return;
            }

            Value = Math.Min(Max, Value + amount);
            Changed?.Invoke();
            if (IsMaxed)
            {
                Maxed?.Invoke();
            }
            else
            {
                Risen?.Invoke();
            }
        }

        /// <summary>
        /// Takes <paramref name="amount"/> off again (never below 0) - reporting the forger
        /// (#3543) and nothing else. An arrest (Max) is final: it is not talked away.
        /// </summary>
        public void Remove(int amount)
        {
            if (amount <= 0 || IsMaxed || Value == 0)
            {
                return;
            }

            Value = Math.Max(0, Value - amount);
            Changed?.Invoke();
        }

        public void Reset()
        {
            if (Value == 0)
            {
                return;
            }

            Value = 0;
            Changed?.Invoke();
        }
    }
}
