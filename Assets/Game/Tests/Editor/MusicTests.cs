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
        Assert.Greater(half - Music.DayLevel, 0.5f * (Music.MenuLevel - Music.DayLevel), "half a second after the menu: still on the way");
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
    /// In WebGL the music's sources carry master and music slider (#3616): at every place and
    /// with any SFX setting it sounds as on the desktop, where the mixer carries them.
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
            float browser = Music.SourceVolume(level, channel, 1f);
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

    // #3646: a track for each place - the menu, the day by turns, the night.
    private static readonly MusicTrack[] s_All = { Music.Elevator, Music.Presenterator, Music.AirportLounge, Music.SneakySnitch };

    [Test]
    public void EveryPlace_HasItsTracks_TheDayTwoByTurns()
    {
        Assert.AreEqual(MusicPlace.Menu, Music.PlaceFor(true, false));
        Assert.AreEqual(MusicPlace.Day, Music.PlaceFor(false, false));
        Assert.AreEqual(MusicPlace.Night, Music.PlaceFor(false, true));
        CollectionAssert.AreEqual(new[] { "Presenterator" }, Music.TracksFor(MusicPlace.Menu).Select(t => t.Title));
        CollectionAssert.AreEqual(new[] { "Local Forecast - Elevator", "Airport Lounge" }, Music.TracksFor(MusicPlace.Day).Select(t => t.Title));
        CollectionAssert.AreEqual(new[] { "Sneaky Snitch" }, Music.TracksFor(MusicPlace.Night).Select(t => t.Title));
        Assert.AreEqual(1, Music.NextTrack(0, 2));
        Assert.AreEqual(0, Music.NextTrack(1, 2), "and back again");
        Assert.AreEqual(0, Music.NextTrack(0, 1));
    }

    [Test]
    public void EveryTrack_IsInTheResources_AndRunsPastItsLoopAndItsChange()
    {
        foreach (MusicTrack track in s_All)
        {
            var clip = Resources.Load<AudioClip>(track.Resource);
            Assert.IsNotNull(clip, track.Title);
            Assert.AreEqual(2, clip.channels, track.Title);
            Assert.Less(track.LoopStart, track.LoopEnd - 30f, $"{track.Title}: a loop of half a minute at least");
            Assert.Greater(clip.length, track.LoopEnd + Music.Crossfade * 0.5f, $"{track.Title}: the crossing needs the tune past the loop's end");
            Assert.GreaterOrEqual(clip.length, Music.ChangeAt(track, clip.length) + Music.ChangeSeconds, $"{track.Title}: the change ends before the clip");
            Assert.Less(clip.length, 180f, $"{track.Title}: cut short for the build");
            Assert.That(track.Gain, Is.InRange(0.3f, 1f), $"{track.Title}: evened out, never boosted past the loudest");
            Assert.AreEqual(track.LoopStart, Music.Wrapped(track.LoopEnd, track), 1e-4f, track.Title);

            var importer = (AudioImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(clip));
            Assert.AreEqual(AudioClipLoadType.CompressedInMemory, importer.defaultSampleSettings.loadType, track.Title);
            Assert.AreEqual(AudioCompressionFormat.Vorbis, importer.defaultSampleSettings.compressionFormat, track.Title);
            Assert.LessOrEqual(importer.defaultSampleSettings.quality, 0.5f, $"{track.Title}: the build size");
            Assert.IsTrue(importer.loadInBackground, track.Title);
        }
    }

    [Test]
    public void ADifferentTune_ComesIn_AtEqualPower()
    {
        for (float p = 0f; p <= 1f; p += 0.25f)
        {
            float a = Music.ChangeWeight(1f - p), b = Music.ChangeWeight(p);
            Assert.AreEqual(1f, a * a + b * b, 1e-4f, $"at {p}: two different tunes keep the loudness");
        }

        Assert.AreEqual(0.5f * 0.5f * 0.53f, Music.SourceVolume(0.5f, 1f, 1f, 0.53f), 1e-5f, "the track's gain on top");
    }

    [Test]
    public void TheCredits_NameEveryTrack_AsTheAuthorAsks()
    {
        string credits = File.ReadAllText(Path.Combine(Application.dataPath, "..", "CREDITS.md"));
        foreach (MusicTrack track in s_All)
        {
            StringAssert.Contains($"\"{track.Title}\" Kevin MacLeod (incompetech.com)", credits, track.Title);
        }

        StringAssert.Contains("http://creativecommons.org/licenses/by/4.0/", credits);
    }

    // #3662: the watch on the start - a track that stands is started again, but only when it may play.
    [Test]
    public void TheWatch_FindsATrackThatStands()
    {
        float seconds = MusicWatch.Seconds;
        Assert.IsTrue(MusicWatch.Stuck(true, true, true, 0f, 0f, seconds), "says it plays, at 0:00, for good");
        Assert.IsTrue(MusicWatch.Stuck(true, true, false, 0f, 0f, seconds), "doesn't play at all");
        Assert.IsTrue(MusicWatch.Stuck(true, true, true, 3f, 3.2f, seconds), "hardly moves");
        Assert.IsFalse(MusicWatch.Stuck(true, true, true, 3f, 3f + seconds, seconds), "runs");
        Assert.IsFalse(MusicWatch.Stuck(false, true, true, 0f, 0f, seconds), "the browser lets nothing play before the first click or key: no touching it then");
        Assert.IsFalse(MusicWatch.Stuck(true, false, true, 0f, 0f, seconds), "the clip still loads");
        Assert.IsFalse(MusicWatch.Stuck(true, true, true, 0f, 0f, seconds * 0.5f), "not looked long enough");
    }

    [Test]
    public void TheWatch_LooksAfterTheFirstPress_TheLoad_AndTheReturn()
    {
        string text = File.ReadAllText("Assets/Game/Scripts/Sounds/Music.cs");
        StringAssert.Contains("InputSystem.onAnyButtonPress.CallOnce", text, "after the first click or key");
        StringAssert.Contains("load == AudioDataLoadState.Loaded && m_LoadState != AudioDataLoadState.Loaded", text, "after the clip has loaded");
        StringAssert.Contains("private void OnApplicationFocus(bool focus)", text, "after the window is back");
        StringAssert.Contains("CheckWatch(current);", text, "looked at every frame");
        StringAssert.Contains("Application.platform != RuntimePlatform.WebGLPlayer || m_Pressed", text, "in the browser only after the first click or key");
    }
}
