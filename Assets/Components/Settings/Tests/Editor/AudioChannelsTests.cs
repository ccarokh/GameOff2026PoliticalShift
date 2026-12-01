using NUnit.Framework;
using Settings;

/**
 * The volume sliders in the browser (#3616): every source carries the master and its own
 * channel - so each slider acts on its own, exactly as through the desktop's mixer. The
 * listener stays at full: in the browser it did not reach every sound.
 */
public class AudioChannelsTests
{
    private static readonly AudioChannel[] s_Channels = { AudioChannel.Sfx, AudioChannel.Music, AudioChannel.Ui };

    private static SettingsData Data(float master, float sfx, float music, float ui)
    {
        return new SettingsData { MainVolume = master, SFXVolume = sfx, MusicVolume = music, UIVolume = ui };
    }

    private static float Slider(SettingsData data, AudioChannel channel)
    {
        return channel == AudioChannel.Music ? data.MusicVolume : channel == AudioChannel.Ui ? data.UIVolume : data.SFXVolume;
    }

    /// <summary>What a source at <paramref name="level"/> is heard at: in the browser its own volume, on the desktop master times channel times source.</summary>
    private static float Heard(bool desktop, SettingsData data, AudioChannel channel, float level)
    {
        return desktop
            ? data.MainVolume * Slider(data, channel) * level * AudioChannels.SourceFactorOn(true, data, channel)
            : level * AudioChannels.SourceFactorOn(false, data, channel);
    }

    [Test]
    public void Desktop_TheMixerCarriesTheSliders()
    {
        SettingsData data = Data(0.5f, 0.2f, 0.7f, 0f);
        foreach (AudioChannel channel in s_Channels)
        {
            Assert.AreEqual(1f, AudioChannels.SourceFactorOn(true, data, channel), channel.ToString());
        }
    }

    [Test]
    public void WithoutSettings_TheSourcesStayAsTheyAre()
    {
        foreach (AudioChannel channel in s_Channels)
        {
            Assert.AreEqual(1f, AudioChannels.SourceFactorOn(false, null, channel), channel.ToString());
        }
    }

    [Test]
    public void ASliderAtZero_SilencesOnlyItsChannel()
    {
        foreach (AudioChannel off in s_Channels)
        {
            SettingsData data = Data(1f, off == AudioChannel.Sfx ? 0f : 0.6f, off == AudioChannel.Music ? 0f : 0.6f, off == AudioChannel.Ui ? 0f : 0.6f);
            foreach (AudioChannel channel in s_Channels)
            {
                float factor = AudioChannels.SourceFactorOn(false, data, channel);
                if (channel == off)
                {
                    Assert.AreEqual(0f, factor, $"{off} at 0");
                }
                else
                {
                    Assert.AreEqual(0.6f, factor, 1e-5f, $"{channel} with {off} at 0");
                }
            }
        }
    }

    [Test]
    public void TheMasterAtZero_SilencesEverything()
    {
        SettingsData data = Data(0f, 1f, 1f, 1f);
        foreach (AudioChannel channel in s_Channels)
        {
            Assert.AreEqual(0f, AudioChannels.SourceFactorOn(false, data, channel), channel.ToString());
        }
    }

    [Test]
    public void TheMaster_ScalesEveryChannel()
    {
        SettingsData data = Data(0.5f, 0.4f, 0.8f, 1f);
        Assert.AreEqual(0.2f, AudioChannels.SourceFactorOn(false, data, AudioChannel.Sfx), 1e-5f);
        Assert.AreEqual(0.4f, AudioChannels.SourceFactorOn(false, data, AudioChannel.Music), 1e-5f);
        Assert.AreEqual(0.5f, AudioChannels.SourceFactorOn(false, data, AudioChannel.Ui), 1e-5f);
    }

    [Test]
    public void TheMusicFarAboveTheEffects_StaysLoud()
    {
        SettingsData low = Data(1f, 0.02f, 1f, 0.1f);
        SettingsData high = Data(1f, 1f, 1f, 0.1f);
        Assert.AreEqual(1f, AudioChannels.SourceFactorOn(false, low, AudioChannel.Music), "the music doesn't follow the SFX slider");
        Assert.AreEqual(Heard(false, high, AudioChannel.Music, 0.5f), Heard(false, low, AudioChannel.Music, 0.5f), 1e-5f);
    }

    [TestCase(SettingsData.DefaultMainVolume, SettingsData.DefaultSFXVolume, SettingsData.DefaultMusicVolume, SettingsData.DefaultUIVolume)]
    [TestCase(0.7f, 0.05f, 0.9f, 1f)]
    [TestCase(0.3f, 1f, 0f, 0.4f)]
    [TestCase(1f, 0f, 0.5f, 0.5f)]
    public void TheBrowser_SoundsAsTheDesktop(float master, float sfx, float music, float ui)
    {
        SettingsData data = Data(master, sfx, music, ui);
        foreach (AudioChannel channel in s_Channels)
        {
            foreach (float level in new[] { 1f, 0.55f, 0.1f })
            {
                Assert.AreEqual(Heard(true, data, channel, level), Heard(false, data, channel, level), 1e-5f, $"{channel} at {level}");
            }
        }
    }

    [Test]
    public void ASource_NeverGoesAboveFull()
    {
        Assert.AreEqual(1f, AudioChannels.SourceFactorOn(false, Data(1f, 1.5f, 1.5f, 1.5f), AudioChannel.Music));
        Assert.AreEqual(0f, AudioChannels.SourceFactorOn(false, Data(1f, -1f, -1f, -1f), AudioChannel.Sfx));
        Assert.AreEqual(1f, AudioChannels.SourceFactorOn(false, Data(1.5f, 1.5f, 1.5f, 1.5f), AudioChannel.Ui), "nor with the master above full");
    }
}
