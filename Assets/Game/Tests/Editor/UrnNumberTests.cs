using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/**
 * World texts are covered by what stands in front of them (#3565): the numbers on the ballot
 * boxes in the counting room were legacy TextMeshes, whose built-in font material is drawn over
 * everything - through a counting helper standing in front. The boxes carry no number at all
 * any more (#3691); what stays is the rule for every world text: no prefab of the rooms or the
 * world has a legacy TextMesh, and no world font draws over everything.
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
