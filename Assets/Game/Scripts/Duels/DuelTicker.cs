using System.Collections.Generic;

namespace PoliticalShift.Duels
{
    /**
     * Which jokes the news ticker runs in an election (#3512): the general ones (joke_01 ...)
     * and the lines of the running duel. A joke that a duel lists as its own (it names that
     * duel's candidates) runs only in that duel. Without duels it is the general jokes, as before.
     */
    public static class DuelTicker
    {
        /// <summary>The key of general joke <paramref name="number"/> (1-based): "joke_01".</summary>
        public static string JokeKey(int number)
        {
            return "joke_" + number.ToString("00");
        }

        /// <summary>
        /// The keys of the ticker for <paramref name="current"/> (null: no duel runs), in the
        /// order general jokes first, then the duel's lines; the ticker shuffles them.
        /// </summary>
        public static List<string> Keys(IReadOnlyList<Duel> duels, Duel current, int jokeCount)
        {
            var owned = new HashSet<string>();
            if (duels != null)
            {
                foreach (Duel duel in duels)
                {
                    if (duel?.TickerKeys == null)
                    {
                        continue;
                    }

                    foreach (string key in duel.TickerKeys)
                    {
                        if (!string.IsNullOrEmpty(key))
                        {
                            owned.Add(key);
                        }
                    }
                }
            }

            var keys = new List<string>();
            for (int i = 1; i <= jokeCount; i++)
            {
                string key = JokeKey(i);
                if (!owned.Contains(key))
                {
                    keys.Add(key);
                }
            }

            if (current?.TickerKeys != null)
            {
                foreach (string key in current.TickerKeys)
                {
                    if (!string.IsNullOrEmpty(key) && !keys.Contains(key))
                    {
                        keys.Add(key);
                    }
                }
            }

            return keys;
        }
    }
}
