using System;
using System.Collections.Generic;

namespace PoliticalShift.BallotMiniGame
{
    /// <summary>
    /// Ein Stapel ausgefüllter Stimmzettel, der ausgezählt wird (z. B. eine Urne): die Zettel,
    /// die noch drin sind, und die sortierten Fächer (je Option und Ungültig). Ein Zettel ist
    /// die Option, für die er zählt, oder <see cref="Invalid"/>.
    ///
    /// Abschließen (TryClose) geht, sobald jeder Zettel in einem Fach liegt.
    ///
    /// Reiner C#-Zustand, testbar im EditMode.
    /// </summary>
    public class CountingBatch
    {
        /// <summary>Ein Zettel, der für niemanden zählt.</summary>
        public const int Invalid = -1;

        private readonly List<int> m_Remaining;
        private readonly int[] m_Piles = new int[BallotLayout.OptionCount];

        public CountingBatch(IEnumerable<int> ballots)
        {
            m_Remaining = new List<int>(ballots ?? Array.Empty<int>());
            for (int i = 0; i < m_Remaining.Count; i++)
            {
                m_Remaining[i] = Normalize(m_Remaining[i]);
            }

            Target = m_Remaining.Count;
        }

        /// <summary>So viele Zettel waren am Anfang drin.</summary>
        public int Target { get; }

        /// <summary>Zettel, die noch in der Urne sind.</summary>
        public int Remaining => m_Remaining.Count;

        /// <summary>Die Zettel, die noch in der Urne sind (der zuletzt genannte kommt als nächster).</summary>
        public IReadOnlyList<int> RemainingBallots => m_Remaining;

        public int InvalidPile { get; private set; }

        public bool IsClosed { get; private set; }

        /// <summary>Zettel, die auf einem anderen Stapel liegen, als sie aus der Urne kamen (gefälscht).</summary>
        public int Changed { get; private set; }

        /// <summary>Zettel in den Fächern.</summary>
        public int Counted
        {
            get
            {
                int sum = InvalidPile;
                foreach (int pile in m_Piles)
                {
                    sum += pile;
                }

                return sum;
            }
        }

        /// <summary>Jeder Zettel liegt in einem Fach: das Protokoll lässt sich unterschreiben.</summary>
        public bool CanClose => !IsClosed && m_Remaining.Count == 0 && Counted == Target;

        /// <summary>Zettel im Fach von <paramref name="option"/> (Invalid = das Fach der ungültigen).</summary>
        public int Pile(int option)
        {
            if (option == Invalid)
            {
                return InvalidPile;
            }

            return option >= 0 && option < m_Piles.Length ? m_Piles[option] : 0;
        }

        /// <summary>
        /// Wie die Urne gerade zählen würde: Fächer plus die Zettel, die noch drin sind.
        /// Für Invalid die ungültigen.
        /// </summary>
        public int CountNow(int option)
        {
            option = Normalize(option);
            int count = Pile(option);
            foreach (int ballot in m_Remaining)
            {
                if (ballot == option)
                {
                    count++;
                }
            }

            return count;
        }

        /// <summary>Nimmt den nächsten Zettel aus der Urne. False, wenn sie leer ist.</summary>
        public bool TryTakeNext(out int ballot)
        {
            if (m_Remaining.Count == 0 || IsClosed)
            {
                ballot = Invalid;
                return false;
            }

            ballot = m_Remaining[m_Remaining.Count - 1];
            m_Remaining.RemoveAt(m_Remaining.Count - 1);
            return true;
        }

        /// <summary>Legt einen Zettel zurück in die Urne (z. B. wer den Tisch verlässt). Er kommt als nächster wieder.</summary>
        public void PutBack(int ballot)
        {
            if (!IsClosed)
            {
                m_Remaining.Add(Normalize(ballot));
            }
        }

        /// <summary>Legt einen Zettel in das Fach, für das er zählt.</summary>
        public void File(int ballot)
        {
            if (IsClosed)
            {
                return;
            }

            ballot = Normalize(ballot);
            if (ballot == Invalid)
            {
                InvalidPile++;
            }
            else
            {
                m_Piles[ballot]++;
            }
        }

        /// <summary>Legt einen Zettel, der als <paramref name="original"/> aus der Urne kam, in das Fach von <paramref name="ballot"/>.</summary>
        public void File(int ballot, int original)
        {
            if (IsClosed)
            {
                return;
            }

            File(ballot);
            if (Normalize(ballot) != Normalize(original))
            {
                Changed++;
            }
        }

        /// <summary>Unterschreibt das Protokoll, wenn es geht (CanClose).</summary>
        public bool TryClose()
        {
            if (!CanClose)
            {
                return false;
            }

            IsClosed = true;
            return true;
        }

        private static int Normalize(int ballot)
        {
            return ballot >= 0 && ballot < BallotLayout.OptionCount ? ballot : Invalid;
        }
    }
}
