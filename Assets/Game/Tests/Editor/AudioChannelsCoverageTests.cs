using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

/**
 * In the browser the sources skip the mixer, so a sound is only as loud as the sliders say
 * if its source scales itself (AudioChannels, #3616). The street outside came after that and
 * went on playing with every slider at 0. Every runtime script that makes or plays an
 * AudioSource has to ask for its channel's factor - directly, through SfxOcclusion.Apply or
 * through a GibberishSpeaker's VolumeScale - and every one that makes a speaker sets that.
 */
public class AudioChannelsCoverageTests
{
    private static readonly string[] s_Roots = { "Game/Scripts", "Components", "MainMenu", "PauseMenu" };

    private static readonly Regex s_PlaysASource = new(@"AddComponent<AudioSource>|PlayOneShot\(|(?<!Sfx)\.Play\(");

    private static readonly Regex s_AsksTheSliders = new(@"AudioChannels\.SourceFactor|SfxOcclusion\.Apply|VolumeScale");

    private static IEnumerable<string> RuntimeScripts()
    {
        foreach (string root in s_Roots)
        {
            string folder = Path.Combine(Application.dataPath, root);
            if (!Directory.Exists(folder))
            {
                continue;
            }

            foreach (string path in Directory.EnumerateFiles(folder, "*.cs", SearchOption.AllDirectories))
            {
                string unix = path.Replace('\\', '/');
                if (!unix.Contains("/Editor/") && !unix.Contains("/Tests/"))
                {
                    yield return unix;
                }
            }
        }
    }

    [Test]
    public void EveryScriptPlayingASource_ScalesItByTheSliders()
    {
        List<string> scripts = RuntimeScripts().ToList();
        Assert.Greater(scripts.Count, 50, "the scripts were found");

        var missing = new List<string>();
        int playing = 0;
        foreach (string path in scripts)
        {
            string text = File.ReadAllText(path);
            if (!text.Contains("AudioSource") || !s_PlaysASource.IsMatch(text))
            {
                continue;
            }

            playing++;
            if (!s_AsksTheSliders.IsMatch(text))
            {
                missing.Add(path.Substring(path.IndexOf("Assets/")));
            }
        }

        Assert.Greater(playing, 8, "the scripts with sources were found");
        Assert.IsEmpty(missing, "these play a source without the sliders' factor: " + string.Join(", ", missing));
    }

    [Test]
    public void EverySpeaker_GetsAVolumeScale()
    {
        var missing = new List<string>();
        foreach (string path in RuntimeScripts())
        {
            string text = File.ReadAllText(path);
            if (text.Contains("AddComponent<GibberishSpeaker>") && !text.Contains("VolumeScale"))
            {
                missing.Add(path.Substring(path.IndexOf("Assets/")));
            }
        }

        Assert.IsEmpty(missing, "these make a speaker without the sliders' factor: " + string.Join(", ", missing));
    }

    [Test]
    public void TheStreet_FollowsTheEffectsSlider()
    {
        string text = File.ReadAllText(Path.Combine(Application.dataPath, "Game/Scripts/Sounds/StreetAmbience.cs"));
        StringAssert.Contains("AudioChannels.SourceFactor(Settings.AudioChannel.Sfx)", text);
    }
}
