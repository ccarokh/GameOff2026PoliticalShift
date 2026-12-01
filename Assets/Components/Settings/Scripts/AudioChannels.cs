using UnityEngine;

namespace Settings
{
    /// <summary>The volume sliders under the master, one per kind of sound (#3616).</summary>
    public enum AudioChannel
    {
        Sfx,
        Music,
        Ui,
    }

    /**
     * How loud a channel's sources play by the player's sliders (#3616). On the desktop every
     * source goes into its group of the settings' mixer, and the mixer carries master and
     * channel: the sources stay at their own level (factor 1). In WebGL the sources skip the
     * mixer (#3508), so every source is scaled by the master and its own channel's slider -
     * the four sliders act on their own, as on the desktop, and none of them silences the
     * others. The master is not left to the listener there: AudioListener.volume did not
     * reach every sound in the browser, at 0 the effects that started went on being heard.
     *
     * A source multiplies its volume with SourceFactor when it starts; one that plays on asks
     * again as it goes (the music and the street every frame, a loop at every wall check).
     * AudioChannelsCoverageTests checks that every script making a source asks.
     */
    public static class AudioChannels
    {
        /// <summary>The factor of a source of <paramref name="channel"/> now: 1 into the mixer, the channel's slider in WebGL.</summary>
        public static float SourceFactor(AudioChannel channel)
        {
            SettingsManager settings = SettingsManager.Instance;
            return SourceFactorOn(SettingsManager.RoutesToMixer, settings != null ? settings.SettingsData : null, channel);
        }

        /// <summary>
        /// The factor of a source of <paramref name="channel"/>: 1 where it goes into the mixer
        /// (<paramref name="routesToMixer"/>) or without settings, otherwise the master times the
        /// channel's slider, each 0 to 1 - a source can't go above full.
        /// </summary>
        public static float SourceFactorOn(bool routesToMixer, SettingsData data, AudioChannel channel)
        {
            if (routesToMixer || data == null)
            {
                return 1f;
            }

            float volume = channel switch
            {
                AudioChannel.Music => data.MusicVolume,
                AudioChannel.Ui => data.UIVolume,
                _ => data.SFXVolume,
            };

            return Mathf.Clamp01(data.MainVolume) * Mathf.Clamp01(volume);
        }
    }
}
