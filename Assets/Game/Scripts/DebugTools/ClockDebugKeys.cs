using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace PoliticalShift.DebugTools
{
    /**
     * Debug keys for the game clock (#3452), only in the editor and in development
     * builds - a release build never creates it:
     *
     * - F5: one game hour ahead.
     * - F6: ahead to the next moment a window of the election day opens or closes
     *   (20:00 polling station closes / counting opens, 06:00 end of the day).
     * - F7: the clock at x10 and back (GameClock.Speed - the TimeSettings asset stays as it is).
     *
     * The jumps go through GameClock.Advance / AdvanceTo, so every minute, hour and window
     * event comes in order, as if the time had passed (the spawner closes, the doors
     * follow, the day ends). While x10 is on, "x10" stands in the lower left corner.
     * The keys do nothing in the main menu, in the pause and after the end of the day.
     * F8 belongs to the VoterSpawner (a voter right away).
     *
     * Creates itself after the first scene loads and lives across scenes; the clock is
     * the GameManager's, found anew every frame.
     */
    public class ClockDebugKeys : MonoBehaviour
    {
        private const int LabelSortingOrder = 45;

        private InputAction m_HourAction;
        private InputAction m_NextWindowAction;
        private InputAction m_FastAction;
        private Canvas m_LabelCanvas;
        private Text m_Label;

        /// <summary>The one instance (editor and development builds), null otherwise.</summary>
        public static ClockDebugKeys Instance { get; private set; }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void CreateInstance()
        {
            if (Instance != null)
            {
                return;
            }

            var keys = new GameObject("Clock Debug Keys");
            DontDestroyOnLoad(keys);
            keys.AddComponent<ClockDebugKeys>();
        }
#endif

        #region Unity Event Functions

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            m_HourAction = new InputAction("DebugClockHour", InputActionType.Button, "<Keyboard>/f5");
            m_NextWindowAction = new InputAction("DebugClockNextWindow", InputActionType.Button, "<Keyboard>/f6");
            m_FastAction = new InputAction("DebugClockFast", InputActionType.Button, "<Keyboard>/f7");
            BuildLabel();
        }

        private void OnEnable()
        {
            m_HourAction?.Enable();
            m_NextWindowAction?.Enable();
            m_FastAction?.Enable();
        }

        private void OnDisable()
        {
            m_HourAction?.Disable();
            m_NextWindowAction?.Disable();
            m_FastAction?.Disable();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }

            m_HourAction?.Dispose();
            m_NextWindowAction?.Dispose();
            m_FastAction?.Dispose();
        }

        private void Update()
        {
            if (m_HourAction.WasPressedThisFrame())
            {
                SkipHour();
            }

            if (m_NextWindowAction.WasPressedThisFrame())
            {
                SkipToNextWindowChange();
            }

            if (m_FastAction.WasPressedThisFrame())
            {
                ToggleFast();
            }

            UpdateLabel();
        }

        #endregion

        #region Public Methods

        /// <summary>F5: one game hour ahead. False if the keys can't act now.</summary>
        public bool SkipHour()
        {
            if (!CanUse(out GameManager manager))
            {
                return false;
            }

            manager.Clock.Advance(ClockDebugRules.HourMinutes);
            Report("+1 h", manager);
            return true;
        }

        /// <summary>F6: ahead to the next opening or closing of a window (or the end of the day).</summary>
        public bool SkipToNextWindowChange()
        {
            if (!CanUse(out GameManager manager))
            {
                return false;
            }

            ElectionSchedule schedule = manager.Schedule;
            float next = ClockDebugRules.NextWindowChange(manager.Clock.ElapsedMinutes,
                new[] { schedule.Voting, schedule.Counting }, manager.Clock.EndMinute);
            if (float.IsNaN(next))
            {
                return false;
            }

            manager.Clock.AdvanceTo(next);
            Report("next window change", manager);
            return true;
        }

        /// <summary>F7: the clock at x10, or back to normal speed.</summary>
        public bool ToggleFast()
        {
            GameManager manager = GameManager.Instance;
            if (manager == null || manager.IsInMainMenu || manager.IsPaused)
            {
                return false;
            }

            manager.Clock.Speed = ClockDebugRules.ToggleSpeed(manager.Clock.Speed);

            // x10 wins over sitting (#3503, GameSpeed): the time scale follows the clock speed.
            manager.ApplyTimeScale();
            Debug.Log($"[{nameof(ClockDebugKeys)}] Clock speed x{manager.Clock.Speed:0}.", this);
            return true;
        }

        #endregion

        #region Private Methods

        private static bool CanUse(out GameManager manager)
        {
            manager = GameManager.Instance;
            return manager != null
                   && ClockDebugRules.CanUse(!manager.IsInMainMenu, manager.IsPaused, manager.Clock.IsFinished);
        }

        private void Report(string what, GameManager manager)
        {
            Debug.Log($"[{nameof(ClockDebugKeys)}] {what}: now {manager.Clock.TimeOfDay} (minute {manager.Clock.ElapsedMinutes:0}), "
                      + $"polling station {(manager.IsPollingStationOpen ? "open" : "closed")}"
                      + (manager.Clock.IsFinished ? ", the day is over." : "."), this);
        }

        private void BuildLabel()
        {
            var canvasObject = new GameObject("Clock Debug Label", typeof(Canvas));
            canvasObject.transform.SetParent(transform, false);
            m_LabelCanvas = canvasObject.GetComponent<Canvas>();
            m_LabelCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            m_LabelCanvas.sortingOrder = LabelSortingOrder;
            UiScaling.UiScale.Apply(m_LabelCanvas);

            m_Label = new GameObject("Text", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            RectTransform rect = m_Label.rectTransform;
            rect.SetParent(canvasObject.transform, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;
            rect.anchoredPosition = new Vector2(12f, 8f);
            rect.sizeDelta = new Vector2(120f, 32f);
            m_Label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            m_Label.fontSize = 22;
            m_Label.fontStyle = FontStyle.Bold;
            m_Label.color = new Color(1f, 0.85f, 0.3f, 0.9f);
            m_Label.raycastTarget = false;
            m_Label.text = $"x{ClockDebugRules.FastSpeed:0}";
            m_LabelCanvas.enabled = false;
        }

        private void UpdateLabel()
        {
            GameManager manager = GameManager.Instance;
            // The level HUD shows the speed next to its clock; this label is only for levels without it.
            bool fast = manager != null && !manager.IsInMainMenu && manager.Clock.Speed > 1.001f
                        && PoliticalShift.Hud.ElectionHud.Instance == null;
            if (m_LabelCanvas.enabled != fast)
            {
                m_LabelCanvas.enabled = fast;
            }

            if (fast)
            {
                m_Label.text = $"x{manager.Clock.Speed:0}";
            }
        }

        #endregion
    }
}
