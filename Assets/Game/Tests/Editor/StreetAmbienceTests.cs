using NUnit.Framework;
using PoliticalShift.Sounds;
using UnityEditor;
using UnityEngine;

/**
 * #3595: the street outside - the team's own recording, two day takes by turns and a quieter one
 * in the evening, crossing over without a seam, heard through the walls indoors (as every sound
 * behind a wall, #3593), and imported small enough for WebGL.
 */
public class StreetAmbienceTests
{
    private const string ExteriorPath = "Assets/Game/Prefabs/World/Exterior.prefab";
    private const string ShellPath = "Assets/Game/Prefabs/Rooms/Shell.prefab";

    [Test]
    public void Crossing_BeginsAtTheTail_AndTakesCrossfadeSeconds()
    {
        Assert.AreEqual(50f, StreetAmbience.CrossAt(54f, 4f), 1e-4f);
        Assert.AreEqual(0f, StreetAmbience.CrossAt(3f, 4f), 1e-4f, "a clip shorter than the crossing hands over at once");
        Assert.AreEqual(0f, StreetAmbience.CrossProgress(50f, 50f, 4f), 1e-4f);
        Assert.AreEqual(0.5f, StreetAmbience.CrossProgress(52f, 50f, 4f), 1e-4f);
        Assert.AreEqual(1f, StreetAmbience.CrossProgress(54f, 50f, 4f), 1e-4f);
        Assert.AreEqual(0.25f, StreetAmbience.CrossProgress(21f, 20f, 4f), 1e-4f, "the evening comes mid-clip: crossing from there");
    }

    [Test]
    public void CrossWeights_KeepThePower_OfTwoDifferentTakes()
    {
        for (float p = 0f; p <= 1f; p += 0.1f)
        {
            float fadingIn = StreetAmbience.CrossWeight(p), fadingOut = StreetAmbience.CrossWeight(1f - p);
            Assert.AreEqual(1f, fadingIn * fadingIn + fadingOut * fadingOut, 1e-4f, $"at {p}");
        }

        Assert.AreEqual(0f, StreetAmbience.CrossWeight(0f), 1e-4f);
        Assert.AreEqual(1f, StreetAmbience.CrossWeight(1f), 1e-4f);
    }

    [Test]
    public void Indoors_ThroughTheWalls_LikeEverySound()
    {
        Assert.AreEqual(1f, StreetAmbience.IndoorFactor(0f), 1e-4f);
        Assert.AreEqual(SfxOcclusion.WallFactor, StreetAmbience.IndoorFactor(1f), 1e-4f);
        Assert.AreEqual(SfxOcclusion.OpenCutoff, StreetAmbience.IndoorCutoff(0f), 1f);
        Assert.AreEqual(SfxOcclusion.WallCutoff, StreetAmbience.IndoorCutoff(1f), 1f);
        float half = StreetAmbience.IndoorCutoff(0.5f);
        Assert.AreEqual(Mathf.Sqrt(SfxOcclusion.OpenCutoff * SfxOcclusion.WallCutoff), half, 1f, "half way in pitch, not in Hz");

        // Through a door: it glides, over IndoorSeconds.
        Assert.AreEqual(0.5f, StreetAmbience.GlideIndoors(0f, true, StreetAmbience.IndoorSeconds * 0.5f), 1e-4f);
        Assert.AreEqual(1f, StreetAmbience.GlideIndoors(0.9f, true, 1f), 1e-4f);
        Assert.AreEqual(0f, StreetAmbience.GlideIndoors(1f, false, StreetAmbience.IndoorSeconds), 1e-4f);
    }

    [Test]
    public void Evening_IsQuieter_ThanTheDay()
    {
        Assert.AreEqual(0.5f, StreetAmbience.LevelFor(false, 0.5f, 0.3f), 1e-4f);
        Assert.AreEqual(0.3f, StreetAmbience.LevelFor(true, 0.5f, 0.3f), 1e-4f);

        var ambience = AssetDatabase.LoadAssetAtPath<GameObject>(ExteriorPath).GetComponentInChildren<StreetAmbience>(true);
        var so = new SerializedObject(ambience);
        Assert.Less(so.FindProperty("m_EveningVolume").floatValue, so.FindProperty("m_DayVolume").floatValue);
    }

    [Test]
    public void Exterior_PlaysTheStreet_TwoDayTakesAndAnEveningOne()
    {
        var ambience = AssetDatabase.LoadAssetAtPath<GameObject>(ExteriorPath).GetComponentsInChildren<StreetAmbience>(true);
        Assert.AreEqual(1, ambience.Length, "one street ambience in the outside world");
        StreetAmbience street = ambience[0];
        Assert.AreEqual(2, street.DayClips.Length, "two day takes by turns: not the same 50 s over and over");
        Assert.AreEqual(1, street.EveningClips.Length);
        Assert.Greater(street.Crossfade, 1f);

        foreach (AudioClip clip in street.DayClips)
            AssertClip(clip, street.Crossfade);
        foreach (AudioClip clip in street.EveningClips)
            AssertClip(clip, street.Crossfade);
        Assert.AreNotEqual(street.DayClips[0], street.DayClips[1]);
    }

    private static void AssertClip(AudioClip clip, float crossfade)
    {
        Assert.IsNotNull(clip);
        string path = AssetDatabase.GetAssetPath(clip);
        StringAssert.StartsWith("Assets/Game/Audio/Ambience/", path);
        Assert.Greater(clip.length, 30f + crossfade, $"{path}: a loop of at least half a minute plus its tail");
        Assert.Less(clip.length, 90f, $"{path}: short enough for WebGL");
        Assert.AreEqual(2, clip.channels, $"{path}: wide - two different stretches left and right");

        var importer = (AudioImporter)AssetImporter.GetAtPath(path);
        Assert.AreEqual(AudioClipLoadType.CompressedInMemory, importer.defaultSampleSettings.loadType, $"{path}: not decompressed into memory");
        Assert.AreEqual(AudioCompressionFormat.Vorbis, importer.defaultSampleSettings.compressionFormat, path);
        Assert.IsFalse(new SerializedObject(importer).FindProperty("m_Normalize").boolValue, $"{path}: the takes keep their matched loudness");
    }

    [Test]
    public void Shell_MarksTheFloorsOfTheBuilding()
    {
        var shell = AssetDatabase.LoadAssetAtPath<GameObject>(ShellPath);
        IndoorFloors[] floors = shell.GetComponentsInChildren<IndoorFloors>(true);
        Assert.AreEqual(1, floors.Length);
        Collider[] colliders = floors[0].GetComponentsInChildren<Collider>(true);
        Assert.GreaterOrEqual(colliders.Length, 5, "the floor of every room");
        foreach (Collider floor in colliders)
            Assert.IsFalse(floor.isTrigger, floor.name);

        var exterior = AssetDatabase.LoadAssetAtPath<GameObject>(ExteriorPath);
        Assert.AreEqual(0, exterior.GetComponentsInChildren<IndoorFloors>(true).Length, "outside - the courtyard too - is not indoors");
    }

    [Test]
    public void IndoorFloors_Below_OnlyAboveAFloorOfTheBuilding()
    {
        var root = new GameObject("Floors (#3595 test)");
        root.AddComponent<IndoorFloors>();
        var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        floor.transform.SetParent(root.transform, false);
        floor.transform.localScale = new Vector3(4f, 0.1f, 4f);
        floor.transform.position = new Vector3(500f, -0.05f, 500f);
        var table = GameObject.CreatePrimitive(PrimitiveType.Cube);
        table.transform.position = new Vector3(500f, 0.7f, 500f);
        var outside = GameObject.CreatePrimitive(PrimitiveType.Cube);
        outside.transform.localScale = new Vector3(4f, 0.1f, 4f);
        outside.transform.position = new Vector3(510f, -0.05f, 500f);
        try
        {
            Physics.SyncTransforms();
            Assert.IsTrue(IndoorFloors.Below(new Vector3(500f, 1.6f, 500f)), "above a table on the floor");
            Assert.IsTrue(IndoorFloors.Below(new Vector3(501.5f, 1.6f, 500f)));
            Assert.IsFalse(IndoorFloors.Below(new Vector3(510f, 1.6f, 500f)), "on other ground");
            Assert.IsFalse(IndoorFloors.Below(new Vector3(500f, 1.6f + IndoorFloors.Reach, 500f)), "far above it");
        }
        finally
        {
            Object.DestroyImmediate(root);
            Object.DestroyImmediate(table);
            Object.DestroyImmediate(outside);
        }
    }
}
