using Hud;
using PoliticalShift.Hud;
using UnityEngine;
using UnityEngine.UI;

namespace PoliticalShift.ShiftScreens
{
    /**
     * The screen at a shift change: the polling station opens (ShiftMoment.DayStart) or it has
     * closed and the count is still ahead (ShiftMoment.Halftime). Both are the same picture - the
     * room behind, a Capsule TV band over the lower third - and differ only in what the band says
     * and which room stands behind it (ShiftRoom).
     *
     * It comes up like the TV of the main menu switching on (#3688, TvSwitch): out of black a
     * white line grows, opens into the picture, then the band slides up from below. Game time
     * stands still while it is up (GameSpeed.Hold) and the player closes it by holding - the
     * left mouse button for a second or Space, the same rule as the explanation cards
     * (HoldToConfirm). A click does nothing on purpose: this is the one briefing of the shift
     * and no stray click may skip it. Closed, the picture switches off again; Closed comes
     * when the screen is black, and ShiftScreenCue switches the game on.
     *
     * Built from code like the end screen, in the artifact's own measurements: everything is
     * written in the 1280 x 720 of the design and scaled to the 1920 x 1080 of the HUD by
     * <see cref="Scale"/>. The room keeps that 1920 x 1080 and is scaled up evenly until it covers
     * the screen of any shape (#3695, CoverScale) - pinned to the top, so a wide screen loses a strip
     * of floor under the band and a narrow one the room's outer edges. Texts come from the
     * string table "Hud" (HudTexts); only "CTV 24" is
     * the same in every language. Spawned by ShiftScreenCue; it dies when it is closed.
     */
    public sealed class ShiftScreen : MonoBehaviour
    {
        /// <summary>Over the HUD, under the end screen (1100) and the camera fade.</summary>
        private const int SortingOrder = 1050;

        /// <summary>The design is 1280 x 720, the HUD canvas 1920 x 1080.</summary>
        private const float Scale = 1.5f;

        /// <summary>The room's own size in canvas units: the design's 1280 x 720, scaled.</summary>
        private static readonly Vector2 StageSize = new(1280f * Scale, 720f * Scale);

        private const float BandHeight = 240f;

        /// <summary>The divider over the bottom row, in the band's own measurements.</summary>
        private const float Divider = 124f;

        /// <summary>
        /// Middle between that divider and the bottom edge of the band: everything in the bottom
        /// row hangs on this, so numbers, meter and hold bar sit on one line instead of each at
        /// its own fixed height.
        /// </summary>
        private const float RowMiddle = (Divider + BandHeight) * 0.5f;

        /// <summary>The band comes once the switched-on picture has opened (TvSwitchMotion.On opens by 0.45 s).</summary>
        private const float BandDelay = 0.5f;
        private const float BandSeconds = 0.55f;

        private readonly HoldToConfirm m_Confirm = new();

        private GameManager m_Manager;
        private HudSettings m_Settings;
        private HudTexts m_Texts;
        private ShiftFacts m_Facts;
        private ShiftMoment m_Moment;
        private ShiftRoom m_Room;

        private Canvas m_Canvas;

        /// <summary>Everything of the screen, squashed as one picture when the TV switches (#3688).</summary>
        private RectTransform m_Picture;
        private RectTransform m_Stage;
        private RectTransform m_Band;
        private Image m_HoldFill;
        private Text m_HoldLabel;
        private RectTransform m_HoldBox;
        /// <summary>Seconds the screen has been up, counted in steps no longer than TvSwitch.MaxStep.</summary>
        private float m_Age;
        private bool m_Closing;

        /// <summary>The clock line in the station bug - rebuilt with the band when the texts arrive (#3625).</summary>
        private Text m_BugLine;

        /// <summary>Raised once when the player has held long enough and the screen is going away.</summary>
        public event System.Action Closed;

        /// <summary>Puts the screen up for <paramref name="moment"/>. Call right after AddComponent.</summary>
        public void Show(ShiftMoment moment)
        {
            m_Manager = GameManager.Instance;
            m_Settings = m_Manager != null ? m_Manager.HudSettings : HudSettings.CreateDefault();
            m_Texts = new HudTexts();
            m_Texts.Changed += OnTextsChanged;
            m_Moment = moment;
            m_Facts = ShiftFacts.Capture(m_Manager, moment, m_Texts);
            m_Age = 0f;
            Build();
            if (m_Manager != null)
            {
                m_Manager.Speed.Hold(this);
            }

            // Over everything: no card opens under it, and its own Space press closes no card (#3621).
            PoliticalShift.Hud.CardSlot.Cover(this);

            // In like a TV switching on, out of the black the level or the day's end left (#3688).
            TvSwitch.Instance.SwitchOn(m_Picture, null);
            Intro(0f);
        }

        #region Unity Event Functions

        private void Update()
        {
            if (m_Closing)
            {
                return;
            }

            // Its own time, in steps no longer than the TV's (#3688): the long first frames of a
            // freshly loaded level must not put the band up before the picture has opened. It
            // starts once the black between off and on is over.
            if (!TvSwitch.IsBlack)
            {
                m_Age += Mathf.Min(Time.unscaledDeltaTime, TvSwitch.MaxStep);
            }

            float t = m_Age;
            FitStage();
            Intro(t);
            m_Room?.Tick(t);

            // Closed only once it is all there: a hold begun in the black would switch it off half open.
            if (TvSwitch.IsBusy)
            {
                return;
            }

            if (m_Confirm.TickFromDevices())
            {
                Close();
                return;
            }

            m_HoldFill.fillAmount = m_Confirm.Progress;
            m_HoldBox.localScale = Vector3.one * (1f + 0.04f * m_Confirm.Progress);
        }

        private void OnDestroy()
        {
            if (m_Manager != null)
            {
                m_Manager.Speed.Release(this);
            }

            PoliticalShift.Hud.CardSlot.Uncover(this);

            if (m_Texts != null)
            {
                m_Texts.Changed -= OnTextsChanged;
                m_Texts.Dispose();
            }
        }

        /// <summary>
        /// The string table has loaded or the language changed: read the numbers again (money is
        /// formatted by the language) and build the band from scratch. The room stays as it is.
        /// </summary>
        private void OnTextsChanged()
        {
            if (m_Band == null || m_Closing)
            {
                return;
            }

            float y = m_Band.anchoredPosition.y;
            Destroy(m_Band.gameObject);
            m_Facts = ShiftFacts.Capture(m_Manager, m_Moment, m_Texts);
            BuildBand(m_Picture);
            m_Band.anchoredPosition = new Vector2(0f, y);
            // The bug's clock line and the room's sign are words too (#3625): on the very first
            // screen the table arrives after they were built and they stayed English.
            ApplyBugLine();
            ApplyRoomTexts();
        }

        #endregion

        #region Intro and closing

        /// <summary>The band slides up from below once the TV has switched the picture on (TvSwitch does the picture).</summary>
        private void Intro(float t)
        {
            float band = Mathf.Clamp01((t - BandDelay) / BandSeconds);
            band = 1f - (1f - band) * (1f - band) * (1f - band);
            m_Band.anchoredPosition = new Vector2(0f, (band - 1f) * BandHeight * Scale);
        }

        /// <summary>
        /// The picture switches off (#3688); once the screen is black, Closed comes and the
        /// screen goes. Time and cards stay held until then - ShiftScreenCue takes over the hold
        /// for the switch back on into the game.
        /// </summary>
        private void Close()
        {
            m_Closing = true;
            TvSwitch.Instance.SwitchOff(m_Picture, () =>
            {
                // Gone already when the level was left in the meantime.
                if (this == null)
                {
                    return;
                }

                Closed?.Invoke();
                Destroy(gameObject);
            });
        }

        #endregion

        #region Build

        private Font Heavy => m_Settings.HeavyFont;

        private Font Bold => m_Settings.BoldFont;

        private Font Regular => m_Settings.Font;

        private bool IsDay => m_Facts.Moment == ShiftMoment.DayStart;

        private Color Accent => IsDay ? HudColors.GreenText : HudColors.Amber;

        /// <summary>Design pixels (top left, y down) to canvas units (top left, y up).</summary>
        private static Vector2 At(float x, float y)
        {
            return new Vector2(x * Scale, -y * Scale);
        }

        private static Vector2 Size(float w, float h)
        {
            return new Vector2(w * Scale, h * Scale);
        }

        private static int Pt(float size)
        {
            return Mathf.RoundToInt(size * Scale);
        }

        /// <summary>
        /// The text for <paramref name="key"/>, or <paramref name="fallback"/> while the string
        /// table is still loading or does not have the key yet - the localization answers a
        /// missing key with "KeyNotFound(...)", which must never reach the screen.
        /// </summary>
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

        private void Build()
        {
            m_Canvas = HudUi.Canvas("Shift Screen", SortingOrder, transform);
            RectTransform root = m_Canvas.GetComponent<RectTransform>();

            // One picture for the TV to squash (#3688): its pivot in the middle, like the menu's.
            m_Picture = HudUi.Rect("Picture", root);
            HudUi.Fill(m_Picture);

            Image back = HudUi.Image("Back", m_Picture, new Color32(0x0A, 0x0F, 0x1A, 0xFF));
            HudUi.Fill(back.rectTransform);
            back.raycastTarget = true;

            // The room at its own size, top middle; FitStage scales it over the whole picture (#3695).
            m_Stage = HudUi.Rect("Stage", m_Picture);
            HudUi.Place(m_Stage, new Vector2(0.5f, 1f), Vector2.zero, StageSize);
            FitStage();
            m_Room = ShiftRoom.Build(m_Facts, m_Stage);
            ApplyRoomTexts();

            BuildBug(m_Picture);
            BuildBand(m_Picture);
        }

        /// <summary>Scales the room over the picture, whatever shape the screen has now (#3695).</summary>
        private void FitStage()
        {
            if (m_Stage == null || m_Picture == null)
            {
                return;
            }

            float scale = CoverScale(m_Picture.rect.size, StageSize);
            m_Stage.localScale = new Vector3(scale, scale, 1f);
        }

        /// <summary>The station bug top left: the logo, the recording light and the clock line.</summary>
        private void BuildBug(RectTransform root)
        {
            RectTransform bug = HudUi.Rect("Bug", root);
            HudUi.Place(bug, new Vector2(0f, 1f), At(32f, 26f), Size(520f, 30f));

            Image ctv = HudUi.Image("CTV", bug, HudColors.Red);
            HudUi.Place(ctv.rectTransform, new Vector2(0f, 1f), Vector2.zero, Size(56f, 30f));
            Text ctvText = HudUi.Text("Text", ctv.rectTransform, Heavy, Pt(19f), HudColors.White, TextAnchor.MiddleCenter);
            HudUi.Fill(ctvText.rectTransform);
            ctvText.text = "CTV";

            Image year = HudUi.Image("24", bug, HudColors.Paper);
            HudUi.Place(year.rectTransform, new Vector2(0f, 1f), At(56f, 0f), Size(34f, 30f));
            Text yearText = HudUi.Text("Text", year.rectTransform, Heavy, Pt(19f), HudColors.Ink, TextAnchor.MiddleCenter);
            HudUi.Fill(yearText.rectTransform);
            yearText.text = "24";

            Image rec = HudUi.Image("Rec", bug, HudColors.Red, HudUi.Circle);
            HudUi.Place(rec.rectTransform, new Vector2(0f, 1f), At(104f, 10f), Size(9f, 9f));

            m_BugLine = HudUi.Text("Line", bug, Bold, Pt(14f), HudColors.Muted);
            HudUi.Place(m_BugLine.rectTransform, new Vector2(0f, 1f), At(127f, 2f), Size(400f, 26f));
            ApplyBugLine();
        }

        private void ApplyBugLine()
        {
            if (m_BugLine == null)
            {
                return;
            }

            m_BugLine.text = T(IsDay ? "shift_clock_day" : "shift_clock_night",
                IsDay ? "DAY {0} · {1} · THE DOORS OPEN" : "DAY {0} · {1} · THE DOORS ARE SHUT",
                m_Facts.Day, m_Facts.ClockText());
        }

        /// <summary>The words inside the drawn room (#3625): the polling room's door sign, the tally sheet.</summary>
        private void ApplyRoomTexts()
        {
            m_Room?.SetTexts(IsDay ? T("shift_sign_polling_room", "POLLING ROOM") : T("shift_sign_count", "COUNT"));
        }

        private void BuildBand(RectTransform root)
        {
            Image band = HudUi.Image("Band", root, new Color(9f / 255f, 13f / 255f, 22f / 255f, 0.96f));
            m_Band = HudUi.Place(band.rectTransform, new Vector2(0f, 0f), Vector2.zero, Size(1280f, BandHeight));
            m_Band.anchorMin = new Vector2(0f, 0f);
            m_Band.anchorMax = new Vector2(1f, 0f);
            m_Band.sizeDelta = new Vector2(0f, BandHeight * Scale);

            Image edge = HudUi.Image("Edge", m_Band, Accent);
            HudUi.Place(edge.rectTransform, new Vector2(0f, 1f), Vector2.zero, Size(1280f, 3f));
            edge.rectTransform.anchorMin = new Vector2(0f, 1f);
            edge.rectTransform.anchorMax = new Vector2(1f, 1f);
            edge.rectTransform.sizeDelta = new Vector2(0f, 3f * Scale);

            BuildHeadline();
            BuildPanel();
            BuildFactsRow();
        }

        /// <summary>Kicker chip and the big line: the duel by day, the one number at night.</summary>
        private void BuildHeadline()
        {
            string kicker = IsDay
                ? T("shift_kicker_day", "ELECTION {0} OF {1}", m_Facts.Election, m_Facts.ElectionCount)
                : T("shift_kicker_night", "POLLS CLOSED");
            Text chip = HudUi.Chip("Kicker", m_Band, Heavy, Pt(12f), HudColors.Ink, Accent, Mathf.RoundToInt(9f * Scale), Mathf.RoundToInt(3f * Scale));
            HudUi.Place(chip.transform.parent as RectTransform, new Vector2(0f, 1f), At(32f, 22f), Size(300f, 21f));
            chip.text = kicker;

            if (IsDay)
            {
                // The side is drawn with the day's duel (#3512), not picked: say plainly whose
                // election the player rigs today, in that side's colour, next to the kicker.
                Text target = HudUi.Chip("Target", m_Band, Heavy, Pt(12f), HudColors.White, m_Facts.PlayerColor,
                    Mathf.RoundToInt(9f * Scale), Mathf.RoundToInt(3f * Scale));
                target.text = T("shift_rig_for", "YOU RIG IT FOR {0}", GameManager.CandidateNameOf(m_Facts.Player).ToUpperInvariant());
                // Right of the kicker's whole chip (300 wide, its text centred in it).
                HudUi.Place(target.transform.parent as RectTransform, new Vector2(0f, 1f), At(32f + 300f + 8f, 22f), Size(420f, 21f));
            }

            if (!IsDay)
            {
                RectTransform line = HudUi.Rect("Headline", m_Band);
                HudUi.Place(line, new Vector2(0f, 1f), At(32f, 51f), Size(HeadlineMaxWidth, 60f));
                // The very number the score bug shows (#3620): the votes still needed to win - or,
                // ahead already, the lead the night has to hold.
                bool ahead = m_Facts.VotesToFind == 0;
                int value = ahead ? m_Facts.ProjectedOwn - m_Facts.ProjectedOpponent : m_Facts.VotesToFind;
                // One vote reads as one ("FIND 1 VOTE"), not as many.
                bool one = value == 1;
                HeadlineRow(line,
                    ahead ? T("shift_ahead", "AHEAD BY") : T("shift_find", "FIND"),
                    m_Texts != null ? m_Texts.Number(value) : value.ToString(),
                    ahead
                        ? one ? T("shift_ahead_hold_one", "VOTE – HOLD IT") : T("shift_ahead_hold", "VOTES – HOLD THEM")
                        : one ? T("shift_vote_tonight", "VOTE TONIGHT") : T("shift_votes_tonight", "VOTES TONIGHT"));
                return;
            }

            BuildDuel();
        }

        /// <summary>
        /// How wide the big line may get (design px): up to the panel on the right, with a gap -
        /// "FORGETFUL OLAF" against "BLACKROCK FRITZ" used to run into the head-start box (#3626).
        /// </summary>
        private const float HeadlineMaxWidth = 1280f - 32f - 360f - 24f - 32f;

        /// <summary>The smallest a line may shrink to fit (share of its full size) - below that it would stop reading as a headline.</summary>
        private const float MinFit = 0.55f;

        /// <summary>
        /// The even scale that makes <paramref name="design"/> cover <paramref name="area"/> (#3695):
        /// the larger of the two ratios, so neither side leaves a gap. 1 while either size is unknown.
        /// </summary>
        public static float CoverScale(Vector2 area, Vector2 design)
        {
            if (area.x <= 0f || area.y <= 0f || design.x <= 0f || design.y <= 0f)
            {
                return 1f;
            }

            return Mathf.Max(area.x / design.x, area.y / design.y);
        }

        /// <summary>The share of its size a row of <paramref name="width"/> keeps to fit into <paramref name="room"/> (#3626). Pure rule.</summary>
        public static float FitFactor(float width, float room)
        {
            return width > room && width > 0f ? Mathf.Max(MinFit, room / width) : 1f;
        }

        /// <summary>The night's big line in three parts - word, yellow number, words - shrunk together if it is too long (#3626).</summary>
        private void HeadlineRow(RectTransform line, string first, string number, string last)
        {
            Text a = HudUi.Text("Find", line, Heavy, Pt(60f), HudColors.Paper);
            Text b = HudUi.Text("Number", line, Heavy, Pt(60f), HudColors.Yellow);
            Text c = HudUi.Text("Rest", line, Heavy, Pt(60f), HudColors.Paper);
            a.text = first;
            b.text = number;
            c.text = last;
            Text[] parts = { a, b, c };
            float gap = 14f * Scale;
            float width = a.preferredWidth + b.preferredWidth + c.preferredWidth + 2f * gap;
            float fit = FitFactor(width, HeadlineMaxWidth * Scale);
            float x = 0f;
            foreach (Text part in parts)
            {
                part.fontSize = Mathf.RoundToInt(Pt(60f) * fit);
                part.horizontalOverflow = HorizontalWrapMode.Overflow;
                HudUi.Place(part.rectTransform, new Vector2(0f, 0.5f), new Vector2(x, 0f), new Vector2(part.preferredWidth + 2f, 60f * Scale));
                x += part.preferredWidth + gap * fit;
            }
        }

        /// <summary>The day headline: both candidates in the winner typography of the end screen, shrunk together if they are too long (#3626).</summary>
        private void BuildDuel()
        {
            RectTransform line = HudUi.Rect("Duel", m_Band);
            HudUi.Place(line, new Vector2(0f, 1f), At(32f, 51f), Size(HeadlineMaxWidth, 60f));

            float width = LayDuel(line, 1f);
            float fit = FitFactor(width, HeadlineMaxWidth * Scale);
            if (fit < 1f)
            {
                for (int i = line.childCount - 1; i >= 0; i--)
                {
                    // Built a moment ago and never drawn: gone at once, so the second layout is the only one.
                    DestroyImmediate(line.GetChild(i).gameObject);
                }

                LayDuel(line, fit);
            }
        }

        /// <summary>Lays out "NAME vs NAME" at <paramref name="fit"/> of the full size; returns how wide it got.</summary>
        private float LayDuel(RectTransform line, float fit)
        {
            float x = 0f;
            Name(line, GameManager.CandidateNameOf(m_Facts.Player).ToUpperInvariant(), m_Facts.PlayerColor, fit, ref x);
            Text versus = HudUi.Text("Vs", line, Heavy, Mathf.RoundToInt(Pt(30f) * fit), HudColors.Yellow);
            versus.text = T("shift_vs", "VS");
            versus.horizontalOverflow = HorizontalWrapMode.Overflow;
            HudUi.Place(versus.rectTransform, new Vector2(0f, 0.5f), new Vector2(x, 0f), new Vector2(versus.preferredWidth + 2f, 40f * Scale));
            x += versus.preferredWidth + 14f * Scale * fit;
            Name(line, GameManager.CandidateNameOf(m_Facts.Opponent).ToUpperInvariant(), m_Facts.OpponentColor, fit, ref x);
            return x - 14f * Scale * fit;
        }

        private Text Name(RectTransform parent, string name, Color color, float fit, ref float x)
        {
            Image box = HudUi.Image("Name", parent, color);
            Text text = HudUi.Text("Text", box.rectTransform, Heavy, Mathf.RoundToInt(Pt(56f) * fit), HudColors.White, TextAnchor.MiddleCenter);
            text.text = name;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            float width = text.preferredWidth + 26f * Scale * fit;
            // The box keeps its height: a shorter line only gets a smaller type, not a thinner bar.
            HudUi.Place(box.rectTransform, new Vector2(0f, 0.5f), new Vector2(x, 0f), new Vector2(width, 63f * Scale));
            HudUi.Fill(text.rectTransform);
            x += width + 14f * Scale * fit;
            return text;
        }

        /// <summary>Right of the headline: the head start by day, the projection at night.</summary>
        private void BuildPanel()
        {
            RectTransform panel = HudUi.Rect("Panel", m_Band);
            float width = IsDay ? 360f : 440f;
            HudUi.Place(panel, new Vector2(0f, 1f), At(1280f - 32f - width, 22f), Size(width, 90f));

            Text head = HudUi.Text("Head", panel, Heavy, Pt(12f), HudColors.Muted);
            HudUi.Place(head.rectTransform, new Vector2(0f, 1f), Vector2.zero, Size(width, 16f));
            head.text = IsDay
                ? T("shift_panel_headstart", "{0}'S HEAD START", GameManager.CandidateNameOf(m_Facts.Opponent).ToUpperInvariant())
                : T("shift_panel_projection", "IF EVERY BOX IS COUNTED HONESTLY");

            if (IsDay)
            {
                Image box = HudUi.Image("Box", panel, new Color32(0x10, 0x1A, 0x2E, 0xFF));
                HudUi.Place(box.rectTransform, new Vector2(0f, 1f), At(0f, 23f), Size(width, 60f));
                Image edge = HudUi.Image("Edge", box.rectTransform, m_Facts.OpponentColor);
                HudUi.Place(edge.rectTransform, new Vector2(0f, 1f), Vector2.zero, Size(4f, 60f));
                Text value = HudUi.Text("Value", box.rectTransform, Heavy, Pt(46f), new Color32(0x9D, 0xB8, 0xF2, 0xFF));
                HudUi.Place(value.rectTransform, new Vector2(0f, 0.5f), At(16f, 0f), Size(120f, 50f));
                value.text = "+" + (m_Texts != null ? m_Texts.Number(m_Facts.HeadStart) : m_Facts.HeadStart.ToString());
                Text note = HudUi.Text("Note", box.rectTransform, Regular, Pt(13f), HudColors.Muted, TextAnchor.MiddleLeft);
                HudUi.Place(note.rectTransform, new Vector2(0f, 0.5f), At(110f, 0f), Size(width - 120f, 50f));
                note.horizontalOverflow = HorizontalWrapMode.Wrap;
                note.text = T("shift_headstart_note", "postal votes, already counted before you open the first box");
                return;
            }

            BuildProjection(panel, width);
        }

        private void BuildProjection(RectTransform panel, float width)
        {
            int own = m_Facts.ProjectedOwn;
            int other = m_Facts.ProjectedOpponent;
            float total = Mathf.Max(1, own + other);

            Image track = HudUi.Image("Bar", panel, new Color32(0x0A, 0x0F, 0x1A, 0xFF));
            HudUi.Place(track.rectTransform, new Vector2(0f, 1f), At(0f, 23f), Size(width, 30f));

            Image red = HudUi.Image("Own", track.rectTransform, m_Facts.PlayerColor);
            HudUi.Place(red.rectTransform, new Vector2(0f, 1f), Vector2.zero, Size(width * (own / total), 30f));
            Image blue = HudUi.Image("Opponent", track.rectTransform, m_Facts.OpponentColor);
            HudUi.Place(blue.rectTransform, new Vector2(1f, 1f), Vector2.zero, Size(width * (other / total), 30f));

            Text ownText = HudUi.Text("OwnVotes", red.rectTransform, Heavy, Pt(15f), HudColors.Paper);
            HudUi.Place(ownText.rectTransform, new Vector2(0f, 0.5f), At(9f, 0f), Size(80f, 30f));
            ownText.text = m_Texts != null ? m_Texts.Number(own) : own.ToString();
            Text otherText = HudUi.Text("OpponentVotes", blue.rectTransform, Heavy, Pt(15f), HudColors.Paper, TextAnchor.MiddleRight);
            HudUi.Place(otherText.rectTransform, new Vector2(1f, 0.5f), At(-9f, 0f), Size(80f, 30f));
            otherText.text = m_Texts != null ? m_Texts.Number(other) : other.ToString();

            Image majority = HudUi.Image("Majority", track.rectTransform, HudColors.Paper);
            HudUi.Place(majority.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, Size(2f, 38f));

            Text left = HudUi.Text("Left", panel, Regular, Pt(12f), HudColors.Muted);
            HudUi.Place(left.rectTransform, new Vector2(0f, 1f), At(0f, 57f), Size(160f, 18f));
            left.text = GameManager.CandidateNameOf(m_Facts.Player);
            Text middle = HudUi.Text("Middle", panel, Regular, Pt(12f), HudColors.Muted, TextAnchor.MiddleCenter);
            HudUi.Place(middle.rectTransform, new Vector2(0.5f, 1f), At(0f, 57f), Size(160f, 18f));
            middle.text = T("shift_majority_line", "majority line");
            Text right = HudUi.Text("Right", panel, Regular, Pt(12f), HudColors.Muted, TextAnchor.MiddleRight);
            HudUi.Place(right.rectTransform, new Vector2(1f, 1f), At(0f, 57f), Size(220f, 18f));
            right.text = T("shift_by_post", "{0} · {1} by post",
                GameManager.CandidateNameOf(m_Facts.Opponent), m_Facts.HeadStart);
        }

        /// <summary>The bottom row: five numbers, the suspicion meter and the hold bar.</summary>
        private void BuildFactsRow()
        {
            Image divider = HudUi.Image("Divider", m_Band, new Color(1f, 1f, 1f, 0.12f));
            HudUi.Place(divider.rectTransform, new Vector2(0f, 1f), At(32f, Divider), Size(1216f, 1f));

            // The numbers first, to measure them: a four-digit balance used to push the suspicion meter
            // into the hold button (#3626). The whole row shrinks together until it fits in front of it.
            var values = new System.Collections.Generic.List<Text>();
            float natural = 0f;
            foreach (ShiftFact fact in m_Facts.Facts)
            {
                Text value = HudUi.Text("Value", m_Band, Heavy, Pt(24f), fact.Color);
                value.text = fact.Value;
                value.horizontalOverflow = HorizontalWrapMode.Overflow;
                values.Add(value);
                natural += value.preferredWidth / Scale + 9f + FactLabelWidth + FactGap;
            }

            float fit = FitFactor(natural, FactsMaxRight - 32f);
            float x = 32f;
            for (int i = 0; i < values.Count; i++)
            {
                ShiftFact fact = m_Facts.Facts[i];
                Text value = values[i];
                value.fontSize = Mathf.RoundToInt(Pt(24f) * fit);
                HudUi.Place(value.rectTransform, new Vector2(0f, 1f), At(x, RowMiddle - 15f), Size(90f, 30f));
                float width = value.preferredWidth + 9f * Scale * fit;

                // Centred in its box, so a label of one line sits on the number's middle and one
                // of two lines straddles it - UpperLeft would hang both from the top edge.
                Text label = HudUi.Text("Label", m_Band, Bold, Pt(11f), HudColors.Muted, TextAnchor.MiddleLeft);
                HudUi.Place(label.rectTransform, new Vector2(0f, 1f), At(x + width / Scale, RowMiddle - 17f), Size(FactLabelWidth * fit, 34f));
                label.horizontalOverflow = HorizontalWrapMode.Wrap;
                label.text = T(fact.LabelKey, FallbackLabel(fact.LabelKey));
                x += width / Scale + (FactLabelWidth + FactGap) * fit;
            }

            BuildSuspicion(x);
            BuildHold();
        }

        /// <summary>A fact's label box and the gap after it (design px).</summary>
        private const float FactLabelWidth = 96f;
        private const float FactGap = 26f;

        /// <summary>Where the facts have to end: the suspicion meter (140) and a gap still fit in front of the hold button.</summary>
        private const float FactsMaxRight = 1280f - 32f - 292f - 16f - 140f;

        private void BuildSuspicion(float x)
        {
            Text head = HudUi.Text("Suspicion", m_Band, Heavy, Pt(11f), HudColors.Muted);
            HudUi.Place(head.rectTransform, new Vector2(0f, 1f), At(x, RowMiddle - 14f), Size(140f, 16f));
            head.text = T("shift_suspicion", "SUSPICION") + " " + m_Facts.Suspicion;

            Image track = HudUi.Image("Meter", m_Band, new Color(1f, 1f, 1f, 0.12f));
            HudUi.Place(track.rectTransform, new Vector2(0f, 1f), At(x, RowMiddle + 6f), Size(112f, 7f));
            float share = m_Facts.SuspicionMax > 0 ? m_Facts.Suspicion / (float)m_Facts.SuspicionMax : 0f;
            Color color = share >= 0.6f ? HudColors.Red : share >= 0.3f ? HudColors.Amber : HudColors.GreenText;
            Image fill = HudUi.Image("Fill", track.rectTransform, color);
            HudUi.Place(fill.rectTransform, new Vector2(0f, 1f), Vector2.zero, Size(112f * share, 7f));
        }

        private void BuildHold()
        {
            Image box = HudUi.Image("Hold", m_Band, HudColors.Yellow);
            m_HoldBox = HudUi.Place(box.rectTransform, new Vector2(1f, 1f), At(-32f, RowMiddle - 25f), Size(292f, 50f));
            m_HoldFill = HudUi.Image("Fill", m_HoldBox, new Color(1f, 1f, 1f, 0.55f));
            HudUi.Fill(m_HoldFill.rectTransform);
            m_HoldFill.type = Image.Type.Filled;
            m_HoldFill.fillMethod = Image.FillMethod.Horizontal;
            m_HoldFill.fillAmount = 0f;
            m_HoldLabel = HudUi.Text("Text", m_HoldBox, Heavy, Pt(19f), HudColors.Ink, TextAnchor.MiddleCenter);
            HudUi.Fill(m_HoldLabel.rectTransform);
            m_HoldLabel.text = T(IsDay ? "shift_go_day" : "shift_go_night",
                IsDay ? "HOLD [SPACE] TO OPEN UP" : "HOLD [SPACE] TO START");
        }

        private static string FallbackLabel(string key)
        {
            return key switch
            {
                "shift_fact_prize" => "prize for a win",
                "shift_fact_hours" => "doors open",
                "shift_fact_smugglers_due" => "smugglers expected",
                "shift_fact_costumes" => "costumes ready",
                "shift_fact_account" => "on the account",
                "shift_fact_ballots" => "ballots by you",
                "shift_fact_wrong" => "went to the other side",
                "shift_fact_accomplice_votes" => "ballots by your complices",
                "shift_fact_smugglers_caught" => "smugglers turned in",
                "shift_fact_bonks" => "voters bonked",
                _ => string.Empty,
            };
        }

        #endregion
    }
}
