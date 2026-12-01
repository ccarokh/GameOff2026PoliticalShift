using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PoliticalShift.Sounds;
using UnityEngine;

/**
 * #3646: the main menu was silent in the browser. The music starts when the game loads, before
 * the first click or key - the browser lets the audio wait, Unity keeps the start waiting too.
 * Moving a waiting clip (setting AudioSource.time after Play) stopped it for good: the source
 * still said it played, at 0:00, and nothing restarted it. A clip's place is set before Play,
 * never after it - in the music, in the street and anywhere else.
 */
public class MusicStartTests
{
    private static readonly string[] CodeFolders = { "Assets/Game/Scripts", "Assets/Components", "Assets/MainMenu/Scripts" };

    private readonly List<Object> m_Owned = new();

    [TearDown]
    public void TearDown()
    {
        foreach (Object owned in m_Owned)
        {
            Object.DestroyImmediate(owned);
        }

        m_Owned.Clear();
    }

    [Test]
    public void NoSource_IsMovedAfterItWasStarted()
    {
        // "source.Play(); source.time = ..." - also with lines in between, up to the next blank line.
        var movedAfterPlay = new Regex(@"(\w+)\.Play\(\);(?:[^\n]*\n(?!\s*\n)){0,4}?[^\n]*\b\1\.(time|timeSamples)\s*=", RegexOptions.Multiline);
        var problems = new List<string>();
        foreach (string folder in CodeFolders)
        {
            foreach (string file in Directory.GetFiles(folder, "*.cs", SearchOption.AllDirectories))
            {
                if (file.Replace('\\', '/').Contains("/Tests/"))
                {
                    continue;
                }

                string text = File.ReadAllText(file);
                foreach (Match match in movedAfterPlay.Matches(text))
                {
                    int line = text.Take(match.Index).Count(c => c == '\n') + 1;
                    problems.Add($"{file}:{line}: {match.Groups[1].Value}.{match.Groups[2].Value} is set after {match.Groups[1].Value}.Play()");
                }
            }
        }

        Assert.IsEmpty(problems, string.Join("\n", problems));
    }

    [Test]
    public void TheMusicAndTheStreet_StartTheirClipsThroughStartClip()
    {
        string music = File.ReadAllText("Assets/Game/Scripts/Sounds/Music.cs");
        Assert.AreEqual(1, Regex.Matches(music, @"\.Play\(\)").Count, "one Play in the music: the one in StartClip");
        int place = music.IndexOf("source.time = StartTime(", System.StringComparison.Ordinal);
        int play = music.IndexOf("source.Play();", System.StringComparison.Ordinal);
        Assert.Greater(place, 0);
        Assert.Greater(play, place, "the place first, then Play");
        StringAssert.Contains("StartClip(source, clip, time);", music);

        string street = File.ReadAllText("Assets/Game/Scripts/Sounds/StreetAmbience.cs");
        StringAssert.Contains("Music.StartClip(source,", street);
        Assert.IsFalse(Regex.IsMatch(street, @"\.Play\(\)"), "the street plays only through StartClip");
    }

    [Test]
    public void StartClip_PlaysTheClip_FromThePlaceAskedFor()
    {
        var holder = new GameObject("Music Start (#3646 test)");
        m_Owned.Add(holder);
        AudioSource source = holder.AddComponent<AudioSource>();
        AudioClip clip = AudioClip.Create("Five Seconds", 44100 * 5, 1, 44100, false);
        m_Owned.Add(clip);

        Music.StartClip(source, clip, 2f);
        Assert.AreSame(clip, source.clip);
        Assert.AreEqual(2f, source.time, 0.05f, "it starts where it was asked to");

        Music.StartClip(source, clip, 0f);
        Assert.AreEqual(0f, source.time, 0.05f, "a new start begins at the start, not where the last one was");
        source.Stop();
    }

    [Test]
    public void StartTime_StaysInsideTheClip()
    {
        Assert.AreEqual(0f, Music.StartTime(-3f, 90f), 1e-4f);
        Assert.AreEqual(41.5f, Music.StartTime(41.5f, 90f), 1e-4f);
        Assert.AreEqual(89.9f, Music.StartTime(120f, 90f), 1e-4f, "short of its very end");
        Assert.AreEqual(0f, Music.StartTime(5f, 0f), 1e-4f, "no clip, no place");
    }
}
