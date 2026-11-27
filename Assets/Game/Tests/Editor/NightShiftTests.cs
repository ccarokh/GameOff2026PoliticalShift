using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PoliticalShift.Counting;
using PoliticalShift.Staff;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/**
 * #3568: at closing time the post guard clears the voting room and leaves it last, the two
 * helpers go home along the voters' way, and the guard walks a round in the corridor
 * through the night, out of the supervisor's way. The rules (who goes when), and the night
 * shift as the GameScene sets it up.
 */
public class NightShiftTests
{
    private const string ScenePath = "Assets/Game/Scenes/GameScene.unity";

    [Test]
    public void Night_BeginsWhenThePollingStationHasClosed()
    {
        Assert.IsFalse(NightShiftRules.HasClosed(true, false), "open");
        Assert.IsFalse(NightShiftRules.HasClosed(false, true), "not open yet");
        Assert.IsTrue(NightShiftRules.HasClosed(false, false));
    }

    [Test]
    public void Helpers_GoOnceTheRoomIsEmpty_OrAfterAWhile()
    {
        Assert.IsFalse(NightShiftRules.HelpersGo(3, 5f, 15f), "voters still in the room");
        Assert.IsTrue(NightShiftRules.HelpersGo(0, 5f, 15f), "nobody left");
        Assert.IsTrue(NightShiftRules.HelpersGo(2, 15f, 15f), "not waiting for ever");
    }

    [Test]
    public void Guard_LeavesLast()
    {
        Assert.IsFalse(NightShiftRules.GuardLeaves(1, 0), "a voter still in");
        Assert.IsFalse(NightShiftRules.GuardLeaves(0, 1), "a helper still in");
        Assert.IsTrue(NightShiftRules.GuardLeaves(0, 0));
    }

    [Test]
    public void Round_Loops_AndWaitsForTheSupervisor()
    {
        Assert.AreEqual(1, NightShiftRules.NextPoint(0, 4));
        Assert.AreEqual(0, NightShiftRules.NextPoint(3, 4), "round and round");
        Assert.AreEqual(-1, NightShiftRules.NextPoint(0, 0));

        var from = new Vector3(12.5f, 0f, 14.3f);
        var to = new Vector3(27f, 0f, 14.3f);
        Assert.IsTrue(NightShiftRules.Blocked(from, to, new Vector3(20f, 0f, 15f), 2.5f), "on the stretch");
        Assert.IsFalse(NightShiftRules.Blocked(from, to, new Vector3(20f, 0f, 18f), 2.5f), "beside it");
        Assert.IsFalse(NightShiftRules.Blocked(from, to, new Vector3(6f, 0f, 14.3f), 2.5f), "beyond its end");
    }

    [Test]
    public void GameScene_SetsUpTheNightShift()
    {
        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
        try
        {
            NightShift shift = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<NightShift>(true)).Single();
            var so = new SerializedObject(shift);
            Assert.IsNotNull(so.FindProperty("m_Guard").objectReferenceValue, "the post guard");
            Assert.AreEqual(2, so.FindProperty("m_Helpers").arraySize, "the two helpers");
            foreach (string field in new[] { "m_RoomDoor", "m_Clearing", "m_DoorInside", "m_WayOut", "m_Patrol", "m_HelperExit", "m_Route", "m_Spawner", "m_Supervisor" })
            {
                Assert.IsNotNull(so.FindProperty(field).objectReferenceValue, field);
            }

            var guard = (Component)so.FindProperty("m_Guard").objectReferenceValue;
            Assert.IsTrue(shift.Inside(guard.transform.position), "his post is in the room");
            for (int i = 0; i < 2; i++)
            {
                Assert.IsTrue(shift.Inside(((Transform)so.FindProperty("m_Helpers").GetArrayElementAtIndex(i).objectReferenceValue).position), "the helpers' desk is in the room");
            }

            foreach (Transform point in (Transform)so.FindProperty("m_Clearing").objectReferenceValue)
            {
                Assert.IsTrue(shift.Inside(point.position), $"{point.name}: he clears the room from inside");
            }

            Assert.IsTrue(shift.Inside(((Transform)so.FindProperty("m_DoorInside").objectReferenceValue).position));
            Transform wayOut = (Transform)so.FindProperty("m_WayOut").objectReferenceValue;
            Assert.IsFalse(shift.Inside(wayOut.GetChild(wayOut.childCount - 1).position), "his way out ends outside the room");

            // The round: in the corridor, and well clear of the supervisor's night ways (guard room, west corridor, counting room door).
            ElectionSupervisor supervisor = shift.Supervisor;
            var nodes = new SerializedObject(supervisor).FindProperty("m_Nodes");
            var night = new List<Vector3>();
            for (int i = 0; i < nodes.arraySize; i++)
            {
                var node = (Transform)nodes.GetArrayElementAtIndex(i).objectReferenceValue;
                if (node != null && int.TryParse(node.name.Substring(0, 2), out int index) && index <= 9)
                {
                    night.Add(node.position);
                }
            }

            Assert.GreaterOrEqual(night.Count, 8, "the supervisor's night ways");
            foreach (Transform point in shift.Patrol)
            {
                Assert.That(point.position.x, Is.InRange(1f, 30f), point.name);
                Assert.That(point.position.z, Is.InRange(11.5f, 17.8f), $"{point.name}: in the corridor");
                Assert.Greater(night.Min(n => Vector3.Distance(n, point.position)), 3f, $"{point.name}: out of the supervisor's way");
                Assert.IsFalse(shift.Inside(point.position), point.name);
            }
        }
        finally
        {
            if (scene.IsValid() && SceneManager.sceneCount > 1)
            {
                EditorSceneManager.CloseScene(scene, true);
            }
        }
    }
}
