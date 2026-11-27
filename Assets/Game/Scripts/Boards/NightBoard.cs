using System.Collections.Generic;
using PoliticalShift.Automation;
using PoliticalShift.Shop;
using TimeSystem;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PoliticalShift.Boards
{
    /**
     * The whiteboard by the punch clock at night (#3604). From the moment the polling station
     * closes until the next morning, the block "THE DAY" of the DayBoard gives way to "TONIGHT":
     * what the player has to do in the counting night, in the same lettering and on the same
     * timeline - the red dots are steps now, not hours:
     *
     *   1 GET A BOX            left of the door, before the poll workers
     *   2 COUNT AT YOUR TABLE  sort, fake if you dare, sign
     *   3 HAND IT IN           right of the door - only then it counts
     *   4 PUNCH OUT            when no box is left
     *
     * and under it the one rule of the night (the supervisor at the door: hands off), plus the
     * warning key for the player's bought poll worker - only while he has one.
     *
     * The rest of the board (today, the matchup, the ballot) holds at night too: the ballots on
     * the counting table are the ones of the day. The night block is built at runtime from a
     * copy of "THE DAY", so it is lettered exactly like it and the board's prefab stays as it
     * was drawn. It switches with the opening hours (ElectionSchedule.Voting), like the shift
     * screens (ShiftScreenCue), without a reload.
     *
     * Every word is a key of the string table "Hud" (NightKeys).
     */
    [RequireComponent(typeof(DayBoard))]
    public class NightBoard : LocalizedLabels
    {
        /// <summary>The key of the night block's head.</summary>
        public const string HeadKey = "board_head_night";

        /// <summary>The steps of the night, in order: what the line says.</summary>
        public static readonly string[] StepKeys = { "board_night_1", "board_night_2", "board_night_3", "board_night_4" };

        /// <summary>The small line under each step.</summary>
        public static readonly string[] NoteKeys = { "board_night_1_note", "board_night_2_note", "board_night_3_note", "board_night_4_note" };

        /// <summary>The rule of the night: the supervisor at the door.</summary>
        public const string SupervisorKey = "board_night_supervisor";

        /// <summary>The warning key for the bought poll worker ({0} = the key).</summary>
        public const string WarnLineKey = "board_night_warn";

        /// <summary>Every key the night block says.</summary>
        public static IEnumerable<string> NightKeys()
        {
            yield return HeadKey;
            foreach (string key in StepKeys)
            {
                yield return key;
            }

            foreach (string key in NoteKeys)
            {
                yield return key;
            }

            yield return SupervisorKey;
            yield return WarnLineKey;
        }

        [Tooltip("The block \"THE DAY\" of the DayBoard: hidden at night, and the night block is built as a copy of it.")]
        [SerializeField]
        private RectTransform m_Day;

        private RectTransform m_Night;
        private TMP_Text m_Head;
        private RectTransform m_HeadRule;
        private readonly List<TMP_Text> m_Numbers = new();
        private readonly List<TMP_Text> m_Steps = new();
        private readonly List<TMP_Text> m_Notes = new();
        private TMP_Text m_Supervisor;
        private TMP_Text m_Warn;
        private ScheduledWindow m_Voting;

        /// <summary>The night block is up.</summary>
        public bool IsNight { get; private set; }

        /// <summary>The night block, null before it is built.</summary>
        public RectTransform NightBlock => m_Night;

        /// <summary>The block "THE DAY".</summary>
        public RectTransform DayBlock => m_Day;

        /// <summary>The line of the bought poll worker, null before the night block is built.</summary>
        public TMP_Text WarnLine => m_Warn;

        /// <summary>
        /// Whether the board shows the night: once the polling station has closed - not in the
        /// morning before it opens, when the clock is short of the closing minute.
        /// </summary>
        public static bool ShowsNight(bool votingOpen, float elapsedMinutes, float votingEndMinute)
        {
            return !votingOpen && elapsedMinutes >= votingEndMinute;
        }

        #region Unity Event Functions

        protected override void Start()
        {
            Build();

            GameManager manager = GameManager.Instance;
            m_Voting = manager != null ? manager.Schedule.Voting : null;
            if (m_Voting != null)
            {
                m_Voting.Opened += OnVotingOpened;
                m_Voting.Closed += OnVotingClosed;
                GameClock clock = manager.Schedule.Clock;
                SetNight(ShowsNight(m_Voting.IsOpen, clock != null ? clock.ElapsedMinutes : 0f, m_Voting.EndMinute));
            }
            else
            {
                SetNight(false);
            }

            base.Start();
        }

        protected override void OnDestroy()
        {
            if (m_Voting != null)
            {
                m_Voting.Opened -= OnVotingOpened;
                m_Voting.Closed -= OnVotingClosed;
            }

            base.OnDestroy();
        }

        #endregion

        #region Public Methods

        /// <summary>Puts the night block up (true) or the block "THE DAY" back (false).</summary>
        public void SetNight(bool night)
        {
            Build();
            IsNight = night;
            if (m_Day != null)
            {
                m_Day.gameObject.SetActive(!night);
            }

            if (m_Night != null)
            {
                m_Night.gameObject.SetActive(night);
            }

            if (night)
            {
                // The bought poll worker may have been hired during the day.
                RunLocalization();
            }
        }

        /// <summary>Builds the night block from a copy of "THE DAY", once. Hidden until SetNight.</summary>
        public void Build()
        {
            if (m_Night != null || m_Day == null)
            {
                return;
            }

            m_Night = Instantiate(m_Day, m_Day.parent);
            m_Night.name = "Tonight";
            m_Night.gameObject.SetActive(false);

            // The copy of THE DAY: its head and rule, three dots with a time, a label and a note,
            // two rails between them, and the hours line under it.
            var dots = new List<RectTransform>();
            var rails = new List<RectTransform>();
            foreach (Transform child in m_Night)
            {
                var rect = (RectTransform)child;
                var text = child.GetComponent<TMP_Text>();
                if (child.name == "HeadDay")
                {
                    m_Head = text;
                    child.name = "HeadNight";
                }
                else if (child.name == "HeadDayRule")
                {
                    m_HeadRule = rect;
                    child.name = "HeadNightRule";
                }
                else if (child.name == "Dot")
                {
                    dots.Add(rect);
                }
                else if (child.name == "Rail")
                {
                    rails.Add(rect);
                }
                else if (child.name.StartsWith("Time"))
                {
                    m_Numbers.Add(text);
                }
                else if (child.name.StartsWith("Note"))
                {
                    m_Notes.Add(text);
                }
                else if (child.name == "Hours")
                {
                    m_Supervisor = text;
                }
                else if (text != null)
                {
                    m_Steps.Add(text);
                }
            }

            if (m_Numbers.Count < 3 || m_Steps.Count < 3 || m_Notes.Count < 3 || dots.Count < 3 || rails.Count < 1 || m_Supervisor == null)
            {
                Debug.LogWarning($"{name}: \"THE DAY\" is not laid out as expected - no night block.", this);
                Destroy(m_Night.gameObject);
                m_Night = null;
                return;
            }

            // One step more than the day has times: the fourth row, one row further down.
            float row = dots[1].anchoredPosition.y - dots[0].anchoredPosition.y;
            Shifted(rails[rails.Count - 1], row, "Rail"); // from the third dot down to the fourth
            m_Numbers.Add(Shifted(m_Numbers[2], row, "Time3"));
            m_Steps.Add(Shifted(m_Steps[2], row, "Step4"));
            m_Notes.Add(Shifted(m_Notes[2], row, "Note3"));
            Shifted(dots[2], row, "Dot");
            Move(m_Supervisor.rectTransform, row);
            m_Supervisor.name = "Supervisor";

            // The bought poll worker's line, under the supervisor's, in the red of the times.
            m_Warn = Shifted(m_Supervisor, row * 0.5f, "Warn");
            m_Warn.color = m_Numbers[0].color;

            for (int i = 0; i < m_Steps.Count; i++)
            {
                m_Steps[i].name = $"Step{i + 1}";
                m_Numbers[i].name = $"Number{i + 1}";
                m_Notes[i].name = $"Note{i + 1}";
            }
        }

        #endregion

        #region Protected

        protected override void WriteMore()
        {
            Build();
            if (m_Night == null)
            {
                return;
            }

            Set(m_Head, GetLocalizedTextFor(HeadKey, false));
            if (m_Head != null && m_HeadRule != null)
            {
                // The rule under a head is as long as the head is wide, as on the rest of the board.
                m_Head.ForceMeshUpdate();
                m_HeadRule.sizeDelta = new Vector2(m_Head.preferredWidth, m_HeadRule.sizeDelta.y);
            }

            for (int i = 0; i < StepKeys.Length && i < m_Steps.Count; i++)
            {
                Set(m_Numbers[i], (i + 1).ToString());
                Set(m_Steps[i], GetLocalizedTextFor(StepKeys[i], false));
                Set(m_Notes[i], GetLocalizedTextFor(NoteKeys[i], false));
            }

            Set(m_Supervisor, GetLocalizedTextFor(SupervisorKey, false));

            GameManager manager = GameManager.Instance;
            bool bought = manager != null && UpgradeEffects.BoughtHelperLevel(manager.Shop) > 0;
            if (m_Warn != null)
            {
                m_Warn.gameObject.SetActive(bought);
                string warn = GetLocalizedTextFor(WarnLineKey, false);
                Set(m_Warn, string.IsNullOrEmpty(warn) ? warn : string.Format(Hud.HudTexts.Culture, warn, WarnKey.KeyName));
            }
        }

        #endregion

        #region Private

        private void OnVotingOpened(ScheduledWindow window)
        {
            SetNight(false);
        }

        private void OnVotingClosed(ScheduledWindow window)
        {
            SetNight(true);
        }

        private static T Shifted<T>(T original, float by, string newName) where T : Component
        {
            T copy = Instantiate(original, original.transform.parent);
            copy.name = newName;
            Move((RectTransform)copy.transform, by);
            return copy;
        }

        private static void Move(RectTransform rect, float by)
        {
            rect.anchoredPosition += new Vector2(0f, by);
        }

        private static void Set(TMP_Text text, string value)
        {
            if (text != null && !string.IsNullOrEmpty(value))
            {
                text.text = value;
            }
        }

        #endregion
    }
}
