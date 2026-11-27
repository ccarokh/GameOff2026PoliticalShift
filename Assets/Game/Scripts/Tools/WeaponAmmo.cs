using System;

namespace PoliticalShift.Tools
{
    /**
     * The ammo of a weapon (#3548): the dart blaster's magazine (#3550) - a fixed number of
     * shots, each shot takes one, a reload fills it up again - or the water pistol's tank:
     * a charge that the stream drains bit by bit while it runs (Drain), filled up at a water
     * cooler. Plain C#, testable in EditMode.
     */
    public class WeaponAmmo
    {
        /// <summary>What is left below this counts as nothing (rounding of many small drains).</summary>
        private const float Epsilon = 1e-3f;

        private float m_Level;

        /// <param name="capacity">Shots or charge when full (at least 1).</param>
        /// <param name="showCapacity">Label "6/8" (true) or just the fill level "73" (false, the tank).</param>
        public WeaponAmmo(int capacity, bool showCapacity = true)
        {
            Capacity = Math.Max(1, capacity);
            ShowCapacity = showCapacity;
            m_Level = Capacity;
        }

        public int Capacity { get; }

        /// <summary>Whether Label shows the capacity too.</summary>
        public bool ShowCapacity { get; }

        /// <summary>What is left, 0..Capacity, with the part a drain has started on.</summary>
        public float Level => m_Level;

        /// <summary>Shots left, 0..Capacity - a part-drained one counts as left, so 0 only when empty.</summary>
        public int Count => Math.Max(0, (int)Math.Ceiling(m_Level - Epsilon));

        public bool IsEmpty => m_Level <= Epsilon;

        public bool IsFull => m_Level >= Capacity - Epsilon;

        /// <summary>Raised after every change of Count.</summary>
        public event Action<WeaponAmmo> Changed;

        /// <summary>Takes one shot; false (and nothing changes) if empty.</summary>
        public bool TryUse()
        {
            if (IsEmpty)
            {
                return false;
            }

            SetLevel(Math.Max(0f, m_Level - 1f));
            return true;
        }

        /// <summary>
        /// Takes <paramref name="amount"/> of charge, or what is left if that is less (the stream).
        /// Returns what it took; 0 when empty.
        /// </summary>
        public float Drain(float amount)
        {
            if (IsEmpty || amount <= 0f)
            {
                return 0f;
            }

            float taken = Math.Min(amount, m_Level);
            float left = m_Level - taken;
            SetLevel(left <= Epsilon ? 0f : left);
            return taken;
        }

        /// <summary>Fills up to Capacity; false if it was full already.</summary>
        public bool Refill()
        {
            if (IsFull)
            {
                return false;
            }

            SetLevel(Capacity);
            return true;
        }

        /// <summary>"6/8" - or "73" for a tank - for the slot bar.</summary>
        public string Label => ShowCapacity ? $"{Count}/{Capacity}" : Count.ToString(System.Globalization.CultureInfo.InvariantCulture);

        private void SetLevel(float level)
        {
            int before = Count;
            m_Level = level;
            if (Count != before)
            {
                Changed?.Invoke(this);
            }
        }
    }
}
