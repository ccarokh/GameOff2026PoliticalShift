using System.Collections.Generic;
using Interaction;
using Player;
using PoliticalShift.Counting;
using PoliticalShift.Health;
using PoliticalShift.Tools;
using SecurityCameras;
using TimeSystem;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Localization;

namespace PoliticalShift.Shifts
{
    /**
     * The punch clock ("Stempeluhr", #3521): it starts and ends a shift. It stands at the
     * player's start point, so every day begins and ends at the same object.
     *
     * Punching in (press): the game clock stands still from the first frame of the level
     * until the player punches in (ShiftTime - only the clock, the player walks around the
     * start room; its door stays locked until then, #3532, and a line at the bottom says
     * what to do) - then the day runs, the door opens and the title card "DAY SHIFT" shows
     * briefly (ShiftHud). The clock teaches itself in the first seconds.
     *
     * Punching out (hold the button for ShiftSettings.HoldSeconds): the whole game runs
     * ShiftSettings.FastForwardFactor times faster (GameSpeed.SetFactor - the votes of the
     * voters keep counting normally, just faster) until the window of the shift closes. While
     * it runs the view cuts to a fixed camera looking down the corridor; the clock and the
     * result bar of the HUD stay. Space or gamepad B brings the view back at once. When the
     * window closes the view cuts back, the player stands in front of the clock and the title
     * card "NIGHT SHIFT" shows (that one also comes when the night starts without a fast
     * forward). At night the same clock runs the counting out; the end screen follows as usual.
     *
     * Like the chair (Seat) the fast forward stops by itself on everything that needs the
     * player: a window of the election day opening or closing, the player being hit or knocked
     * out, the end of the day and the level being left.
     *
     * By day punching out early is allowed - the hint names what is given up ("2 costumes left -
     * hold to punch out"). By night it is not: as long as one ballot box is still waiting, the
     * clock refuses and says how many are left (#3521.8). Running the night out would hand those
     * boxes to the poll workers unnoticed and decide the election by one keypress.
     *
     * When there is really nothing left to do (day: no booth visit left; night: no ballot box
     * waiting, in the hands or on the table) the HUD says so, the lamp on the clock blinks, a
     * sound plays and - the first time ever - a card explains the clock.
     *
     * The rules of all of this are plain C# in ShiftRules (tested in ShiftRulesTests).
     */
    public class PunchClock : Interactable
    {
        private static PunchClock s_FastForwarding;

        [Header("Shift")]
        [Tooltip("Factor, hold times and card durations. Empty = the built-in defaults.")]
        [SerializeField]
        private ShiftSettings m_Settings;

        [Tooltip("Hold the game clock at the start of a level until the player punches in. Off = the day runs at once (the clock then only punches out).")]
        [SerializeField]
        private bool m_HoldTimeUntilPunchIn = true;

        [Tooltip("The door out of the start room: locked until the player punches in, then open (#3532). Empty = no door.")]
        [SerializeField]
        private Doors.Door m_StartRoomDoor;

        [Tooltip("Fixed camera looking down the corridor, shown while the fast forward runs. Empty = no cut, only the speed-up.")]
        [SerializeField]
        private Camera m_CorridorCamera;

        [Tooltip("Fixed camera for the night shift (the counting room). Empty = the corridor camera is shown at night too.")]
        [SerializeField]
        private Camera m_NightCamera;

        [Tooltip("Where the player stands when a shift ends (in front of the clock). Empty = he stays where he is.")]
        [SerializeField]
        private Transform m_StandPoint;

        [Header("Lamp")]
        [Tooltip("Blinks while there is nothing left to do. Switched off the rest of the time.")]
        [SerializeField]
        private Light m_LampLight;

        [Tooltip("Emissive parts of the lamp - switched on and off with the light.")]
        [SerializeField]
        private Renderer[] m_LampRenderers = new Renderer[0];

        [Header("Sound")]
        [SerializeField]
        private AudioSource m_Sound;

        [Tooltip("The stamp of punching in and out.")]
        [SerializeField]
        private AudioClip m_PunchClip;

        [Tooltip("Played once when there is nothing left to do.")]
        [SerializeField]
        private AudioClip m_AlertClip;

        [Header("Texts (string table \"Interaction\")")]
        [SerializeField]
        private LocalizedString m_PunchIn = new(DefaultTable, "punch_in");

        [SerializeField]
        private LocalizedString m_PunchOut = new(DefaultTable, "punch_out");

        [SerializeField]
        private LocalizedString m_PunchOutCostumes = new(DefaultTable, "punch_out_costumes");

        [SerializeField]
        private LocalizedString m_PunchOutCostumeOne = new(DefaultTable, "punch_out_costume_one");

        [SerializeField]
        private LocalizedString m_PunchOutVoteLeft = new(DefaultTable, "punch_out_vote_left");

        [SerializeField]
        private LocalizedString m_PunchOutBoxes = new(DefaultTable, "punch_out_boxes");

        [SerializeField]
        private LocalizedString m_PunchOutBoxOne = new(DefaultTable, "punch_out_box_one");

        [SerializeField]
        private LocalizedString m_ShiftOver = new(DefaultTable, "punch_shift_over");

        /// <summary>One hint of the clock, kept in the current language (like Seat's hints).</summary>
        private sealed class Line
        {
            private readonly LocalizedString m_String;

            public Line(LocalizedString text)
            {
                m_String = text;
            }

            /// <summary>The text in the current language, empty while the table loads.</summary>
            public string Text { get; private set; } = string.Empty;

            public void Subscribe(bool on)
            {
                if (m_String == null || m_String.IsEmpty)
                {
                    return;
                }

                if (on)
                {
                    m_String.StringChanged += OnChanged;
                }
                else
                {
                    m_String.StringChanged -= OnChanged;
                }
            }

            private void OnChanged(string value)
            {
                Text = value ?? string.Empty;
            }
        }

        private readonly List<Line> m_Lines = new();
        private readonly List<ScheduledWindow> m_Windows = new();
        private Line m_InLine;
        private Line m_OutLine;
        private Line m_CostumesLine;
        private Line m_CostumeOneLine;
        private Line m_VoteLeftLine;
        private Line m_BoxesLine;
        private Line m_BoxOneLine;
        private Line m_OverLine;

        private PunchState m_State = PunchState.BeforeShift;
        private ShiftKind m_Kind = ShiftKind.Day;
        private bool m_Holding;
        private float m_HoldStart;

        /// <summary>The fixed camera the running fast forward watches (null while the player looks himself).</summary>
        private Camera m_CutCamera;
        private float m_NothingSince = -1f;
        private bool m_Alerting;
        private bool m_TimeHeld;
        private PlayerHealth m_Health;
        private PlayerController m_FastPlayer;
        private bool m_InputEnabledBefore = true;

        /// <summary>The punch clock of the running level, null if the scene has none.</summary>
        public static PunchClock Instance { get; private set; }

        /// <summary>
        /// A punch clock is running its fast forward right now - the corridor HUD keeps its
        /// result bar up while it does (ElectionHud).
        /// </summary>
        public static bool IsFastForwarding => s_FastForwarding != null;

        /// <summary>The settings asset, or the built-in defaults. Never null.</summary>
        public ShiftSettings Settings => m_Settings != null ? m_Settings : ShiftSettings.Default;

        /// <summary>What the clock is doing: waiting for the punch in, on shift, fast forwarding.</summary>
        public PunchState State => m_State;

        #region Unity Event Functions

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
            }

            m_InLine = AddLine(m_PunchIn);
            m_OutLine = AddLine(m_PunchOut);
            m_CostumesLine = AddLine(m_PunchOutCostumes);
            m_CostumeOneLine = AddLine(m_PunchOutCostumeOne);
            m_VoteLeftLine = AddLine(m_PunchOutVoteLeft);
            m_BoxesLine = AddLine(m_PunchOutBoxes);
            m_BoxOneLine = AddLine(m_PunchOutBoxOne);
            m_OverLine = AddLine(m_ShiftOver);
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            foreach (Line line in m_Lines)
            {
                line.Subscribe(true);
            }

            Subscribe(true);
        }

        protected override void OnDisable()
        {
            StopFastForward(true);

            // Only forget the hold - the clock is the GameManager's again: it restarts it for the
            // next level and stops it for the menu. Starting it here could undo that stop.
            m_TimeHeld = false;
            Subscribe(false);

            // Nobody else writes the box: switched off, the clock takes its line with it.
            ShiftHud hud = ShiftHud.Instance;
            if (hud != null)
            {
                hud.PromptLine = string.Empty;
            }

            foreach (Line line in m_Lines)
            {
                line.Subscribe(false);
            }

            base.OnDisable();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void Start()
        {
            // After the GameManager set the level up (it resets the speed on every scene load),
            // so the hold of the first frames is not thrown away again.
            ShiftHud.Ensure();
            HoldTime(ShiftRules.TimeHeld(m_State) && m_HoldTimeUntilPunchIn);
            LockDoor(true);
        }

        private void Update()
        {
            GameManager manager = GameManager.Instance;
            if (manager == null)
            {
                return;
            }

            Subscribe(true);
            HoldTime(ShiftRules.TimeHeld(m_State) && m_HoldTimeUntilPunchIn);
            LockDoor(false);

            // The player is spawned with every level and after a knock-out: follow whoever is there.
            PlayerController current = manager.Player;
            WatchHealth(current != null ? current.GetComponent<PlayerHealth>() : null);

            // One box at the bottom, one text in it: while the player looks at the clock its own
            // hint ("[E] Punch in", with the hold bar) is what the yellow box says - the clock
            // writes no overlay of its own (ShowsOwnPrompt), so nothing lies on top of anything.
            // Someone else's hint (a bench's "[E] Sit down", #3537) is an overlay as before and
            // takes the box away, same as the stand-up hint while the player sits.
            PlayerInteractor interactor = current != null ? current.Interactor : null;
            Interactable focus = interactor != null ? interactor.Current : null;
            ShiftHud hud = ShiftHud.Instance;
            if (hud != null)
            {
                bool mine = focus == this;
                bool sitting = Seating.Seat.Occupied != null;
                hud.PromptLine = mine ? interactor.CurrentPrompt : string.Empty;
                hud.ShowPunchIn = m_State == PunchState.BeforeShift && m_HoldTimeUntilPunchIn
                    && !manager.IsElectionOver && focus == null && !sitting;
            }

            if (m_State == PunchState.FastForward)
            {
                UpdateFastForward(manager);
            }

            UpdateNothingLeftToDo(manager);
            UpdateLamp();
        }

        #endregion

        #region Interactable

        public override bool CanInteract(PlayerController player)
        {
            GameManager manager = GameManager.Instance;
            if (!base.CanInteract(player) || player == null || manager == null)
            {
                return false;
            }

            if (m_State == PunchState.FastForward || CardIsUp)
            {
                return false;
            }

            if (m_State == PunchState.BeforeShift)
            {
                return !manager.IsPaused && !manager.IsElectionOver && player.InputEnabled;
            }

            ElectionSchedule schedule = manager.Schedule;
            return ShiftRules.CanPunchOut(schedule.Voting.IsOpen, schedule.Counting.IsOpen,
                manager.IsElectionOver, manager.IsPaused, IsPlayerBusy(manager), BoxesLeftForPlayer(out _));
        }

        /// <summary>
        /// Why the clock refuses: outside of both windows the shift is over; at night it refuses
        /// as long as ballot boxes are still waiting to be counted (#3521.8) and names how many.
        /// </summary>
        public override string BlockedReason
        {
            get
            {
                GameManager manager = GameManager.Instance;
                if (manager == null || m_State != PunchState.OnShift || manager.IsElectionOver || manager.IsPaused)
                {
                    return string.Empty;
                }

                ElectionSchedule schedule = manager.Schedule;
                if (!ShiftRules.IsShiftRunning(schedule.Voting.IsOpen, schedule.Counting.IsOpen))
                {
                    return Text(m_OverLine);
                }

                PunchPrompt blocked = ShiftRules.BlockedPrompt(m_State, schedule.Counting.IsOpen, BoxesLeftForPlayer(out _));
                return blocked.Key.Length == 0 ? string.Empty : Text(LineFor(blocked.Key), blocked.Count);
            }
        }

        /// <summary>
        /// "Punch in" before the shift, else "… - hold to punch out" with what is still open and
        /// the hold behind it. Read every frame by the PlayerInteractor.
        /// </summary>
        /// <summary>
        /// The clock says it itself: its hint goes into the yellow box of the ShiftHud (PromptLine),
        /// which stands at the very place the overlay would write it (#3521).
        /// </summary>
        public override bool ShowsOwnPrompt => true;

        public override string Prompt
        {
            get
            {
                GameManager manager = GameManager.Instance;
                if (manager == null)
                {
                    return string.Empty;
                }

                ElectionSchedule schedule = manager.Schedule;
                DisguiseState disguise = manager.Disguise;
                PunchPrompt prompt = ShiftRules.PromptFor(m_State, schedule.Voting.IsOpen,
                    disguise.CostumesLeft, !disguise.IsRecognized);
                string text = Text(LineFor(prompt.Key), prompt.Count);
                float progress = m_Holding ? ShiftRules.HoldProgress(Time.unscaledTime - m_HoldStart, Settings.HoldSeconds) : 0f;
                return ShiftRules.WithHoldBar(text, progress);
            }
        }

        protected override void OnInteractionStarted(PlayerController player)
        {
            if (m_State == PunchState.BeforeShift)
            {
                // The time stands still, so a hold measured in game time would never finish:
                // punching in is a single press.
                PunchIn();
                return;
            }

            m_Holding = true;
            m_HoldStart = Time.unscaledTime;
        }

        protected override void OnInteractionHeld(PlayerController player, float heldTime)
        {
            // heldTime runs in game time (and would crawl during a fast forward) - the hold of
            // the clock is real time, like every other hold in the HUD.
            if (!m_Holding || !ShiftRules.HoldDone(Time.unscaledTime - m_HoldStart, Settings.HoldSeconds))
            {
                return;
            }

            m_Holding = false;
            PunchOut(player);
        }

        protected override void OnInteractionEnded(PlayerController player, bool canceled)
        {
            m_Holding = false;
        }

        #endregion

        #region Public Methods

        /// <summary>The shift begins: the game time runs and the title card shows.</summary>
        public void PunchIn()
        {
            if (m_State != PunchState.BeforeShift)
            {
                return;
            }

            m_State = ShiftRules.AfterPunchIn(m_State);
            HoldTime(false);
            LockDoor(false);
            Play(m_PunchClip, Sounds.SfxSound.PunchIn);

            ShiftHud.Ensure().ShowPunchIn = false;

            GameManager manager = GameManager.Instance;
            ShiftHud hud = ShiftHud.Ensure();
            // The day starts here, whatever the opening hours of this election are.
            hud.ShowTitle(ShiftKind.Day, manager != null ? manager.Schedule.Voting.Window.End.ToString() : string.Empty);
        }

        /// <summary>
        /// The shift is run out: the whole game goes to the fast forward factor and the view
        /// cuts to the corridor camera, until the window of the shift closes.
        /// </summary>
        public void PunchOut(PlayerController player)
        {
            GameManager manager = GameManager.Instance;
            if (manager == null || m_State != PunchState.OnShift)
            {
                return;
            }

            ElectionSchedule schedule = manager.Schedule;
            if (!ShiftRules.CanPunchOut(schedule.Voting.IsOpen, schedule.Counting.IsOpen,
                    manager.IsElectionOver, manager.IsPaused, false, BoxesLeftForPlayer(out _)))
            {
                return;
            }

            m_Kind = ShiftRules.Kind(schedule.Voting.IsOpen);
            m_State = ShiftRules.AfterPunchOut(m_State);

            // The wage for the shift, handed over at the clock (#3488). It is the same for
            // everybody, which is why it is worth so much more to a player whose day's work
            // brings in 30 than to one who brings in 200 - and the shop is what the weaker
            // player is short of. RecordWage keeps the end screen's accounting straight (#3622):
            // the money is paid into the wallet directly, not earned per ballot.
            int wage = Settings.ShiftWage;
            if (wage > 0)
            {
                manager.Wallet.Add(wage);
                manager.Stats.RecordWage(wage);
            }

            s_FastForwarding = this;
            m_Alerting = false;
            m_NothingSince = -1f;
            Play(m_PunchClip, Sounds.SfxSound.PunchOut);

            manager.Speed.SetFactor(ShiftRules.FactorFor(m_State, Settings.FastForwardFactor));
            TakeOverPlayer(player != null ? player : manager.Player);
            CutToCorridor(true);

            ShiftHud hud = ShiftHud.Ensure();
            hud.Factor = Settings.FastForwardFactor;
            hud.ShowFastForward = true;
        }

        /// <summary>
        /// Back to normal speed and to the player's own view. <paramref name="canceled"/>: the
        /// player pressed Space (or something else needs him) - else the window of the shift
        /// closed and he is put in front of the clock.
        /// </summary>
        public void StopFastForward(bool canceled)
        {
            if (m_State != PunchState.FastForward)
            {
                return;
            }

            m_State = ShiftRules.AfterStop(m_State);
            if (s_FastForwarding == this)
            {
                s_FastForwarding = null;
            }

            GameManager manager = GameManager.Instance;
            if (manager != null)
            {
                manager.Speed.ResetFactor();
            }

            CutToCorridor(false);
            PlayerController player = GiveBackPlayer();
            if (!canceled && player != null && m_StandPoint != null)
            {
                player.Movement.Teleport(m_StandPoint.position, m_StandPoint.eulerAngles.y);
            }

            if (ShiftHud.Instance != null)
            {
                ShiftHud.Instance.ShowFastForward = false;
            }
        }

        #endregion

        #region Private Methods

        private static bool CardIsUp => ShiftHud.Instance != null && ShiftHud.Instance.IsCardOpen;

        private void UpdateFastForward(GameManager manager)
        {
            ElectionSchedule schedule = manager.Schedule;
            if (manager.IsElectionOver || !ShiftRules.ShiftWindowOpen(m_Kind, schedule.Voting.IsOpen, schedule.Counting.IsOpen))
            {
                StopFastForward(false);
                return;
            }

            // The factor may have been reset by something else (a scene load, a debug tool).
            manager.Speed.SetFactor(Settings.FastForwardFactor);

            PlayerController player = manager.Player;
            if (player == null)
            {
                StopFastForward(true);
                return;
            }

            ShiftHud hud = ShiftHud.Instance;
            if (hud != null)
            {
                hud.Gamepad = player.LastUsedDevice is Gamepad;
            }

            // Space / gamepad B - but not the press that just closed a card.
            Keyboard keyboard = Keyboard.current;
            Gamepad gamepad = Gamepad.current;
            bool space = keyboard != null && keyboard.spaceKey.wasPressedThisFrame;
            bool padB = gamepad != null && gamepad.buttonEast.wasPressedThisFrame;
            bool cardKeys = hud != null && hud.CardTakesKeys;
            if (!cardKeys && ShiftRules.CancelPressed(space, padB, manager.IsPaused))
            {
                StopFastForward(true);
            }
        }

        /// <summary>
        /// Points the player at the clock once there is really nothing left to do: the HUD line,
        /// the blinking lamp, a sound - and the first time ever the card that explains it.
        /// </summary>
        private void UpdateNothingLeftToDo(GameManager manager)
        {
            ElectionSchedule schedule = manager.Schedule;
            int boxes = BoxesLeftForPlayer(out bool boxesKnown);
            bool nothing = m_State == PunchState.OnShift && !manager.IsElectionOver && !manager.IsPaused && boxesKnown
                           && ShiftRules.NothingLeftToDo(schedule.Voting.IsOpen, schedule.Counting.IsOpen,
                               manager.Disguise.IsOutOfOutfits, boxes, IsPlayerBusy(manager));

            ShiftHud hud = ShiftHud.Instance;
            if (!nothing)
            {
                m_NothingSince = -1f;
                m_Alerting = false;
                if (hud != null)
                {
                    hud.ShowObjective = false;
                }

                return;
            }

            if (m_NothingSince < 0f)
            {
                m_NothingSince = Time.unscaledTime;
            }

            if (Time.unscaledTime - m_NothingSince < Settings.AlertDelaySeconds)
            {
                return;
            }

            ShiftKind kind = ShiftRules.Kind(schedule.Voting.IsOpen);
            if (hud != null)
            {
                hud.ObjectiveKind = kind;
                hud.ShowObjective = true;
            }

            if (!m_Alerting)
            {
                m_Alerting = true;
                Play(m_AlertClip, Sounds.SfxSound.ClockAlert);
            }

            // The one-time card, the very first time this ever happens to this player. Tried
            // again every frame: the string table may still have been loading a moment ago.
            if (!ShiftFlags.SeenPunchOutCard && hud != null && hud.OpenCard(Settings.CardHoldSeconds))
            {
                ShiftFlags.MarkPunchOutCardSeen();
            }
        }

        private void UpdateLamp()
        {
            ShiftSettings settings = Settings;
            bool lit = m_Alerting && m_State == PunchState.OnShift
                       && BlinkingLight.IsOn(Time.unscaledTime, settings.LampPeriod, settings.LampOnFraction, 0f);
            if (m_LampLight != null && m_LampLight.enabled != lit)
            {
                m_LampLight.enabled = lit;
            }

            foreach (Renderer lamp in m_LampRenderers)
            {
                if (lamp != null && lamp.enabled != lit)
                {
                    lamp.enabled = lit;
                }
            }
        }

        /// <summary>
        /// Ballot boxes the player could still count: waiting in the voting room, on the way,
        /// on a platform, in his hands or on the table. The ones a poll worker has are not his
        /// any more. <paramref name="known"/> is false before anything is packed - then nothing
        /// can be said about the night yet.
        /// </summary>
        private static int BoxesLeftForPlayer(out bool known)
        {
            CountingCentre centre = CountingCentre.Instance;
            GameManager manager = GameManager.Instance;
            bool counting = manager != null && manager.Schedule.Counting.IsOpen;
            if (centre == null || !counting)
            {
                // No counting centre or no night: the night rule has nothing to say.
                known = true;
                return 0;
            }

            System.Collections.Generic.IReadOnlyList<Urn> urns = centre.Urns;
            known = centre.IsNight && urns.Count > 0;
            int count = 0;
            for (int i = 0; i < urns.Count; i++)
            {
                Urn urn = urns[i];
                if (urn != null && urn.Place != UrnPlace.Counted && urn.Place != UrnPlace.Helper)
                {
                    count++;
                }
            }

            return count;
        }

        private static bool IsPlayerBusy(GameManager manager)
        {
            PlayerController player = manager.Player;
            if (player == null)
            {
                return true;
            }

            // A booth, the table and the computer take the view; a knocked-out player can do nothing.
            return player.IsCameraFocused || !player.InputEnabled
                   || (player.TryGetComponent(out PlayerHealth health) && health.IsKnockedOut);
        }

        /// <summary>Takes the controls away for the fast forward (the view is somewhere else).</summary>
        private void TakeOverPlayer(PlayerController player)
        {
            if (player == null)
            {
                return;
            }

            m_FastPlayer = player;
            m_InputEnabledBefore = player.InputEnabled;
            player.Interactor?.CancelInteraction();
            player.InputEnabled = false;
            if (player.TryGetComponent(out PlayerTools tools))
            {
                tools.Slots.PutAway();
                tools.Blocked = true;
            }
        }

        private PlayerController GiveBackPlayer()
        {
            PlayerController player = m_FastPlayer;
            m_FastPlayer = null;
            if (player == null)
            {
                return null;
            }

            player.InputEnabled = m_InputEnabledBefore;
            if (player.TryGetComponent(out PlayerTools tools))
            {
                tools.Blocked = false;
            }

            return player;
        }

        /// <summary>
        /// Cuts between the player's view and the fixed camera of the running shift (no fade -
        /// a cut): by day the corridor the voters hurry through, by night the counting room
        /// where the poll workers carry the boxes. Without a night camera the corridor does both.
        /// </summary>
        private void CutToCorridor(bool on)
        {
            GameManager manager = GameManager.Instance;
            PlayerController player = manager != null ? manager.Player : null;
            Camera view = player != null && player.Camera != null ? player.Camera.ViewCamera : null;
            if (on)
            {
                m_CutCamera = ShiftCamera(manager);
                if (m_CutCamera == null)
                {
                    return;
                }

                // The fixed camera first, so no frame is drawn without any camera at all.
                m_CutCamera.gameObject.SetActive(true);
                m_CutCamera.enabled = true;
                if (view != null)
                {
                    view.enabled = false;
                }

                return;
            }

            if (view != null)
            {
                view.enabled = true;
            }

            if (m_CutCamera != null)
            {
                m_CutCamera.enabled = false;
                m_CutCamera.gameObject.SetActive(false);
                m_CutCamera = null;
            }
        }

        /// <summary>The camera the fast forward watches: the night one during the counting shift.</summary>
        private Camera ShiftCamera(GameManager manager)
        {
            bool night = manager != null && ShiftRules.Kind(manager.Schedule.Voting.IsOpen) == ShiftKind.Night;
            return night && m_NightCamera != null ? m_NightCamera : m_CorridorCamera;
        }

        /// <summary>
        /// Stops (<paramref name="hold"/> true) or releases the game clock until the player
        /// punches in (ShiftTime, #3532) - the clock only, not the time scale, so the player
        /// can walk. Called every frame on purpose: should anything have started the clock
        /// again (a scene load), it simply stands again. Without a GameManager (a test scene)
        /// there is no game clock to hold.
        /// </summary>
        private void HoldTime(bool hold)
        {
            GameManager manager = GameManager.Instance;
            if (manager == null)
            {
                m_TimeHeld = false;
                return;
            }

            m_TimeHeld = ShiftTime.Apply(manager.Clock, hold, m_TimeHeld, manager.IsPaused);
        }

        /// <summary>Locks the start room's door before the shift and opens it once punched in (ShiftRules.DoorLocked).</summary>
        private void LockDoor(bool immediately)
        {
            if (m_StartRoomDoor != null)
            {
                m_StartRoomDoor.SetLocked(ShiftRules.DoorLocked(m_State) && m_HoldTimeUntilPunchIn, immediately);
            }
        }

        /// <summary>
        /// The night's title card, and every automatic stop of the fast forward: a window
        /// opening or closing, a hit, a knock-out and the end of the day (like the Seat, #3503).
        /// </summary>
        private void Subscribe(bool on)
        {
            GameManager manager = GameManager.Instance;
            if (on)
            {
                // Called again from Update: the manager may only arrive after this OnEnable.
                if (m_Windows.Count > 0 || manager == null)
                {
                    return;
                }

                m_Windows.Add(manager.Schedule.Voting);
                m_Windows.Add(manager.Schedule.Counting);
                manager.Schedule.Counting.Opened += OnCountingOpened;
                manager.Clock.Finished += OnForcedStop;
                foreach (ScheduledWindow window in m_Windows)
                {
                    window.Opened += OnWindowChanged;
                    window.Closed += OnWindowChanged;
                }

                return;
            }

            if (m_Windows.Count == 0)
            {
                WatchHealth(null);
                return;
            }

            foreach (ScheduledWindow window in m_Windows)
            {
                if (window != null)
                {
                    window.Opened -= OnWindowChanged;
                    window.Closed -= OnWindowChanged;
                }
            }

            m_Windows.Clear();
            if (manager != null)
            {
                manager.Schedule.Counting.Opened -= OnCountingOpened;
                if (manager.Clock != null)
                {
                    manager.Clock.Finished -= OnForcedStop;
                }
            }

            WatchHealth(null);
        }

        private void WatchHealth(PlayerHealth health)
        {
            if (health == m_Health)
            {
                return;
            }

            if (m_Health != null)
            {
                m_Health.Hit -= OnHit;
                m_Health.KnockedOut -= OnForcedStop;
            }

            m_Health = health;
            if (m_Health != null)
            {
                m_Health.Hit += OnHit;
                m_Health.KnockedOut += OnForcedStop;
            }
        }

        private void OnWindowChanged(ScheduledWindow window)
        {
            // The window of the running shift closing is the normal end; everything else
            // (another window moving, the counting opening) breaks the fast forward off.
            GameManager manager = GameManager.Instance;
            bool natural = manager != null
                           && !ShiftRules.ShiftWindowOpen(m_Kind, manager.Schedule.Voting.IsOpen, manager.Schedule.Counting.IsOpen);
            StopFastForward(!natural);
        }

        private void OnCountingOpened(ScheduledWindow window)
        {
            GameManager manager = GameManager.Instance;
            if (manager == null || manager.IsElectionOver)
            {
                return;
            }

            ShiftHud.Ensure().ShowTitle(ShiftKind.Night, window.Window.End.ToString());
        }

        private void OnHit(int hits)
        {
            StopFastForward(true);
        }

        private void OnForcedStop()
        {
            StopFastForward(true);
        }

        private Line AddLine(LocalizedString text)
        {
            var line = new Line(text);
            m_Lines.Add(line);
            return line;
        }

        private Line LineFor(string key)
        {
            switch (key)
            {
                case "punch_in":
                    return m_InLine;
                case "punch_out_costumes":
                    return m_CostumesLine;
                case "punch_out_costume_one":
                    return m_CostumeOneLine;
                case "punch_out_vote_left":
                    return m_VoteLeftLine;
                case "punch_out_boxes":
                    return m_BoxesLine;
                case "punch_out_box_one":
                    return m_BoxOneLine;
                default:
                    return m_OutLine;
            }
        }

        /// <summary>The line with {0} replaced by <paramref name="count"/> (Smart Format is off in the tables).</summary>
        private static string Text(Line line, int count = 0)
        {
            string text = line != null ? line.Text : string.Empty;
            return count > 0 && text.Length > 0 ? text.Replace("{0}", count.ToString()) : text;
        }

        /// <summary>
        /// A clip set here on the clock plays on its own source; without one the clock's sound
        /// of the SfxLibrary plays, at the clock, into the SFX group (#3593).
        /// </summary>
        private void Play(AudioClip clip, Sounds.SfxSound sound)
        {
            if (m_Sound != null && clip != null)
            {
                m_Sound.PlayOneShot(clip);
                return;
            }

            Sounds.Sfx.Play(sound, transform.position);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
            s_FastForwarding = null;
        }

        #endregion
    }
}
