using System.Collections.Generic;
using UnityEngine;

namespace PoliticalShift.Voters
{
    /**
     * A shuffle bag: tickets by weight go into a bag, they are drawn one by one in a random
     * order, and when the bag is empty it is filled again. Over a bag everybody gets exactly
     * their share - over a day the realised shares match the weights within a ticket or two,
     * while the order stays random (plain Random.value lets a day swing far off, #3522).
     *
     * Weights 55 : 45 : 20 with Size 24 give 11 : 9 : 4 tickets; a weight above zero always
     * gets at least one ticket, so nothing drops out of the bag completely.
     *
     * Plain C#, the roll comes from outside (Draw) - testable in EditMode.
     */
    public sealed class ShuffleBag
    {
        /// <summary>Tickets in a full bag: big enough for exact shares, small enough to stay unpredictable.</summary>
        public const int DefaultSize = 24;

        private readonly int[] m_Fill;
        private readonly List<int> m_Tickets = new();

        /// <param name="weights">Weight per value (index 0, 1, ...); negative counts as 0.</param>
        /// <param name="size">Tickets in a full bag.</param>
        public ShuffleBag(IReadOnlyList<float> weights, int size = DefaultSize)
        {
            m_Fill = Distribute(weights, size);
            Refill();
        }

        /// <summary>Tickets of <paramref name="value"/> in a full bag.</summary>
        public int TicketsFor(int value) => value >= 0 && value < m_Fill.Length ? m_Fill[value] : 0;

        /// <summary>Tickets in a full bag.</summary>
        public int Size
        {
            get
            {
                int sum = 0;
                foreach (int tickets in m_Fill)
                {
                    sum += tickets;
                }

                return sum;
            }
        }

        /// <summary>Tickets still in the bag.</summary>
        public int Remaining => m_Tickets.Count;

        /// <summary>
        /// Draws a ticket with <paramref name="roll"/> in [0, 1) and takes it out of the bag; the
        /// empty bag is filled again first. -1 if there is nothing to draw (no weight at all).
        /// </summary>
        public int Draw(float roll)
        {
            if (m_Tickets.Count == 0)
            {
                Refill();
            }

            if (m_Tickets.Count == 0)
            {
                return -1;
            }

            int index = Mathf.Clamp(Mathf.FloorToInt(Mathf.Clamp01(roll) * m_Tickets.Count), 0, m_Tickets.Count - 1);
            int value = m_Tickets[index];
            m_Tickets.RemoveAt(index);
            return value;
        }

        /// <summary>Puts a full bag of tickets back (a new day, a new election).</summary>
        public void Refill()
        {
            m_Tickets.Clear();
            for (int value = 0; value < m_Fill.Length; value++)
            {
                for (int i = 0; i < m_Fill[value]; i++)
                {
                    m_Tickets.Add(value);
                }
            }
        }

        /// <summary>
        /// The tickets of a full bag: <paramref name="size"/> of them, shared out by
        /// <paramref name="weights"/> (largest remainder, so the sum is exactly size). A weight
        /// above zero gets at least one ticket - it is taken from the biggest share.
        /// </summary>
        public static int[] Distribute(IReadOnlyList<float> weights, int size)
        {
            int count = weights != null ? weights.Count : 0;
            var tickets = new int[count];
            if (count == 0 || size <= 0)
            {
                return tickets;
            }

            float total = 0f;
            for (int i = 0; i < count; i++)
            {
                total += Mathf.Max(0f, weights[i]);
            }

            if (total <= 0f)
            {
                return tickets;
            }

            // Whole tickets first, the rest to the biggest remainders.
            var remainder = new float[count];
            int given = 0;
            for (int i = 0; i < count; i++)
            {
                float exact = Mathf.Max(0f, weights[i]) / total * size;
                tickets[i] = Mathf.FloorToInt(exact);
                remainder[i] = exact - tickets[i];
                given += tickets[i];
            }

            while (given < size)
            {
                int best = -1;
                for (int i = 0; i < count; i++)
                {
                    if (remainder[i] > 0f && (best < 0 || remainder[i] > remainder[best]))
                    {
                        best = i;
                    }
                }

                if (best < 0)
                {
                    best = Biggest(tickets);
                }

                tickets[best]++;
                remainder[best] = 0f;
                given++;
            }

            // Nobody with a weight falls out of the bag.
            for (int i = 0; i < count; i++)
            {
                if (tickets[i] > 0 || Mathf.Max(0f, weights[i]) <= 0f)
                {
                    continue;
                }

                int from = Biggest(tickets);
                if (from < 0 || tickets[from] <= 1)
                {
                    continue;
                }

                tickets[from]--;
                tickets[i]++;
            }

            return tickets;
        }

        private static int Biggest(int[] tickets)
        {
            int best = -1;
            for (int i = 0; i < tickets.Length; i++)
            {
                if (best < 0 || tickets[i] > tickets[best])
                {
                    best = i;
                }
            }

            return best;
        }
    }
}
