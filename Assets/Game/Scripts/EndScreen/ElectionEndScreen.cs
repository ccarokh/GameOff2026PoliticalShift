using System.Collections.Generic;
using System.Text;
using Hud;
using Player;
using PoliticalShift.Hud;
using PoliticalShift.Shop;
using PoliticalShift.Tools;
using TimeSystem;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.Localization;
using UnityEngine.UI;

namespace PoliticalShift.EndScreen
{
    /**
     * The end screen of an election (#3481): a Capsule TV "Election Night Special" over
     * the whole screen. It shows the winner with a stamp (VICTORY / DEFEAT / TIE), the
     * vote bar, the votes hour by hour as mirrored bars (cast by day, counted at night,
     * the player's own part striped), the player's night in numbers, the campaign fund of the day (with the election prize)
     * and what the polling station keeps. Next to the numbers, one single line says how much of
     * the lead the player's own poll workers brought him (#3543) - no bar, no running display
     * and no share: without a lead, or without anybody on the payroll, the line is not there. The election of the day is named, the day number
     * only counts it (#3520). Then: the next election after a win, the same one again after
     * a loss or a tie, the same day again after an arrest (money and purchases as the day
     * started) - or Main Menu.
     *
     * In a duel (#3512) a line of the duel's own comments on the result under the headline
     * (#3618): who won - the red or the blue candidate - or a tie, whichever side the player rigged
     * it for. Votes and chart move down by a line to make room; without a duel the screen is as
     * it was.
     *
     * Won, lost and tied look different: gold with confetti, grey with the opponent in
     * the headline, or neutral amber. Everything builds up in a short sequence that any
     * key, click or gamepad button skips.
     *
     * The GameManager creates it when the clock has run out (after evaluating the
     * election). If the player is still at a booth or the upgrade computer it waits for
     * the view to come back (the shop is closed right away); from then on movement,
     * tools and the pause are locked and the cursor is free. All texts come from the
     * string table "Hud" (HudTexts); it dies with the level.
     */
    public class ElectionEndScreen : MonoBehaviour
    {
        // Above everything, the camera fade (1000) included: a knock-out that ends the day
        // leaves the screen black until the player stands up - the end screen is opaque anyway.
        private const int SortingOrder = 1100;
        private const float Left = 42f;
        private const float LeftWidth = 1170f;
        private const float RightX = 1248f;
        private const float RightWidth = 630f;
        private const int MaxDayDots = 12;
        private const int MaxItems = 6;
        private const int ConfettiCount = 70;

        // The sequence, in real seconds since the screen came up.
        private const float FadeIn = 0.35f;
        private const float HeadAt = 0.25f;
        private const float StampAt = 0.85f;
        private const float BarFrom = 0.55f;
        private const float BarTo = 1.45f;
        private const float ChartFrom = 1.0f;
        private const float ChartTo = 2.6f;
        private const float StatsFrom = 1.4f;
        private const float StatsTo = 2.2f;
        private const float LedgerFrom = 1.8f;

        /// <summary>The room the duel's line takes under the headline (#3618); votes and chart move down by it.</summary>
        public const float DuelLineRoom = 38f;

        /// <summary>The duel's line: its size and the width it has (canvas units).</summary>
        public const int DuelLineSize = 25;
        public const float DuelLineWidth = LeftWidth;

        /// <summary>Rows of the campaign fund: start, votes, wrong votes, wage and rewards, spending, prize (#3622).</summary>
        private const int LedgerCount = 6;

        /// <summary>Distance between two rows of the campaign fund (canvas units).</summary>
        private const float LedgerRowStep = 30f;
        private const float LedgerStep = 0.15f;
        private const float BalanceFrom = 2.6f;
        private const float BalanceTo = 3.2f;
        private const float Done = 3.35f;

        private static readonly Color Ground = new Color32(0x0A, 0x0F, 0x1A, 0xFF);
        private static readonly Color Bar = new Color32(0x09, 0x0D, 0x16, 0xFF);
        private static readonly Color Tile = new Color32(0x12, 0x1A, 0x29, 0xFF);
        private static readonly Color Slate = new Color32(0x2A, 0x34, 0x46, 0xFF);
        private static readonly Color StampGrey = new Color32(0x9A, 0xA3, 0xB2, 0xFF);
        private static readonly Color Struck = new Color32(0x5B, 0x62, 0x70, 0xFF);
        private static readonly Color CountingBand = new Color32(0x18, 0x21, 0x33, 0xFF);
        private static readonly Color GridLine = new Color32(0x22, 0x2C, 0x3E, 0xFF);

        private struct Stat
        {
            public Text Value;
            public int Target;
            public string Format;
        }

        private struct LedgerRow
        {
            public CanvasGroup Group;
        }

        private struct Confetto
        {
            public RectTransform Rect;
            public Vector2 Velocity;
            public float Spin;
            public float Sway;
        }

        private GameManager m_Manager;
        private HudSettings m_Settings;
        private HudTexts m_Texts;

        // What is shown - taken when the screen is created.
        private ElectionResult m_Result;
        private ElectionStats m_Stats;
        private Party m_Player;
        private Party m_Opponent;
        private int m_Day;

        // The election ladder (#3520): the one that was played, the one that comes next.
        private int m_Election = 1;
        private int m_NextElection = 1;
        private int m_ElectionCount = ElectionLadder.DefaultCount;
        private bool m_Completed;
        private string m_ElectionName = string.Empty;
        private string m_NextName = string.Empty;
        private int m_Balance;
        private int m_CostumesUsed;
        private int m_CostumeCount;
        private int m_Streak;
        private string m_Time = "06:00";
        private readonly List<ElectionOutcome> m_Days = new();

        private bool m_Shown;
        private bool m_JinglePlayed;
        private bool m_Finished;
        private bool m_Leaving;
        private float m_T;
        private int m_EnableFrame = -1;
        private bool m_TextsDirty = true;

        // UI
        private CanvasGroup m_Root;
        private Text m_HeaderTitle;
        private Text m_CampaignLabel;
        private Text m_StreakChip;
        private Text m_DayText;
        private Text m_FinalChip;
        private Text m_Kicker;
        private RectTransform m_Headline;
        private CanvasGroup m_HeadlineGroup;
        private Text m_WinnerName;
        private Text m_Wins;
        private Text m_Sub;

        // The duel's line (#3618): its key, empty without a duel - and the room it takes.
        private Text m_DuelLine;
        private string m_DuelKey = string.Empty;
        private float m_DuelRoom;
        private RectTransform m_Stamp;
        private CanvasGroup m_StampGroup;
        private Text m_StampText;
        private Text m_RedVotes;
        private Text m_BlueVotes;
        private Text m_RedName;
        private Text m_BlueName;
        private GameObject m_RedYou;
        private GameObject m_BlueYou;
        private Image m_RedFill;
        private Image m_BlueFill;
        private Text m_RedPercent;
        private Text m_BluePercent;
        private Text m_Invalid;
        private Text m_Majority;
        private Text m_ChartTitle;
        private Text m_LegendOwn;
        private Text m_LegendYou;
        private Text m_LegendOpponent;
        private Text m_CastCaption;
        private Text m_CountedCaption;
        private Text m_RestLabel;
        private UiMirroredBars m_Bars;
        private Texture2D m_Hatch;
        private CanvasGroup m_PeakGroup;
        private readonly List<Text> m_KoLabels = new();
        private readonly List<HourVotes> m_Hours = new();
        private int m_CastOwn;
        private int m_CastOpponent;
        private int m_CountedOwn;
        private int m_CountedOpponent;
        private bool m_HasCounted;
        private Text m_NumbersTitle;
        private Text m_HelperLine;
        private int m_HelperLead;
        private readonly List<Text> m_StatLabels = new();
        private readonly List<Stat> m_StatValues = new();
        private Text m_FundTitle;
        private readonly List<(Text label, Text amount)> m_LedgerTexts = new();
        private readonly List<LedgerRow> m_LedgerRows = new();
        private Text m_CarriedLabel;
        private Text m_CarriedAmount;
        private CanvasGroup m_CarriedGroup;
        private Text m_KeepsTitle;
        private Text m_KeepsNone;
        private readonly List<(ShopItem item, Text name, Text tag)> m_ItemChips = new();
        private readonly List<(LocalizedString text, LocalizedString.ChangeHandler handler)> m_NameHandlers = new();
        private Text m_More;
        private Button m_NextButton;
        private Button m_MenuButton;
        private Text m_NextLabel;
        private Text m_MenuLabel;
        private Image m_NextFocus;
        private Image m_MenuFocus;
        private CanvasGroup m_ButtonGroup;
        private Text m_TickerTag;
        private NewsTicker m_Ticker;
        private Text m_SkipHint;
        private RectTransform m_ConfettiLayer;
        private readonly List<Confetto> m_Confetti = new();

        private ElectionOutcome Outcome => m_Result.Outcome;

        #region Unity Event Functions

        private void Awake()
        {
            m_Manager = GameManager.Instance;
            m_Settings = m_Manager != null ? m_Manager.HudSettings : HudSettings.CreateDefault();
            m_Texts = new HudTexts();
            m_Texts.Changed += OnTextsChanged;

            Capture();
            Build();
        }

        private void OnDestroy()
        {
            foreach (var (text, handler) in m_NameHandlers)
            {
                text.StringChanged -= handler;
            }

            m_NameHandlers.Clear();
            if (m_Hatch != null)
            {
                Destroy(m_Hatch);
            }

            m_Texts.Changed -= OnTextsChanged;
            m_Texts.Dispose();
        }

        private void Update()
        {
            if (m_Manager == null)
            {
                return;
            }

            if (!m_Shown)
            {
                if (!TryShow())
                {
                    return;
                }
            }

            HoldPlayer();

            if (m_TextsDirty && m_Texts.IsReady)
            {
                m_TextsDirty = false;
                RefreshTexts();
            }

            float dt = Time.unscaledDeltaTime;
            if (!m_Finished)
            {
                m_T += dt;
                if (m_T > FadeIn && SkipPressed())
                {
                    m_T = Done;
                }

                if (m_T >= Done)
                {
                    m_T = Done;
                    m_Finished = true;
                    m_EnableFrame = Time.frameCount + 1;
                }
            }

            Animate(m_T);
            UpdateConfetti(dt);

            if (m_EnableFrame >= 0 && Time.frameCount >= m_EnableFrame)
            {
                m_EnableFrame = -1;
                EnableButtons();
            }

            GameObject selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            m_NextFocus.enabled = m_Finished && selected == m_NextButton.gameObject;
            m_MenuFocus.enabled = m_Finished && selected == m_MenuButton.gameObject;
        }

        #endregion

        #region Showing

        private void Capture()
        {
            m_Result = m_Manager != null && m_Manager.Result.HasValue ? m_Manager.Result.Value : default;
            m_Stats = m_Manager != null ? m_Manager.Stats : new ElectionStats();
            m_Player = m_Result.PlayerParty;
            m_Opponent = m_Result.OpponentParty;
            if (m_Manager == null)
            {
                return;
            }

            // The duel's own line on the result (#3618): who of the two won, or nobody.
            PoliticalShift.Duels.Duel duel = m_Manager.Duel;
            m_DuelKey = duel != null ? duel.EndKey(WinnerOf(m_Result)) : string.Empty;
            m_DuelRoom = string.IsNullOrEmpty(m_DuelKey) ? 0f : DuelLineRoom;

            m_Day = Mathf.Max(1, m_Manager.Campaign.Day);

            // After an arrest the day's earnings are gone: it starts over with what it began with.
            m_Balance = m_Result.Arrested ? m_Manager.Campaign.DayStartMoney : m_Manager.Wallet.Balance;
            m_CostumesUsed = m_Manager.Disguise.CostumesUsed;
            m_CostumeCount = m_Manager.Disguise.CostumeCount;
            m_Streak = m_Manager.Campaign.WinStreak;
            m_Time = m_Manager.Clock.TimeOfDay.ToString();

            // What the player's own poll workers brought him (#3543): one line, and only when
            // there were any and they actually ended up ahead.
            PoliticalShift.Counting.CountingCentre centre = PoliticalShift.Counting.CountingCentre.Instance;
            if (centre != null && centre.BoughtHelperLevel > 0)
            {
                m_HelperLead = PoliticalShift.Counting.HelperRules.LeadFromHelpers(centre.HelperLead, m_Result.Lead);
            }

            m_Days.AddRange(m_Manager.Campaign.Results);

            // The campaign has already moved on (GameManager.OnClockFinished): the election
            // that was played is the manager's, the one the button offers the campaign's.
            m_Election = m_Manager.Election;
            m_NextElection = m_Manager.Campaign.Election;
            m_ElectionCount = m_Manager.Ladder.Count;
            m_Completed = m_Manager.Campaign.Completed;
            Follow(m_Manager.Stage.Name, value => m_ElectionName = value);
            if (m_NextElection != m_Election)
            {
                Follow(m_Manager.Ladder.Stage(m_NextElection).Name, value => m_NextName = value);
            }
        }

        /// <summary>
        /// Keeps <paramref name="apply"/> fed with the text of <paramref name="text"/> - when
        /// the string table has loaded and again after a language change.
        /// </summary>
        private void Follow(LocalizedString text, System.Action<string> apply)
        {
            if (text == null || text.IsEmpty)
            {
                return;
            }

            LocalizedString.ChangeHandler handler = value =>
            {
                apply(value ?? string.Empty);
                m_TextsDirty = true;
            };
            text.StringChanged += handler;
            m_NameHandlers.Add((text, handler));
        }

        /// <summary>Comes up once the view belongs to the player again (no booth, no computer).</summary>
        private bool TryShow()
        {
            PlayerController player = m_Manager.Player;
            if (player != null && player.IsCameraFocused)
            {
                // The election is over: every focus moment ends by itself - the shop closes, the
                // counting table and the booth are left - and the end screen follows once the camera is back.
                foreach (ShopScreen screen in FindObjectsByType<ShopScreen>(FindObjectsSortMode.None))
                {
                    if (screen.IsOpen)
                    {
                        screen.Close();
                    }
                }

                foreach (PoliticalShift.Counting.CountingTable table in FindObjectsByType<PoliticalShift.Counting.CountingTable>(FindObjectsSortMode.None))
                {
                    table.LeaveForElectionEnd();
                }

                foreach (VotingBooth booth in FindObjectsByType<VotingBooth>(FindObjectsSortMode.None))
                {
                    booth.LeaveForElectionEnd();
                }

                return false;
            }

            m_Shown = true;
            m_Root.gameObject.SetActive(true);
            EnsureEventSystem();

            if (player != null)
            {
                if (player.TryGetComponent(out PlayerTools tools))
                {
                    tools.Slots.PutAway();
                }

                if (player.Interactor != null)
                {
                    player.Interactor.CancelInteraction();
                }
            }

            return true;
        }

        /// <summary>
        /// Every frame: no input for the player and a free cursor - a knock-out that ends
        /// now would otherwise hand the input back when the player stands up.
        /// </summary>
        private void HoldPlayer()
        {
            // On the way out: freeing the cursor now would undo the lock the Next click just took (#3527).
            if (m_Leaving)
            {
                return;
            }

            PlayerController player = m_Manager.Player;
            if (player != null)
            {
                player.InputEnabled = false;
                player.SetCursorLocked(false);
            }

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private static bool SkipPressed()
        {
            Keyboard keyboard = Keyboard.current;
            Mouse mouse = Mouse.current;
            Gamepad gamepad = Gamepad.current;
            return (keyboard != null && keyboard.anyKey.wasPressedThisFrame)
                   || (mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame))
                   || (gamepad != null && (gamepad.buttonSouth.wasPressedThisFrame || gamepad.buttonEast.wasPressedThisFrame
                                                                                   || gamepad.startButton.wasPressedThisFrame));
        }

        private void EnableButtons()
        {
            m_ButtonGroup.interactable = true;
            m_ButtonGroup.blocksRaycasts = true;
            if (EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(m_NextButton.gameObject);
            }
        }

        private void OnNextClicked()
        {
            if (m_Leaving || m_Manager == null)
            {
                return;
            }

            m_Leaving = true;
            m_ButtonGroup.interactable = false;

            // The next election, the same one again, or the same day again after an arrest (#3520).
            m_Manager.ContinueAfterElection();
        }

        private void OnMenuClicked()
        {
            if (m_Leaving || m_Manager == null)
            {
                return;
            }

            m_Leaving = true;
            m_ButtonGroup.interactable = false;
            m_Manager.ReturnToMainMenu();
        }

        private static void EnsureEventSystem()
        {
            if (EventSystem.current != null)
            {
                return;
            }

            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        }

        private void OnTextsChanged()
        {
            m_TextsDirty = true;
        }

        #endregion

        #region Animation

        private static float Phase(float t, float from, float to)
        {
            return Mathf.Clamp01((t - from) / (to - from));
        }

        private static float EaseOut(float p)
        {
            float q = 1f - p;
            return 1f - q * q * q;
        }

        private void Animate(float t)
        {
            m_Root.alpha = Phase(t, 0f, FadeIn);

            float head = EaseOut(Phase(t, HeadAt, HeadAt + 0.35f));
            m_HeadlineGroup.alpha = head;
            m_Headline.anchoredPosition = new Vector2(Left - 40f * (1f - head), -172f);

            float stamp = Phase(t, StampAt, StampAt + 0.22f);
            m_StampGroup.alpha = stamp;
            m_Stamp.localScale = Vector3.one * Mathf.Lerp(2.2f, 1f, EaseOut(stamp));
            if (stamp > 0f && Outcome == ElectionOutcome.Won && m_Confetti.Count == 0)
            {
                SpawnConfetti();
            }

            // The jingle of the result comes with the stamp (#3594): bright for a win, falling otherwise.
            if (stamp > 0f && !m_JinglePlayed)
            {
                m_JinglePlayed = true;
                PoliticalShift.Sounds.Sfx.PlayUi(Outcome == ElectionOutcome.Won
                    ? PoliticalShift.Sounds.SfxSound.ElectionWon
                    : PoliticalShift.Sounds.SfxSound.ElectionLost);
            }

            float bar = EaseOut(Phase(t, BarFrom, BarTo));
            int red = m_Player == Party.Red ? m_Result.PlayerVotes : m_Result.OpponentVotes;
            int blue = m_Player == Party.Blue ? m_Result.PlayerVotes : m_Result.OpponentVotes;
            int total = red + blue;
            float redShare = total > 0 ? red / (float)total : 0.5f;
            m_RedFill.fillAmount = redShare * bar;
            m_BlueFill.fillAmount = (1f - redShare) * bar;
            m_RedVotes.text = m_Texts.Number(Mathf.RoundToInt(red * bar));
            m_BlueVotes.text = m_Texts.Number(Mathf.RoundToInt(blue * bar));
            m_RedPercent.text = m_Texts.Percent(redShare * 100f * bar) + " %";
            m_BluePercent.text = m_Texts.Percent((1f - redShare) * 100f * bar) + " %";

            m_Bars.Progress = Phase(t, ChartFrom, ChartTo);
            m_PeakGroup.alpha = Phase(t, ChartTo - 0.1f, ChartTo + 0.2f);

            float stats = EaseOut(Phase(t, StatsFrom, StatsTo));
            foreach (Stat stat in m_StatValues)
            {
                int value = Mathf.RoundToInt(stat.Target * stats);
                stat.Value.text = FormatStat(stat.Format, value, stat.Target);
            }

            for (int i = 0; i < m_LedgerRows.Count; i++)
            {
                m_LedgerRows[i].Group.alpha = Phase(t, LedgerFrom + i * LedgerStep, LedgerFrom + i * LedgerStep + 0.2f);
            }

            float balance = EaseOut(Phase(t, BalanceFrom, BalanceTo));
            m_CarriedGroup.alpha = Phase(t, BalanceFrom, BalanceFrom + 0.2f);
            m_CarriedAmount.text = m_Texts.Money(Mathf.RoundToInt(Mathf.Lerp(m_Stats.StartMoney, m_Balance, balance)));

            m_ButtonGroup.alpha = Phase(t, Done - 0.25f, Done);
            m_SkipHint.enabled = !m_Finished && t > FadeIn;
        }

        private string FormatStat(string format, int value, int target)
        {
            switch (format)
            {
                case "times":
                    return m_Texts.Get("end_times", m_Texts.Number(value));
                case "costumes":
                    return value + "/" + m_CostumeCount;
                case "signed":
                    return (value > 0 ? "+" : value < 0 ? "−" : string.Empty) + m_Texts.Number(Mathf.Abs(value));
                default:
                    return m_Texts.Number(value);
            }
        }

        private void SpawnConfetti()
        {
            Color[] colors = { HudColors.Yellow, GameManager.PartyColorOf(m_Player), HudColors.Paper, HudColors.Amber };
            for (int i = 0; i < ConfettiCount; i++)
            {
                Image piece = HudUi.Image("Confetto", m_ConfettiLayer, colors[i % colors.Length]);
                RectTransform rect = piece.rectTransform;
                rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
                rect.sizeDelta = new Vector2(Random.Range(10f, 20f), Random.Range(6f, 10f));
                rect.anchoredPosition = new Vector2(Random.Range(0f, HudUi.ReferenceResolution.x), Random.Range(20f, 260f));
                rect.localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
                m_Confetti.Add(new Confetto
                {
                    Rect = rect,
                    Velocity = new Vector2(Random.Range(-60f, 60f), -Random.Range(260f, 520f)),
                    Spin = Random.Range(-360f, 360f),
                    Sway = Random.Range(0f, 6.28f),
                });
            }
        }

        private void UpdateConfetti(float dt)
        {
            for (int i = m_Confetti.Count - 1; i >= 0; i--)
            {
                Confetto piece = m_Confetti[i];
                if (piece.Rect == null)
                {
                    continue;
                }

                piece.Sway += dt * 3f;
                Vector2 position = piece.Rect.anchoredPosition + (piece.Velocity + new Vector2(Mathf.Sin(piece.Sway) * 80f, 0f)) * dt;
                piece.Rect.anchoredPosition = position;
                piece.Rect.Rotate(0f, 0f, piece.Spin * dt);
                m_Confetti[i] = piece;
                if (position.y < -HudUi.ReferenceResolution.y - 40f)
                {
                    piece.Rect.gameObject.SetActive(false);
                }
            }
        }

        #endregion

        #region Texts

        private void RefreshTexts()
        {
            string playerName = GameManager.CandidateNameOf(m_Player);
            string opponentName = GameManager.CandidateNameOf(m_Opponent);
            int lead = Mathf.Abs(m_Result.Lead);

            m_HeaderTitle.text = m_Texts.Get("end_title");
            m_CampaignLabel.text = m_Texts.Get("end_campaign_day", m_Texts.Number(m_Day));
            m_StreakChip.text = m_Texts.Get("end_streak", m_Texts.Number(m_Streak));

            // The election names the day, the day number only counts it (#3520).
            m_DayText.text = m_Texts.Get("end_election", ElectionName, m_Time);
            m_FinalChip.text = m_Texts.Get("end_final");

            switch (Outcome)
            {
                case ElectionOutcome.Lost when m_Result.Arrested:
                    // Suspicion 100 (#3428): the election is lost, whatever the count says.
                    m_Kicker.text = m_Texts.Get("end_kicker_arrested");
                    m_WinnerName.text = opponentName.ToUpperInvariant();
                    m_Wins.text = m_Texts.Get("end_wins");
                    m_Sub.text = m_Texts.Get("end_sub_arrested", playerName);
                    m_StampText.text = m_Texts.Get("end_stamp_arrested");
                    break;
                case ElectionOutcome.Won:
                    m_Kicker.text = m_Texts.Get(m_Completed ? "end_kicker_completed" : "end_kicker_won");
                    m_WinnerName.text = playerName.ToUpperInvariant();
                    m_Wins.text = m_Texts.Get("end_wins");
                    string sub = lead == 1 ? m_Texts.Get("end_sub_won_1") : m_Texts.Get("end_sub_won", m_Texts.Number(lead));

                    // The last election of the ladder: the campaign is through (#3520).
                    m_Sub.text = m_Completed ? sub + " " + m_Texts.Get("end_sub_completed", ElectionName) : sub;
                    m_StampText.text = m_Texts.Get(m_Completed ? "end_stamp_completed" : "end_stamp_won");
                    break;
                case ElectionOutcome.Lost:
                    m_Kicker.text = m_Texts.Get("end_kicker_lost");
                    m_WinnerName.text = opponentName.ToUpperInvariant();
                    m_Wins.text = m_Texts.Get("end_wins");
                    string lost = lead == 1 ? m_Texts.Get("end_sub_lost_1", playerName) : m_Texts.Get("end_sub_lost", playerName, m_Texts.Number(lead));
                    string hint = m_Stats.Penalties > 0
                        ? m_Texts.Get("end_hint_wrong", m_Texts.Number(m_Stats.WrongBallots), m_Texts.Money(m_Stats.Penalties))
                        : m_Texts.Get("end_hint_upgrade");
                    m_Sub.text = lost + " " + hint;
                    m_StampText.text = m_Texts.Get("end_stamp_lost");
                    break;
                default:
                    m_Kicker.text = m_Texts.Get("end_kicker_tied");
                    m_WinnerName.text = m_Texts.Get("end_tied_head");
                    m_Wins.text = string.Empty;
                    m_Sub.text = m_Texts.Get("end_sub_tied", m_Texts.Number(m_Result.PlayerVotes), m_Texts.Number(m_Result.OpponentVotes));
                    m_StampText.text = m_Texts.Get("end_stamp_tied");
                    break;
            }

            if (m_DuelLine != null)
            {
                m_DuelLine.text = m_Texts.Get(m_DuelKey);
            }

            m_RedName.text = GameManager.CandidateNameOf(Party.Red);
            m_BlueName.text = GameManager.CandidateNameOf(Party.Blue);
            m_RedYou.GetComponentInChildren<Text>().text = m_Texts.Get("end_you");
            m_BlueYou.GetComponentInChildren<Text>().text = m_Texts.Get("end_you");
            int invalid = m_Manager != null ? m_Manager.Votes.Invalid : 0;
            m_Invalid.text = m_Texts.Get("end_invalid", m_Texts.Number(invalid));
            m_Majority.text = m_Texts.Get("end_majority");

            m_ChartTitle.text = m_Texts.Get("end_chart_title");
            m_LegendOwn.text = playerName;
            m_LegendYou.text = m_Texts.Get("end_chart_you");
            m_LegendOpponent.text = opponentName;
            m_CastCaption.text = m_Texts.Get("end_chart_voting", m_Texts.Number(m_CastOwn), m_Texts.Number(m_CastOpponent));
            m_CountedCaption.text = m_HasCounted
                ? m_Texts.Get("end_chart_counting", m_Texts.Number(m_CountedOwn), m_Texts.Number(m_CountedOpponent))
                : string.Empty;
            if (m_RestLabel != null)
            {
                m_RestLabel.text = m_Texts.Get("end_chart_rest");
            }

            foreach (Text ko in m_KoLabels)
            {
                ko.text = m_Texts.Get("end_chart_ko");
            }

            m_NumbersTitle.text = m_Texts.Get("end_numbers");
            if (m_HelperLine != null)
            {
                m_HelperLine.text = m_Texts.Get("end_helpers", m_Texts.Number(m_HelperLead), m_Texts.Number(lead));
            }

            string[] statKeys = { "end_stat_ballots", "end_stat_wrong", "end_stat_bonked", "end_stat_knockouts", "end_stat_costumes", "end_stat_lead" };
            for (int i = 0; i < m_StatLabels.Count; i++)
            {
                m_StatLabels[i].text = m_Texts.Get(statKeys[i]);
            }

            int reward = m_Manager != null ? m_Manager.RewardPerVote : GameSettings.DefaultRewardPerVote;
            int penalty = m_Manager != null ? m_Manager.PenaltyPerWrongBallot : GameSettings.DefaultPenaltyPerWrongBallot;
            m_FundTitle.text = m_Texts.Get("fund_label");
            SetLedger(0, m_Texts.Get("end_row_start"), m_Texts.Money(m_Stats.StartMoney));
            string votesRow = m_Stats.NightVotes > 0
                ? m_Texts.Get("end_row_votes_night", playerName, m_Texts.Number(m_Stats.BallotsForYou), m_Texts.Number(m_Stats.NightVotes), m_Texts.Money(reward))
                : m_Texts.Get("end_row_votes", playerName, m_Texts.Number(m_Stats.BallotsForYou), m_Texts.Money(reward));
            // The streaks paid more than one reward per vote: named, so the line adds up (#3622).
            int streak = m_Stats.StreakBonus(reward);
            if (streak > 0)
            {
                votesRow += " " + m_Texts.Get("end_row_streak", m_Texts.Money(streak));
            }

            SetLedger(1, votesRow, m_Texts.SignedMoney(m_Stats.Earned));
            SetLedger(2, m_Texts.Get("end_row_penalties", m_Texts.Number(m_Stats.WrongBallots), m_Texts.Money(penalty)), m_Texts.SignedMoney(-m_Stats.Penalties));
            // The wage of the shift and the rewards for turning somebody in - paid into the wallet
            // without a line of their own until #3622, so the account never added up.
            SetLedger(3, m_Texts.Get("end_row_wage"), m_Texts.SignedMoney(m_Stats.Wages + m_Stats.Bounties));
            SetLedger(4, m_Texts.Get("end_row_spent"), m_Texts.SignedMoney(-(m_Stats.Spent + m_Stats.MachineSpent)));

            // The fixed prize of the election (#3520): all of it for a win, half for a
            // loss or a tie, nothing after an arrest.
            string prizeKey = m_Result.Arrested ? "end_row_prize_none"
                : Outcome == ElectionOutcome.Won ? "end_row_prize" : "end_row_prize_half";
            SetLedger(5, m_Texts.Get(prizeKey, ElectionName), m_Texts.SignedMoney(m_Result.Bonus));
            m_CarriedLabel.text = m_Result.Arrested
                ? m_Texts.Get("end_row_carried_arrested")
                : m_Texts.Get("end_row_carried", m_Texts.Number(m_Day + 1));

            m_KeepsTitle.text = m_Texts.Get("end_keeps");
            m_KeepsNone.text = m_Texts.Get("end_keeps_none");
            foreach (var chip in m_ItemChips)
            {
                if (chip.tag != null)
                {
                    chip.tag.text = m_Texts.Get("end_new");
                }
            }

            if (m_More != null)
            {
                int owned = m_Manager != null ? m_Manager.Shop.Owned.Count : 0;
                m_More.text = m_Texts.Get("end_more", m_Texts.Number(owned - MaxItems));
            }

            m_NextLabel.text = NextButtonText();
            m_MenuLabel.text = m_Texts.Get("end_menu");
            m_TickerTag.text = m_Texts.Get("tag_breaking");
            m_SkipHint.text = m_Texts.Get("end_skip");
            RefreshTicker(playerName, opponentName);
        }

        /// <summary>The name of the election that was played; its number while the table loads.</summary>
        private string ElectionName => NameOf(m_ElectionName, m_Election);

        /// <summary>The name of the election the button offers.</summary>
        private string NextElectionName => m_NextElection == m_Election ? ElectionName : NameOf(m_NextName, m_NextElection);

        private string NameOf(string name, int election)
        {
            return string.IsNullOrEmpty(name) ? m_Texts.Get("end_election_number", m_Texts.Number(election)) : name;
        }

        /// <summary>
        /// What the button offers: the next election after a win, the same one again after a
        /// loss or a tie, the same day again after an arrest - and one more go at the last
        /// election once the campaign is through (#3520).
        /// </summary>
        private string NextButtonText()
        {
            if (m_Completed)
            {
                return m_Texts.Get("end_next_again", NextElectionName);
            }

            if (m_Result.Arrested)
            {
                return m_Texts.Get("end_next_retry", ElectionName);
            }

            return Outcome == ElectionOutcome.Won
                ? m_Texts.Get("end_next_election", NextElectionName)
                : m_Texts.Get("end_next_repeat", ElectionName);
        }

        private void SetLedger(int index, string label, string amount)
        {
            m_LedgerTexts[index].label.text = label;
            m_LedgerTexts[index].amount.text = amount;
        }

        /// <summary>
        /// The place whose candidate won <paramref name="result"/>, null for a tie. After an arrest
        /// the opponent has won, whatever the count says.
        /// </summary>
        public static Party? WinnerOf(ElectionResult result)
        {
            if (result.Arrested)
            {
                return result.OpponentParty;
            }

            return result.Lead == 0 ? (Party?)null : result.Winner;
        }

        private void RefreshTicker(string playerName, string opponentName)
        {
            string prefix = Outcome switch
            {
                ElectionOutcome.Won => "end_won_",
                ElectionOutcome.Lost => "end_lost_",
                _ => "end_tied_",
            };
            int count = Outcome == ElectionOutcome.Tied ? 3 : 5;
            string separator = "     <color=" + HudColors.Hex(HudColors.Red) + ">+++</color>     ";
            var line = new StringBuilder(separator);
            for (int i = 1; i <= count; i++)
            {
                line.Append(m_Texts.Get(prefix + i.ToString("00"), playerName, opponentName)).Append(separator);
            }

            m_Ticker.SetContent(line.ToString());
        }

        #endregion

        #region Building

        private Font Font => m_Settings.Font;

        private Font Bold => m_Settings.BoldFont;

        private Font Heavy => m_Settings.HeavyFont;

        private Color Accent => Outcome switch
        {
            ElectionOutcome.Won => HudColors.Yellow,
            ElectionOutcome.Lost => HudColors.ClosedDot,
            _ => HudColors.Amber,
        };

        private static Color Tint(Color color)
        {
            return Color.Lerp(color, Color.white, 0.45f);
        }

        private void Build()
        {
            Canvas canvas = HudUi.Canvas("End Screen", SortingOrder, transform, true);
            m_Root = canvas.gameObject.AddComponent<CanvasGroup>();
            m_Root.alpha = 0f;
            RectTransform root = (RectTransform)canvas.transform;

            Image ground = HudUi.Image("Ground", root, Ground);
            ground.raycastTarget = true; // nothing behind it is clickable
            HudUi.Fill(ground.rectTransform);

            BuildHeader(root);
            BuildHeadline(root);
            BuildVotes(root);
            BuildChart(root);
            BuildNumbers(root);
            BuildFund(root);
            BuildKeeps(root);
            BuildButtons(root);
            BuildTicker(root);

            m_SkipHint = Label("Skip", root, Font, 18, HudColors.Muted, TextAnchor.LowerRight);
            HudUi.Place(m_SkipHint.rectTransform, new Vector2(1f, 0f), new Vector2(-Left, 66f), new Vector2(600f, 24f));

            m_ConfettiLayer = HudUi.Rect("Confetti", root);
            HudUi.Fill(m_ConfettiLayer);

            m_Root.gameObject.SetActive(false);
            Animate(0f);
        }

        private void BuildHeader(RectTransform root)
        {
            Image header = HudUi.Image("Header", root, Bar);
            RectTransform rect = header.rectTransform;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.sizeDelta = new Vector2(0f, 84f);
            rect.anchoredPosition = Vector2.zero;

            Image line = HudUi.Image("Accent", rect, Accent);
            line.rectTransform.anchorMin = new Vector2(0f, 0f);
            line.rectTransform.anchorMax = new Vector2(1f, 0f);
            line.rectTransform.pivot = new Vector2(0.5f, 1f);
            line.rectTransform.sizeDelta = new Vector2(0f, 5f);
            line.rectTransform.anchoredPosition = Vector2.zero;

            HorizontalLayoutGroup brand = HudUi.Row("Brand", rect, 22f, null, null, true, TextAnchor.MiddleLeft);
            brand.childForceExpandHeight = false;
            HudUi.Place((RectTransform)brand.transform, new Vector2(0f, 0.5f), new Vector2(Left, 0f), new Vector2(0f, 54f));
            Text logo = HudUi.Chip("Channel", brand.transform, Heavy, 34, HudColors.Ink, HudColors.Paper, 14);
            logo.text = "CTV<size=18><color=" + HudColors.Hex(HudColors.Red) + ">24</color></size>";
            m_HeaderTitle = HudUi.Text("Title", brand.transform, Heavy, 34, Color.white);

            HorizontalLayoutGroup info = HudUi.Row("Info", rect, 16f, null, null, true, TextAnchor.MiddleRight);
            info.childForceExpandHeight = false;
            HudUi.Place((RectTransform)info.transform, new Vector2(1f, 0.5f), new Vector2(-Left, 0f), new Vector2(0f, 54f));
            m_CampaignLabel = HudUi.Text("Campaign", info.transform, Bold, 20, HudColors.Muted);

            HorizontalLayoutGroup dots = HudUi.Row("Days", info.transform, 9f, null, null, true, TextAnchor.MiddleCenter);
            dots.childForceExpandHeight = false;
            int first = Mathf.Max(0, m_Days.Count - MaxDayDots);
            for (int i = first; i < m_Days.Count; i++)
            {
                bool today = i == m_Days.Count - 1;
                Color color = m_Days[i] switch
                {
                    ElectionOutcome.Won => HudColors.GreenText,
                    ElectionOutcome.Lost => HudColors.ClosedDot,
                    _ => HudColors.Amber,
                };
                Image dot = HudUi.Image("Day " + (i + 1), dots.transform, color, HudUi.Circle);
                var size = dot.gameObject.AddComponent<LayoutElement>();
                size.preferredWidth = size.preferredHeight = today ? 24f : 16f;
            }

            m_StreakChip = HudUi.Chip("Streak", info.transform, Heavy, 20, HudColors.Ink, HudColors.Yellow, 10, 4);
            m_StreakChip.transform.parent.gameObject.SetActive(m_Streak > 1 && Outcome == ElectionOutcome.Won);

            m_DayText = HudUi.Text("Day", info.transform, Bold, 24, Color.white);
            m_FinalChip = HudUi.Chip("Final", info.transform, Heavy, 20, Color.white, HudColors.Red, 14, 6);
        }

        private void BuildHeadline(RectTransform root)
        {
            bool won = Outcome == ElectionOutcome.Won;
            bool tied = Outcome == ElectionOutcome.Tied;
            m_Kicker = FitChip("Kicker", root, Heavy, 21, won || tied ? HudColors.Ink : Color.white, won ? HudColors.Yellow : tied ? HudColors.Amber : Slate, 14, 6);
            HudUi.Place((RectTransform)m_Kicker.transform.parent, new Vector2(0f, 1f), new Vector2(Left, -120f), new Vector2(0f, 38f));

            HorizontalLayoutGroup headline = HudUi.Row("Headline", root, 26f, null, null, true, TextAnchor.MiddleLeft);
            m_Headline = HudUi.Place((RectTransform)headline.transform, new Vector2(0f, 1f), new Vector2(Left, -172f), new Vector2(0f, 128f));
            m_HeadlineGroup = headline.gameObject.AddComponent<CanvasGroup>();
            Color winnerColor = won ? GameManager.PartyColorOf(m_Player)
                : tied ? Slate : GameManager.PartyColorOf(m_Opponent);
            m_WinnerName = HudUi.Chip("Winner", headline.transform, Heavy, 104, Color.white, winnerColor, 22);
            m_Wins = HudUi.Text("Wins", headline.transform, Heavy, 104, Color.white);

            m_Sub = Label("Sub", root, Font, 27, new Color(1f, 1f, 1f, 0.82f), TextAnchor.UpperLeft);
            m_Sub.horizontalOverflow = HorizontalWrapMode.Wrap;
            At(m_Sub.rectTransform, Left, -312f, LeftWidth, 40f);

            // The duel's comment on the result (#3618), in the colour of the outcome.
            if (m_DuelRoom > 0f)
            {
                m_DuelLine = Label("Duel Line", root, Bold, DuelLineSize, Accent, TextAnchor.UpperLeft);
                At(m_DuelLine.rectTransform, Left, -312f - DuelLineRoom, DuelLineWidth, DuelLineRoom);
            }

            Color stampColor = won ? HudColors.Yellow : tied ? HudColors.Amber : StampGrey;
            HorizontalLayoutGroup stamp = HudUi.Row("Stamp", root, 0f, new RectOffset(26, 26, 6, 10), stampColor, true, TextAnchor.MiddleCenter);
            Image frame = stamp.GetComponent<Image>();
            frame.sprite = HudUi.Frame;
            frame.type = Image.Type.Sliced;
            m_Stamp = (RectTransform)stamp.transform;
            m_Stamp.anchorMin = m_Stamp.anchorMax = new Vector2(0f, 1f);
            m_Stamp.pivot = new Vector2(1f, 0.5f);
            m_Stamp.anchoredPosition = new Vector2(Left + LeftWidth - 24f, -150f);
            m_Stamp.sizeDelta = new Vector2(0f, 94f);
            m_Stamp.localRotation = Quaternion.Euler(0f, 0f, 8f);
            m_StampGroup = stamp.gameObject.AddComponent<CanvasGroup>();
            m_StampText = HudUi.Text("Text", stamp.transform, Heavy, 56, stampColor, TextAnchor.MiddleCenter);
        }

        private void BuildVotes(RectTransform root)
        {
            RectTransform panel = Panel("Votes", root, Left, -366f - m_DuelRoom, LeftWidth, 170f, Tile);
            Color red = GameManager.PartyColorOf(Party.Red);
            Color blue = GameManager.PartyColorOf(Party.Blue);

            HorizontalLayoutGroup redRow = HudUi.Row("Red", panel, 14f, null, null, true, TextAnchor.LowerLeft);
            redRow.childForceExpandHeight = false;
            HudUi.Place((RectTransform)redRow.transform, new Vector2(0f, 1f), new Vector2(24f, -10f), new Vector2(0f, 66f));
            m_RedVotes = HudUi.Text("Votes", redRow.transform, Heavy, 54, Tint(red));
            m_RedName = HudUi.Text("Name", redRow.transform, Bold, 24, Color.white);
            m_RedYou = SmallChip(HudUi.Chip("You", redRow.transform, Heavy, 16, HudColors.Ink, HudColors.Paper, 8), 26f);
            m_RedYou.SetActive(m_Player == Party.Red);

            HorizontalLayoutGroup blueRow = HudUi.Row("Blue", panel, 14f, null, null, true, TextAnchor.LowerRight);
            blueRow.childForceExpandHeight = false;
            HudUi.Place((RectTransform)blueRow.transform, new Vector2(1f, 1f), new Vector2(-24f, -10f), new Vector2(0f, 66f));
            m_BlueYou = SmallChip(HudUi.Chip("You", blueRow.transform, Heavy, 16, HudColors.Ink, HudColors.Paper, 8), 26f);
            m_BlueYou.SetActive(m_Player == Party.Blue);
            m_BlueName = HudUi.Text("Name", blueRow.transform, Bold, 24, Color.white);
            m_BlueVotes = HudUi.Text("Votes", blueRow.transform, Heavy, 54, Tint(blue));

            const float barWidth = LeftWidth - 48f;
            RectTransform bar = Panel("Bar", panel, 24f, -86f, barWidth, 40f, Ground);
            m_RedFill = HudUi.Image("Red", bar, red);
            HudUi.Fill(m_RedFill.rectTransform);
            m_RedFill.type = Image.Type.Filled;
            m_RedFill.fillMethod = Image.FillMethod.Horizontal;
            m_RedFill.fillOrigin = (int)Image.OriginHorizontal.Left;
            m_BlueFill = HudUi.Image("Blue", bar, blue);
            HudUi.Fill(m_BlueFill.rectTransform);
            m_BlueFill.type = Image.Type.Filled;
            m_BlueFill.fillMethod = Image.FillMethod.Horizontal;
            m_BlueFill.fillOrigin = (int)Image.OriginHorizontal.Right;
            m_RedPercent = Label("Red %", bar, Heavy, 20, Color.white, TextAnchor.MiddleLeft);
            HudUi.Fill(m_RedPercent.rectTransform).offsetMin = new Vector2(14f, 0f);
            m_BluePercent = Label("Blue %", bar, Heavy, 20, Color.white, TextAnchor.MiddleRight);
            HudUi.Fill(m_BluePercent.rectTransform).offsetMax = new Vector2(-14f, 0f);
            Image half = HudUi.Image("Majority", bar, HudColors.Paper);
            HudUi.Place(half.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(3f, 56f));

            m_Invalid = Label("Invalid", panel, Font, 20, HudColors.Muted, TextAnchor.MiddleLeft);
            At(m_Invalid.rectTransform, 24f, -138f, barWidth * 0.7f, 26f);
            m_Majority = Label("Majority", panel, Font, 20, HudColors.Muted, TextAnchor.MiddleRight);
            HudUi.Place(m_Majority.rectTransform, new Vector2(1f, 1f), new Vector2(-24f, -138f), new Vector2(barWidth * 0.3f, 26f));
        }

        /// <summary>
        /// The votes hour by hour as mirrored bars (#3481): the player's party up, the
        /// opponent down, the player's own part of every upper bar striped. By day the bars
        /// are the votes cast (booths and voters), by night the votes counted (ballot boxes,
        /// fakes included), and at the end the boxes nobody counted (REST).
        /// </summary>
        private void BuildChart(RectTransform root)
        {
            float top = -556f - m_DuelRoom;
            float height = HudUi.ReferenceResolution.y - 84f - 30f + top;
            RectTransform panel = Panel("Chart", root, Left, top, LeftWidth, height, Tile);

            m_ChartTitle = Label("Title", panel, Heavy, 21, Color.white, TextAnchor.MiddleLeft);
            At(m_ChartTitle.rectTransform, 26f, -12f, 520f, 30f);

            // The data: one bar per hour, the rest at the end; the totals of both halves.
            float votingEndHour = m_Manager != null
                ? m_Manager.Schedule.Voting.EndMinute / (float)ClockTime.MinutesPerHour
                : 12f;
            m_Hours.AddRange(m_Stats.VotesByHour(votingEndHour));
            var bars = new List<UiMirroredBars.Bar>(m_Hours.Count);
            int firstCounted = m_Hours.Count;
            for (int i = 0; i < m_Hours.Count; i++)
            {
                HourVotes hour = m_Hours[i];
                bars.Add(new UiMirroredBars.Bar { Up = hour.Own, UpMarked = hour.ByYou, Down = hour.Opponent });
                if (hour.Counted)
                {
                    firstCounted = Mathf.Min(firstCounted, i);
                    m_CountedOwn += hour.Own;
                    m_CountedOpponent += hour.Opponent;
                    m_HasCounted = true;
                }
                else
                {
                    m_CastOwn += hour.Own;
                    m_CastOpponent += hour.Opponent;
                }
            }

            Color own = GameManager.PartyColorOf(m_Player);
            Color opponent = GameManager.PartyColorOf(m_Opponent);
            m_Hatch = UiMirroredBars.Hatch(Tint(own), own);

            // Legend, top right: who is up, what the stripes are, who is down.
            HorizontalLayoutGroup legend = HudUi.Row("Legend", panel, 10f, null, null, true, TextAnchor.MiddleRight);
            legend.childForceExpandHeight = false;
            HudUi.Place((RectTransform)legend.transform, new Vector2(1f, 1f), new Vector2(-34f, -12f), new Vector2(0f, 30f));
            Swatch(legend.transform, own, null);
            m_LegendOwn = HudUi.Text("Own", legend.transform, Bold, 18, Color.white);
            Spacer(legend.transform, 14f);
            Swatch(legend.transform, Color.white, m_Hatch);
            m_LegendYou = HudUi.Text("You", legend.transform, Bold, 18, Color.white);
            Spacer(legend.transform, 14f);
            Swatch(legend.transform, opponent, null);
            m_LegendOpponent = HudUi.Text("Opponent", legend.transform, Bold, 18, Color.white);

            const float plotLeft = 84f;
            const float plotRight = 34f;
            const float plotTop = 82f;
            const float plotBottom = 46f;
            float plotWidth = LeftWidth - plotLeft - plotRight;
            float plotHeight = height - plotTop - plotBottom;
            RectTransform plot = HudUi.Rect("Plot", panel);
            At(plot, plotLeft, -plotTop, plotWidth, plotHeight);

            int slots = Mathf.Max(1, bars.Count);
            float slot = plotWidth / slots;
            float half = plotHeight * 0.5f;

            // The night: from the first counted hour to the end - opaque, a faint white
            // comes out far too bright in linear colour space.
            float closeX = firstCounted * slot;
            if (m_HasCounted)
            {
                Image band = HudUi.Image("Counting", plot, CountingBand);
                At(band.rectTransform, closeX, 0f, plotWidth - closeX, plotHeight);
                Image close = HudUi.Image("Polls Closed", plot, StampGrey);
                At(close.rectTransform, closeX - 1f, 0f, 2f, plotHeight);
            }

            // The scale follows the hours: the REST of the night may be far larger than any
            // hour - it is cut at full height (with a break) instead of flattening the rest.
            bool hasRest = m_Hours.Count > 0 && m_Hours[m_Hours.Count - 1].IsRest;
            int hourCount = hasRest ? bars.Count - 1 : bars.Count;
            int scale = MirroredBarsMath.Scale(hourCount > 0 ? bars.GetRange(0, hourCount) : bars);

            // Grid: round steps on both sides, labelled on the left.
            int step = MirroredBarsMath.GridStep(scale);
            for (int value = step; value <= scale; value += step)
            {
                for (int sign = 1; sign >= -1; sign -= 2)
                {
                    // Up is +y: the upper half above the middle line, the lower half below it.
                    float y = -half + sign * (MirroredBarsMath.Height(value, scale, half - 2f) + 2f);
                    Image line = HudUi.Image("Grid", plot, GridLine);
                    At(line.rectTransform, 0f, y, plotWidth, 1f);
                    Text label = Label("Y", panel, Font, 16, HudColors.Muted, TextAnchor.MiddleRight);
                    label.text = value.ToString();
                    At(label.rectTransform, 0f, -plotTop + y + 12f, plotLeft - 12f, 24f);
                }
            }

            m_Bars = HudUi.Rect("Bars", plot).gameObject.AddComponent<UiMirroredBars>();
            HudUi.Fill((RectTransform)m_Bars.transform);
            m_Bars.Build(bars, own, opponent, Color.white, m_Hatch, 0.62f, 2f, scale, CountingBand);
            m_Bars.Progress = 0f;

            Image baseline = HudUi.Image("Baseline", plot, StampGrey);
            At(baseline.rectTransform, 0f, -half + 1f, plotWidth, 2f);

            // The two halves with their totals (own : opponent), above the plot.
            m_CastCaption = Label("Cast", panel, Bold, 17, HudColors.Muted, TextAnchor.LowerLeft);
            At(m_CastCaption.rectTransform, plotLeft + 8f, -50f, Mathf.Max(220f, closeX - 16f), 26f);
            m_CountedCaption = Label("Counted", panel, Bold, 17, HudColors.Muted, TextAnchor.LowerLeft);
            At(m_CountedCaption.rectTransform, plotLeft + closeX + 8f, -50f, Mathf.Max(220f, plotWidth - closeX - 8f), 26f);

            // Numbers: the highest hour of each side, and both sides of the REST.
            m_PeakGroup = HudUi.Rect("Peaks", plot).gameObject.AddComponent<CanvasGroup>();
            HudUi.Fill((RectTransform)m_PeakGroup.transform);
            int peakUp = -1;
            int peakDown = -1;
            for (int i = 0; i < hourCount; i++)
            {
                if (bars[i].Up > 0 && (peakUp < 0 || bars[i].Up > bars[peakUp].Up))
                {
                    peakUp = i;
                }

                if (bars[i].Down > 0 && (peakDown < 0 || bars[i].Down > bars[peakDown].Down))
                {
                    peakDown = i;
                }
            }

            if (peakUp >= 0)
            {
                ValueLabel(peakUp, bars[peakUp].Up, true, slot, half, scale);
            }

            if (peakDown >= 0)
            {
                ValueLabel(peakDown, bars[peakDown].Down, false, slot, half, scale);
            }

            if (hasRest)
            {
                ValueLabel(bars.Count - 1, bars[bars.Count - 1].Up, true, slot, half, scale);
                ValueLabel(bars.Count - 1, bars[bars.Count - 1].Down, false, slot, half, scale);
            }

            // Knock-outs.
            foreach (float hour in m_Stats.KnockOutHours)
            {
                float x = Mathf.Clamp(hour, 0f, slots) * slot;
                Image mark = HudUi.Image("Knock-out", plot, HudColors.Amber);
                At(mark.rectTransform, x - 1f, 0f, 2f, plotHeight);
                Text label = Label("KO", plot, Heavy, 15, HudColors.Amber, TextAnchor.UpperCenter);
                At(label.rectTransform, x - 30f, -plotHeight - 4f, 60f, 20f);
                m_KoLabels.Add(label);
            }

            // Time along the bottom: every four hours on the hour lines, REST under its bar.
            int hours = 0;
            foreach (HourVotes hour in m_Hours)
            {
                if (!hour.IsRest)
                {
                    hours++;
                }
            }

            int startMinute = m_Manager != null ? m_Manager.Clock.Config.StartTime.TotalMinutes : 8 * ClockTime.MinutesPerHour;
            for (int h = 0; h <= hours; h += 4)
            {
                AxisTime(plot, h * slot, plotHeight, startMinute + h * ClockTime.MinutesPerHour);
            }

            if (hours % 4 != 0)
            {
                AxisTime(plot, hours * slot, plotHeight, startMinute + hours * ClockTime.MinutesPerHour);
            }

            if (m_Hours.Count > 0 && m_Hours[m_Hours.Count - 1].IsRest)
            {
                m_RestLabel = Label("Rest", plot, Bold, 15, HudColors.Muted, TextAnchor.UpperCenter);
                At(m_RestLabel.rectTransform, (m_Hours.Count - 0.5f) * slot - 40f, -plotHeight - 4f, 80f, 20f);
            }
        }

        /// <summary>
        /// The number of one bar: just beyond its end where there is room, else inside the
        /// bar below its end (a cut bar's break included).
        /// </summary>
        private void ValueLabel(int index, int value, bool up, float slot, float half, int scale)
        {
            if (value <= 0)
            {
                return;
            }

            const float labelHeight = 22f;
            float length = MirroredBarsMath.Height(Mathf.Min(value, scale), scale, half - 2f) + 2f;
            bool outside = half - length >= labelHeight + 2f;

            // The label's top edge (up is +y): outside beyond the end, inside under the break.
            float y;
            if (up)
            {
                y = outside ? -half + length + labelHeight + 2f : -half + length - 18f;
            }
            else
            {
                y = outside ? -half - length - 2f : -half - length + labelHeight + 18f;
            }

            TextAnchor anchor = up == outside ? TextAnchor.LowerCenter : TextAnchor.UpperCenter;
            Text label = Label(up ? "Value Up" : "Value Down", m_PeakGroup.transform, Heavy, 17, Color.white, anchor);
            label.text = value.ToString();
            At(label.rectTransform, (index + 0.5f) * slot - 40f, y, 80f, labelHeight);
        }

        private static void Swatch(Transform parent, Color color, Texture2D pattern)
        {
            Graphic swatch;
            if (pattern != null)
            {
                var raw = new GameObject("Swatch", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
                raw.rectTransform.SetParent(parent, false);
                raw.texture = pattern;
                raw.uvRect = new UnityEngine.Rect(0f, 0f, 16f / pattern.width, 16f / pattern.height);
                swatch = raw;
            }
            else
            {
                swatch = HudUi.Image("Swatch", parent, color);
            }

            swatch.color = color;
            swatch.raycastTarget = false;
            var size = swatch.gameObject.AddComponent<LayoutElement>();
            size.preferredWidth = size.preferredHeight = 16f;
        }

        private static void Spacer(Transform parent, float width)
        {
            HudUi.Rect("Space", parent).gameObject.AddComponent<LayoutElement>().preferredWidth = width;
        }

        private void AxisTime(RectTransform plot, float x, float plotHeight, int minuteOfDay)
        {
            Text label = Label("Time", plot, Font, 16, HudColors.Muted, TextAnchor.UpperCenter);
            label.text = ClockTime.FromMinutes(ClockTime.Wrap(minuteOfDay)).ToString();
            At(label.rectTransform, x - 40f, -plotHeight - 22f, 80f, 22f);
        }

        private void BuildNumbers(RectTransform root)
        {
            m_NumbersTitle = Label("Numbers", root, Heavy, 21, Color.white, TextAnchor.LowerLeft);
            At(m_NumbersTitle.rectTransform, RightX, -120f, RightWidth, 30f);

            // The one line about the bought poll workers (#3543), on the heading's row: the
            // screen has 44 elements already, so this gets no box and no bar of its own - and
            // without a lead or without bought people it is not built at all.
            if (m_HelperLead > 0)
            {
                const float titleRoom = 290f;
                m_HelperLine = Label("Helpers", root, Bold, 17, HudColors.GreenText, TextAnchor.LowerRight);
                At(m_HelperLine.rectTransform, RightX + titleRoom, -120f, RightWidth - titleRoom, 30f);
            }

            int lead = m_Result.Lead;
            AddStat(0, m_Stats.BallotsForYou, "number", Color.white);
            AddStat(1, m_Stats.WrongBallots, "number", m_Stats.WrongBallots > 0 ? HudColors.RedText : Color.white);
            AddStat(2, m_Stats.VotersBonked, "number", Color.white);
            AddStat(3, m_Stats.KnockOuts, "times", HudColors.Amber);
            AddStat(4, m_CostumesUsed, "costumes", Color.white);
            AddStat(5, lead, "signed", lead > 0 ? HudColors.GreenText : lead < 0 ? HudColors.RedText : Color.white);

            void AddStat(int index, int target, string format, Color color)
            {
                const float width = (RightWidth - 24f) / 3f;
                const float height = 100f;
                float x = RightX + index % 3 * (width + 12f);
                float y = -160f - index / 3 * (height + 12f);
                RectTransform tile = Panel("Stat " + (index + 1), root, x, y, width, height, Tile);
                Text value = Label("Value", tile, Heavy, 42, color, TextAnchor.UpperLeft);
                At(value.rectTransform, 18f, -8f, width - 24f, 52f);
                Text label = Label("Label", tile, Bold, 18, HudColors.Muted, TextAnchor.UpperLeft);
                At(label.rectTransform, 18f, -64f, width - 24f, 26f);
                m_StatValues.Add(new Stat { Value = value, Target = target, Format = format });
                m_StatLabels.Add(label);
            }
        }

        private void BuildFund(RectTransform root)
        {
            RectTransform panel = Panel("Campaign Fund", root, RightX, -390f, RightWidth, 300f, HudColors.Paper);
            m_FundTitle = Label("Title", panel, Heavy, 21, HudColors.Ink, TextAnchor.MiddleLeft);
            At(m_FundTitle.rectTransform, 22f, -14f, RightWidth - 44f, 30f);

            for (int i = 0; i < LedgerCount; i++)
            {
                // After an arrest everything but the balance the day started with is gone (#3520).
                bool struck = m_Result.Arrested && i >= 1;
                Color ink = struck ? Struck : HudColors.Ink;
                RectTransform row = HudUi.Rect("Row " + (i + 1), panel);
                // Six rows since #3622 (wage and rewards): a little tighter, the panel keeps its size.
                At(row, 22f, -50f - i * LedgerRowStep, RightWidth - 44f, LedgerRowStep);
                Text label = Label("Label", row, Font, 21, ink, TextAnchor.MiddleLeft);
                HudUi.Fill(label.rectTransform);
                Text amount = Label("Amount", row, Bold, 21, ink, TextAnchor.MiddleRight);
                HudUi.Fill(amount.rectTransform);
                if (struck)
                {
                    Image strike = HudUi.Image("Strike", row, Struck);
                    strike.rectTransform.anchorMin = new Vector2(0f, 0.5f);
                    strike.rectTransform.anchorMax = new Vector2(1f, 0.5f);
                    strike.rectTransform.sizeDelta = new Vector2(0f, 2f);
                }

                m_LedgerTexts.Add((label, amount));
                m_LedgerRows.Add(new LedgerRow { Group = row.gameObject.AddComponent<CanvasGroup>() });
            }

            RectTransform total = HudUi.Rect("Carried", panel);
            At(total, 22f, -236f, RightWidth - 44f, 64f);
            m_CarriedGroup = total.gameObject.AddComponent<CanvasGroup>();
            Image rule = HudUi.Image("Rule", total, HudColors.Ink);
            At(rule.rectTransform, 0f, 0f, RightWidth - 44f, 3f);
            m_CarriedLabel = Label("Label", total, Heavy, 22, HudColors.Ink, TextAnchor.MiddleLeft);
            At(m_CarriedLabel.rectTransform, 0f, -8f, RightWidth * 0.6f, 52f);
            m_CarriedAmount = Label("Amount", total, Heavy, 46, m_Balance < 0 ? HudColors.Danger : HudColors.Ink, TextAnchor.MiddleRight);
            HudUi.Place(m_CarriedAmount.rectTransform, new Vector2(1f, 1f), new Vector2(0f, -6f), new Vector2(RightWidth * 0.4f, 56f));
        }

        private void BuildKeeps(RectTransform root)
        {
            m_KeepsTitle = Label("Keeps", root, Heavy, 21, Color.white, TextAnchor.LowerLeft);
            At(m_KeepsTitle.rectTransform, RightX, -712f, RightWidth, 30f);

            var items = new List<ShopItem>();
            if (m_Manager != null)
            {
                foreach (KeyValuePair<ShopItem, int> pair in m_Manager.Shop.Owned)
                {
                    if (pair.Key != null && pair.Value > 0)
                    {
                        items.Add(pair.Key);
                    }
                }
            }

            m_KeepsNone = Label("None", root, Font, 19, HudColors.Muted, TextAnchor.UpperLeft);
            m_KeepsNone.horizontalOverflow = HorizontalWrapMode.Wrap;
            At(m_KeepsNone.rectTransform, RightX, -752f, RightWidth, 60f);
            m_KeepsNone.gameObject.SetActive(items.Count == 0);

            RectTransform grid = HudUi.Rect("Items", root);
            At(grid, RightX, -752f, RightWidth, 110f);
            var layout = grid.gameObject.AddComponent<GridLayoutGroup>();
            layout.cellSize = new Vector2((RightWidth - 18f) / 3f, 46f);
            layout.spacing = new Vector2(9f, 9f);
            layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            layout.constraintCount = 3;

            int shown = Mathf.Min(items.Count, items.Count > MaxItems ? MaxItems - 1 : MaxItems);
            for (int i = 0; i < shown; i++)
            {
                ShopItem item = items[i];
                HorizontalLayoutGroup chip = HudUi.Row(item.name, grid, 8f, new RectOffset(12, 10, 0, 0), Tile, false, TextAnchor.MiddleLeft);
                chip.childForceExpandHeight = false;
                Text name = HudUi.Text("Name", chip.transform, Bold, 19, Color.white);
                name.text = item.name;
                name.horizontalOverflow = HorizontalWrapMode.Wrap;
                name.resizeTextForBestFit = true;
                name.resizeTextMinSize = 12;
                name.resizeTextMaxSize = 19;
                name.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
                Text tag = null;
                if (Contains(m_Stats.BoughtToday, item))
                {
                    tag = HudUi.Chip("New", chip.transform, Heavy, 14, HudColors.Ink, HudColors.Yellow, 6);
                    SmallChip(tag, 22f);
                }

                m_ItemChips.Add((item, name, tag));
                FollowName(item.Name, name);
            }

            if (items.Count > MaxItems)
            {
                HorizontalLayoutGroup more = HudUi.Row("More", grid, 0f, new RectOffset(12, 10, 0, 0), Tile, false, TextAnchor.MiddleLeft);
                m_More = HudUi.Text("Text", more.transform, Bold, 19, HudColors.Muted);
            }
        }

        private static bool Contains(IReadOnlyList<ShopItem> list, ShopItem item)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] == item)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Shows the item's name in the current language, and again whenever the language changes.</summary>
        private void FollowName(LocalizedString text, Text target)
        {
            if (text == null || text.IsEmpty)
            {
                return;
            }

            LocalizedString.ChangeHandler handler = value =>
            {
                if (target != null && !string.IsNullOrEmpty(value))
                {
                    target.text = value;
                }
            };
            text.StringChanged += handler;
            m_NameHandlers.Add((text, handler));
        }

        private void BuildButtons(RectTransform root)
        {
            RectTransform group = HudUi.Rect("Buttons", root);
            At(group, RightX, -(HudUi.ReferenceResolution.y - 54f - 30f - 80f), RightWidth, 80f);
            m_ButtonGroup = group.gameObject.AddComponent<CanvasGroup>();
            m_ButtonGroup.interactable = false;
            m_ButtonGroup.blocksRaycasts = false;

            const float menuWidth = 210f;
            m_NextButton = MakeButton("Next Election", group, 0f, RightWidth - menuWidth - 15f, HudColors.Yellow, out m_NextLabel, out m_NextFocus, Heavy, 28, HudColors.Ink);
            m_MenuButton = MakeButton("Main Menu", group, RightWidth - menuWidth, menuWidth, new Color(1f, 1f, 1f, 0.06f), out m_MenuLabel, out m_MenuFocus, Bold, 22, Color.white);
            Image border = HudUi.Image("Border", m_MenuButton.transform, new Color(1f, 1f, 1f, 0.5f), HudUi.Frame);
            HudUi.Fill(border.rectTransform);

            m_NextButton.onClick.AddListener(OnNextClicked);

            // The next election loads right away: in the browser its click captures the mouse (#3527).
            m_NextButton.gameObject.AddComponent<PointerLockButton>();
            m_MenuButton.onClick.AddListener(OnMenuClicked);

            Navigation next = m_NextButton.navigation;
            next.mode = Navigation.Mode.Explicit;
            next.selectOnRight = m_MenuButton;
            m_NextButton.navigation = next;
            Navigation menu = m_MenuButton.navigation;
            menu.mode = Navigation.Mode.Explicit;
            menu.selectOnLeft = m_NextButton;
            m_MenuButton.navigation = menu;
        }

        private static Button MakeButton(string name, RectTransform parent, float x, float width, Color background, out Text label, out Image focus,
            Font font, int size, Color ink)
        {
            Image image = HudUi.Image(name, parent, background);
            image.raycastTarget = true;
            At(image.rectTransform, x, 0f, width, 80f);
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(0.88f, 0.88f, 0.88f, 1f);
            colors.selectedColor = Color.white;
            colors.pressedColor = new Color(0.7f, 0.7f, 0.7f, 1f);
            colors.disabledColor = Color.white;
            button.colors = colors;

            label = HudUi.Text("Label", image.rectTransform, font, size, ink, TextAnchor.MiddleCenter);
            HudUi.Fill(label.rectTransform);

            // Keyboard and gamepad focus: a thick white frame around the button.
            focus = HudUi.Image("Focus", image.rectTransform, Color.white, HudUi.Frame);
            HudUi.Fill(focus.rectTransform).offsetMin = new Vector2(-8f, -8f);
            focus.rectTransform.offsetMax = new Vector2(8f, 8f);
            focus.enabled = false;
            return button;
        }

        private void BuildTicker(RectTransform root)
        {
            HorizontalLayoutGroup band = HudUi.Row("Ticker", root, 0f, null, Bar, false);
            var rect = (RectTransform)band.transform;
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(1f, 0f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.sizeDelta = new Vector2(0f, 54f);
            rect.anchoredPosition = Vector2.zero;
            band.childForceExpandWidth = false;

            Color tag = Outcome == ElectionOutcome.Won ? HudColors.Red : Slate;
            m_TickerTag = HudUi.Chip("Label", band.transform, Heavy, 22, Color.white, tag, 18);
            RectTransform view = HudUi.Rect("View", band.transform);
            view.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            m_Ticker = view.gameObject.AddComponent<NewsTicker>();
            m_Ticker.Build(Font, 24, Color.white);
            m_Ticker.Speed = m_Settings.TickerSpeed;
        }

        // --- small helpers

        private static RectTransform At(RectTransform rect, float x, float y, float width, float height)
        {
            return HudUi.Place(rect, new Vector2(0f, 1f), new Vector2(x, y), new Vector2(width, height));
        }

        private static RectTransform Panel(string name, RectTransform parent, float x, float y, float width, float height, Color color)
        {
            Image image = HudUi.Image(name, parent, color);
            return At(image.rectTransform, x, y, width, height);
        }

        private static Text Label(string name, Transform parent, Font font, int size, Color color, TextAnchor anchor)
        {
            return HudUi.Text(name, parent, font, size, color, anchor);
        }

        /// <summary>Keeps a chip inside a layout row at a fixed height instead of the row's.</summary>
        private static GameObject SmallChip(Text text, float height)
        {
            GameObject box = text.transform.parent.gameObject;
            var size = box.AddComponent<LayoutElement>();
            size.minHeight = size.preferredHeight = height;
            size.flexibleHeight = 0f;
            return box;
        }

        /// <summary>A chip (HudUi.Chip) that sizes itself to its text, also outside a layout row.</summary>
        private static Text FitChip(string name, Transform parent, Font font, int size, Color ink, Color background, int padX, int padY = 0)
        {
            Text text = HudUi.Chip(name, parent, font, size, ink, background, padX, padY);
            var fitter = text.transform.parent.gameObject.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            if (padY > 0)
            {
                fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            }

            return text;
        }

        #endregion
    }
}
