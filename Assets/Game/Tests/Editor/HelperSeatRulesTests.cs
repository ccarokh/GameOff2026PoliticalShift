using NUnit.Framework;
using PoliticalShift.Counting;
using UnityEditor;
using UnityEngine;

/**
 * #3668: the poll workers sit on chairs at lower tables to count. The chair's seat and the
 * table's top are where HelperSeatRules says they are (the helper's hips are measured against
 * them), and a seat sits far enough behind the table's edge for a round belly to stay clear.
 */
public class HelperSeatRulesTests
{
    private const string ChairPath = "Assets/Game/Prefabs/CountingRoom/CountingChair.prefab";
    private const string TablePath = "Assets/Game/Prefabs/CountingRoom/CountingTable.prefab";

    [Test]
    public void SeatBehindEdge_IsTheBodyAndTheClearance()
    {
        Assert.AreEqual(0.44f + HelperSeatRules.BellyClearance, HelperSeatRules.SeatBehindEdge(0.44f), 1e-5f);
        Assert.AreEqual(HelperSeatRules.BellyClearance, HelperSeatRules.SeatBehindEdge(-1f), 1e-5f);
    }

    [Test]
    public void TableTop_IsAboveTheChairSeat()
    {
        Assert.Greater(HelperSeatRules.TableTop, HelperSeatRules.ChairSeatHeight + 0.4f);
    }

    [Test]
    public void ChairSeat_IsAtChairSeatHeight()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ChairPath);
        Assert.IsNotNull(prefab, ChairPath);
        Transform seat = prefab.transform.Find("Seat");
        Assert.IsNotNull(seat, "the chair has a Seat");

        // A unit cube: its top is half its height above its middle.
        float top = prefab.transform.InverseTransformPoint(seat.TransformPoint(new Vector3(0f, 0.5f, 0f))).y;

        Assert.AreEqual(HelperSeatRules.ChairSeatHeight, top, 0.005f);
    }

    [Test]
    public void CountingTable_IsAtTableTop()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(TablePath);
        Assert.IsNotNull(prefab, TablePath);
        var box = prefab.GetComponent<BoxCollider>();
        Assert.IsNotNull(box, "the table blocks with a box");

        float top = box.center.y + box.size.y * 0.5f;

        Assert.AreEqual(HelperSeatRules.TableTop, top, 0.005f);
    }
}
