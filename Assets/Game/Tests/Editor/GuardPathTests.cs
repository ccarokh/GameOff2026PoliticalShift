using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PoliticalShift.Guard;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

/// <summary>
/// A guard walks over the NavMesh only (#3687): back to his post after a chase he walked straight
/// through a wall when the way didn't reach - and after every way, the last bit to the target.
/// </summary>
public class GuardPathTests
{
    private const string GameScenePath = "Assets/Game/Scenes/GameScene.unity";

    [Test]
    public void TheLastStep_OnlyAfterAWayThatReaches_AndShort()
    {
        Assert.IsTrue(GuardPathRules.TakesLastStep(true, 0.3f));
        Assert.IsFalse(GuardPathRules.TakesLastStep(false, 0.3f), "a way that only came near: no step on");
        Assert.IsFalse(GuardPathRules.TakesLastStep(true, 2f), "too far beyond the way's end");
    }

    [Test]
    public void SetAtHisPost_OnlyStuck_AndUnseen()
    {
        Assert.IsFalse(GuardPathRules.SetsHome(0.5f, false));
        Assert.IsFalse(GuardPathRules.SetsHome(5f, true), "never before the player's eyes");
        Assert.IsTrue(GuardPathRules.SetsHome(GuardPathRules.StuckSeconds, false));
    }

    private static bool IsWall(Collider collider)
    {
        for (Transform t = collider.transform; t != null; t = t.parent)
        {
            if (t.name.StartsWith("Wall"))
                return true;
        }

        return false;
    }

    private static List<string> WallsCrossed(Vector3 from, IReadOnlyList<Vector3> corners)
    {
        var crossed = new List<string>();
        Vector3 a = from;
        foreach (Vector3 b in corners)
        {
            Vector3 p = a + Vector3.up * 0.5f, q = b + Vector3.up * 0.5f;
            if ((q - p).sqrMagnitude > 1e-4f)
            {
                foreach (RaycastHit hit in Physics.RaycastAll(p, q - p, Vector3.Distance(p, q), ~0, QueryTriggerInteraction.Ignore))
                {
                    if (IsWall(hit.collider))
                        crossed.Add($"{a} -> {b} through {hit.collider.transform.parent?.name}/{hit.collider.name}");
                }
            }

            a = b;
        }

        return crossed;
    }

    [Test]
    public void FromEveryPost_ToEveryRoom_TheWayRunsRoundTheWalls()
    {
        Scene scene = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Additive);
        Unity.AI.Navigation.NavMeshSurface surface = null;
        try
        {
            Physics.SyncTransforms();

            // The level builds its NavMesh when it starts (VoterSpawner): here the same way.
            var spawner = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<PoliticalShift.Voters.VoterSpawner>(true)).First();
            surface = spawner.GetComponent<Unity.AI.Navigation.NavMeshSurface>();
            typeof(PoliticalShift.Voters.VoterSpawner).GetField("m_Surface", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(spawner, surface);
            spawner.BuildNavMesh();
            Assert.IsTrue(NavMesh.SamplePosition(spawner.transform.position, out _, 100f, NavMesh.AllAreas), "the scene's NavMesh is there");
            List<Vector3> posts = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<GuardPost>(true)).Select(g => g.transform.position).ToList();
            List<Vector3> rooms = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<VotingBooth>(true)).Select(b => b.VoterStandPosition).ToList();
            rooms.AddRange(scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<PoliticalShift.Counting.CountingTable>(true)).Select(t => t.transform.position + t.transform.forward));
            rooms.AddRange(scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<DressingMirror>(true)).Select(m => m.transform.position + m.transform.forward * 1.5f));
            Assert.Greater(posts.Count, 0, "guard posts");
            Assert.Greater(rooms.Count, 3, "places in several rooms");

            var problems = new List<string>();
            var corners = new List<Vector3>();
            int reached = 0;
            foreach (Vector3 post in posts)
            {
                foreach (Vector3 room in rooms)
                {
                    reached += GuardChaser.PlanPath(room, post, corners) ? 1 : 0;
                    problems.AddRange(WallsCrossed(room, corners));
                    reached += GuardChaser.PlanPath(post, room, corners) ? 1 : 0;
                    problems.AddRange(WallsCrossed(post, corners));
                }
            }

            Assert.Greater(reached, posts.Count * rooms.Count, "most ways reach");
            Assert.IsEmpty(problems, string.Join("\n", problems.Distinct().Take(20)));

            // A target the NavMesh doesn't reach (far outside, under the floor): no way straight at it.
            Vector3 nowhere = posts[0] + new Vector3(0f, -30f, 0f);
            Assert.IsFalse(GuardChaser.PlanPath(posts[0], nowhere, corners), "it doesn't reach");
            Assert.IsFalse(corners.Contains(nowhere), "and doesn't head straight for it");
        }
        finally
        {
            if (surface != null)
                surface.RemoveData();
            EditorSceneManager.CloseScene(scene, true);
        }
    }
}
