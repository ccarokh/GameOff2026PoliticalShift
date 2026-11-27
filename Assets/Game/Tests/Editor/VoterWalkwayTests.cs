using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PoliticalShift.Voters;
using Unity.AI.Navigation;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/**
 * #3587: every way the voters walk in the GameScene - from the street to the queue, from the
 * queue into every booth, from every booth out and home, moving up in the queues - has room for
 * the widest body along the line their agent really takes (VoterWalkwayCheck), with the swing
 * doors open as they stand when someone walks through. And at the VOTING door the voters first
 * walk straight into the room, past the open leaves, before they turn off to their booth.
 */
public class VoterWalkwayTests
{
    private const string ScenePath = "Assets/Game/Scenes/GameScene.unity";

    private Scene m_Scene;
    private VoterSpawner m_Spawner;
    private VoterRoute m_Route;
    private VoterWalkwayCheck.OpenLeaves m_Leaves;
    private float m_Radius;

    [OneTimeSetUp]
    public void OpenScene()
    {
        m_Scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
        m_Spawner = m_Scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<VoterSpawner>(true)).Single();
        m_Route = m_Scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<VoterRoute>(true)).Single();
        m_Radius = VoterWalkwayCheck.WidestBodyRadius(m_Spawner);
        VoterWalkwayCheck.BuildNavMesh(m_Spawner);
        m_Leaves = VoterWalkwayCheck.BuildOpenLeaves();
        Physics.SyncTransforms();
    }

    [OneTimeTearDown]
    public void CloseScene()
    {
        m_Leaves?.Dispose();
        if (m_Spawner != null)
        {
            m_Spawner.GetComponent<NavMeshSurface>().RemoveData();
        }

        if (m_Scene.IsValid() && SceneManager.sceneCount > 1)
        {
            EditorSceneManager.CloseScene(m_Scene, true);
        }
    }

    [Test]
    public void EveryWalk_HasRoomForTheWidestBody()
    {
        Assert.Greater(m_Radius, 0.3f, "the widest voter of the spawner");
        var tooNarrow = new List<string>();
        foreach (VoterWalkwayCheck.Walk walk in VoterWalkwayCheck.Walks(m_Spawner, m_Route))
        {
            VoterWalkwayCheck.Narrowest narrowest = VoterWalkwayCheck.Measure(walk, m_Radius + 0.15f, m_Leaves);
            if (narrowest.Clearance + 0.0001f < m_Radius)
            {
                tooNarrow.Add(VoterWalkwayCheck.Describe(narrowest, m_Radius));
            }
        }

        Assert.IsEmpty(tooNarrow, "move or add waypoints (VoterRoute) so the widest body keeps clear:\n" + string.Join("\n", tooNarrow));
    }

    [Test]
    public void TheWalks_CoverEveryRouteAndEveryBooth()
    {
        List<VoterWalkwayCheck.Walk> walks = VoterWalkwayCheck.Walks(m_Spawner, m_Route);
        int booths = Object.FindObjectsByType<VotingBooth>(FindObjectsSortMode.None).Length;
        Assert.Greater(booths, 0);
        Assert.AreEqual(m_Spawner.StreetEnds.Count, walks.Count(w => w.Name.StartsWith("in from")), "in from every street end");
        Assert.AreEqual(booths, walks.Count(w => w.Name.StartsWith("queue -> ")), "from the queue into every booth");
        Assert.AreEqual(booths * m_Spawner.StreetEnds.Count, walks.Count(w => w.Name.Contains(" -> out to ")), "from every booth home to every end");
        Assert.IsTrue(walks.Any(w => w.Name.StartsWith("queue ") && !w.Name.StartsWith("queue -> ")), "moving up in the queue");
        Assert.IsTrue(walks.Any(w => w.Name.StartsWith("outside ")), "moving up outside the door");
    }

    [Test]
    public void AWayThroughAnOpenLeaf_IsCaught()
    {
        // Across the doorway just inside the VOTING door and off to the left, through its open
        // left leaf - the corner the voters used to cut on their way to a booth.
        Doors.Door door = VotingDoor();
        var walk = new VoterWalkwayCheck.Walk { Name = "through the leaf" };
        walk.Points.Add(door.transform.TransformPoint(new Vector3(0.5f, 0f, 0.7f)));
        walk.Points.Add(door.transform.TransformPoint(new Vector3(-1.6f, 0f, 0.7f)));

        VoterWalkwayCheck.Narrowest narrowest = VoterWalkwayCheck.Measure(walk, m_Radius + 0.15f, m_Leaves);

        Assert.Less(narrowest.Clearance, m_Radius, VoterWalkwayCheck.Describe(narrowest, m_Radius));
        StringAssert.Contains("open in", narrowest.Collider);
    }

    [Test]
    public void VotingDoor_StraightIntoTheRoom_InOnTheLeftOutOnTheRight()
    {
        Doors.Door door = VotingDoor();
        // Past the open leaves (0.94 m) with the widest body, then the waypoint switch distance.
        float pastTheLeaves = 0.94f + m_Radius + VoterNpc.WaypointReach;
        List<Vector3> into = m_Route.QueueToVoting.Select(p => door.transform.InverseTransformPoint(p)).ToList();
        List<Vector3> outOf = m_Route.VotingToExit.Select(p => door.transform.InverseTransformPoint(p)).ToList();

        Assert.GreaterOrEqual(into[into.Count - 1].z, pastTheLeaves, "the way in ends far enough inside: straight in, then to the booth");
        Assert.GreaterOrEqual(outOf[0].z, pastTheLeaves, "the way out starts as far inside: the leaves stay out of it");
        Assert.IsTrue(into.Where(p => Mathf.Abs(p.z) < pastTheLeaves).All(p => p.x < 0f), "in through the left half");
        Assert.IsTrue(outOf.Where(p => Mathf.Abs(p.z) < pastTheLeaves).All(p => p.x > 0f), "out through the right half");
    }

    private Doors.Door VotingDoor()
    {
        Doors.Door door = m_Scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Doors.Door>(true)).FirstOrDefault(d => d.name == "Door_Voting");
        Assert.IsNotNull(door, "Door_Voting");
        return door;
    }
}
