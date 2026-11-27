using System;
using System.Collections.Generic;
using System.Globalization;
using GraphicsQuality;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Localization;
using UnityEngine.UI;

namespace Settings
{
    /**
     * The settings panel, in three tabs:
     * - General: four volume sliders, the language and the reset of the tutorial cards.
     * - Display: display mode (full screen or window), resolution, render resolution,
     *   VSync and the frame rate limit.
     * - Graphics: quality preset, shadows, ambient occlusion, bloom and anti-aliasing.
     * Below the page an info box explains the option the mouse points at or keyboard and
     * gamepad have selected (SettingsInfo on each row), and "Restore Defaults" resets the
     * options of the shown page. Lives on the root of the SettingsMenu prefab, a plain panel
     * without a canvas of its own - the main menu and the pause menu each carry an instance
     * inside theirs and show it with Open.
     *
     * The tutorial row stands apart: the cards live in the game's savegame, which this
     * component knows nothing about, so the game plugs its store into TutorialReset. Without
     * one the row is hidden.
     *
     * The panel only shows and forwards values; reading, applying and saving them is the
     * SettingsManager's job. Closing is announced through Closed, so the menu that opened
     * the panel can come back, and saves the settings (SettingsManager.Save).
     *
     * Texts: the static labels are localized by the menu's LocalizeTextChildren (object
     * name = key in the Menu table). The dropdown entries and the info box are set from
     * code, so their texts sit on that component's ignore list.
     *
     * The resolution dropdown lists the monitor's sizes (Screen.resolutions, each size
     * once, largest first); its row is hidden where the resolution can't be chosen (WebGL),
     * and so is VSync, which the browser decides there.
     */
    public class SettingsMenuController : MonoBehaviour
    {
        #region Constants

        /// <summary>Locale codes of the dropdown entries, in the order they are listed.</summary>
        private static readonly string[] LanguageCodes = { "de", "en" };

        private static readonly string[] LanguageNames = { "Deutsch", "English" };

        private const string Table = "Menu";

        /// <summary>Title of the tutorial row in the info box, and the answer after the reset.</summary>
        private const string TutorialTitleKey = "TutorialsLabel";

        private const string TutorialDoneKey = "Info_TutorialsDone";

        private const int GeneralTab = 0;
        private const int DisplayTab = 1;
        private const int GraphicsTab = 2;
        private const int FullscreenEntry = 0;
        private const int WindowedEntry = 1;

        /// <summary>Option texts set from code, with their English fallback until the table answered.</summary>
        private static readonly (string key, string fallback)[] OptionKeys =
        {
            ("OptionOff", "Off"), ("OptionOn", "On"), ("OptionLow", "Low"), ("OptionMedium", "Medium"),
            ("OptionHigh", "High"), ("OptionUltra", "Ultra"), ("OptionCustom", "Custom"), ("OptionUnlimited", "Unlimited"),
            ("OptionFxaa", "FXAA (fast)"), ("OptionSmaa", "SMAA (sharp)"), ("OptionNative", "native"),
            ("DisplayModeFullscreen", "Fullscreen"), ("DisplayModeWindowed", "Windowed"),
        };

        #endregion

        #region Serialized Fields

        [Header("Tabs")]
        [Tooltip("General, Display, Graphics - in this order, like the pages.")]
        [SerializeField]
        private Button[] m_TabButtons = Array.Empty<Button>();

        [SerializeField]
        private GameObject[] m_Pages = Array.Empty<GameObject>();

        [SerializeField]
        private Color m_TabColor = new Color(0.26f, 0.28f, 0.34f, 1f);

        [SerializeField]
        private Color m_TabTextColor = new Color(0.92f, 0.92f, 0.92f, 1f);

        [SerializeField]
        private Color m_SelectedTabColor = new Color(0.92f, 0.92f, 0.92f, 1f);

        [SerializeField]
        private Color m_SelectedTabTextColor = new Color(0.17f, 0.18f, 0.22f, 1f);

        [Header("General")]
        [SerializeField]
        private Slider m_MasterSlider;

        [SerializeField]
        private Slider m_MusicSlider;

        [SerializeField]
        private Slider m_SfxSlider;

        [SerializeField]
        private Slider m_UiSlider;

        [SerializeField]
        private Dropdown m_LanguageDropdown;

        [Header("Display")]
        [Tooltip("Entry 0 = full screen, entry 1 = window.")]
        [SerializeField]
        private Dropdown m_DisplayModeDropdown;

        [SerializeField]
        private Dropdown m_ResolutionDropdown;

        [Tooltip("The row of the resolution dropdown, hidden where the resolution can't be chosen (WebGL).")]
        [SerializeField]
        private GameObject m_ResolutionRow;

        [SerializeField]
        private Dropdown m_RenderScaleDropdown;

        [SerializeField]
        private Dropdown m_VSyncDropdown;

        [Tooltip("The row of VSync, hidden where the browser paces the frames (WebGL).")]
        [SerializeField]
        private GameObject m_VSyncRow;

        [SerializeField]
        private Dropdown m_FrameLimitDropdown;

        [Tooltip("The row of the frame rate limit, dimmed while VSync is on (VSync wins).")]
        [SerializeField]
        private CanvasGroup m_FrameLimitRow;

        [Header("Graphics")]
        [SerializeField]
        private Dropdown m_PresetDropdown;

        [SerializeField]
        private Dropdown m_ShadowsDropdown;

        [SerializeField]
        private Dropdown m_AmbientOcclusionDropdown;

        [SerializeField]
        private Dropdown m_BloomDropdown;

        [SerializeField]
        private Dropdown m_AntiAliasingDropdown;

        [Header("Tutorials")]
        [Tooltip("The row with the reset of the tutorial cards, hidden where the game offers none.")]
        [SerializeField]
        private GameObject m_TutorialRow;

        [Tooltip("Forgets every tutorial card, so each one opens again.")]
        [SerializeField]
        private Button m_TutorialResetButton;

        [Header("Info and buttons")]
        [SerializeField]
        private Text m_InfoTitle;

        [SerializeField]
        private Text m_InfoBody;

        [Tooltip("Shown while nothing is selected.")]
        [SerializeField]
        private string m_InfoHintKey = "Info_Hint";

        [SerializeField]
        private Button m_ResetButton;

        [SerializeField]
        private Button m_BackButton;

        #endregion

        #region Private Fields

        private readonly List<Vector2Int> m_Resolutions = new();
        private readonly Dictionary<string, string> m_Labels = new();
        private readonly List<(LocalizedString text, LocalizedString.ChangeHandler handler)> m_LabelStrings = new();
        private readonly List<QualityPreset> m_PresetEntries = new();
        private LocalizedString m_InfoTitleString;
        private LocalizedString m_InfoBodyString;
        private int m_Tab = GeneralTab;
        private GameObject m_LastSelected;
        private bool m_Refreshing;

        #endregion

        #region Properties

        public bool IsOpen => gameObject.activeSelf;

        /// <summary>The page shown: 0 = General, 1 = Display, 2 = Graphics.</summary>
        public int CurrentTab => m_Tab;

        #endregion

        #region Events

        /// <summary>Raised after the panel was closed, by the back button or by Close.</summary>
        public event Action Closed;

        #endregion

        #region Unity Event Functions

        private void Awake()
        {
            foreach (var (key, fallback) in OptionKeys)
            {
                m_Labels[key] = fallback;
            }

            m_InfoTitleString = new LocalizedString(Table, m_InfoHintKey);
            m_InfoBodyString = new LocalizedString(Table, m_InfoHintKey);
        }

        private void OnEnable()
        {
            Refresh();
            ShowTab(GeneralTab, false);

            m_MasterSlider.onValueChanged.AddListener(OnMasterVolumeChanged);
            m_MusicSlider.onValueChanged.AddListener(OnMusicVolumeChanged);
            m_SfxSlider.onValueChanged.AddListener(OnSfxVolumeChanged);
            m_UiSlider.onValueChanged.AddListener(OnUiVolumeChanged);
            m_LanguageDropdown.onValueChanged.AddListener(OnLanguageChanged);
            m_BackButton.onClick.AddListener(Close);
            AddListener(m_ResetButton, OnResetClicked);
            AddListener(m_TutorialResetButton, OnTutorialResetClicked);
            AddListener(m_DisplayModeDropdown, OnDisplayModeChanged);
            AddListener(m_ResolutionDropdown, OnResolutionChanged);
            AddListener(m_RenderScaleDropdown, OnRenderScaleChanged);
            AddListener(m_VSyncDropdown, OnVSyncChanged);
            AddListener(m_FrameLimitDropdown, OnFrameLimitChanged);
            AddListener(m_PresetDropdown, OnPresetChanged);
            AddListener(m_ShadowsDropdown, OnQualityOptionChanged);
            AddListener(m_AmbientOcclusionDropdown, OnQualityOptionChanged);
            AddListener(m_BloomDropdown, OnQualityOptionChanged);
            AddListener(m_AntiAliasingDropdown, OnQualityOptionChanged);

            for (int i = 0; i < m_TabButtons.Length; i++)
            {
                int tab = i;
                m_TabButtons[i].onClick.AddListener(() => ShowTab(tab, true));
            }

            foreach (var (key, _) in OptionKeys)
            {
                var text = new LocalizedString(Table, key);
                string captured = key;
                LocalizedString.ChangeHandler handler = value => OnLabelChanged(captured, value);
                text.StringChanged += handler;
                m_LabelStrings.Add((text, handler));
            }

            m_InfoTitleString.StringChanged += OnInfoTitleChanged;
            m_InfoBodyString.StringChanged += OnInfoBodyChanged;

            // Something has to be selected for gamepad and keyboard navigation.
            if (EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(m_MasterSlider.gameObject);
            }
        }

        private void OnDisable()
        {
            m_MasterSlider.onValueChanged.RemoveListener(OnMasterVolumeChanged);
            m_MusicSlider.onValueChanged.RemoveListener(OnMusicVolumeChanged);
            m_SfxSlider.onValueChanged.RemoveListener(OnSfxVolumeChanged);
            m_UiSlider.onValueChanged.RemoveListener(OnUiVolumeChanged);
            m_LanguageDropdown.onValueChanged.RemoveListener(OnLanguageChanged);
            m_BackButton.onClick.RemoveListener(Close);
            RemoveListener(m_ResetButton, OnResetClicked);
            RemoveListener(m_TutorialResetButton, OnTutorialResetClicked);
            RemoveListener(m_DisplayModeDropdown, OnDisplayModeChanged);
            RemoveListener(m_ResolutionDropdown, OnResolutionChanged);
            RemoveListener(m_RenderScaleDropdown, OnRenderScaleChanged);
            RemoveListener(m_VSyncDropdown, OnVSyncChanged);
            RemoveListener(m_FrameLimitDropdown, OnFrameLimitChanged);
            RemoveListener(m_PresetDropdown, OnPresetChanged);
            RemoveListener(m_ShadowsDropdown, OnQualityOptionChanged);
            RemoveListener(m_AmbientOcclusionDropdown, OnQualityOptionChanged);
            RemoveListener(m_BloomDropdown, OnQualityOptionChanged);
            RemoveListener(m_AntiAliasingDropdown, OnQualityOptionChanged);

            foreach (Button tab in m_TabButtons)
            {
                tab.onClick.RemoveAllListeners();
            }

            foreach (var (text, handler) in m_LabelStrings)
            {
                text.StringChanged -= handler;
            }

            m_LabelStrings.Clear();
            m_InfoTitleString.StringChanged -= OnInfoTitleChanged;
            m_InfoBodyString.StringChanged -= OnInfoBodyChanged;

            // Closed by Back, by the menu around it (Esc in the pause menu) or by a scene
            // change: what was set here is written now - a browser never quits the app (#3500).
            if (SettingsManager.Instance != null)
            {
                SettingsManager.Instance.Save();
            }
        }

        private void Update()
        {
            // Keyboard and gamepad: the selected control explains itself, a selected tab shows its page.
            GameObject selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            if (selected == m_LastSelected)
            {
                return;
            }

            m_LastSelected = selected;
            if (selected == null || !selected.transform.IsChildOf(transform))
            {
                return;
            }

            if (m_ResetButton != null && selected == m_ResetButton.gameObject)
            {
                ShowInfo("ResetButtonText", ResetInfoKey());
                return;
            }

            SettingsInfo info = selected.GetComponentInParent<SettingsInfo>();
            if (info == null)
            {
                return;
            }

            if (info.Tab >= 0 && info.Tab != m_Tab)
            {
                ShowTab(info.Tab, false);
            }

            ShowInfo(info);
        }

        #endregion

        #region Public Methods

        public void Open()
        {
            gameObject.SetActive(true);
        }

        public void Close()
        {
            if (!gameObject.activeSelf)
            {
                return;
            }

            gameObject.SetActive(false);

            Closed?.Invoke();
        }

        /// <summary>Shows the explanation of a row (called by SettingsInfo on mouse over, and on selection).</summary>
        public void ShowInfo(SettingsInfo info)
        {
            if (info != null)
            {
                ShowInfo(info.TitleKey, info.DescriptionKey);
            }
        }

        /// <summary>Shows a page: 0 = General, 1 = Display, 2 = Graphics.</summary>
        public void ShowTab(int tab, bool selectTabButton)
        {
            if (m_Pages.Length == 0)
            {
                return;
            }

            m_Tab = Mathf.Clamp(tab, 0, m_Pages.Length - 1);
            for (int i = 0; i < m_Pages.Length; i++)
            {
                m_Pages[i].SetActive(i == m_Tab);
            }

            for (int i = 0; i < m_TabButtons.Length; i++)
            {
                bool selected = i == m_Tab;
                if (m_TabButtons[i].targetGraphic != null)
                {
                    m_TabButtons[i].targetGraphic.color = selected ? m_SelectedTabColor : m_TabColor;
                }

                Text label = m_TabButtons[i].GetComponentInChildren<Text>(true);
                if (label != null)
                {
                    label.color = selected ? m_SelectedTabTextColor : m_TabTextColor;
                }
            }

            RefreshNavigation();

            SettingsInfo tabInfo = m_TabButtons.Length > m_Tab ? m_TabButtons[m_Tab].GetComponent<SettingsInfo>() : null;
            ShowInfo(tabInfo);

            if (selectTabButton && EventSystem.current != null && m_TabButtons.Length > m_Tab)
            {
                EventSystem.current.SetSelectedGameObject(m_TabButtons[m_Tab].gameObject);
                m_LastSelected = m_TabButtons[m_Tab].gameObject;
            }
        }

        #endregion

        #region Private Methods - Refresh

        /// <summary>Puts the stored settings on the controls without triggering their callbacks.</summary>
        private void Refresh()
        {
            m_Refreshing = true;

            m_LanguageDropdown.ClearOptions();
            m_LanguageDropdown.AddOptions(new List<string>(LanguageNames));

            RefreshResolutionOptions();
            RefreshOptionLabels();
            RefreshTutorialRow();

            SettingsManager manager = SettingsManager.Instance;
            if (manager == null)
            {
                Debug.LogWarning($"{nameof(SettingsMenuController)}: no {nameof(SettingsManager)} in the scene - the settings are not applied.", this);
                m_Refreshing = false;
                return;
            }

            SettingsData data = manager.SettingsData;

            m_MasterSlider.SetValueWithoutNotify(data.MainVolume);
            m_MusicSlider.SetValueWithoutNotify(data.MusicVolume);
            m_SfxSlider.SetValueWithoutNotify(data.SFXVolume);
            m_UiSlider.SetValueWithoutNotify(data.UIVolume);

            int languageIndex = Array.IndexOf(LanguageCodes, manager.GetLanguageKey());
            m_LanguageDropdown.SetValueWithoutNotify(Mathf.Max(0, languageIndex));

            if (m_DisplayModeDropdown != null)
            {
                // In WebGL the browser leaves full screen on its own (Escape), so show what it is.
                bool fullscreen = SettingsManager.CanChooseResolution ? data.Fullscreen : Screen.fullScreen;
                m_DisplayModeDropdown.SetValueWithoutNotify(fullscreen ? FullscreenEntry : WindowedEntry);
            }

            if (m_ResolutionDropdown != null && m_Resolutions.Count > 0)
            {
                int resolutionIndex = m_Resolutions.IndexOf(manager.GetResolution());
                m_ResolutionDropdown.SetValueWithoutNotify(Mathf.Max(0, resolutionIndex));
            }

            RefreshGraphicsValues();

            m_Refreshing = false;
        }

        /// <summary>Selects the stored graphics values in their dropdowns and dims what VSync overrides.</summary>
        private void RefreshGraphicsValues()
        {
            SettingsManager manager = SettingsManager.Instance;
            if (manager == null)
            {
                return;
            }

            GraphicsSettingsData graphics = manager.SettingsData.Graphics;

            FillPresetOptions(graphics.Preset);
            SetValue(m_RenderScaleDropdown, GraphicsPresets.ClosestIndex(GraphicsPresets.RenderScales, graphics.RenderScale));
            SetValue(m_VSyncDropdown, graphics.VSync ? 1 : 0);
            SetValue(m_FrameLimitDropdown, GraphicsPresets.IndexOrFirst(GraphicsPresets.FrameRateLimits, graphics.FrameRateLimit));
            SetValue(m_ShadowsDropdown, (int)graphics.Options.Shadows);
            SetValue(m_AmbientOcclusionDropdown, (int)graphics.Options.AmbientOcclusion);
            SetValue(m_BloomDropdown, graphics.Options.Bloom ? 1 : 0);
            SetValue(m_AntiAliasingDropdown, (int)graphics.Options.AntiAliasing);

            bool vSyncAvailable = GraphicsApplier.VSyncAvailable;
            if (m_VSyncRow != null)
            {
                m_VSyncRow.SetActive(vSyncAvailable);
            }

            bool limitUsed = !vSyncAvailable || !graphics.VSync;
            if (m_FrameLimitRow != null)
            {
                m_FrameLimitRow.alpha = limitUsed ? 1f : 0.45f;
            }

            if (m_FrameLimitDropdown != null)
            {
                m_FrameLimitDropdown.interactable = limitUsed;
            }
        }

        /// <summary>Fills every dropdown whose entries are set from code, in the current language, keeping the selection.</summary>
        private void RefreshOptionLabels()
        {
            string off = m_Labels["OptionOff"], on = m_Labels["OptionOn"], low = m_Labels["OptionLow"], medium = m_Labels["OptionMedium"];
            string high = m_Labels["OptionHigh"], ultra = m_Labels["OptionUltra"];

            FillOptions(m_DisplayModeDropdown, m_Labels["DisplayModeFullscreen"], m_Labels["DisplayModeWindowed"]);
            FillOptions(m_VSyncDropdown, off, on);
            FillOptions(m_ShadowsDropdown, off, low, medium, high, ultra);
            FillOptions(m_AmbientOcclusionDropdown, off, low, high);
            FillOptions(m_BloomDropdown, off, on);
            FillOptions(m_AntiAliasingDropdown, off, m_Labels["OptionFxaa"], m_Labels["OptionSmaa"]);

            var scales = new List<string>();
            foreach (float scale in GraphicsPresets.RenderScales)
            {
                string percent = Percent(scale);
                scales.Add(Mathf.Approximately(scale, 1f) ? $"{percent} ({m_Labels["OptionNative"]})" : percent);
            }

            FillOptions(m_RenderScaleDropdown, scales.ToArray());

            var limits = new List<string>();
            foreach (int limit in GraphicsPresets.FrameRateLimits)
            {
                limits.Add(limit > 0 ? $"{limit} FPS" : m_Labels["OptionUnlimited"]);
            }

            FillOptions(m_FrameLimitDropdown, limits.ToArray());

            SettingsManager manager = SettingsManager.Instance;
            FillPresetOptions(manager != null ? manager.SettingsData.Graphics.Preset : GraphicsSettingsData.DefaultPreset);
        }

        /// <summary>The presets to pick from; Custom is listed only while it is what the options are.</summary>
        private void FillPresetOptions(QualityPreset current)
        {
            if (m_PresetDropdown == null)
            {
                return;
            }

            m_PresetEntries.Clear();
            m_PresetEntries.AddRange(GraphicsPresets.Selectable);
            if (current == QualityPreset.Custom)
            {
                m_PresetEntries.Add(QualityPreset.Custom);
            }

            var names = new List<string>();
            foreach (QualityPreset preset in m_PresetEntries)
            {
                names.Add(m_Labels[PresetKey(preset)]);
            }

            m_PresetDropdown.ClearOptions();
            m_PresetDropdown.AddOptions(names);
            m_PresetDropdown.SetValueWithoutNotify(Mathf.Max(0, m_PresetEntries.IndexOf(current)));
            m_PresetDropdown.RefreshShownValue();
        }

        /// <summary>Shows the tutorial row only where the game has a store of tutorial cards.</summary>
        private void RefreshTutorialRow()
        {
            if (m_TutorialRow != null)
            {
                m_TutorialRow.SetActive(TutorialReset.Available);
            }
        }

        private void RefreshResolutionOptions()
        {
            bool canChoose = SettingsManager.CanChooseResolution;
            if (m_ResolutionRow != null)
            {
                m_ResolutionRow.SetActive(canChoose);
            }

            if (m_ResolutionDropdown == null || !canChoose)
            {
                return;
            }

            m_Resolutions.Clear();
            m_Resolutions.AddRange(DisplayResolutions.Distinct(Screen.resolutions));

            var labels = new List<string>(m_Resolutions.Count);
            foreach (Vector2Int size in m_Resolutions)
            {
                labels.Add(DisplayResolutions.Label(size));
            }

            m_ResolutionDropdown.ClearOptions();
            m_ResolutionDropdown.AddOptions(labels);
        }

        /// <summary>
        /// Explicit navigation for keyboard and gamepad: along the tabs left and right, from
        /// a tab down into its page, down the rows and on to the buttons, and back up.
        /// Automatic navigation jumped between the columns and skipped rows.
        /// </summary>
        private void RefreshNavigation()
        {
            var controls = new List<Selectable>();
            if (m_Pages.Length > m_Tab)
            {
                foreach (Selectable control in m_Pages[m_Tab].GetComponentsInChildren<Selectable>(false))
                {
                    if (control.interactable && !(control is Scrollbar) && !(control is Toggle))
                    {
                        controls.Add(control);
                    }
                }
            }

            Selectable tabButton = m_TabButtons.Length > m_Tab ? m_TabButtons[m_Tab] : null;
            Selectable first = controls.Count > 0 ? controls[0] : null;
            Selectable last = controls.Count > 0 ? controls[controls.Count - 1] : tabButton;
            Selectable bottom = m_ResetButton != null ? m_ResetButton : m_BackButton;

            for (int i = 0; i < m_TabButtons.Length; i++)
            {
                m_TabButtons[i].navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnLeft = i > 0 ? m_TabButtons[i - 1] : null,
                    selectOnRight = i < m_TabButtons.Length - 1 ? m_TabButtons[i + 1] : null,
                    selectOnDown = first != null ? first : bottom,
                };
            }

            for (int i = 0; i < controls.Count; i++)
            {
                controls[i].navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnUp = i > 0 ? controls[i - 1] : tabButton,
                    selectOnDown = i < controls.Count - 1 ? controls[i + 1] : bottom,
                };
            }

            if (m_ResetButton != null)
            {
                m_ResetButton.navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnUp = last,
                    selectOnRight = m_BackButton,
                };
            }

            m_BackButton.navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnUp = last,
                selectOnLeft = m_ResetButton,
            };
        }

        #endregion

        #region Private Methods - Callbacks

        private void OnMasterVolumeChanged(float value)
        {
            if (SettingsManager.Instance != null)
            {
                SettingsManager.Instance.ChangeMasterVolume(value);
            }
        }

        private void OnMusicVolumeChanged(float value)
        {
            if (SettingsManager.Instance != null)
            {
                SettingsManager.Instance.ChangeMusicVolume(value);
            }
        }

        private void OnSfxVolumeChanged(float value)
        {
            if (SettingsManager.Instance != null)
            {
                SettingsManager.Instance.ChangeSFXVolume(value);
            }
        }

        private void OnUiVolumeChanged(float value)
        {
            if (SettingsManager.Instance != null)
            {
                SettingsManager.Instance.ChangeUIVolume(value);
            }
        }

        private void OnDisplayModeChanged(int index)
        {
            if (SettingsManager.Instance != null)
            {
                SettingsManager.Instance.SetFullscreen(index == FullscreenEntry);
            }
        }

        private void OnResolutionChanged(int index)
        {
            if (SettingsManager.Instance != null && index >= 0 && index < m_Resolutions.Count)
            {
                Vector2Int size = m_Resolutions[index];
                SettingsManager.Instance.SetResolution(size.x, size.y);
            }
        }

        private void OnRenderScaleChanged(int index)
        {
            if (SettingsManager.Instance != null && index >= 0 && index < GraphicsPresets.RenderScales.Length)
            {
                SettingsManager.Instance.SetRenderScale(GraphicsPresets.RenderScales[index]);
            }
        }

        private void OnVSyncChanged(int index)
        {
            if (SettingsManager.Instance == null)
            {
                return;
            }

            SettingsManager.Instance.SetVSync(index == 1);
            RefreshGraphicsValues();
            RefreshNavigation();
        }

        private void OnFrameLimitChanged(int index)
        {
            if (SettingsManager.Instance != null && index >= 0 && index < GraphicsPresets.FrameRateLimits.Length)
            {
                SettingsManager.Instance.SetFrameRateLimit(GraphicsPresets.FrameRateLimits[index]);
            }
        }

        private void OnPresetChanged(int index)
        {
            if (SettingsManager.Instance == null || index < 0 || index >= m_PresetEntries.Count)
            {
                return;
            }

            SettingsManager.Instance.SetQualityPreset(m_PresetEntries[index]);
            RefreshGraphicsValues();
        }

        /// <summary>A single quality option changed: the preset follows (matching one, or Custom).</summary>
        private void OnQualityOptionChanged(int _)
        {
            if (SettingsManager.Instance == null || m_Refreshing)
            {
                return;
            }

            var options = new GraphicsOptions(
                (ShadowLevel)Mathf.Max(0, m_ShadowsDropdown.value),
                (AmbientOcclusionQuality)Mathf.Max(0, m_AmbientOcclusionDropdown.value),
                m_BloomDropdown.value == 1,
                (AntiAliasingMode)Mathf.Max(0, m_AntiAliasingDropdown.value));
            SettingsManager.Instance.SetGraphicsOptions(options);
            FillPresetOptions(SettingsManager.Instance.SettingsData.Graphics.Preset);
        }

        /// <summary>
        /// Forgets every tutorial card: each one opens again the next time its situation comes
        /// up. The info box below says so - the only answer the button gives, so the selection
        /// is kept as it is, or Update would put the row's own text back at once.
        /// </summary>
        private void OnTutorialResetClicked()
        {
            TutorialReset.Reset();
            ShowInfo(TutorialTitleKey, TutorialDoneKey);

            if (EventSystem.current != null && m_TutorialResetButton != null)
            {
                EventSystem.current.SetSelectedGameObject(m_TutorialResetButton.gameObject);
                m_LastSelected = m_TutorialResetButton.gameObject;
            }
        }

        private void OnResetClicked()
        {
            SettingsManager manager = SettingsManager.Instance;
            if (manager == null)
            {
                return;
            }

            switch (m_Tab)
            {
                case GeneralTab:
                    manager.ResetVolumes();
                    break;
                case DisplayTab:
                    manager.ResetFrameOptions();
                    break;
                case GraphicsTab:
                    manager.ResetGraphicsQuality();
                    break;
            }

            Refresh();
            RefreshNavigation();
        }

        private void OnLanguageChanged(int index)
        {
            if (SettingsManager.Instance != null && index >= 0 && index < LanguageCodes.Length)
            {
                SettingsManager.Instance.SetLanguageKey(LanguageCodes[index]);
            }
        }

        private void OnLabelChanged(string key, string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return;
            }

            m_Labels[key] = value;
            m_Refreshing = true;
            RefreshOptionLabels();
            RefreshGraphicsValues();
            m_Refreshing = false;
        }

        private void OnInfoTitleChanged(string value)
        {
            if (m_InfoTitle != null)
            {
                m_InfoTitle.text = value;
            }
        }

        private void OnInfoBodyChanged(string value)
        {
            if (m_InfoBody != null)
            {
                m_InfoBody.text = value;
            }
        }

        #endregion

        #region Private Methods - Helpers

        private void ShowInfo(string titleKey, string bodyKey)
        {
            if (string.IsNullOrEmpty(titleKey) || string.IsNullOrEmpty(bodyKey))
            {
                return;
            }

            if (m_InfoTitleString.TableEntryReference.Key != titleKey)
            {
                m_InfoTitleString.TableEntryReference = titleKey;
            }

            if (m_InfoBodyString.TableEntryReference.Key != bodyKey)
            {
                m_InfoBodyString.TableEntryReference = bodyKey;
            }
        }

        private string ResetInfoKey()
        {
            switch (m_Tab)
            {
                case DisplayTab:
                    return "Info_ResetDisplay";
                case GraphicsTab:
                    return "Info_ResetGraphics";
                default:
                    return "Info_ResetGeneral";
            }
        }

        private static string PresetKey(QualityPreset preset)
        {
            switch (preset)
            {
                case QualityPreset.Low:
                    return "OptionLow";
                case QualityPreset.Medium:
                    return "OptionMedium";
                case QualityPreset.High:
                    return "OptionHigh";
                case QualityPreset.Ultra:
                    return "OptionUltra";
                default:
                    return "OptionCustom";
            }
        }

        /// <summary>A share as percent in the game's language: "75 %" in German, "75%" in English.</summary>
        private static string Percent(float share)
        {
            int value = Mathf.RoundToInt(share * 100f);
            bool german = SettingsManager.Instance != null && SettingsManager.Instance.GetLanguageKey().StartsWith("de");
            return german ? value.ToString(CultureInfo.InvariantCulture) + " %" : value.ToString(CultureInfo.InvariantCulture) + "%";
        }

        private static void FillOptions(Dropdown dropdown, params string[] options)
        {
            if (dropdown == null)
            {
                return;
            }

            int selected = dropdown.value;
            dropdown.ClearOptions();
            dropdown.AddOptions(new List<string>(options));
            dropdown.SetValueWithoutNotify(Mathf.Clamp(selected, 0, options.Length - 1));
            dropdown.RefreshShownValue();
        }

        private static void SetValue(Dropdown dropdown, int value)
        {
            if (dropdown != null)
            {
                dropdown.SetValueWithoutNotify(value);
                dropdown.RefreshShownValue();
            }
        }

        private static void AddListener(Dropdown dropdown, UnityEngine.Events.UnityAction<int> action)
        {
            if (dropdown != null)
            {
                dropdown.onValueChanged.AddListener(action);
            }
        }

        private static void RemoveListener(Dropdown dropdown, UnityEngine.Events.UnityAction<int> action)
        {
            if (dropdown != null)
            {
                dropdown.onValueChanged.RemoveListener(action);
            }
        }

        private static void AddListener(Button button, UnityEngine.Events.UnityAction action)
        {
            if (button != null)
            {
                button.onClick.AddListener(action);
            }
        }

        private static void RemoveListener(Button button, UnityEngine.Events.UnityAction action)
        {
            if (button != null)
            {
                button.onClick.RemoveListener(action);
            }
        }

        #endregion
    }
}
