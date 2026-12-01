using System;
using System.Collections.Generic;

namespace PoliticalShift.Duels
{
    /**
     * Which duel an election is fought between and whose side the player rigs it for (#3512).
     *
     * At the start of a campaign the duels are shuffled; every new day draws the next one, so
     * each comes once before any comes again. When all have run the order is shuffled anew -
     * never with the last one first, so no duel runs twice in a row. With every duel a side is
     * drawn at random (Target): the player no longer picks a party, he rigs the election for
     * whoever the day gives him.
     *
     * A day played again (RetryDay) keeps its duel and its side. The order, the sides and the
     * place in it are saved with the campaign (CampaignSave), so "Continue" goes on with the
     * same order.
     *
     * Plain C#, owned by the campaign (CampaignState.Duels). The random numbers come from
     * outside (0..1), so the tests can pin them.
     */
    public class DuelRotation
    {
        private readonly List<int> m_Order = new();
        private readonly List<Party> m_Targets = new();

        /// <summary>The place in the order of the running day; -1 before the first draw.</summary>
        public int Position { get; private set; } = -1;

        /// <summary>A duel has been drawn.</summary>
        public bool HasDuel => Position >= 0 && Position < m_Order.Count;

        /// <summary>The index of the running duel in the GameSettings list; -1 before the first draw.</summary>
        public int Duel => HasDuel ? m_Order[Position] : -1;

        /// <summary>The side the player rigs the running election for.</summary>
        public Party Target => HasDuel ? m_Targets[Position] : Party.Red;

        /// <summary>The drawn order (indices into the GameSettings list).</summary>
        public IReadOnlyList<int> Order => m_Order;

        /// <summary>The side drawn with each entry of the order.</summary>
        public IReadOnlyList<Party> Targets => m_Targets;

        /// <summary>The order was drawn for <paramref name="count"/> duels and stands on one of them.</summary>
        public bool Fits(int count)
        {
            return count > 0 && m_Order.Count == count && HasDuel;
        }

        /// <summary>A new campaign: a fresh order of <paramref name="count"/> duels, the first one runs.</summary>
        public void Begin(int count, Func<float> random)
        {
            Begin(count, random, -1);
        }

        /// <summary>
        /// A new campaign that opens with the duel <paramref name="first"/> (#3624: always The Don
        /// against Tired Joey on the first day); the others stay shuffled behind it, and the side is
        /// drawn as usual. -1 or an index outside the list: like <see cref="Begin(int, Func{float})"/>.
        /// </summary>
        public void Begin(int count, Func<float> random, int first)
        {
            Shuffle(count, random, -1);
            int at = first >= 0 ? m_Order.IndexOf(first) : -1;
            if (at > 0)
            {
                (m_Order[0], m_Order[at]) = (m_Order[at], m_Order[0]);
            }

            Position = m_Order.Count > 0 ? 0 : -1;
        }

        /// <summary>
        /// A new day: the next duel of the order. Past the last one the order is shuffled anew,
        /// without the duel that just ran in first place. An order that does not fit the list
        /// (none yet, or the list changed) starts over.
        /// </summary>
        public void Advance(int count, Func<float> random)
        {
            if (!Fits(count))
            {
                Begin(count, random);
                return;
            }

            Position++;
            if (Position < m_Order.Count)
            {
                return;
            }

            int last = m_Order[m_Order.Count - 1];
            Shuffle(count, random, last);
            Position = 0;
        }

        /// <summary>
        /// A new campaign as <see cref="Begin(int, Func{float}, int)"/>, with how likely each duel is
        /// to run when its turn comes (#3684, Duel.Chance): the opening duel always runs, any other
        /// one that loses its roll is skipped this round. Duels at 1 take no roll.
        /// </summary>
        public void Begin(int count, Func<float> random, int first, Func<int, float> chance)
        {
            Begin(count, random, first);
            if (first < 0 || Duel != first)
            {
                SkipUnlucky(count, random, chance);
            }
        }

        /// <summary>
        /// The next day as <see cref="Advance(int, Func{float})"/>, skipping a duel that loses its roll
        /// (#3684): each gets one roll per round of the order, when its turn comes.
        /// </summary>
        public void Advance(int count, Func<float> random, Func<int, float> chance)
        {
            int yesterday = Duel;
            Advance(count, random);
            SkipUnlucky(count, random, chance);

            // A skip at the start of a round can land on yesterday's duel: the next one that always
            // runs goes first (no roll of its own taken twice), yesterday's a day later.
            if (HasDuel && Duel == yesterday && chance != null)
            {
                for (int next = Position + 1; next < m_Order.Count; next++)
                {
                    if (chance(m_Order[next]) >= 1f)
                    {
                        (m_Order[Position], m_Order[next]) = (m_Order[next], m_Order[Position]);
                        (m_Targets[Position], m_Targets[next]) = (m_Targets[next], m_Targets[Position]);
                        break;
                    }
                }
            }
        }

        /// <summary>On past the running duel while it loses its roll; after two rounds of losses the one it stands on runs.</summary>
        private void SkipUnlucky(int count, Func<float> random, Func<int, float> chance)
        {
            if (chance == null)
            {
                return;
            }

            for (int tries = 0; tries < 2 * count && HasDuel; tries++)
            {
                float p = chance(Duel);
                if (p >= 1f)
                {
                    return;
                }

                float roll = random != null ? random() : 0f;
                if (roll < p)
                {
                    return;
                }

                Advance(count, random);
            }
        }

        /// <summary>
        /// A saved order (#3487). False - and nothing drawn - if it does not fit
        /// <paramref name="count"/> duels: not every duel exactly once, a side that is no
        /// party, or a place outside the order.
        /// </summary>
        public bool Restore(IReadOnlyList<int> order, IReadOnlyList<int> targets, int position, int count)
        {
            Clear();
            if (order == null || targets == null || count <= 0 || order.Count != count || targets.Count != count
                || position < 0 || position >= count)
            {
                return false;
            }

            var seen = new bool[count];
            for (int i = 0; i < count; i++)
            {
                int duel = order[i];
                if (duel < 0 || duel >= count || seen[duel] || !Enum.IsDefined(typeof(Party), targets[i]))
                {
                    return false;
                }

                seen[duel] = true;
            }

            for (int i = 0; i < count; i++)
            {
                m_Order.Add(order[i]);
                m_Targets.Add((Party)targets[i]);
            }

            Position = position;
            return true;
        }

        /// <summary>Forgets the order: no duel runs.</summary>
        public void Clear()
        {
            m_Order.Clear();
            m_Targets.Clear();
            Position = -1;
        }

        private void Shuffle(int count, Func<float> random, int notFirst)
        {
            Clear();
            if (count <= 0)
            {
                return;
            }

            for (int i = 0; i < count; i++)
            {
                m_Order.Add(i);
            }

            for (int i = count - 1; i > 0; i--)
            {
                int j = Pick(random, i + 1);
                (m_Order[i], m_Order[j]) = (m_Order[j], m_Order[i]);
            }

            if (count > 1 && m_Order[0] == notFirst)
            {
                (m_Order[0], m_Order[1]) = (m_Order[1], m_Order[0]);
            }

            for (int i = 0; i < count; i++)
            {
                m_Targets.Add(Pick(random, 2) == 0 ? Party.Red : Party.Blue);
            }
        }

        /// <summary>An index below <paramref name="count"/> from a random number 0..1 (1 included).</summary>
        private static int Pick(Func<float> random, int count)
        {
            float roll = random != null ? random() : 0f;
            int index = (int)(roll * count);
            return index < 0 ? 0 : index >= count ? count - 1 : index;
        }
    }
}
