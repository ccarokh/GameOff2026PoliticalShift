using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// The helpers' desk in the voting room (#3689): its top at the height of the counting desks,
/// the monitor and the papers lying on it, the two helpers at a voter's size and clear of the desk.
/// </summary>
public class VotingHelperDeskTests
{
    private const string RoomPath = "Assets/Game/Prefabs/Rooms/Room_Voting.prefab";
    private const float DeskTop = 0.82f;

    /// <summary>The largest scale a helper may have: the voters are 1.0, but their figures are built smaller.</summary>
    private const float HelperScaleMax = 0.75f;

    private GameObject m_Room;

    [OneTimeSetUp]
    public void Load() => m_Room = PrefabUtility.LoadPrefabContents(RoomPath);

    [OneTimeTearDown]
    public void Unload() => PrefabUtility.UnloadPrefabContents(m_Room);

    private Bounds Table => m_Room.transform.Find("Props/HelperDesk/Table").GetComponent<Renderer>().bounds;

    [Test]
    public void Desk_TopAtCountingDeskHeight()
    {
        Assert.AreEqual(DeskTop, Table.max.y, 0.01f);
    }

    [Test]
    public void MonitorAndPapers_LieOnTheTop()
    {
        foreach (Transform item in m_Room.transform.Find("Props/HelperDesk"))
        {
            if (item.name == "Table") continue;
            Bounds b = item.GetComponent<Renderer>().bounds;
            Assert.AreEqual(Table.max.y, b.min.y, 0.01f, $"{item.name} lies on the top");
            Assert.IsTrue(Table.min.x <= b.center.x && b.center.x <= Table.max.x && Table.min.z <= b.center.z && b.center.z <= Table.max.z, $"{item.name} is over the desk");
        }
    }

    [TestCase("Helper_Voting_01")]
    [TestCase("Helper_Voting_02")]
    public void Helper_VoterSizedAndClearOfTheDesk(string name)
    {
        Transform helper = m_Room.transform.Find("Characters/" + name);
        Assert.LessOrEqual(helper.localScale.y, HelperScaleMax, $"{name} is no giant next to the voters");
        var capsule = helper.GetComponent<CapsuleCollider>();
        float radius = capsule.radius * helper.lossyScale.x;
        Vector3 centre = helper.TransformPoint(capsule.center);
        Bounds table = Table;
        Vector3 nearest = new Vector3(Mathf.Clamp(centre.x, table.min.x, table.max.x), centre.y, Mathf.Clamp(centre.z, table.min.z, table.max.z));
        Assert.Greater(Vector3.Distance(centre, nearest), radius, $"{name} stands clear of the desk");
    }
}
