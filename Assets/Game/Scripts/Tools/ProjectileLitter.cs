using System;
using System.Collections.Generic;

namespace PoliticalShift.Tools
{
    /**
     * The projectiles lying around (#3550, the foam darts): at most Cap at once. A new one
     * beyond the cap pushes out the oldest, which the owner then removes from the world.
     * Plain C#, testable in EditMode.
     */
    public class ProjectileLitter<T> where T : class
    {
        private readonly List<T> m_Items = new();

        public ProjectileLitter(int cap)
        {
            Cap = cap;
        }

        /// <summary>The most at once, at least 1.</summary>
        public int Cap
        {
            get => m_Cap;
            set => m_Cap = Math.Max(1, value);
        }

        private int m_Cap;

        public int Count => m_Items.Count;

        public bool Contains(T item) => m_Items.Contains(item);

        /// <summary>Adds <paramref name="item"/>; returns the oldest ones that no longer fit (empty if all fit).</summary>
        public List<T> Add(T item)
        {
            var pushedOut = new List<T>();
            if (item == null || m_Items.Contains(item))
            {
                return pushedOut;
            }

            m_Items.Add(item);
            while (m_Items.Count > m_Cap)
            {
                pushedOut.Add(m_Items[0]);
                m_Items.RemoveAt(0);
            }

            return pushedOut;
        }

        /// <summary>Forgets <paramref name="item"/> (it despawned by itself).</summary>
        public bool Remove(T item) => m_Items.Remove(item);

        /// <summary>Forgets every item that matches <paramref name="gone"/> (e.g. destroyed with a scene).</summary>
        public int RemoveAll(Predicate<T> gone) => m_Items.RemoveAll(gone);

        public void Clear() => m_Items.Clear();
    }

    /// <summary>When a projectile goes (#3550), as pure functions.</summary>
    public static class ProjectileRules
    {
        /// <summary>A projectile <paramref name="age"/> seconds old despawns once it reached <paramref name="lifetime"/> (at least 0.1 s).</summary>
        public static bool IsDue(float age, float lifetime)
        {
            return age >= Math.Max(0.1f, lifetime);
        }
    }
}
