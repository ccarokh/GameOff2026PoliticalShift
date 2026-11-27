using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/**
 * Light per room (#3555): every lamp lights only the room it hangs in (URP rendering layers),
 * outdoor lights only the outside, sun and moon everything. Room geometry carries the layer of
 * its room and not Default, so no lamp of another room reaches it through a wall; things that
 * are made at runtime (voters, the player) keep Default and are lit by every lamp as before.
 * The WebGL renderer uses Forward+, so a big surface (the corridor ceiling with six lamps)
 * no longer drops lamps once more than four reach it.
 */
public class GameSceneLightLayerTests
{
    private const int Default = 0, Corridor = 1, Voting = 2, Management = 3, Counting = 4, GuardRoom = 5, Outside = 6;

    private static readonly (string Prefab, int Layer)[] Rooms =
    {
        ("Assets/Game/Prefabs/Rooms/Room_Corridor.prefab", Corridor),
        ("Assets/Game/Prefabs/Rooms/Room_Voting.prefab", Voting),
        ("Assets/Game/Prefabs/Rooms/Room_Management.prefab", Management),
        ("Assets/Game/Prefabs/Rooms/Room_Counting.prefab", Counting),
        ("Assets/Game/Prefabs/Rooms/Room_GuardRoom.prefab", GuardRoom),
    };

    [Test]
    public void RenderingLayers_AreNamedAfterTheRooms()
    {
        string[] names = RenderingLayerMask.GetDefinedRenderingLayerNames();
        CollectionAssert.IsSubsetOf(new[] { "Default", "Corridor", "VotingRoom", "Management", "CountingRoom", "GuardRoom", "Outside" }, names);
        Assert.AreEqual(Corridor, RenderingLayerMask.NameToRenderingLayer("Corridor"));
        Assert.AreEqual(Outside, RenderingLayerMask.NameToRenderingLayer("Outside"));
    }

    [Test]
    public void RoomGeometry_IsNotOnTheDefaultLayer()
    {
        foreach ((string path, int layer) in Rooms.Append(("Assets/Game/Prefabs/Rooms/Shell.prefab", -1)))
        {
            var root = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                Assert.AreEqual(0u, renderer.renderingLayerMask & (1u << Default), $"{path}: {renderer.name} is on Default, every lamp would reach it");
                Assert.AreNotEqual(0u, renderer.renderingLayerMask, $"{path}: {renderer.name} has no layer, no lamp would light it");
            }
        }
    }

    [Test]
    public void MostOfARoom_IsOnItsOwnLayer()
    {
        foreach ((string path, int layer) in Rooms)
        {
            Renderer[] renderers = AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponentsInChildren<Renderer>(true);
            int own = renderers.Count(r => (r.renderingLayerMask & (1u << layer)) != 0);
            // The security room carries the cameras it watches the other rooms with.
            Assert.Greater(own, renderers.Length * 0.8f, $"{path}: only {own} of {renderers.Length} renderers on the room's layer");
        }
    }

    [Test]
    public void Lamps_LightTheirRoomOnly_SunAndMoonLightEverything()
    {
        var lighting = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Prefabs/World/Lighting.prefab");
        foreach (Light light in lighting.GetComponentsInChildren<Light>(true))
        {
            uint mask = (uint)light.GetComponent<UniversalAdditionalLightData>().renderingLayers;
            if (light.type == LightType.Directional)
            {
                Assert.AreEqual(0x7Fu, mask & 0x7Fu, $"{light.name} must light every layer");
                continue;
            }

            int rooms = Enumerable.Range(Corridor, Outside - Corridor + 1).Count(l => (mask & (1u << l)) != 0);
            Assert.AreEqual(1, rooms, $"{light.name} at {light.transform.position} lights {rooms} rooms");
            Assert.AreNotEqual(0u, mask & (1u << Default), $"{light.name} must still light the figures (Default)");
        }

        var exterior = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Prefabs/World/Exterior.prefab");
        foreach (Light light in exterior.GetComponentsInChildren<Light>(true))
        {
            var data = light.GetComponent<UniversalAdditionalLightData>();
            Assert.IsNotNull(data, light.name);
            Assert.AreEqual((1u << Outside) | (1u << Default), (uint)data.renderingLayers, $"{light.name} must light the outside only");
        }
    }

    [Test]
    public void WebGlRenderer_UsesForwardPlus()
    {
        var renderer = new SerializedObject(AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/Settings/Mobile_Renderer.asset"));
        Assert.AreEqual((int)RenderingMode.ForwardPlus, renderer.FindProperty("m_RenderingMode").intValue);
        Assert.IsTrue(AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/Mobile_RPAsset.asset").useRenderingLayers);
    }
}
