using System;
using System.Collections.Generic;

namespace PoliticalShift.Characters
{
    /// <summary>
    /// The figures of one NPC review session in the order they were shown (#3654): rate the
    /// current one and the next comes, skip it, or go back to correct an earlier verdict.
    /// Every figure keeps its number (index) for the session; a verdict on a figure that
    /// already has one is a correction. Every figure is of a kind (voter, helper, guard); new
    /// figures are of <see cref="Kind"/>. Knows nothing of files or scenes.
    /// </summary>
    public class NpcReviewQueue
    {
        private readonly Func<int> m_NextSeed;
        private readonly List<int> m_Seeds = new();
        private readonly List<string> m_Verdicts = new();
        private readonly List<NpcReviewKind> m_Kinds = new();
        private int m_Position;

        /// <param name="nextSeed">Gives the seed of every new figure.</param>
        /// <param name="firstSeed">Seed of the first figure, 0 = from <paramref name="nextSeed"/> too.</param>
        /// <param name="kind">Kind of the first and every new figure, until <see cref="SetKind"/>.</param>
        public NpcReviewQueue(Func<int> nextSeed, int firstSeed = 0, NpcReviewKind kind = NpcReviewKind.Voter)
        {
            m_NextSeed = nextSeed ?? throw new ArgumentNullException(nameof(nextSeed));
            Kind = kind;
            AddFigure(firstSeed != 0 ? firstSeed : m_NextSeed());
        }

        /// <summary>Number of the figure on screen in this session, from 0.</summary>
        public int Index => m_Position;

        public int Seed => m_Seeds[m_Position];

        /// <summary>The kind of the figure on screen.</summary>
        public NpcReviewKind FigureKind => m_Kinds[m_Position];

        /// <summary>The kind of new figures.</summary>
        public NpcReviewKind Kind { get; private set; }

        /// <summary>The verdict the figure on screen already has (going back), null if none.</summary>
        public string Verdict => m_Verdicts[m_Position];

        /// <summary>The figure on screen is an earlier one, shown again to correct it.</summary>
        public bool IsRevisit => m_Position < m_Seeds.Count - 1;

        public bool CanGoBack => m_Position > 0;

        /// <summary>Verdicts of this session (corrections counted once, as corrected).</summary>
        public int OkCount => Count(NpcReviewRecord.Ok);

        public int RejectedCount => Count(NpcReviewRecord.Rejected);

        /// <summary>
        /// Records the verdict on the figure on screen and moves on: to a new figure, or
        /// after a correction back to the newest one. Returns what to write: the figure's
        /// seed and index, and whether it corrects an earlier verdict.
        /// </summary>
        public (int seed, int index, bool correction) Rate(bool ok)
        {
            int index = m_Position;
            bool correction = m_Verdicts[index] != null;
            m_Verdicts[index] = ok ? NpcReviewRecord.Ok : NpcReviewRecord.Rejected;
            int seed = m_Seeds[index];
            Forward();
            return (seed, index, correction);
        }

        /// <summary>Leaves the figure on screen without a verdict (an earlier one keeps its verdict).</summary>
        public void Skip() => Forward();

        /// <summary>Shows the figure before again, to correct its verdict. False at the first figure.</summary>
        public bool Back()
        {
            if (!CanGoBack)
                return false;

            m_Position--;
            return true;
        }

        /// <summary>
        /// New figures are of <paramref name="kind"/> from now on. Back to the newest figure;
        /// if it has no verdict yet it becomes one of the new kind (the same seed - the same
        /// face in the other clothes). Rated figures keep their kind.
        /// </summary>
        public void SetKind(NpcReviewKind kind)
        {
            Kind = kind;
            m_Position = m_Seeds.Count - 1;
            if (m_Verdicts[m_Position] == null)
                m_Kinds[m_Position] = kind;
        }

        private void Forward()
        {
            if (IsRevisit)
                m_Position = m_Seeds.Count - 1;
            else
                AddFigure(m_NextSeed());
        }

        private void AddFigure(int seed)
        {
            m_Seeds.Add(seed);
            m_Verdicts.Add(null);
            m_Kinds.Add(Kind);
            m_Position = m_Seeds.Count - 1;
        }

        private int Count(string verdict)
        {
            int count = 0;
            foreach (string v in m_Verdicts)
            {
                if (v == verdict)
                    count++;
            }

            return count;
        }
    }
}
