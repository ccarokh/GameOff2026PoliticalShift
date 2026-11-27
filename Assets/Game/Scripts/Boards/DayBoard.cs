using System;
using System.Collections.Generic;
using PoliticalShift.BallotMiniGame;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PoliticalShift.Boards
{
    /**
     * The whiteboard on the north wall of the storeroom, beside the punch clock: what
     * the player needs to know about the day he is about to work, and nothing else.
     * Four blocks, read left to right (the "Zeitachse" layout):
     *
     *   TODAY        which day of the campaign, which election (ElectionStage.Name)
     *   THE DAY      the three times that matter and how long each half runs
     *   MATCHUP      the two candidates as cards, the player's party on the left
     *   THE BALLOT   the ballot of this election, printed the way the booths print it
     *
     * Everything comes from the running election, so the board tells the truth on
     * every rung of the ladder: the hours from ElectionStage, the parties from the
     * GameManager, the ballot from BallotDifficultyRules. The misprint card only
     * shows on the elections that print the third candidate.
     *
     * Every word is a key of the string table "Hud" - names of people and parties
     * come from the GameSettings, which are the same in every language.
     * The plan of the building hangs on the other wall (RoomPlanBoard).
     */
    public class DayBoard : LocalizedLabels
    {
        /// <summary>One of the two candidate cards: what takes the party's colour, the poster and the names.</summary>
        [Serializable]
        public class PartyCard
        {
            [Tooltip("Everything that takes the party's colour: the card's header, the magnet that holds it.")]
            public Graphic[] Tinted;

            [Tooltip("The campaign poster of the party - the same one that hangs in the corridor.")]
            public RawImage Portrait;

            public TMP_Text PartyName;

            [Tooltip("The name printed on the poster itself, in its top banner.")]
            public TMP_Text Candidate;

            [Tooltip("The small line under the portrait.")]
            public TMP_Text Slogan;

            [Tooltip("The banner at the foot of the poster.")]
            public TMP_Text Claim;

            [Tooltip("The snoring over the blue candidate - on his poster only.")]
            public GameObject Snooze;
        }

        /// <summary>One row of the ballot drawn on the board.</summary>
        [Serializable]
        public class BallotRow
        {
            public GameObject Root;

            public Graphic Swatch;

            public TMP_Text Name;
        }

        [Header("Today")]
        [SerializeField]
        private TMP_Text m_DayLine;

        [SerializeField]
        private TMP_Text m_ElectionName;

        [Header("The day")]
        [Tooltip("The three clock times, in this order: doors open, doors shut, last box signed.")]
        [SerializeField]
        private TMP_Text[] m_Times = Array.Empty<TMP_Text>();

        [SerializeField]
        private TMP_Text m_Hours;

        [Header("Matchup")]
        [SerializeField]
        private PartyCard m_You;

        [SerializeField]
        private PartyCard m_Them;

        [Header("The ballot")]
        [Tooltip("The two party rows first, the misprinted third candidate last.")]
        [SerializeField]
        private BallotRow[] m_Rows = Array.Empty<BallotRow>();

        [SerializeField]
        private TMP_Text m_PrintLine;

        [SerializeField]
        private TMP_Text m_Hint;

        [SerializeField]
        private GameObject m_MisprintCard;

        [SerializeField]
        private TMP_Text m_MisprintHead;

        [Header("The campaign posters from the corridor")]
        [SerializeField]
        private Texture m_RedPoster;

        [SerializeField]
        private Texture m_BluePoster;

        [Header("Colours of a black-and-white copy")]
        [SerializeField]
        private Color m_CopyInk = new Color32(0x8D, 0x8A, 0x85, 0xFF);

        [SerializeField]
        private Color m_CopyFaint = new Color32(0xB9, 0xB6, 0xB0, 0xFF);

        [SerializeField]
        private Color m_MisprintInk = new Color32(0x87, 0x83, 0x7C, 0xFF);

        private GameManager m_Manager;

        /// <summary>Where the ballot rows sit when all three are printed.</summary>
        private float[] m_RowHome;

        public TMP_Text DayLineText => m_DayLine;

        public TMP_Text ElectionNameText => m_ElectionName;

        public TMP_Text HoursText => m_Hours;

        public IEnumerable<TMP_Text> TimeTexts()
        {
            return m_Times ?? Array.Empty<TMP_Text>();
        }

        public IEnumerable<BallotRow> BallotRows()
        {
            return m_Rows ?? Array.Empty<BallotRow>();
        }

        public IEnumerable<PartyCard> Cards()
        {
            yield return m_You;
            yield return m_Them;
        }

        /// <summary>The two campaign posters, red first.</summary>
        public IEnumerable<Texture> Posters()
        {
            yield return m_RedPoster;
            yield return m_BluePoster;
        }

        /// <summary>Every text the board writes itself - the rest has to come from a key.</summary>
        public IEnumerable<TMP_Text> RuntimeTexts()
        {
            yield return m_DayLine;
            yield return m_ElectionName;
            yield return m_Hours;
            yield return m_PrintLine;
            yield return m_Hint;
            yield return m_MisprintHead;
            foreach (TMP_Text time in TimeTexts())
            {
                yield return time;
            }

            foreach (PartyCard card in Cards())
            {
                if (card == null)
                {
                    continue;
                }

                yield return card.PartyName;
                yield return card.Candidate;
                yield return card.Slogan;
                yield return card.Claim;
            }

            foreach (BallotRow row in BallotRows())
            {
                if (row != null)
                {
                    yield return row.Name;
                }
            }
        }

        #region Unity Event Functions

        protected override void Start()
        {
            m_Manager = GameManager.Instance;
            if (m_Manager != null)
            {
                m_Manager.StageNameChanged += RunLocalization;
            }

            base.Start();
        }

        protected override void OnDestroy()
        {
            if (m_Manager != null)
            {
                m_Manager.StageNameChanged -= RunLocalization;
            }

            base.OnDestroy();
        }

        #endregion

        #region Public Methods

        /// <summary>The clock time of a whole game hour, as the board writes it: "20:00".</summary>
        public static string Clock(int hour)
        {
            return hour.ToString("00") + ":00";
        }

        /// <summary>Hours the counting runs: from the closing over midnight to the end of the night.</summary>
        public static int CountingHours(int closeHour, int countingEndHour)
        {
            int hours = 24 - closeHour + countingEndHour;
            return hours <= 0 ? hours + 24 : hours;
        }

        /// <summary>The key of the line that says how this election's ballots are printed.</summary>
        public static string PrintKey(BallotDifficulty difficulty)
        {
            switch (difficulty)
            {
                case BallotDifficulty.Shuffled: return "board_print_shuffled";
                case BallotDifficulty.ShuffledCopy: return "board_print_copy";
                default: return "board_print_normal";
            }
        }

        /// <summary>The key of the line that says what that means for the player.</summary>
        public static string HintKey(BallotDifficulty difficulty)
        {
            switch (difficulty)
            {
                case BallotDifficulty.Shuffled: return "board_hint_shuffled";
                case BallotDifficulty.ShuffledCopy: return "board_hint_copy";
                default: return "board_hint_normal";
            }
        }

        #endregion

        #region Protected

        protected override void WriteMore()
        {
            GameManager manager = GameManager.Instance;
            ElectionStage stage = manager != null ? manager.Stage : null;
            BallotDifficulty difficulty = stage != null ? stage.Ballots : BallotDifficulty.Normal;
            bool misprint = stage != null && stage.Misprint;

            WriteDay(manager, stage);
            WriteTimes(stage);
            WriteMatchup(manager);
            WriteBallot(manager, difficulty, misprint);
        }

        #endregion

        #region Private

        private string Format(string key, params object[] args)
        {
            string text = GetLocalizedTextFor(key, false);
            if (string.IsNullOrEmpty(text) || args == null || args.Length == 0)
            {
                return text ?? string.Empty;
            }

            try
            {
                return string.Format(Hud.HudTexts.Culture, text, args);
            }
            catch (FormatException)
            {
                return text;
            }
        }

        private void WriteDay(GameManager manager, ElectionStage stage)
        {
            int day = manager != null ? Mathf.Max(1, manager.Campaign.Day) : 1;
            int election = manager != null ? manager.Election : 1;
            int count = manager != null && manager.Ladder != null ? manager.Ladder.Count : ElectionLadder.DefaultCount;

            Set(m_DayLine, Format("board_day_line", day, election, count));

            if (m_ElectionName == null)
            {
                return;
            }

            // The name of the election lives in the same table; the GameManager has it
            // ready once the table has loaded and tells us again when it changes
            // (StageNameChanged). Before that we look its key up ourselves, so the board
            // never shows the name of the wrong election.
            string name = manager != null ? manager.StageName : string.Empty;
            if (string.IsNullOrEmpty(name) && stage != null && !stage.Name.IsEmpty)
            {
                string key = stage.Name.TableEntryReference.Key;
                if (!string.IsNullOrEmpty(key))
                {
                    name = GetLocalizedTextFor(key, false);
                }
            }

            if (!string.IsNullOrEmpty(name))
            {
                m_ElectionName.text = name;
            }
        }

        private void WriteTimes(ElectionStage stage)
        {
            int open = stage != null ? stage.OpenHour : 8;
            int close = stage != null ? stage.CloseHour : 20;
            int end = stage != null ? stage.CountingEndHour : 6;

            if (m_Times != null)
            {
                int[] hours = { open, close, end };
                for (int i = 0; i < m_Times.Length && i < hours.Length; i++)
                {
                    Set(m_Times[i], Clock(hours[i]));
                }
            }

            Set(m_Hours, Format("board_hours", Mathf.Max(0, close - open), CountingHours(close, end)));
        }

        private void WriteMatchup(GameManager manager)
        {
            Party player = manager != null ? manager.PlayerParty : Party.Red;
            Party opponent = manager != null ? manager.OpponentParty : Party.Blue;

            WriteCard(m_You, player);
            WriteCard(m_Them, opponent);
        }

        private void WriteCard(PartyCard card, Party party)
        {
            if (card == null)
            {
                return;
            }

            Color colour = GameManager.PartyColorOf(party);
            if (card.Tinted != null)
            {
                foreach (Graphic graphic in card.Tinted)
                {
                    if (graphic != null)
                    {
                        graphic.color = colour;
                    }
                }
            }

            // The running duel's candidate (#3512): his poster - the corridor's - and its lines.
            // Without a duel the board shows the posters it was built with.
            PoliticalShift.Duels.DuelCandidate candidate = GameManager.CandidateOf(party);
            bool red = party == Party.Red;

            if (card.Portrait != null)
            {
                Texture poster = candidate != null && candidate.Poster != null ? candidate.Poster
                    : red ? m_RedPoster : m_BluePoster;
                if (poster != null)
                {
                    card.Portrait.texture = poster;
                }
            }

            Set(card.PartyName, GetLocalizedTextFor(GameManager.PartyNameKeyOf(party), false));
            Set(card.Candidate, GameManager.CandidateNameOf(party).ToUpperInvariant());
            Set(card.Slogan, Upper(GetLocalizedTextFor(candidate != null ? candidate.SloganKey
                : red ? "poster_slogan_red" : "poster_slogan_blue", false)));
            Set(card.Claim, Upper(GetLocalizedTextFor(candidate != null ? candidate.ClaimKey
                : red ? "poster_claim_red" : "poster_claim_blue", false)));

            if (card.Snooze != null)
            {
                // Only the blue candidate of the old posters sleeps through his own campaign;
                // a duel's poster carries its snoring in the picture.
                card.Snooze.SetActive(candidate == null && !red);
            }
        }

        private void WriteBallot(GameManager manager, BallotDifficulty difficulty, bool misprint)
        {
            bool grey = difficulty == BallotDifficulty.ShuffledCopy;
            bool shuffled = difficulty != BallotDifficulty.Normal;

            Party player = manager != null ? manager.PlayerParty : Party.Red;
            Party opponent = manager != null ? manager.OpponentParty : Party.Blue;

            // A shuffled ballot is printed in a new order for every voter; the board shows
            // one of them, with the opponent on top, so the player sees that it moves.
            Party[] order = shuffled ? new[] { opponent, player } : new[] { Party.Red, Party.Blue };

            if (m_Rows != null)
            {
                CentreRows(misprint);
                for (int i = 0; i < m_Rows.Length; i++)
                {
                    BallotRow row = m_Rows[i];
                    if (row == null)
                    {
                        continue;
                    }

                    bool isMisprint = i >= order.Length;
                    if (row.Root != null)
                    {
                        row.Root.SetActive(!isMisprint || misprint);
                    }

                    if (isMisprint)
                    {
                        if (row.Swatch != null)
                        {
                            row.Swatch.color = grey ? m_CopyFaint : m_MisprintInk;
                        }

                        Set(row.Name, BallotLayout.DefaultMisprintName);
                        continue;
                    }

                    if (row.Swatch != null)
                    {
                        row.Swatch.color = grey ? m_CopyInk : GameManager.PartyColorOf(order[i]);
                    }

                    Set(row.Name, GameManager.CandidateNameOf(order[i]));
                }
            }

            Set(m_PrintLine, GetLocalizedTextFor(PrintKey(difficulty), false));
            Set(m_Hint, GetLocalizedTextFor(HintKey(difficulty), false));

            if (m_MisprintCard != null)
            {
                m_MisprintCard.SetActive(misprint);
            }

            if (misprint)
            {
                Set(m_MisprintHead, Format("board_bob", BallotLayout.DefaultMisprintName));
            }
        }

        /// <summary>
        /// A ballot without the misprint has one row less, which would leave its place
        /// empty at the foot of the sheet. The two that are left move down half a row,
        /// so they sit in the middle of the paper the way a printed ballot does.
        /// </summary>
        private void CentreRows(bool misprint)
        {
            if (m_Rows.Length == 0 || m_Rows[0] == null || m_Rows[0].Root == null)
            {
                return;
            }

            var first = (RectTransform)m_Rows[0].Root.transform;
            if (m_RowHome == null)
            {
                m_RowHome = new float[m_Rows.Length];
                for (int i = 0; i < m_Rows.Length; i++)
                {
                    m_RowHome[i] = m_Rows[i] != null && m_Rows[i].Root != null
                        ? ((RectTransform)m_Rows[i].Root.transform).anchoredPosition.y
                        : 0f;
                }
            }

            float shift = misprint ? 0f : first.rect.height * 0.5f;
            for (int i = 0; i < m_Rows.Length; i++)
            {
                if (m_Rows[i] == null || m_Rows[i].Root == null)
                {
                    continue;
                }

                var rect = (RectTransform)m_Rows[i].Root.transform;
                rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, m_RowHome[i] - shift);
            }
        }

        private static void Set(TMP_Text text, string value)
        {
            if (text != null && !string.IsNullOrEmpty(value))
            {
                text.text = value;
            }
        }

        /// <summary>A poster line in capitals, as it is printed - in the language's own capitals.</summary>
        private static string Upper(string value)
        {
            return string.IsNullOrEmpty(value) ? value : value.ToUpper(Hud.HudTexts.Culture);
        }

        #endregion
    }
}
