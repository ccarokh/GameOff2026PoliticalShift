using Interaction;
using Player;
using PoliticalShift.Hud;
using UnityEngine;

namespace PoliticalShift.Printing
{
    /**
     * The ballot printer on the desk beside the upgrade computer (#3631). It is not there until the
     * player buys it (UpgradeEffects.PrinterLevel); from then on it stands on the desk at once and
     * the papers that lay there make room.
     *
     * It prints on the game clock: nothing before the player punches in (the clock stands still),
     * then all day and all night until the election ends - in the fast forward as well, at the
     * speed of the clock. Level I prints 2 sheets a game hour into a tray of 5, level II twice as
     * fast into 10 (GameSettings). A full tray stops it: it beeps every few real seconds (not while
     * paused) and says so once as a LIVE line (TrayFilled).
     *
     * E takes as many sheets as fit into the player's pockets (GameManager.PocketSize). The yellow
     * hint names how many and what is left; an empty tray or full pockets say why nothing happens.
     *
     * The stock itself lives in GameManager.Paper (PaperStock) - it outlasts the level, so what lies
     * in the tray at the end of the night is still there the next day. The prefab gives the body;
     * the paper stack in the tray, the sheet coming out and the lamp are moved here.
     */
    public class BallotPrinter : Interactable
    {
        [Tooltip("Everything that shows the printer (body, tray, lamp). Hidden until the printer is bought.")]
        [SerializeField]
        private GameObject m_Model;

        [Tooltip("Where the stack of printed sheets lies in the tray (its bottom centre). Its local scale is the size of one sheet.")]
        [SerializeField]
        private Transform m_Stack;

        [Tooltip("A sheet that slides out of the slot onto the stack each time one is printed.")]
        [SerializeField]
        private Transform m_Sheet;

        [Tooltip("Where the sliding sheet starts, inside the slot.")]
        [SerializeField]
        private Transform m_SlotPoint;

        [Tooltip("The status lamp: green while it prints, red blinking while the tray is full, off before the shift.")]
        [SerializeField]
        private Renderer m_Lamp;

        [SerializeField]
        private Material m_LampPrinting;

        [SerializeField]
        private Material m_LampFull;

        [SerializeField]
        private Material m_LampOff;

        [Tooltip("Things on the desk that make room for the printer once it is bought (the papers lying there).")]
        [SerializeField]
        private GameObject[] m_HideWhenPlaced = new GameObject[0];

        [Tooltip("Height of one sheet in the stack (m).")]
        [SerializeField]
        [Min(0.0005f)]
        private float m_SheetHeight = 0.006f;

        [Tooltip("Seconds the printed sheet takes to slide out onto the stack.")]
        [SerializeField]
        [Min(0.05f)]
        private float m_SlideSeconds = 0.8f;

        private HudTexts m_Texts;
        private Collider[] m_Colliders;
        private bool m_Placed;
        private bool m_Initialized;
        private float m_LastMinute;
        private float m_BeepTimer;
        private bool m_WasFull;
        private float m_SlideStart = -10f;
        private Vector3 m_SheetRest;

        /// <summary>A printer's tray has just filled - it prints no more until the player takes the sheets.</summary>
        public static event System.Action TrayFilled;

        /// <summary>Raised when the player takes sheets: how many.</summary>
        public static event System.Action<int> Taken;

        private HudTexts Texts => m_Texts ??= new HudTexts();

        private static GameManager Manager => GameManager.Instance;

        /// <summary>The printer is bought and stands on the desk.</summary>
        public bool IsPlaced => m_Placed;

        /// <summary>The clock runs: the shift has begun and the election is not over.</summary>
        private static bool IsWorking
        {
            get
            {
                GameManager manager = Manager;
                return manager != null && !manager.IsInMainMenu && !manager.IsElectionOver && manager.Clock.IsRunning;
            }
        }

        public override string Prompt
        {
            get
            {
                GameManager manager = Manager;
                if (manager == null)
                {
                    return string.Empty;
                }

                PaperStock paper = manager.Paper;
                return Texts.Get("printer_take", paper.Takeable(manager.PocketSize), paper.Pocket, manager.PocketSize);
            }
        }

        public override string BlockedReason
        {
            get
            {
                GameManager manager = Manager;
                if (!m_Placed || manager == null)
                {
                    return string.Empty;
                }

                PaperStock paper = manager.Paper;
                if (paper.Pocket >= manager.PocketSize && paper.Tray > 0)
                {
                    return Texts.Get("printer_pocket_full", manager.PocketSize);
                }

                if (paper.Tray <= 0)
                {
                    return Texts.Get(manager.IsClockHeld ? "printer_waiting" : "printer_empty");
                }

                return string.Empty;
            }
        }

        public override bool CanInteract(PlayerController player)
        {
            GameManager manager = Manager;
            return base.CanInteract(player) && m_Placed && manager != null && manager.Paper.Takeable(manager.PocketSize) > 0;
        }

        private void Awake()
        {
            m_Colliders = GetComponents<Collider>();
            if (m_Sheet != null)
            {
                m_SheetRest = m_Sheet.localPosition;
                m_Sheet.gameObject.SetActive(false);
            }

            SetPlaced(false, true);
        }

        private void OnDestroy()
        {
            m_Texts?.Dispose();
        }

        protected override void OnInteractionStarted(PlayerController player)
        {
            GameManager manager = Manager;
            if (manager == null)
            {
                return;
            }

            int taken = manager.Paper.Take(manager.PocketSize);
            if (taken <= 0)
            {
                return;
            }

            Sounds.Sfx.Play(Sounds.SfxSound.PaperTake, m_Stack != null ? m_Stack.position : transform.position);
            m_WasFull = false;
            m_BeepTimer = 0f;
            RefreshStack(manager.Paper.Tray);
            Taken?.Invoke(taken);
        }

        private void Update()
        {
            GameManager manager = Manager;
            if (manager == null)
            {
                return;
            }

            SetPlaced(manager.PrinterLevel > 0, false);
            float minute = manager.Clock.ElapsedMinutes;
            if (!m_Initialized)
            {
                m_Initialized = true;
                m_LastMinute = minute;
            }

            // The clock's minutes since the last frame - they only move while it runs (punched in,
            // not paused, election not over), and faster in the fast forward.
            float hours = Mathf.Max(0f, minute - m_LastMinute) / TimeSystem.ClockTime.MinutesPerHour;
            m_LastMinute = minute;
            if (!m_Placed)
            {
                return;
            }

            PaperStock paper = manager.Paper;
            PrinterLevel level = manager.Printer;
            bool working = IsWorking;

            // Printed by the minutes that passed, not by whether the clock runs right now: the minutes
            // only move while it runs, and a jump that ends with the clock stopped (the shift change at
            // the opening of the counting centre, a knock-out) must not lose what it printed.
            if (!manager.IsElectionOver && paper.Print(hours, level.SheetsPerHour, level.TrayCapacity) > 0)
            {
                Sounds.Sfx.Play(Sounds.SfxSound.PrinterPrint, transform.position);
                m_SlideStart = Time.time;
            }

            bool full = paper.IsTrayFull(level.TrayCapacity);
            if (full && !m_WasFull && !manager.IsElectionOver)
            {
                TrayFilled?.Invoke();
            }

            m_WasFull = full;

            // The warning beep: real seconds, but not while paused (the pause stops the clock as well).
            float beepDelta = manager.IsPaused || Time.timeScale <= 0f ? 0f : Time.unscaledDeltaTime;
            float interval = manager.Settings != null ? manager.Settings.PrinterBeepSeconds : PrinterRules.DefaultBeepSeconds;
            if (PrinterRules.Beep(full && working, ref m_BeepTimer, beepDelta, interval))
            {
                Sounds.Sfx.Play(Sounds.SfxSound.PrinterBeep, transform.position);
            }

            RefreshStack(paper.Tray);
            RefreshSheet();
            RefreshLamp(working, full);
        }

        /// <summary>Shows or hides the whole printer; the papers on the desk make room while it is there.</summary>
        private void SetPlaced(bool placed, bool force)
        {
            if (placed == m_Placed && !force)
            {
                return;
            }

            m_Placed = placed;
            IsInteractable = placed;
            if (m_Model != null)
            {
                m_Model.SetActive(placed);
            }

            if (m_Colliders != null)
            {
                foreach (Collider collider in m_Colliders)
                {
                    collider.enabled = placed;
                }
            }

            foreach (GameObject thing in m_HideWhenPlaced)
            {
                if (thing != null)
                {
                    thing.SetActive(!placed);
                }
            }
        }

        /// <summary>The stack in the tray: as high as the sheets lying there (the one sliding out not yet).</summary>
        private void RefreshStack(int sheets)
        {
            if (m_Stack == null)
            {
                return;
            }

            int shown = Mathf.Max(0, sheets - (Sliding ? 1 : 0));
            m_Stack.gameObject.SetActive(shown > 0);
            Vector3 scale = m_Stack.localScale;
            scale.y = Mathf.Max(0.0005f, shown * m_SheetHeight);
            m_Stack.localScale = scale;
        }

        private bool Sliding => Time.time - m_SlideStart < m_SlideSeconds;

        /// <summary>The sheet that just came out slides from the slot onto the stack.</summary>
        private void RefreshSheet()
        {
            if (m_Sheet == null)
            {
                return;
            }

            bool sliding = Sliding;
            m_Sheet.gameObject.SetActive(sliding);
            if (!sliding)
            {
                return;
            }

            float t = Mathf.Clamp01((Time.time - m_SlideStart) / m_SlideSeconds);
            t = 1f - (1f - t) * (1f - t);
            Vector3 from = m_SlotPoint != null ? m_Sheet.parent.InverseTransformPoint(m_SlotPoint.position) : m_SheetRest;
            m_Sheet.localPosition = Vector3.Lerp(from, m_SheetRest, t);
        }

        /// <summary>Green while it prints, red blinking while the tray is full, off before the shift.</summary>
        private void RefreshLamp(bool working, bool full)
        {
            if (m_Lamp == null)
            {
                return;
            }

            Material material = !working ? m_LampOff
                : full ? (Mathf.Repeat(Time.unscaledTime, 1f) < 0.5f ? m_LampFull : m_LampOff)
                : m_LampPrinting;
            if (material != null && m_Lamp.sharedMaterial != material)
            {
                m_Lamp.sharedMaterial = material;
            }
        }
    }
}
