using Hud;
using PoliticalShift.Hud;
using PoliticalShift.Sounds;
using TimeSystem;
using UnityEngine;

namespace PoliticalShift.ShiftScreens
{
    /**
     * Watches the opening hours and puts the shift screens up: the day screen when the polling
     * station opens, the halftime screen when it closes (ShiftScreen). Nothing else decides when
     * they come - the windows do (ElectionSchedule.Voting), so an upgrade that moves the opening
     * hour moves the screen with it.
     *
     * The day's end (#3688): when the polling station closes, the clock stands still, a stamp
     * like the counting table's SIGNED says the day shift is over and the whistle blows in the
     * background. StampSeconds later the TV switches off (TvSwitch) and on again with the
     * halftime screen. A shift screen that is closed switches off; once it is black, the game
     * switches on again - the time and the cards stay held until its picture is whole.
     *
     * The GameManager creates one of these with the HUD; it lives as long as the level does.
     */
    public sealed class ShiftScreenCue : MonoBehaviour
    {
        /// <summary>How long the day's-end stamp stands before the TV switches off (s, game paused not counted).</summary>
        public const float StampSeconds = 2f;

        /// <summary>Over the HUD, under the shift screen (1050).</summary>
        private const int StampSortingOrder = 1045;

        private ElectionSchedule m_Schedule;
        private GameManager m_Manager;
        private ShiftScreen m_Screen;
        private HudTexts m_Texts;
        private HudStamp m_Stamp;

        /// <summary>How long the day's-end stamp has stood; negative while there is none.</summary>
        private float m_StampAge = -1f;

        private bool m_Holding;

        /// <summary>The day's-end stamp is up (#3688): the HUD's own title cards keep quiet under it.</summary>
        public static bool IsDayEnding { get; private set; }

        #region Unity Event Functions

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            IsDayEnding = false;
        }

        private void Start()
        {
            m_Manager = GameManager.Instance;
            if (m_Manager == null)
            {
                return;
            }

            m_Texts = new HudTexts();
            m_Schedule = m_Manager.Schedule;
            m_Schedule.Voting.Opened += OnVotingOpened;
            m_Schedule.Voting.Closed += OnVotingClosed;

            // The day usually starts with the station already open - the window opened before
            // anything could listen, so Opened will not come. Only at the very beginning of the
            // run, so loading into a running day does not put the screen up again.
            GameClock clock = m_Schedule.Clock;
            float elapsed = clock != null ? clock.ElapsedMinutes : 0f;
            if (m_Schedule.Voting.IsOpen && elapsed <= m_Schedule.Voting.StartMinute + 1f)
            {
                Show(ShiftMoment.DayStart);
            }
        }

        private void Update()
        {
            if (m_StampAge < 0f)
            {
                return;
            }

            // The pause menu over the stamp: the stamp waits behind it, and so does the switch.
            bool paused = m_Manager != null && m_Manager.IsPaused;
            if (m_Stamp != null)
            {
                m_Stamp.Tick(!paused);
            }

            if (!paused)
            {
                // In the TV's steps: a long frame (the counting opens at the same moment) must not cut the two seconds short.
                m_StampAge += Mathf.Min(Time.unscaledDeltaTime, TvSwitch.MaxStep);
            }

            if (m_StampAge >= StampSeconds && !paused && !TvSwitch.IsBusy)
            {
                m_StampAge = -1f;
                TvSwitch.Instance.SwitchOff(null, OnDayEndBlack);
            }
        }

        private void OnDestroy()
        {
            IsDayEnding = false;
            Release();
            if (m_Texts != null)
            {
                m_Texts.Dispose();
            }

            if (m_Schedule == null)
            {
                return;
            }

            m_Schedule.Voting.Opened -= OnVotingOpened;
            m_Schedule.Voting.Closed -= OnVotingClosed;
        }

        #endregion

        private void OnVotingOpened(ScheduledWindow window)
        {
            Show(ShiftMoment.DayStart);
        }

        private void OnVotingClosed(ScheduledWindow window)
        {
            // Every postal ballot in before the standing is read: the headline has to be the number
            // the night really starts from (#3620), not one the rest of the pile changes a frame later.
            PoliticalShift.Counting.CountingCentre centre = PoliticalShift.Counting.CountingCentre.Instance;
            if (centre != null)
            {
                centre.CompletePostalVotes();
            }

            EndDay();
        }

        /// <summary>The day shift is over (#3688): the clock stands, the stamp, the whistle - the switch to the night follows in Update.</summary>
        private void EndDay()
        {
            if (m_Screen != null || m_StampAge >= 0f)
            {
                return;
            }

            Hold();
            if (m_Stamp == null)
            {
                BuildStamp();
            }

            string time = m_Manager != null && m_Manager.Clock != null ? m_Manager.Clock.TimeOfDay.ToString() : string.Empty;
            // Up until the screen is black: the switch photographs it on the way out.
            m_Stamp.Show(HudColors.Amber, T("shift_over_title", "DAY SHIFT OVER"), T("shift_over_sub", "Polls closed at {0}", time), 60f);
            m_StampAge = 0f;
            IsDayEnding = true;
            Sfx.PlayUi(SfxSound.ShiftOver);
        }

        private void BuildStamp()
        {
            HudSettings settings = m_Manager != null ? m_Manager.HudSettings : null;
            Font heavy = settings != null ? settings.HeavyFont : null;
            Font bold = settings != null ? settings.BoldFont : null;
            Canvas canvas = HudUi.Canvas("Day End Stamp", StampSortingOrder, transform);
            // Where SIGNED stands at the counting table, a little over the middle.
            m_Stamp = HudStamp.Create("Day Shift Over", canvas.transform, heavy, bold, new Vector2(0f, 40f));
        }

        /// <summary>The screen is black after the day's end: the stamp goes, the halftime screen switches on.</summary>
        private void OnDayEndBlack()
        {
            if (this == null)
            {
                return;
            }

            if (m_Stamp != null)
            {
                m_Stamp.Hide();
            }

            IsDayEnding = false;

            // The screen holds the time and the cards itself from here on.
            Show(ShiftMoment.Halftime);
            Release();
        }

        /// <summary>One screen at a time; a second cue while one is up is dropped.</summary>
        private void Show(ShiftMoment moment)
        {
            if (m_Screen != null)
            {
                return;
            }

            m_Screen = new GameObject("Shift Screen").AddComponent<ShiftScreen>();
            m_Screen.Closed += OnClosed;
            m_Screen.Show(moment);
        }

        /// <summary>The screen is black after a shift screen (#3688): the game switches on, held until it is whole.</summary>
        private void OnClosed()
        {
            m_Screen = null;
            Hold();
            TvSwitch.Instance.SwitchOn(null, Release);
        }

        /// <summary>The clock stands and no card opens (the counting-night card would come at once).</summary>
        private void Hold()
        {
            if (m_Holding)
            {
                return;
            }

            m_Holding = true;
            if (m_Manager != null)
            {
                m_Manager.Speed.Hold(this);
            }

            CardSlot.Cover(this);
        }

        private void Release()
        {
            if (!m_Holding)
            {
                return;
            }

            m_Holding = false;
            if (m_Manager != null)
            {
                m_Manager.Speed.Release(this);
            }

            CardSlot.Uncover(this);
        }

        /// <summary>The text for <paramref name="key"/>, <paramref name="fallback"/> while the table loads or lacks it (ShiftScreen.T).</summary>
        private string T(string key, string fallback, params object[] args)
        {
            string text = m_Texts != null ? m_Texts.Get(key, args) : string.Empty;
            if (!string.IsNullOrEmpty(text) && !text.StartsWith("KeyNotFound", System.StringComparison.Ordinal))
            {
                return text;
            }

            try
            {
                return args != null && args.Length > 0 ? string.Format(HudTexts.Culture, fallback, args) : fallback;
            }
            catch (System.FormatException)
            {
                return fallback;
            }
        }
    }
}
