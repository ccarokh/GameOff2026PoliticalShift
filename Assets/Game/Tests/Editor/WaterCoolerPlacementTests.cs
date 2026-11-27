using System.Linq;
using NUnit.Framework;
using PoliticalShift.Tools;
using UnityEditor;
using UnityEngine;

/**
 * Where the water pistol is refilled (#3548): a WaterCooler in the corridor by the voter queue
 * and one in the management room by the dressing mirror, both in their room prefab, lit by the
 * lamps of that room only (#3555) and solid, so the NavMesh goes round them.
 */
public class WaterCoolerPlacementTests
{
    private const string CoolerPrefab = "Assets/Game/Prefabs/Common/WaterCooler.prefab";

    [TestCase("Assets/Game/Prefabs/Rooms/Room_Corridor.prefab", 1)]
    [TestCase("Assets/Game/Prefabs/Rooms/Room_Management.prefab", 3)]
    public void Room_HasAWaterCooler_OnItsOwnLightLayer(string roomPrefab, int layer)
    {
        var room = AssetDatabase.LoadAssetAtPath<GameObject>(roomPrefab);
        WaterRefill[] coolers = room.GetComponentsInChildren<WaterRefill>(true);
        Assert.AreEqual(1, coolers.Length, roomPrefab);

        GameObject cooler = coolers[0].gameObject;
        Assert.AreEqual(CoolerPrefab, PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(cooler));
        Assert.AreEqual(0f, cooler.transform.position.y, 1e-3f, "stands on the floor");
        Assert.IsNotNull(cooler.GetComponent<BoxCollider>(), "solid: the NavMesh is built from the colliders");
        foreach (Renderer renderer in cooler.GetComponentsInChildren<Renderer>(true))
        {
            Assert.AreEqual(1u << layer, renderer.renderingLayerMask, $"{roomPrefab}: {renderer.name}");
        }
    }
}
