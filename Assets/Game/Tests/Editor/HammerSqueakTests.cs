using System.Linq;
using NUnit.Framework;
using PoliticalShift.Tools;
using UnityEditor;
using UnityEngine;

/**
 * The squeaky hammer squeaks (#3569): every hit on a voter or a guard plays exactly one of the
 * six squeaks of the team's own recording, never the same twice in a row, a little higher or
 * lower each time; a swing into thin air plays none. The clips are mono and decompressed on
 * load (short clips, WebGL).
 */
public class HammerSqueakTests
{
    [SetUp]
    public void SetUp()
    {
        HammerSqueak.ResetLast();
    }

    [Test]
    public void OnlyAHitSqueaks()
    {
        Assert.IsTrue(HammerSqueak.Squeaks(true, false), "a voter");
        Assert.IsTrue(HammerSqueak.Squeaks(false, true), "a guard");
        Assert.IsFalse(HammerSqueak.Squeaks(false, false), "thin air");
    }

    [Test]
    public void NextIndex_NeverTheSameTwiceInARow_AndAllSixCome()
    {
        var random = new System.Random(3569);
        int previous = -1;
        var counts = new int[6];
        for (int i = 0; i < 6000; i++)
        {
            int next = HammerSqueak.NextIndex(6, previous, random.NextDouble());
            Assert.That(next, Is.InRange(0, 5));
            Assert.AreNotEqual(previous, next, $"squeak {i}");
            counts[next]++;
            previous = next;
        }

        Assert.IsTrue(counts.All(c => c > 800), "evenly: " + string.Join(",", counts));
        Assert.AreEqual(-1, HammerSqueak.NextIndex(0, -1, 0.5), "no clips");
        Assert.AreEqual(0, HammerSqueak.NextIndex(1, 0, 0.5), "one clip: that one");
        Assert.AreEqual(5, HammerSqueak.NextIndex(6, -1, 1.0), "roll 1 stays in range");
    }

    [Test]
    public void Pitch_VariesByUpToEightPercent()
    {
        Assert.AreEqual(1f - HammerSqueak.PitchVariation, HammerSqueak.Pitch(0.0), 1e-5f);
        Assert.AreEqual(1f, HammerSqueak.Pitch(0.5), 1e-5f);
        Assert.AreEqual(1f + HammerSqueak.PitchVariation, HammerSqueak.Pitch(1.0), 1e-5f);
        Assert.That(HammerSqueak.PitchVariation, Is.InRange(0.05f, 0.1f));
    }

    [Test]
    public void Play_ExactlyOneSqueak_WithAClip_AtThePoint()
    {
        int squeaks = 0;
        int last = -1;
        Vector3 at = Vector3.zero;
        void OnSqueak(int index, float pitch, Vector3 point)
        {
            squeaks++;
            Assert.AreNotEqual(last, index);
            last = index;
            at = point;
        }

        HammerSqueak.Squeaked += OnSqueak;
        try
        {
            Assert.IsTrue(HammerSqueak.Play(new Vector3(1f, 2f, 3f)));
            Assert.AreEqual(1, squeaks, "one hit, one squeak");
            Assert.AreEqual(new Vector3(1f, 2f, 3f), at);
            for (int i = 0; i < 20; i++)
                HammerSqueak.Play(Vector3.zero);
            Assert.AreEqual(21, squeaks);
        }
        finally
        {
            HammerSqueak.Squeaked -= OnSqueak;
        }
    }

    [Test]
    public void TheSixSqueaks_AreInToolModels_MonoAndDecompressedOnLoad()
    {
        var models = AssetDatabase.LoadAssetAtPath<ToolModels>("Assets/Config/Tools/Resources/ToolModels.asset");
        Assert.IsNotNull(models);
        Assert.AreEqual(6, models.HammerSqueaks.Length);
        for (int i = 0; i < 6; i++)
        {
            AudioClip clip = models.HammerSqueaks[i];
            Assert.IsNotNull(clip, $"squeak {i + 1}");
            string path = AssetDatabase.GetAssetPath(clip);
            Assert.AreEqual($"Assets/Game/Audio/SFX/Hammer/Hammer_Squeak_{i + 1}.wav", path);
            Assert.That(clip.length, Is.InRange(0.1f, 0.5f), path);

            var importer = (AudioImporter)AssetImporter.GetAtPath(path);
            Assert.IsTrue(importer.forceToMono, path);
            Assert.AreEqual(AudioClipLoadType.DecompressOnLoad, importer.defaultSampleSettings.loadType, path);
        }
    }
}
