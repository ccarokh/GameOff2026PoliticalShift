using NUnit.Framework;
using PoliticalShift.Counting;
using TMPro;
using UnityEditor;
using UnityEngine;

/**
 * World texts are covered by what stands in front of them (#3565): the numbers on the ballot
 * boxes in the counting room were legacy TextMeshes, whose built-in font material is drawn over
 * everything - through a counting helper standing in front. They are TextMeshPro now, depth
 * tested like the signs; and no prefab of the rooms or the world has a legacy TextMesh left.
 */
public class UrnNumberTests
{
    private static readonly string[] Prefabs =
    {
        "Assets/Game/Prefabs/Rooms/Room_Corridor.prefab", "Assets/Game/Prefabs/Rooms/Room_Voting.prefab",
        "Assets/Game/Prefabs/Rooms/Room_Management.prefab", "Assets/Game/Prefabs/Rooms/Room_Counting.prefab",
        "Assets/Game/Prefabs/Rooms/Room_GuardRoom.prefab", "Assets/Game/Prefabs/Rooms/Shell.prefab",
        "Assets/Game/Prefabs/World/Exterior.prefab", "Assets/Game/Prefabs/World/Environment.prefab",
    };

    private const string SettingsPath = "Assets/Game/Settings/CountingSettings.asset";
    private const string FontPath = "Assets/Game/Art/Fonts/WorldText SDF.asset";

    private GameObject m_Box;
    private TMP_FontAsset m_Font;

    [SetUp]
    public void SetUp()
    {
        m_Box = new GameObject("UrnNumberTests Box");
        var settings = AssetDatabase.LoadAssetAtPath<CountingSettings>(SettingsPath);
        Assert.IsNotNull(settings, SettingsPath);
        m_Font = settings.NumberFont;
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(m_Box);
    }

    [Test]
    public void UrnNumber_IsTextMeshPro_NotALegacyTextMesh()
    {
        TextMeshPro label = CountingCentre.CreateNumberLabel(m_Box.transform, 12, m_Font);

        Assert.AreEqual("12", label.text);
        Assert.IsNull(m_Box.GetComponentInChildren<TextMesh>(true), "a legacy TextMesh is drawn over everything");
        Assert.AreEqual(FontPath, AssetDatabase.GetAssetPath(m_Font), "the static world font of the signs");
        Assert.AreSame(m_Font, label.font);
        Assert.AreEqual(m_Box.transform, label.transform.parent);
        Assert.Less(label.transform.localPosition.z, -0.17f, "on the front of the box, just off its face");
    }

    [Test]
    public void UrnNumber_IsDepthTested()
    {
        TextMeshPro label = CountingCentre.CreateNumberLabel(m_Box.transform, 3, m_Font);
        Material material = label.fontSharedMaterial;

        Assert.IsNotNull(material);
        StringAssert.StartsWith("TextMeshPro/", material.shader.name);
        StringAssert.DoesNotContain("Overlay", material.shader.name, "the overlay shaders skip the depth test");
        Assert.AreNotEqual("GUI/Text Shader", material.shader.name);
    }

    [Test]
    public void NoLegacyTextMesh_InTheRoomsAndTheWorld()
    {
        foreach (string path in Prefabs)
        {
            var root = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Assert.IsNotNull(root, path);
            Assert.IsEmpty(root.GetComponentsInChildren<TextMesh>(true), path);
        }
    }

    [Test]
    public void WorldTextMaterials_AreNoOverlays()
    {
        foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets/Game/Art/Fonts", "Assets/TextMesh Pro/Resources" }))
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
            StringAssert.DoesNotContain("Overlay", material.shader.name, material.name);
        }
    }
}
