using NUnit.Framework;
using PoliticalShift.Sounds;
using Settings;

/**
 * The volumes a fresh install starts on (#3648): the effects louder than the music, the menu
 * sounds between the two, the master at full. They hold for "Restore defaults" too; saved
 * volumes are not touched.
 */
public class SettingsDefaultVolumesTests
{
    [Test]
    public void TheEffects_AreLouderThanTheMusic()
    {
        Assert.Greater(SettingsData.DefaultSFXVolume, SettingsData.DefaultMusicVolume);
    }

    [Test]
    public void TheMenuSounds_SitBetweenEffectsAndMusic()
    {
        Assert.Greater(SettingsData.DefaultUIVolume, SettingsData.DefaultMusicVolume);
        Assert.Less(SettingsData.DefaultUIVolume, SettingsData.DefaultSFXVolume);
    }

    [Test]
    public void TheMaster_IsFull_AndNoChannelIsSilentOrAboveFull()
    {
        Assert.AreEqual(1f, SettingsData.DefaultMainVolume);
        foreach (float channel in new[] { SettingsData.DefaultSFXVolume, SettingsData.DefaultMusicVolume, SettingsData.DefaultUIVolume })
        {
            Assert.That(channel, Is.GreaterThan(0.3f).And.LessThanOrEqualTo(1f), "audible from the start, with room to turn it up");
        }
    }

    [Test]
    public void AFreshInstall_StartsOnTheDefaults()
    {
        var data = new SettingsData();
        Assert.AreEqual(SettingsData.DefaultMainVolume, data.MainVolume);
        Assert.AreEqual(SettingsData.DefaultSFXVolume, data.SFXVolume);
        Assert.AreEqual(SettingsData.DefaultMusicVolume, data.MusicVolume);
        Assert.AreEqual(SettingsData.DefaultUIVolume, data.UIVolume);
    }

    [Test]
    public void InTheBrowser_TheEffectsChannel_IsAboveTheMusicAtEveryPlace()
    {
        // Where the sources carry the sliders (WebGL, #3616): an effect at its own level against
        // the music at the level of its place, both at the defaults.
        var data = new SettingsData();
        float effects = AudioChannels.SourceFactorOn(false, data, AudioChannel.Sfx);
        foreach (float level in new[] { Music.MenuLevel, Music.DayLevel, Music.NightLevel })
        {
            float music = Music.SourceVolume(level, AudioChannels.SourceFactorOn(false, data, AudioChannel.Music), 1f);
            Assert.Greater(effects, music, $"music level {level}");
        }
    }

    [Test]
    public void InTheMenu_TheClicksStandOutOfTheMusic()
    {
        // Measured in the browser at the defaults (#3648): with the menu music at level 1 a click
        // came out at the music's average. The menu level takes the music at least 4 dB under it -
        // and keeps the menu a little above the day.
        float underTheClicks = 20f * UnityEngine.Mathf.Log10(Music.MenuLevel / 1f);
        Assert.LessOrEqual(underTheClicks, -4f);
        Assert.Greater(Music.MenuLevel, Music.DayLevel);
    }
}
