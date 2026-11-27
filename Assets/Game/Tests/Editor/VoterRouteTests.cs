using System.Collections.Generic;
using NUnit.Framework;
using PoliticalShift.Voters;
using UnityEngine;

public class VoterRouteTests
{
    // A walkway along x: 0 -> 5 -> 10 -> 15.
    private static readonly List<Vector3> Walkway = new()
    {
        new Vector3(0f, 0f, 0f),
        new Vector3(5f, 0f, 0f),
        new Vector3(10f, 0f, 0f),
        new Vector3(15f, 0f, 0f),
    };

    [Test]
    public void BeforeTheFirstWaypoint_StartsAtIt()
    {
        Assert.AreEqual(0, VoterRoute.StartIndex(new Vector3(-3f, 0f, 1f), Walkway));
    }

    [Test]
    public void BetweenTwoWaypoints_SkipsTheOneBehind()
    {
        // Nearest is 5, but the voter is already past it on the way to 10.
        Assert.AreEqual(2, VoterRoute.StartIndex(new Vector3(6f, 0f, 1f), Walkway));
    }

    [Test]
    public void BeforeANearWaypoint_KeepsIt()
    {
        // Nearest is 5 and still ahead of the voter.
        Assert.AreEqual(1, VoterRoute.StartIndex(new Vector3(4f, 0f, 2f), Walkway));
    }

    [Test]
    public void NearTheLastWaypoint_StartsAtIt()
    {
        Assert.AreEqual(3, VoterRoute.StartIndex(new Vector3(16f, 0f, 0f), Walkway));
    }

    [Test]
    public void HeightDoesNotCount()
    {
        Assert.AreEqual(2, VoterRoute.StartIndex(new Vector3(6f, 5f, 0f), Walkway));
        Assert.AreEqual(3f, VoterRoute.Flat(new Vector3(0f, 10f, 0f), new Vector3(3f, -2f, 0f)), 1e-5f);
    }

    [Test]
    public void EmptyWalkway_StartsAtZero()
    {
        Assert.AreEqual(0, VoterRoute.StartIndex(Vector3.zero, new List<Vector3>()));
        Assert.AreEqual(0, VoterRoute.StartIndex(Vector3.zero, null));
    }

    // #3502: the way out goes on outside - the corridor walkway, then the one round the building.
    private static readonly List<Vector3> Inside = new() { new Vector3(20f, 0f, 19f), new Vector3(12f, 0f, 14f), new Vector3(4.5f, 0f, 14f) };
    private static readonly List<Vector3> Outside = new() { new Vector3(-1f, 0f, 13.7f), new Vector3(-1.2f, 0f, 11f), new Vector3(-0.6f, 0f, 9.8f) };

    [Test]
    public void Join_PutsTheOutsideWalkwayAfterTheInsideOne()
    {
        List<Vector3> way = VoterRoute.Join(Inside, Outside);

        Assert.AreEqual(6, way.Count);
        Assert.AreEqual(Inside[0], way[0]);
        Assert.AreEqual(Inside[2], way[2]);
        Assert.AreEqual(Outside[0], way[3]);
        Assert.AreEqual(Outside[2], way[5]);
    }

    [Test]
    public void Join_WithoutOutside_IsTheInsideWalkway()
    {
        CollectionAssert.AreEqual(Inside, VoterRoute.Join(Inside, null));
        CollectionAssert.AreEqual(Outside, VoterRoute.Join(null, Outside));
        Assert.IsEmpty(VoterRoute.Join(null, null));
    }

    [Test]
    public void LeavingFromThePollingRoom_WalksTheWholeWayOut()
    {
        List<Vector3> way = VoterRoute.Join(Inside, Outside);

        Assert.AreEqual(0, VoterRoute.StartIndex(new Vector3(20.5f, 0f, 19.5f), way), "starts inside, then out of the door");
    }

    [Test]
    public void LeavingFromTheQueueOutside_StartsOutside()
    {
        List<Vector3> way = VoterRoute.Join(Inside, Outside);

        // A voter fleeing from the queue in front of the entrance does not walk back into the building.
        Assert.GreaterOrEqual(VoterRoute.StartIndex(new Vector3(-3.5f, 0f, 14.5f), way), 3);
    }
}
