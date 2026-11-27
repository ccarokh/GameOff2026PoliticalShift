using System;

namespace PoliticalShift.BallotMiniGame
{
    /// <summary>Wie schwer die Wahlzettel zu lesen sind.</summary>
    public enum BallotDifficulty
    {
        /// <summary>Die Kandidaten stehen immer in derselben Reihenfolge, in Farbe.</summary>
        Normal,

        /// <summary>Jeder Zettel mischt die Reihenfolge neu.</summary>
        Shuffled,

        /// <summary>Gemischt und als Schwarz-Weiß-Kopie: nur der Name sagt, wer wo steht.</summary>
        ShuffledCopy,
    }

    /// <summary>
    /// Der Druck eines einzelnen Wahlzettels: welche Option (Kandidat) in welcher Zeile steht,
    /// ob er eine Schwarz-Weiß-Kopie ist und ob eine Zeile mehr darauf steht - der fehlgedruckte
    /// dritte Kandidat (BallotLayout.MisprintOption), der gar nicht zur Wahl steht. Zeilen zählen
    /// von oben (0 = oberste); die Kreise zum Ankreuzen liegen Zeile für Zeile an derselben Stelle
    /// (BallotLayout.CircleCenterPx), nur der Kandidat dahinter wechselt. default = der normale Zettel.
    /// </summary>
    public readonly struct BallotPrint
    {
        private readonly int[] m_RowOrder;

        /// <param name="rowOrder">Je Zeile (von oben) die Option, die dort steht; null = der Reihe nach.</param>
        /// <param name="grayscale">Als Schwarz-Weiß-Kopie gedruckt.</param>
        /// <param name="misprint">Eine Zeile mehr: der fehlgedruckte Kandidat.</param>
        public BallotPrint(int[] rowOrder, bool grayscale, bool misprint = false)
        {
            Misprint = misprint;
            m_RowOrder = IsPermutation(rowOrder, BallotLayout.RowCount(misprint)) ? (int[])rowOrder.Clone() : null;
            Grayscale = grayscale;
        }

        /// <summary>Schwarz-Weiß-Kopie: keine Farbe, nur Grau.</summary>
        public bool Grayscale { get; }

        /// <summary>Der Zettel zeigt den fehlgedruckten dritten Kandidaten.</summary>
        public bool Misprint { get; }

        /// <summary>So viele Zeilen hat dieser Zettel (mit Fehldruck eine mehr).</summary>
        public int RowCount => BallotLayout.RowCount(Misprint);

        /// <summary>Die Reihenfolge ist die übliche (Option = Zeile).</summary>
        public bool IsInOrder
        {
            get
            {
                if (m_RowOrder == null) return true;
                for (int row = 0; row < m_RowOrder.Length; row++)
                {
                    if (m_RowOrder[row] != row) return false;
                }

                return true;
            }
        }

        /// <summary>Ein ganz normaler Zettel: übliche Reihenfolge, in Farbe, ohne Fehldruck.</summary>
        public bool IsNormal => IsInOrder && !Grayscale && !Misprint;

        /// <summary>Die Reihenfolge je Zeile (eine Kopie), null = der Reihe nach.</summary>
        public int[] RowOrder => IsInOrder ? null : (int[])m_RowOrder.Clone();

        /// <summary>Die Zeile, in der <paramref name="option"/> steht.</summary>
        public int RowOf(int option)
        {
            if (m_RowOrder == null) return option;
            for (int row = 0; row < m_RowOrder.Length; row++)
            {
                if (m_RowOrder[row] == option) return row;
            }

            return option;
        }

        /// <summary>Die Option, die in Zeile <paramref name="row"/> steht.</summary>
        public int OptionInRow(int row)
        {
            return m_RowOrder != null && row >= 0 && row < m_RowOrder.Length ? m_RowOrder[row] : row;
        }

        /// <summary>
        /// Ein Zettel der Schwierigkeit <paramref name="difficulty"/>: gemischt wird mit
        /// <paramref name="random"/> (null = UnityEngine.Random).
        /// </summary>
        public static BallotPrint For(BallotDifficulty difficulty, Random random)
        {
            return For(difficulty, false, random);
        }

        /// <summary>
        /// Ein Zettel der Schwierigkeit <paramref name="difficulty"/>, mit
        /// <paramref name="misprint"/> samt fehlgedrucktem dritten Kandidaten; gemischt wird mit
        /// <paramref name="random"/> (null = UnityEngine.Random). Gemischt wandert auch der
        /// Fehldruck mit - er steht nicht immer unten.
        /// </summary>
        public static BallotPrint For(BallotDifficulty difficulty, bool misprint, Random random = null)
        {
            if (difficulty == BallotDifficulty.Normal) return new BallotPrint(null, false, misprint);

            var order = new int[BallotLayout.RowCount(misprint)];
            for (int i = 0; i < order.Length; i++) order[i] = i;
            for (int i = order.Length - 1; i > 0; i--)
            {
                int j = random != null ? random.Next(i + 1) : UnityEngine.Random.Range(0, i + 1);
                (order[i], order[j]) = (order[j], order[i]);
            }

            return new BallotPrint(order, difficulty == BallotDifficulty.ShuffledCopy, misprint);
        }

        /// <summary>Ein Schlüssel für zwischengespeicherte Drucke ("01", "10g", "201mg" ...).</summary>
        public string Key
        {
            get
            {
                int rows = RowCount;
                var key = new char[rows + (Misprint ? 1 : 0) + (Grayscale ? 1 : 0)];
                for (int row = 0; row < rows; row++) key[row] = (char)('0' + OptionInRow(row));
                int next = rows;
                if (Misprint) key[next++] = 'm';
                if (Grayscale) key[next] = 'g';
                return new string(key);
            }
        }

        private static bool IsPermutation(int[] order, int rows)
        {
            if (order == null || order.Length != rows) return false;
            var seen = new bool[order.Length];
            foreach (int option in order)
            {
                if (option < 0 || option >= order.Length || seen[option]) return false;
                seen[option] = true;
            }

            return true;
        }
    }
}
