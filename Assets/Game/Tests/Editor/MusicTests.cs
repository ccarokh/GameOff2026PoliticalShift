using System.IO;
using System.Linq;
using NUnit.Framework;
using PoliticalShift.Sounds;
using UnityEditor;
using UnityEngine;

/// <summary>
/// The elevator music (#3599): loud enough in the main menu, quieter under the effects in the
/// game and quieter again in the counting night, gliding from one to the next; a loop of 52
/// bars that crosses over at the bar line; compressed for the build; credited as CC BY asks.
/// </summary>
public class MusicTests
{
    private const string ClipPath = "Assets/Game/Resources/Music/LocalForecastElevator.ogg";

    [Test]
    public void TheClip_IsInTheResources_Stereo_AndRunsPastTheLoop()
    {
        var clip = Resources.Load<AudioClip>(Music.ResourceName);
        Assert.IsNotNull(clip);
        Assert.AreEqual(2, clip.channels, "stereo, 2D in the menu");
        Assert.Greater(clip.length, Music.LoopEnd + Music.Crossfade * 0.5f, "the crossing needs the tune past the loop's end");
        Assert.Less(clip.length, 180f, "cut before the track's ending");
    }

    [Test]
    public void TheLoop_Is52Bars_At82Bpm()
    {
        float bar = 4f * 60f / 82f;
        Assert.AreEqual(52f, (Music.LoopEnd - Music.LoopStart) / bar, 0.002f, "from bar 8 to bar 60, the same place in the tune");
        Assert.AreEqual(Music.LoopStart, Music.Wrapped(Music.LoopEnd), 1e-4f);
    }

    [Test]
    public void TheClip_IsCompressed_NotTheRawMp3()
    {
        var importer = (AudioImporter)AssetImporter.GetAtPath(ClipPath);
        Assert.IsNotNull(importer);
        Assert.AreEqual(AudioClipLoadType.CompressedInMemory, importer.defaultSampleSettings.loadType, "never decompressed whole into memory");
        Assert.AreEqual(AudioCompressionFormat.Vorbis, importer.defaultSampleSettings.compressionFormat);
        Assert.LessOrEqual(importer.defaultSampleSettings.quality, 0.5f, "the build size");
        Assert.IsFalse(importer.forceToMono);
        Assert.IsTrue(importer.loadInBackground, "no hitch when the menu loads");

        Assert.IsEmpty(AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets/Game" })
            .Select(AssetDatabase.GUIDToAssetPath)
            .Where(path => path.EndsWith(".mp3")), "the downloaded MP3 stays out of the project");
    }

    [Test]
    public void TheMenu_IsLoudest_TheNight_Quietest()
    {
        Assert.AreEqual(Music.MenuLevel, Music.LevelFor(true, false));
        Assert.AreEqual(Music.DayLevel, Music.LevelFor(false, false));
        Assert.AreEqual(Music.NightLevel, Music.LevelFor(false, true));
        Assert.Greater(Music.MenuLevel, Music.DayLevel);
        Assert.Greater(Music.DayLevel, Music.NightLevel);
        Assert.Greater(Music.NightLevel, 0f, "the night keeps the tune");
    }

    [Test]
    public void TheLevel_Glides_NeverJumps()
    {
        float Run(float from, float to, float seconds, float frame)
        {
            float level = from;
            for (float t = 0f; t < seconds - 1e-4f; t += frame)
            {
                level = Music.Glide(level, to, frame);
            }

            return level;
        }

        float half = Run(Music.MenuLevel, Music.DayLevel, 0.5f, 1f / 60f);
        Assert.Greater(half, Music.DayLevel + 0.2f, "half a second after the menu: still on the way");
        Assert.Less(half, Music.MenuLevel);
        Assert.AreEqual(Music.DayLevel, Run(Music.MenuLevel, Music.DayLevel, Music.FadeSeconds * 2.5f, 1f / 60f), 0.003f, "arrived");

        float night = Run(Music.DayLevel, Music.NightLevel, 1f, 1f / 60f);
        Assert.Greater(night - Music.NightLevel, 0.25f * (Music.DayLevel - Music.NightLevel), "the small step into the night takes as long");

        Assert.Less(Music.Glide(Music.MenuLevel, Music.DayLevel, 3f), Music.MenuLevel);
        Assert.Greater(Music.Glide(Music.MenuLevel, Music.DayLevel, 3f), Music.MenuLevel - 0.1f, "a loading frame of 3 s counts as a short one");
        Assert.AreEqual(0.4f, Music.Glide(0.4f, 1f, 0f), "no time, no step");
    }

    [Test]
    public void TheCrossing_Begins_HalfACrossfadeBeforeTheLoopsEnd()
    {
        Assert.AreEqual(-1f, Music.CrossProgress(Music.LoopStart));
        Assert.AreEqual(-1f, Music.CrossProgress(Music.LoopEnd - Music.Crossfade * 0.5f - 0.01f));
        Assert.AreEqual(0.5f, Music.CrossProgress(Music.LoopEnd), 1e-4f, "half way at the bar line");
        Assert.AreEqual(1f, Music.CrossProgress(Music.LoopEnd + Music.Crossfade));

        for (float p = 0f; p <= 1f; p += 0.25f)
        {
            float sum = Music.SourceVolume(1f, 1f, 1f - p) + Music.SourceVolume(1f, 1f, p);
            Assert.AreEqual(Music.SourceVolume(1f, 1f, 1f), sum, 1e-5f, "the two together as loud as one: the same tune, no bump");
        }
    }

    /// <summary>
    /// In WebGL the listener carries the master volume and the music's sources the music slider
    /// (#3616): at every place and with any SFX setting it sounds as on the desktop, where the
    /// Music group of the mixer carries the slider.
    /// </summary>
    [TestCase(0.1f, 0.3f)]
    [TestCase(0.05f, 1f)]
    [TestCase(0f, 0.3f)]
    [TestCase(1f, 0.2f)]
    public void WebGl_SoundsAsOnTheDesktop_WhateverTheEffects(float sfx, float music)
    {
        var data = new Settings.SettingsData { MainVolume = 0.8f, SFXVolume = sfx, MusicVolume = music };
        float channel = Settings.AudioChannels.SourceFactorOn(false, data, Settings.AudioChannel.Music);
        Assert.AreEqual(1f, Settings.AudioChannels.SourceFactorOn(true, data, Settings.AudioChannel.Music), "the desktop's mixer carries the slider");

        foreach (float level in new[] { Music.MenuLevel, Music.DayLevel, Music.NightLevel })
        {
            float desktop = Music.SourceVolume(level, 1f, 1f) * music * data.MainVolume;
            float browser = Music.SourceVolume(level, channel, 1f) * Settings.SettingsManager.ListenerVolume(data.MainVolume);
            Assert.AreEqual(desktop, browser, 1e-5f, $"level {level}");
        }

        Assert.AreEqual(1f, Music.SourceVolume(1f, 100f, 1f), "a source can't go above full");
    }

    [Test]
    public void TheCredits_NameTheTrack_AsTheAuthorAsks()
    {
        string credits = File.ReadAllText(Path.Combine(Application.dataPath, "..", "CREDITS.md"));
        StringAssert.Contains("\"Local Forecast - Elevator\" Kevin MacLeod (incompetech.com)", credits);
        StringAssert.Contains("Licensed under Creative Commons: By Attribution 4.0", credits);
        StringAssert.Contains("https://creativecommons.org/licenses/by/4.0/", credits);
    }
}
