using System;
using System.Collections.Generic;

namespace PoliticalShift.Voters
{
    /**
     * A queue of voters with a fixed number of places, as plain C# so the rules can be
     * tested in EditMode. Index 0 is the front (the next one to get a booth); every
     * member stands at the place of its index, so when someone leaves - at the front
     * or from the middle - everybody behind moves up one place.
     *
     * The VoterSpawner keeps two of them: the queue at the barrier inside and the one
     * in front of the entrance door outside. The places themselves are markers in the
     * scene; this class only decides who stands where.
     */
    public class VoterQueue<T> where T : class
    {
        private readonly List<T> m_Members = new();

        public VoterQueue(int capacity)
        {
            Capacity = Math.Max(0, capacity);
        }

        /// <summary>Number of places.</summary>
        public int Capacity { get; }

        public int Count => m_Members.Count;

        public bool IsEmpty => m_Members.Count == 0;

        public bool IsFull => m_Members.Count >= Capacity;

        /// <summary>The member at place <paramref name="index"/> (0 = front).</summary>
        public T this[int index] => m_Members[index];

        /// <summary>The front member, null if the queue is empty.</summary>
        public T Front => m_Members.Count > 0 ? m_Members[0] : null;

        /// <summary>Lines <paramref name="member"/> up at the back; returns its place, -1 if the queue is full.</summary>
        public int Enqueue(T member)
        {
            if (member == null || IsFull || m_Members.Contains(member))
            {
                return -1;
            }

            m_Members.Add(member);
            return m_Members.Count - 1;
        }

        /// <summary>Takes the front member out (everybody moves up); null if the queue is empty.</summary>
        public T Dequeue()
        {
            if (m_Members.Count == 0)
            {
                return null;
            }

            T front = m_Members[0];
            m_Members.RemoveAt(0);
            return front;
        }

        /// <summary>Takes <paramref name="member"/> out wherever it stands; the ones behind move up.</summary>
        public bool Remove(T member)
        {
            return member != null && m_Members.Remove(member);
        }

        /// <summary>Takes out every member <paramref name="match"/> is true for; returns how many.</summary>
        public int RemoveAll(Predicate<T> match)
        {
            return m_Members.RemoveAll(match);
        }

        /// <summary>The place of <paramref name="member"/>, -1 if it isn't in the queue.</summary>
        public int IndexOf(T member)
        {
            return m_Members.IndexOf(member);
        }

        public bool Contains(T member)
        {
            return m_Members.Contains(member);
        }
    }
}
