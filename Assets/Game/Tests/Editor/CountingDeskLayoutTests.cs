using System.Linq;
using NUnit.Framework;
using PoliticalShift.Counting;
using UnityEditor;
using UnityEngine;

/// <summary>
/// The counting desks look alike (#3668): no monitor on them, each helper's box stands at the
/// back left of his desk as the player's box does on his table, and only a sheet stays on a
/// desk without a box (DeskClutter).
/// </summary>
public class CountingDeskLayoutTests
{
    private const string RoomPath = "Assets/Game/Prefabs/Rooms/Room_Counting.prefab";
    private const string TablePath = "Assets/Game/Prefabs/CountingRoom/CountingTable.prefab";

    private GameObject m_Room;

    [OneTimeSetUp]
    public void Load() => m_Room = PrefabUtility.LoadPrefabContents(RoomPath);

    [OneTimeTearDown]
    public void Unload() => PrefabUtility.UnloadPrefabContents(m_Room);

    private Transform Tables => m_Room.transform.Find("Props/CountingTables");

    [Test]
    public void CountingDesks_HaveNoMonitor()
    {
        string[] names = m_Room.GetComponentsInChildren<Transform>(true)
            .Where(t => t.name.ToLowerInvariant().Contains("monitor") || t.name.ToLowerInvariant().Contains("computer")).Select(t => t.name).ToArray();
        Assert.IsEmpty(names, "the counting room has no monitor");
    }

    [Test]
    public void HelperBoxes_StandWhereThePlayersBoxStands()
    {
        GameObject table = PrefabUtility.LoadPrefabContents(TablePath);
        try
        {
            Transform box = table.transform.Find("BoxSpot");
            Bounds top = table.transform.Find("Desk/Top").GetComponent<Renderer>().bounds;
            float playerBack = top.max.z - box.position.z;
            Assert.AreEqual(Quaternion.identity, box.rotation);
            Assert.Less(box.position.x, top.center.x, "the player's box: left of his seat");

            foreach (Transform desk in Tables.Cast<Transform>().Where(t => t.name == "CountingDesk"))
            {
                Bounds deskTop = desk.Find("Top").GetComponent<Renderer>().bounds;
                Transform spot = m_Room.transform.Find("HelperRoutes").Cast<Transform>()
                    .Single(s => s.name.EndsWith("_Desk") && deskTop.Contains(new Vector3(s.position.x, deskTop.center.y, s.position.z)));
                Assert.AreEqual(deskTop.max.y, spot.position.y, 0.005f, $"{spot.name}: on the top");
                Assert.AreEqual(playerBack, deskTop.max.z - spot.position.z, 0.01f, $"{spot.name}: as far from the back edge as the player's box");
                Assert.Less(spot.position.x, deskTop.center.x - 0.3f, $"{spot.name}: left of the helper");
                Assert.AreEqual(Quaternion.identity, spot.rotation, $"{spot.name}: turned as the player's box");
            }
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(table);
        }
    }

    [Test]
    public void EveryHelperDesk_KeepsOnlyASheetWithoutABox()
    {
        DeskClutter[] clutter = Tables.GetComponentsInChildren<DeskClutter>(true);
        Assert.AreEqual(3, clutter.Length, "one for each helper's desk");
        foreach (DeskClutter c in clutter)
        {
            var so = new SerializedObject(c);
            var spot = so.FindProperty("m_Spot").objectReferenceValue as Transform;
            Assert.IsNotNull(spot, $"{c.name}: its box spot");
            Assert.IsFalse(DeskClutter.HasBox(spot), $"{c.name}: no box in the prefab");
            SerializedProperty with = so.FindProperty("m_WithBox");
            int papers = c.transform.childCount;
            Assert.AreEqual(papers - 1, with.arraySize, $"{c.name}: all papers but one only with a box");
        }
    }

    [Test]
    public void HasBox_WhenAViewHangsUnderTheSpot()
    {
        var spot = new GameObject("Spot");
        try
        {
            Assert.IsFalse(DeskClutter.HasBox(spot.transform));
            new GameObject("Ballot Box 1").transform.SetParent(spot.transform);
            Assert.IsTrue(DeskClutter.HasBox(spot.transform));
            Assert.IsFalse(DeskClutter.HasBox(null));
        }
        finally
        {
            Object.DestroyImmediate(spot);
        }
    }
}
