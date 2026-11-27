using System.Collections;
using GraphicsQuality;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace Settings
{
    /**
     * The SettingsManager class is responsible for managing user preferences and
     * application settings such as volume levels and language selection. It interacts
     * with Unity's AudioMixer, a SettingsStore (a settings file on the desktop, the
     * PlayerPrefs in WebGL) and LocalizationSettings to persist and apply configuration
     * data across scenes and sessions. The class employs a
     * singleton pattern to ensure a single instance manages settings globally and
     * automatically saves changes when the application quits or the component is
     * disabled.
     */
    public class SettingsManager : MonoBehaviour
    {
        [SerializeField]
        private AudioMixer m_AudioMixer;

        /// <summary>
        /// The mixer every volume slider writes to. Exposed so code-created audio
        /// sources - ones with no scene object to wire an AudioMixerGroup on in the
        /// inspector, e.g. SceneTransitionOverlay's - can route themselves into the
        /// same channels and honour the player's volume settings.
        /// </summary>
        public AudioMixer Mixer => m_AudioMixer;

        /// <summary>
        /// Whether code-created audio sources go into the mixer's groups. Not in WebGL: there
        /// every Play() of a source with an output group logs three FMOD errors (#3508) -
        /// for every letter a voter says. The sources go straight to the listener instead:
        /// the listener carries the master volume (ListenerVolume), every source its own
        /// channel's (AudioChannels, #3616).
        /// </summary>
        public static bool RoutesToMixer => RoutesToMixerOn(Application.platform);

        public static SettingsManager Instance = null;

        private static string MasterVolumeMixerName = "MasterVol";
        private static string MusicVolumeMixerName = "MusicVol";
        private static string SFXVolumeMixerName = "SFXVol";
        private static string UIVolumeMixerName = "UIVol";

        // The keys a new settings file takes over from the PlayerPrefs (SettingsStore).
        private static readonly string[] s_FloatKeys =
        {
            "Volume_Master", "Volume_SFXPlayer", "Volume_Music", "Volume_UI", GraphicsRenderScaleKey,
        };

        private static readonly string[] s_IntKeys =
        {
            "DamageNumbers", "ScreenShake", "ScreenCracks", "ShowControls", "Vibration", "QuickLoot", "InventorySort",
            "DisplayFullscreen", "ResolutionWidth", "ResolutionHeight",
            GraphicsPresetKey, GraphicsShadowsKey, GraphicsAmbientOcclusionKey, GraphicsBloomKey,
            GraphicsAntiAliasingKey, GraphicsVSyncKey, GraphicsFrameRateLimitKey,
        };

        private static readonly string[] s_StringKeys = { "LanguageKey" };

        private SettingsData m_SettingsData = new();

        // Where the settings are kept: a file of their own on the desktop - one for the
        // editor, one for the build - and the PlayerPrefs in WebGL (#3510, SettingsStore).
        private SettingsStore m_Prefs;

        private SettingsStore Prefs => m_Prefs ??= SettingsStore.Create(s_FloatKeys, s_IntKeys, s_StringKeys);

        // Volumes are only written to the settings once the player actually moved
        // a slider. Until then the channels stay on their SettingsData defaults, so a
        // fresh install - or a wiped save - always comes back up at that volume
        // instead of at whatever a previous session happened to quit with.
        private bool m_VolumesChanged = false;

        // A slider sends a value every frame while it is dragged: the volumes are saved a
        // moment after the last one, and when the settings menu closes (Save). A browser
        // never quits the app, so in WebGL waiting for OnApplicationQuit lost them (#3500).
        private readonly SettingsSaveTimer m_VolumeSave = new();

        // Like the volumes: the graphics are only written once the player changed one, so
        // a fresh install follows the defaults of whatever version it runs.
        private bool m_GraphicsChanged = false;

        private const string GraphicsPresetKey = "Gfx_Preset";
        private const string GraphicsShadowsKey = "Gfx_Shadows";
        private const string GraphicsAmbientOcclusionKey = "Gfx_AmbientOcclusion";
        private const string GraphicsBloomKey = "Gfx_Bloom";
        private const string GraphicsAntiAliasingKey = "Gfx_AntiAliasing";
        private const string GraphicsRenderScaleKey = "Gfx_RenderScale";
        private const string GraphicsVSyncKey = "Gfx_VSync";
        private const string GraphicsFrameRateLimitKey = "Gfx_FrameRateLimit";

        public SettingsData SettingsData => m_SettingsData;

        #region Unity Event Functions

        private void Awake()
        {
            // A second manager must do NOTHING but disappear. Several scenes carry their
            // own SettingsManager (the menu, every test scene), so loading one while the
            // game is already running produces a duplicate - and the duplicate used to run
            // the rest of this method: it re-applied the volumes out of the PlayerPrefs and
            // so threw away whatever the player had set on a slider since the game started.
            // The prefs are only written when the game quits, so "since the game started"
            // meant every change made in the pause menu, and in a scene that reloads itself
            // it happened on every single restart.
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);

                return;
            }

            Instance = this;

            transform.parent = null;

            DontDestroyOnLoad(gameObject);

            // Volumes are applied here rather than in Start so the very first clip a
            // scene plays already runs through the player's levels - the mixer asset
            // itself sits at full volume.
            m_VolumesChanged = Prefs.HasKey("Volume_Master") || Prefs.HasKey("Volume_SFXPlayer") ||
                               Prefs.HasKey("Volume_Music") || Prefs.HasKey("Volume_UI");

            m_SettingsData.MainVolume = Prefs.GetFloat("Volume_Master", m_SettingsData.MainVolume);
            SetAudioMixerVolume(MasterVolumeMixerName, m_SettingsData.MainVolume);

            m_SettingsData.SFXVolume = Prefs.GetFloat("Volume_SFXPlayer", m_SettingsData.SFXVolume);
            SetAudioMixerVolume(SFXVolumeMixerName, m_SettingsData.SFXVolume);

            m_SettingsData.MusicVolume = Prefs.GetFloat("Volume_Music", m_SettingsData.MusicVolume);
            SetAudioMixerVolume(MusicVolumeMixerName, m_SettingsData.MusicVolume);

            m_SettingsData.UIVolume = Prefs.GetFloat("Volume_UI", m_SettingsData.UIVolume);
            SetAudioMixerVolume(UIVolumeMixerName, m_SettingsData.UIVolume);
            ApplyListenerVolume();

            // No language here on purpose: asking LocalizationSettings for the selected locale
            // before it has initialized loads it synchronously, which WebGL does not support -
            // it threw and the rest of Awake (the display) never ran (#3500). The language is
            // read and applied once the localization is ready (ChangeLanguage).

            // The display is set up here as well, so the very first frame already comes
            // up in the player's window mode and resolution.
            LoadDisplaySettings();

            // And the graphics, so the first rendered frame already has the player's quality.
            LoadGraphicsSettings();
        }

        private void OnApplicationQuit()
        {
            SaveSettings();
        }

        private void OnDisable()
        {
            // Only the manager that actually holds the settings writes them. A duplicate on
            // its way out carries a freshly constructed SettingsData and would save that
            // over the real one.
            if (Instance != this)
            {
                return;
            }

            SaveSettings();
        }

        private void Update()
        {
            if (m_VolumeSave.IsDue(Time.unscaledTime))
            {
                SaveSettings();
            }
        }

        private void Start()
        {
            // Again, on purpose: values set on the mixer in Awake of the first scene are
            // overwritten when the mixer starts up with its snapshot, so the channels
            // came up at full volume until the player touched a slider.
            SetAudioMixerVolume(MasterVolumeMixerName, m_SettingsData.MainVolume);
            SetAudioMixerVolume(SFXVolumeMixerName, m_SettingsData.SFXVolume);
            SetAudioMixerVolume(MusicVolumeMixerName, m_SettingsData.MusicVolume);
            SetAudioMixerVolume(UIVolumeMixerName, m_SettingsData.UIVolume);
            ApplyListenerVolume();

            // Empty = never chosen: ChangeLanguage keeps the locale the localization selected
            // on its own (system language or its default) once it is ready.
            m_SettingsData.LanguageKey = Prefs.GetString("LanguageKey", m_SettingsData.LanguageKey);

            m_SettingsData.DamageNumbersToggle = Prefs.GetInt("DamageNumbers", 0) == 1;

            m_SettingsData.ScreenShakeToggle = Prefs.GetInt("ScreenShake", 0) == 1;

            m_SettingsData.ScreenCracksToggle = Prefs.GetInt("ScreenCracks", 0) == 1;

            // Defaults to 1, unlike the toggles above: see SettingsData.ShowControlsToggle.
            m_SettingsData.ShowControlsToggle = Prefs.GetInt("ShowControls", 1) == 1;

            // Defaults to 1 as well: see SettingsData.VibrationToggle.
            m_SettingsData.VibrationToggle = Prefs.GetInt("Vibration", 1) == 1;

            m_SettingsData.QuickLootToggle = Prefs.GetInt("QuickLoot", 0) == 1;

            m_SettingsData.InventorySortMode = Prefs.GetInt("InventorySort", 0);

            ChangeLanguage();
        }

        #endregion

        #region Public

        /// <summary>
        /// The language to use: the saved one if the player ever chose one, otherwise the
        /// one the localization selected by itself (<paramref name="selectedLocaleCode"/>,
        /// may be empty while it isn't known).
        /// </summary>
        public static string LanguageToApply(string savedKey, string selectedLocaleCode)
        {
            return !string.IsNullOrEmpty(savedKey) ? savedKey : selectedLocaleCode ?? string.Empty;
        }

        public static bool RoutesToMixerOn(RuntimePlatform platform)
        {
            return platform != RuntimePlatform.WebGLPlayer;
        }

        /// <summary>
        /// The listener's volume where the sources skip the mixer (WebGL): the master volume,
        /// as the master group would make it - at most 1, the listener's top. The channels
        /// (SFX, music, UI) scale their own sources (AudioChannels, #3616).
        /// </summary>
        public static float ListenerVolume(float master)
        {
            return Mathf.Clamp01(master);
        }

        /// <summary>
        /// The mixer group <paramref name="path"/> (e.g. "SFX") for a code-created source;
        /// null if there is none - or in WebGL, where sources are not routed (RoutesToMixer).
        /// </summary>
        public AudioMixerGroup FindOutput(string path)
        {
            if (!RoutesToMixer || m_AudioMixer == null)
            {
                return null;
            }

            AudioMixerGroup[] groups = m_AudioMixer.FindMatchingGroups(path);
            return groups.Length > 0 ? groups[0] : null;
        }

        public string GetLanguageKey()
        {
            if (m_SettingsData == null || string.IsNullOrEmpty(m_SettingsData.LanguageKey))
            {
                return "en";
            }

            return m_SettingsData.LanguageKey;
        }
        public void ChangeMasterVolume(float value)
        {
            SetAudioMixerVolume(MasterVolumeMixerName, value);

            m_SettingsData.MainVolume = value;

            ApplyListenerVolume();

            m_VolumesChanged = true;

            m_VolumeSave.Changed(Time.unscaledTime);
        }

        public void ChangeMusicVolume(float value)
        {
            SetAudioMixerVolume(MusicVolumeMixerName, value);

            m_SettingsData.MusicVolume = value;

            m_VolumesChanged = true;

            m_VolumeSave.Changed(Time.unscaledTime);
        }

        public void ChangeSFXVolume(float value)
        {
            SetAudioMixerVolume(SFXVolumeMixerName, value);

            m_SettingsData.SFXVolume = value;

            m_VolumesChanged = true;

            m_VolumeSave.Changed(Time.unscaledTime);
        }

        public void ChangeUIVolume(float value)
        {
            SetAudioMixerVolume(UIVolumeMixerName, value);

            m_SettingsData.UIVolume = value;

            m_VolumesChanged = true;

            m_VolumeSave.Changed(Time.unscaledTime);
        }

        /// <summary>
        /// Writes every setting to its storage now, e.g. when the settings menu closes.
        /// The language, display mode and resolution save themselves when they change; the
        /// volumes a moment after the last change - this saves them at once.
        /// </summary>
        public void Save()
        {
            SaveSettings();
        }

        public void SetLanguageKey(string key)
        {
            m_SettingsData.LanguageKey = key;

            SaveSettings();

            ChangeLanguage();
        }

        public void SetDamageNumberToggle(bool state)
        {
            m_SettingsData.DamageNumbersToggle = state;

            SaveSettings();
        }

        public void SetScreenShakeToggle(bool state)
        {
            m_SettingsData.ScreenShakeToggle = state;

            SaveSettings();
        }

        public void SetScreenCracksToggle(bool state)
        {
            m_SettingsData.ScreenCracksToggle = state;

            SaveSettings();
        }

        public void SetShowControlsToggle(bool state)
        {
            m_SettingsData.ShowControlsToggle = state;

            SaveSettings();
        }

        public void SetVibrationToggle(bool state)
        {
            m_SettingsData.VibrationToggle = state;

            SaveSettings();
        }

        public void SetQuickLootToggle(bool state)
        {
            m_SettingsData.QuickLootToggle = state;

            SaveSettings();
        }

        public void SetInventorySortMode(int mode)
        {
            m_SettingsData.InventorySortMode = mode;

            SaveSettings();
        }

        /// <summary>
        /// Whether the resolution can be chosen. Not in WebGL: there the page decides the
        /// size, and only the switch to full screen is left.
        /// </summary>
        public static bool CanChooseResolution => Application.platform != RuntimePlatform.WebGLPlayer;

        /// <summary>Full screen (true) or a window (false); takes effect at once.</summary>
        public void SetFullscreen(bool fullscreen)
        {
            m_SettingsData.Fullscreen = fullscreen;

            ApplyDisplaySettings();

            SaveSettings();
        }

        /// <summary>Sets the resolution; takes effect at once, in the current display mode.</summary>
        public void SetResolution(int width, int height)
        {
            m_SettingsData.ResolutionWidth = width;

            m_SettingsData.ResolutionHeight = height;

            ApplyDisplaySettings();

            SaveSettings();
        }

        /// <summary>Picks a quality preset; its options replace the single ones (Custom changes nothing).</summary>
        public void SetQualityPreset(QualityPreset preset)
        {
            m_SettingsData.Graphics.SelectPreset(preset);

            GraphicsChanged();
        }

        /// <summary>Sets the single quality options; the preset follows (matching preset or Custom).</summary>
        public void SetGraphicsOptions(GraphicsOptions options)
        {
            m_SettingsData.Graphics.SetOptions(options);

            GraphicsChanged();
        }

        /// <summary>Share of the screen resolution the 3D world is rendered at (0.5 .. 1).</summary>
        public void SetRenderScale(float scale)
        {
            m_SettingsData.Graphics.RenderScale = scale;

            GraphicsChanged();
        }

        public void SetVSync(bool vSync)
        {
            m_SettingsData.Graphics.VSync = vSync;

            GraphicsChanged();
        }

        /// <summary>Frames per second while VSync is off; 0 = unlimited.</summary>
        public void SetFrameRateLimit(int framesPerSecond)
        {
            m_SettingsData.Graphics.FrameRateLimit = framesPerSecond;

            GraphicsChanged();
        }

        /// <summary>Quality preset and its options back to the default (High).</summary>
        public void ResetGraphicsQuality()
        {
            m_SettingsData.Graphics.ResetQuality();

            GraphicsChanged();
        }

        /// <summary>Render resolution, VSync and frame rate limit back to their defaults; window mode and resolution stay.</summary>
        public void ResetFrameOptions()
        {
            m_SettingsData.Graphics.ResetFrameOptions();

            GraphicsChanged();
        }

        /// <summary>The four volumes back to their defaults, as on a fresh install. The language stays.</summary>
        public void ResetVolumes()
        {
            m_SettingsData.MainVolume = SettingsData.DefaultMainVolume;
            m_SettingsData.SFXVolume = SettingsData.DefaultSFXVolume;
            m_SettingsData.MusicVolume = SettingsData.DefaultMusicVolume;
            m_SettingsData.UIVolume = SettingsData.DefaultUIVolume;

            SetAudioMixerVolume(MasterVolumeMixerName, m_SettingsData.MainVolume);
            SetAudioMixerVolume(SFXVolumeMixerName, m_SettingsData.SFXVolume);
            SetAudioMixerVolume(MusicVolumeMixerName, m_SettingsData.MusicVolume);
            SetAudioMixerVolume(UIVolumeMixerName, m_SettingsData.UIVolume);

            // Back to "never touched": the defaults apply, also when a later version changes them.
            m_VolumesChanged = false;
            Prefs.DeleteKey("Volume_Master");
            Prefs.DeleteKey("Volume_SFXPlayer");
            Prefs.DeleteKey("Volume_Music");
            Prefs.DeleteKey("Volume_UI");

            SaveSettings();
        }

        /// <summary>
        /// The resolution the game runs at for the settings menu: the saved one (or the
        /// next smaller one the monitor offers), or the current size if none was chosen.
        /// </summary>
        public Vector2Int GetResolution()
        {
            if (m_SettingsData.ResolutionWidth <= 0 || m_SettingsData.ResolutionHeight <= 0)
            {
                return new Vector2Int(Screen.width, Screen.height);
            }

            return DisplayResolutions.Pick(new Vector2Int(m_SettingsData.ResolutionWidth, m_SettingsData.ResolutionHeight),
                                           DisplayResolutions.Distinct(Screen.resolutions));
        }

        #endregion

        #region Private

        private void SaveSettings()
        {
            m_VolumeSave.Saved();

            if (m_VolumesChanged)
            {
                Prefs.SetFloat("Volume_Master", m_SettingsData.MainVolume);

                Prefs.SetFloat("Volume_SFXPlayer", m_SettingsData.SFXVolume);

                Prefs.SetFloat("Volume_Music", m_SettingsData.MusicVolume);

                Prefs.SetFloat("Volume_UI", m_SettingsData.UIVolume);
            }

            Prefs.SetString("LanguageKey", m_SettingsData.LanguageKey);

            Prefs.SetInt("DamageNumbers", m_SettingsData.DamageNumbersToggle ? 1 : 0);

            Prefs.SetInt("ScreenShake", m_SettingsData.ScreenShakeToggle ? 1 : 0);

            Prefs.SetInt("ScreenCracks", m_SettingsData.ScreenCracksToggle ? 1 : 0);

            Prefs.SetInt("ShowControls", m_SettingsData.ShowControlsToggle ? 1 : 0);

            Prefs.SetInt("Vibration", m_SettingsData.VibrationToggle ? 1 : 0);

            Prefs.SetInt("QuickLoot", m_SettingsData.QuickLootToggle ? 1 : 0);

            Prefs.SetInt("InventorySort", m_SettingsData.InventorySortMode);

            Prefs.SetInt("DisplayFullscreen", m_SettingsData.Fullscreen ? 1 : 0);

            Prefs.SetInt("ResolutionWidth", m_SettingsData.ResolutionWidth);

            Prefs.SetInt("ResolutionHeight", m_SettingsData.ResolutionHeight);

            if (m_GraphicsChanged)
            {
                GraphicsSettingsData graphics = m_SettingsData.Graphics;
                Prefs.SetInt(GraphicsPresetKey, (int)graphics.Preset);
                Prefs.SetInt(GraphicsShadowsKey, (int)graphics.Options.Shadows);
                Prefs.SetInt(GraphicsAmbientOcclusionKey, (int)graphics.Options.AmbientOcclusion);
                Prefs.SetInt(GraphicsBloomKey, graphics.Options.Bloom ? 1 : 0);
                Prefs.SetInt(GraphicsAntiAliasingKey, (int)graphics.Options.AntiAliasing);
                Prefs.SetFloat(GraphicsRenderScaleKey, graphics.RenderScale);
                Prefs.SetInt(GraphicsVSyncKey, graphics.VSync ? 1 : 0);
                Prefs.SetInt(GraphicsFrameRateLimitKey, graphics.FrameRateLimit);
            }

            Prefs.Save();
        }

        private void GraphicsChanged()
        {
            m_GraphicsChanged = true;

            GraphicsApplier.Apply(m_SettingsData.Graphics);

            SaveSettings();
        }

        private void LoadGraphicsSettings()
        {
            GraphicsSettingsData graphics = m_SettingsData.Graphics;
            m_GraphicsChanged = Prefs.HasKey(GraphicsShadowsKey);

            if (m_GraphicsChanged)
            {
                GraphicsOptions defaults = graphics.Options;
                var options = new GraphicsOptions(
                    GraphicsPresets.ClampEnum(Prefs.GetInt(GraphicsShadowsKey, (int)defaults.Shadows), defaults.Shadows),
                    GraphicsPresets.ClampEnum(Prefs.GetInt(GraphicsAmbientOcclusionKey, (int)defaults.AmbientOcclusion), defaults.AmbientOcclusion),
                    Prefs.GetInt(GraphicsBloomKey, defaults.Bloom ? 1 : 0) == 1,
                    GraphicsPresets.ClampEnum(Prefs.GetInt(GraphicsAntiAliasingKey, (int)defaults.AntiAliasing), defaults.AntiAliasing));

                // The preset is worked out from the options, so it always matches them.
                graphics.SetOptions(options);
                graphics.RenderScale = Mathf.Clamp(Prefs.GetFloat(GraphicsRenderScaleKey, graphics.RenderScale), 0.5f, 1f);
                graphics.VSync = Prefs.GetInt(GraphicsVSyncKey, graphics.VSync ? 1 : 0) == 1;
                graphics.FrameRateLimit = Mathf.Max(0, Prefs.GetInt(GraphicsFrameRateLimitKey, graphics.FrameRateLimit));
            }

            GraphicsApplier.Apply(graphics);
        }

        private void SetAudioMixerVolume(string name, float volumeValue)
        {
            // No mixer assigned yet: the values are still kept and saved, they just
            // have nothing to act on.
            if (m_AudioMixer == null)
            {
                return;
            }

            if (!m_AudioMixer.SetFloat(name, ValueToVolume(volumeValue)))
            {
                Debug.Log($"Failed to set volume for '{name}'");
            }
        }

        /// <summary>Where the sources skip the mixer (WebGL), the listener carries the master volume.</summary>
        private void ApplyListenerVolume()
        {
            if (!RoutesToMixer)
            {
                AudioListener.volume = ListenerVolume(m_SettingsData.MainVolume);
            }
        }

        private void LoadDisplaySettings()
        {
            // Without a saved mode the game stays in the one it started in.
            bool startedFullscreen = Screen.fullScreenMode != FullScreenMode.Windowed;

            m_SettingsData.Fullscreen = Prefs.GetInt("DisplayFullscreen", startedFullscreen ? 1 : 0) == 1;

            m_SettingsData.ResolutionWidth = Prefs.GetInt("ResolutionWidth", 0);

            m_SettingsData.ResolutionHeight = Prefs.GetInt("ResolutionHeight", 0);

            // A browser only goes full screen on a click, so WebGL always starts in the
            // page and keeps what the player switches only until the page is closed.
            if (!CanChooseResolution)
            {
                m_SettingsData.Fullscreen = Screen.fullScreen;

                return;
            }

            ApplyDisplaySettings();
        }

        private void ApplyDisplaySettings()
        {
            if (!CanChooseResolution)
            {
                Screen.fullScreen = m_SettingsData.Fullscreen;

                return;
            }

            FullScreenMode mode = m_SettingsData.Fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;

            // No resolution chosen yet: only the mode changes, the size stays.
            if (m_SettingsData.ResolutionWidth <= 0 || m_SettingsData.ResolutionHeight <= 0)
            {
                Screen.fullScreenMode = mode;

                return;
            }

            // A saved size the monitor doesn't offer (any more) falls back to the next smaller one.
            Vector2Int size = GetResolution();

            Screen.SetResolution(size.x, size.y, mode);
        }

        private float ValueToVolume(float value)
        {
            return Mathf.Log10(Mathf.Clamp(value, 0.0001f, 1.5f)) * 20;
        }


        private void ChangeLanguage()
        {
            if (!LocalizationSettings.Instance.GetInitializationOperation().IsDone)
            {
                StartCoroutine(WaitForLanguagesLoaded());

                return;
            }

            // Ready now: reading the selected locale no longer loads anything synchronously.
            Locale selected = LocalizationSettings.Instance.GetSelectedLocale();
            m_SettingsData.LanguageKey = LanguageToApply(m_SettingsData.LanguageKey,
                                                         selected != null ? selected.Identifier.Code : string.Empty);

            if (string.IsNullOrEmpty(m_SettingsData.LanguageKey))
            {
                return;
            }

            Locale locale = LocalizationSettings.Instance.GetAvailableLocales().
                                                 GetLocale(new LocaleIdentifier(m_SettingsData.LanguageKey));

            // An unknown saved code (a removed language) keeps the current one.
            if (locale != null)
            {
                LocalizationSettings.Instance.SetSelectedLocale(locale);
            }
        }


        private IEnumerator WaitForLanguagesLoaded()
        {
            AsyncOperationHandle<LocalizationSettings> operation =
                LocalizationSettings.Instance.GetInitializationOperation();

            WaitForSeconds wait = new WaitForSeconds(0.5f);

            while (!operation.IsDone)
            {
                yield return wait;
            }

            yield return wait;

            ChangeLanguage();
        }

        #endregion
    }
}
