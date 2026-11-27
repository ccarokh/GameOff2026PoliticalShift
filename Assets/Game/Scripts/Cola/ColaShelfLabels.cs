using TMPro;
using UnityEngine;

namespace PoliticalShift.Cola
{
    /**
     * The labels on the four shelves of the vending machine (#3512): "RED COLA · ..." under
     * every row of cans. Rows one and three hold the red side's cans, two and four the blue
     * side's, so each candidate has two lines - the running duel's (DuelCandidate.ShelfKeys),
     * keys of the string table "Hud". Without a duel they are the machine's own lines
     * (cola_red_1 ... cola_blue_2). The texts size themselves to fit their strip.
     */
    public class ColaShelfLabels : LocalizedLabels
    {
        public const string RedKey1 = "cola_red_1";
        public const string RedKey2 = "cola_red_2";
        public const string BlueKey1 = "cola_blue_1";
        public const string BlueKey2 = "cola_blue_2";

        [Tooltip("The labels of the red side's rows, upper first.")]
        [SerializeField]
        private TMP_Text[] m_Red = new TMP_Text[0];

        [Tooltip("The labels of the blue side's rows, upper first.")]
        [SerializeField]
        private TMP_Text[] m_Blue = new TMP_Text[0];

        public TMP_Text[] RedLabels => m_Red;

        public TMP_Text[] BlueLabels => m_Blue;

        /// <summary>The key of row <paramref name="row"/> (0 = upper) of <paramref name="party"/>'s side.</summary>
        public static string KeyOf(Party party, int row)
        {
            Duels.DuelCandidate candidate = GameManager.CandidateOf(party);
            if (candidate != null && candidate.ShelfKeys != null && row < candidate.ShelfKeys.Length
                && !string.IsNullOrEmpty(candidate.ShelfKeys[row]))
            {
                return candidate.ShelfKeys[row];
            }

            return party == Party.Red ? (row == 0 ? RedKey1 : RedKey2) : (row == 0 ? BlueKey1 : BlueKey2);
        }

        protected override void WriteMore()
        {
            Write(m_Red, Party.Red);
            Write(m_Blue, Party.Blue);
        }

        private void Write(TMP_Text[] labels, Party party)
        {
            if (labels == null)
            {
                return;
            }

            for (int row = 0; row < labels.Length; row++)
            {
                if (labels[row] == null)
                {
                    continue;
                }

                string text = GetLocalizedTextFor(KeyOf(party, row), false);
                if (!string.IsNullOrEmpty(text))
                {
                    labels[row].text = text;
                }
            }
        }
    }
}
