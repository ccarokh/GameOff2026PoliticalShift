using System;

namespace PoliticalShift.BallotMiniGame
{
    /// <summary>
    /// Ergebnis einer Session des Wahlzettel-Minigames: rohe Zählungen und wie sie
    /// geendet hat. Ob die Stimmen zählen und für wen, entscheidet das Spiel - das
    /// Minigame kennt nur Optionen (Zeilen auf dem Zettel), keine Parteien.
    ///
    /// Dazu, was die eigenen Stimmen wert sind (RewardUnits): alle mit dem besten
    /// Multiplikator, den die Serie in diesem Besuch erreicht hat (BestMultiplier) -
    /// 8 Stimmen × 2 = 16. -1 = nicht mitgezählt (z. B. alte Aufrufer), dann ist jede
    /// eigene Stimme 1 wert.
    /// </summary>
    public readonly struct BallotSessionSummary
    {
        private readonly int[] m_ValidPerOption;

        public BallotSessionSummary(int validVotes, int invalidVotes, BallotSessionResult result, int[] validPerOption)
            : this(validVotes, invalidVotes, result, validPerOption, -1f, 0, 1f)
        {
        }

        public BallotSessionSummary(int validVotes, int invalidVotes, BallotSessionResult result, int[] validPerOption,
            float rewardUnits, int bestStreak, float bestMultiplier)
            : this(validVotes, invalidVotes, result, validPerOption, rewardUnits, bestStreak, bestMultiplier, 0)
        {
        }

        public BallotSessionSummary(int validVotes, int invalidVotes, BallotSessionResult result, int[] validPerOption,
            float rewardUnits, int bestStreak, float bestMultiplier, int preparedUsed)
        {
            PreparedUsed = preparedUsed;
            ValidVotes = validVotes;
            InvalidVotes = invalidVotes;
            Result = result;
            m_ValidPerOption = validPerOption != null ? (int[])validPerOption.Clone() : Array.Empty<int>();
            RewardUnits = rewardUnits;
            BestStreak = bestStreak;
            BestMultiplier = bestMultiplier;
        }

        /// <summary>Vorbereitete Zettel (aus der Tasche), die in der Urne gelandet sind - sie sind verbraucht.</summary>
        public int PreparedUsed { get; }

        /// <summary>Gültige Zettel insgesamt.</summary>
        public int ValidVotes { get; }

        public int InvalidVotes { get; }

        public BallotSessionResult Result { get; }

        /// <summary>
        /// Die eigenen Stimmen mit dem besten Multiplikator des Besuchs (z. B. 8 Stimmen × 2 = 16);
        /// -1, wenn nicht mitgezählt.
        /// </summary>
        public float RewardUnits { get; }

        /// <summary>Die längste Serie eigener Stimmen in dieser Session.</summary>
        public int BestStreak { get; }

        /// <summary>Der beste Multiplikator dieser Session - er gilt für alle eigenen Stimmen (×1 ohne Serie).</summary>
        public float BestMultiplier { get; }

        /// <summary>Anzahl der Optionen, für die gezählt wurde.</summary>
        public int OptionCount => m_ValidPerOption != null ? m_ValidPerOption.Length : 0;

        /// <summary>Gültige Zettel mit dem Kreuz bei dieser Option (0 = erste Zeile); 0 außerhalb des Bereichs.</summary>
        public int ValidFor(int option)
        {
            return m_ValidPerOption != null && option >= 0 && option < m_ValidPerOption.Length ? m_ValidPerOption[option] : 0;
        }
    }
}
