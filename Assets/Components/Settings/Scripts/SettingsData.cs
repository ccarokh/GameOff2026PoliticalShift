using GraphicsQuality;

namespace Settings
{
    /**
     * The SettingsData class is responsible for storing user preferences and
     * configuration options for an application or game. It provides public properties
     * to manage volume levels, language settings, and toggle features, allowing
     * seamless integration with UI components and data persistence systems. The use of
     * public fields simplifies direct access while maintaining a clear structure for
     * configuration management.
     */
    public class SettingsData
    {
        /// <summary>
        /// Volumes every channel starts on before the player ever touches a slider - a
        /// fresh install, a wiped save and "Restore defaults"; saved volumes stay as they
        /// are. The effects are louder than the music (#3648): the game is heard in what
        /// happens - blows, ballots, voices - and the music lies under it; the menu sounds
        /// sit between the two. The master sits at full volume on purpose: it is chained
        /// in front of the other channels, so a master default of 0.1 stacked with a
        /// channel default of 0.1 came out at 1% (-40 dB) - a fresh install was inaudible.
        /// </summary>
        public const float DefaultMainVolume = 1.0f;
        public const float DefaultSFXVolume = 0.8f;
        public const float DefaultMusicVolume = 0.5f;
        public const float DefaultUIVolume = 0.7f;

        public float MainVolume = DefaultMainVolume;

        public float SFXVolume = DefaultSFXVolume;

        public float MusicVolume = DefaultMusicVolume;

        public float UIVolume = DefaultUIVolume;

        public string LanguageKey;

        public bool DamageNumbersToggle = false;

        public bool ScreenShakeToggle = false;

        public bool ScreenCracksToggle = false;

        /// <summary>
        /// Whether the controls card is shown before the first section of a run. On by
        /// default, and the only toggle here that starts on: a player who has never seen
        /// the controls is the one who needs them, and it takes one click to switch off
        /// - either on the card itself or in the settings menu.
        /// </summary>
        public bool ShowControlsToggle = true;

        /// <summary>
        /// Controller rumble (see Haptics.HapticsManager). On by default as well: it only
        /// ever reaches a player who is holding a gamepad, and on a gamepad rumble is
        /// expected - the one switch turns all of it off.
        /// </summary>
        public bool VibrationToggle = true;

        /// <summary>
        /// QUICK LOOT in the loot dialog (LootSelectionUIController): while on, a freight
        /// container opens straight to its cards, without the crate and its animation. Off
        /// by default - the opening is the reward moment, skipping it is the player's call.
        /// Switched in the dialog itself, not in the settings menu, and kept across runs.
        /// </summary>
        public bool QuickLootToggle = false;

        /// <summary>
        /// How the inventory window orders its module grid, as an InventorySorting.Mode
        /// index (0 = equipped first, the order the grid always had). Set with the window's
        /// SORT button, kept across runs.
        /// </summary>
        public int InventorySortMode = 0;

        /// <summary>
        /// Display mode: true = full screen (FullScreenMode.FullScreenWindow), false = a
        /// window. Until the player picks one it follows whatever the game started in
        /// (the player settings), see SettingsManager.
        /// </summary>
        public bool Fullscreen = true;

        /// <summary>
        /// The chosen resolution. 0 x 0 = never chosen: the game keeps the size it
        /// started with. Not used in WebGL, where the page decides the size.
        /// </summary>
        public int ResolutionWidth = 0;

        public int ResolutionHeight = 0;

        /// <summary>
        /// Graphics quality (preset, shadows, ambient occlusion, bloom, anti-aliasing),
        /// render resolution and frame pacing. Starts on the defaults of
        /// GraphicsSettingsData (preset High, VSync on) until the player changes one.
        /// </summary>
        public GraphicsSettingsData Graphics = new();
    }
}