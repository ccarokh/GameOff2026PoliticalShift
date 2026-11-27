using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PoliticalShift.Voters;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/**
 * #3563: voters come and go along the sidewalk in front of the school, out of sight of the
 * building - from both ends - and walk through the gate and along the entrance path to the
 * door (north half in, south half out). The far stretches of the sidewalk get ground for the
 * NavMesh that the player never stands on. Whoever finds no place at the gate lines up on
 * the sidewalk in front of it. Checked in the GameScene's markers.
 */
public class VoterStreetTests
{
    private const string ScenePath = "Assets/Game/Scenes/GameScene.unity";

    // The gate between the brick pillars (Exterior/West/Forecourt/Gate) and the entrance door.
    private static readonly Vector3 Gate = new(-14.3f, 0f, 14.5f);
    private const float GateHalfWidth = 2.6f;
    private const float DoorX = 0f;

    // The street lamps on the sidewalk south of the gate, and where the railway crosses it.
    private static readonly float[] StreetLampsZ = { 2f, -18f };
    private const float RailwayZ = -26f;

    // Rendered from every window and the entrance door (#3563): nothing of a voter shows
    // north of z 120 or south of z -180 on the sidewalk.
    private const float HiddenNorth = 120f;
    private const float HiddenSouth = -180f;

    private Scene m_Scene;
    private VoterSpawner m_Spawner;
    private VoterRoute m_Route;

    [OneTimeSetUp]
    public void OpenScene()
    {
        m_Scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
        m_Spawner = m_Scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<VoterSpawner>(true)).Single();
        m_Route = m_Scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<VoterRoute>(true)).Single();
    }

    [OneTimeTearDown]
    public void CloseScene()
    {
        if (m_Scene.IsValid() && SceneManager.sceneCount > 1)
        {
            EditorSceneManager.CloseScene(m_Scene, true);
        }
    }

    [Test]
    public void StreetEnds_AtBothEndsOfTheSidewalk_OutOfSight()
    {
        Assert.IsTrue(m_Spawner.UsesStreet);
        Assert.AreEqual(2, m_Spawner.StreetEnds.Count, "from the left and from the right");
        Assert.IsTrue(m_Spawner.StreetEnds.Any(e => e.position.z >= HiddenNorth), "one end far up the road");
        Assert.IsTrue(m_Spawner.StreetEnds.Any(e => e.position.z <= HiddenSouth), "one far down it");
        foreach (Transform end in m_Spawner.StreetEnds)
        {
            Assert.Less(end.position.x, Gate.x - 1f, $"{end.name} is on the sidewalk, outside the hedge");
            Assert.Greater(Vector3.Dot(end.forward, Gate - end.position), 0f, $"{end.name} faces the way to the gate");
        }
    }

    [Test]
    public void WayIn_FromTheSidewalk_ThroughTheGate_ToTheDoor()
    {
        IReadOnlyList<Vector3> way = m_Route.StreetToEntrance;
        Assert.GreaterOrEqual(way.Count, 3);
        Assert.Less(way[0].x, Gate.x - 1f, "starts on the sidewalk");
        Assert.Greater(way[way.Count - 1].x, DoorX - 2f, "ends at the entrance door");
        AssertThroughTheGate(way, "in");
        Assert.IsTrue(way.Skip(1).All(p => p.z > Gate.z), "the north half of the entrance path");
    }

    [Test]
    public void WayOut_FromTheDoor_ThroughTheGate_ToTheSidewalk()
    {
        IReadOnlyList<Vector3> way = m_Route.ExitOutside;
        Assert.Greater(way[0].x, DoorX - 2f, "starts at the entrance door");
        Assert.Less(way[way.Count - 1].x, Gate.x - 1f, "ends on the sidewalk");
        AssertThroughTheGate(way, "out");
        Assert.IsTrue(way.All(p => p.z < Gate.z), "the south half of the entrance path");
    }

    [Test]
    public void WayNorth_GoesRoundTheBusStop()
    {
        // The shelter, its pole and the figure waiting there fill the sidewalk at z 23-28.
        Transform north = m_Spawner.StreetEnds.First(e => e.position.z > Gate.z);
        List<Vector3> way = VoterSpawner.WayTo(north);
        way.Add(north.position);
        for (float z = 23f; z <= 28f; z += 0.25f)
        {
            Assert.Less(XAt(way, z), -17.2f, $"at z {z} along the kerb, clear of the bus stop");
        }
    }

    [Test]
    public void Walkway_GivesTheNavMeshGround_ButNotThePlayer()
    {
        Transform street = m_Spawner.StreetEnds[0].parent;
        BoxCollider walkway = street.GetComponentsInChildren<BoxCollider>(true).Single();
        Assert.IsFalse(walkway.isTrigger, "the NavMesh is built on solid colliders only");
        Assert.AreEqual(~0, walkway.excludeLayers.value, "nobody stands on it: the player can't walk off along it");
        Bounds bounds = walkway.bounds;
        foreach (Transform end in m_Spawner.StreetEnds)
        {
            Assert.IsTrue(bounds.min.z < end.position.z && end.position.z < bounds.max.z, $"{end.name} is on it");
            Assert.IsTrue(bounds.min.x < end.position.x && end.position.x < bounds.max.x, $"{end.name} is on it");
        }

        Assert.AreEqual(0f, bounds.max.y, 0.03f, "level with the ground");
    }

    [Test]
    public void StreetLine_OnTheSidewalk_FromTheGateDown()
    {
        var places = (Transform)new UnityEditor.SerializedObject(m_Spawner).FindProperty("m_StreetPlaces").objectReferenceValue;
        Assert.IsNotNull(places, "a line on the sidewalk for whoever finds no place at the gate");
        Assert.GreaterOrEqual(places.childCount, 30, "long enough for the ones on their way (ShouldSendWalker counts it)");
        Transform street = m_Spawner.StreetEnds[0].parent;
        Bounds sidewalk = street.GetComponentsInChildren<BoxCollider>(true).Single().bounds;

        float last = Gate.z;
        foreach (Transform place in places)
        {
            Vector3 p = place.position;
            Assert.Less(p.x, Gate.x - 0.5f, $"{place.name}: outside the hedge");
            Assert.IsTrue(sidewalk.center.x < p.x && p.x < sidewalk.max.x, $"{place.name}: on the sidewalk, on the hedge side");
            Assert.Less(p.z, last, $"{place.name}: behind the one before, away from the gate");
            Assert.IsTrue(StreetLampsZ.All(lamp => Mathf.Abs(p.z - lamp) >= 0.55f), $"{place.name}: not inside a street lamp");
            Assert.Greater(p.z, RailwayZ + 1f, $"{place.name}: before the railway");
            Assert.Greater(Vector3.Dot(place.forward, Gate - p), 0f, $"{place.name}: faces the gate");
            last = p.z;
        }

        Assert.Less(Gate.z - places.GetChild(0).position.z, 1.5f, "the front is right at the gate");
    }

    private static void AssertThroughTheGate(IReadOnlyList<Vector3> way, string name)
    {
        // Where the way crosses the hedge line, it is between the pillars.
        for (int i = 1; i < way.Count; i++)
        {
            Vector3 a = way[i - 1], b = way[i];
            if ((a.x - Gate.x) * (b.x - Gate.x) > 0f)
            {
                continue;
            }

            float t = Mathf.InverseLerp(a.x, b.x, Gate.x);
            float z = Mathf.Lerp(a.z, b.z, t);
            Assert.Less(Mathf.Abs(z - Gate.z), GateHalfWidth, $"{name}: through the gate, not the hedge");
            return;
        }

        Assert.Fail($"{name}: never passes the gate");
    }

    private static float XAt(List<Vector3> way, float z)
    {
        for (int i = 1; i < way.Count; i++)
        {
            if ((way[i - 1].z - z) * (way[i].z - z) <= 0f && way[i - 1].z != way[i].z)
            {
                return Mathf.Lerp(way[i - 1].x, way[i].x, Mathf.InverseLerp(way[i - 1].z, way[i].z, z));
            }
        }

        return float.NaN;
    }
}
