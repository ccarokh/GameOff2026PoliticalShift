using System;

namespace PoliticalShift.BallotMiniGame
{
    /// <summary>
    /// Gibt die Drucke eines Stapels der Reihe nach aus - und nie zweimal hintereinander
    /// dieselbe Reihenfolge.
    ///
    /// Zur Wahl stehen nur zwei Kandidaten (BallotLayout.OptionCount), ein gemischter Zettel
    /// hat also nur zwei mögliche Reihenfolgen (mit Fehldruck sechs). Einfach gewürfelt kommt
    /// damit im Schnitt jeder zweite Zettel genauso heraus wie der davor - der Stapel wirkt
    /// dann gar nicht gemischt.
    ///
    /// Wie streng die Regel ist, hängt davon ab, wie viel es zu mischen gibt:
    /// - Ab drei möglichen Reihenfolgen (Fehldruck) kommt nie zweimal dieselbe hintereinander.
    /// - Bei nur zwei möglichen Reihenfolgen wäre das striktes Abwechseln - nach zwei Zetteln
    ///   wüsste der Spieler, was kommt. Dort darf sich eine Reihenfolge einmal wiederholen,
    ///   aber nie ein drittes Mal: der Wurf bleibt eine Überraschung, die Momente mit vier
    ///   gleichen Zetteln fallen weg.
    ///
    /// Normale Zettel (BallotDifficulty.Normal) stehen immer gleich: da gibt es nichts zu
    /// mischen, und die Regel hält sich heraus.
    ///
    /// Reine Regel, testbar im EditMode.
    /// </summary>
    public sealed class BallotShuffle
    {
        /// <summary>So oft wird neu gewürfelt, bevor die Reihenfolge erzwungen wird.</summary>
        const int MaxTries = 8;

        readonly Random random;
        int[] last;
        int repeats;

        /// <param name="random">Womit gemischt wird; null = UnityEngine.Random.</param>
        public BallotShuffle(Random random = null)
        {
            this.random = random;
        }

        /// <summary>Die Reihenfolge des zuletzt ausgegebenen Zettels (eine Kopie), null = noch keiner.</summary>
        public int[] Last => last != null ? (int[])last.Clone() : null;

        /// <summary>
        /// Der Druck des nächsten Zettels: gemischt, aber nie in der Reihenfolge des Zettels
        /// davor.
        /// </summary>
        public BallotPrint Next(BallotDifficulty difficulty, bool misprint)
        {
            if (difficulty == BallotDifficulty.Normal)
            {
                // Alle Zettel gleich: der nächste darf wieder aussehen wie dieser.
                last = null;
                repeats = 0;
                return BallotPrint.For(difficulty, misprint, random);
            }

            // Bei zwei Reihenfolgen darf sich eine einmal wiederholen, sonst wird aus der Regel
            // ein Takt, den man mitzählen kann.
            int allowed = BallotLayout.RowCount(misprint) > 2 ? 0 : 1;
            for (int tries = 0; tries < MaxTries; tries++)
            {
                BallotPrint print = BallotPrint.For(difficulty, misprint, random);
                if (!IsLikeLast(print) || repeats < allowed)
                {
                    Remember(print);
                    return print;
                }
            }

            // Ging es so oft nicht, wird die letzte Reihenfolge weitergedreht - die ist sicher
            // eine andere.
            var forced = new BallotPrint(Rotated(last), difficulty == BallotDifficulty.ShuffledCopy, misprint);
            Remember(forced);
            return forced;
        }

        /// <summary>Ein neuer Stapel beginnt: der erste Zettel darf jede Reihenfolge haben.</summary>
        public void Reset()
        {
            last = null;
            repeats = 0;
        }

        /// <summary>Steht auf <paramref name="print"/> dasselbe wie auf dem Zettel davor?</summary>
        bool IsLikeLast(BallotPrint print)
        {
            if (last == null || last.Length != print.RowCount) return false;
            for (int row = 0; row < last.Length; row++)
            {
                if (last[row] != print.OptionInRow(row)) return false;
            }

            return true;
        }

        void Remember(BallotPrint print)
        {
            repeats = IsLikeLast(print) ? repeats + 1 : 0;
            last = new int[print.RowCount];
            for (int row = 0; row < last.Length; row++) last[row] = print.OptionInRow(row);
        }

        /// <summary>Dieselben Optionen, jede eine Zeile weiter nach oben.</summary>
        static int[] Rotated(int[] order)
        {
            var rotated = new int[order.Length];
            for (int row = 0; row < order.Length; row++) rotated[row] = order[(row + 1) % order.Length];
            return rotated;
        }
    }
}
