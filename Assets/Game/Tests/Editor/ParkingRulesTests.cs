using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PoliticalShift.Parking;
using UnityEditor;
using UnityEngine;

/**
 * #3562: the parking lot outside - which bay a car takes, when the next comes and how long it
 * stays, the evening when everybody leaves, one car at a time on the lot, how fast a car
 * drives, and the routes into and out of every bay of the lot in Exterior.prefab: they start
 * and end where they should and never touch a car in the next bay or a lamp mast.
 */
public class ParkingRulesTests
{
    // A car of the lot (Ext_Car_*: 2.02 x 4.36 m): half its width and half its length.
    private static readonly Vector2 CarHalf = new(1.01f, 2.18f);

    [Test]
    public void PickFreeBay_NeverATakenOne_AndNoneWhenFull()
    {
        var taken = new List<bool> { true, false, true, false, false };
        var picked = new HashSet<int>();
        for (int i = 0; i <= 20; i++)
        {
            int bay = ParkingRules.PickFreeBay(taken, i / 20f);
            Assert.IsFalse(taken[bay], $"roll {i / 20f}");
            picked.Add(bay);
        }

        CollectionAssert.AreEquivalent(new[] { 1, 3, 4 }, picked, "every free bay can come up");
        Assert.AreEqual(-1, ParkingRules.PickFreeBay(new List<bool> { true, true }, 0.5f));
        Assert.AreEqual(-1, ParkingRules.PickFreeBay(null, 0.5f));
    }

    [Test]
    public void Within_StaysInItsRange()
    {
        var range = new Vector2(20f, 55f);
        Assert.AreEqual(20f, ParkingRules.Within(range, 0f), 1e-5f);
        Assert.AreEqual(55f, ParkingRules.Within(range, 1f), 1e-5f);
        Assert.AreEqual(55f, ParkingRules.Within(range, 3f), 1e-5f);
        Assert.AreEqual(20f, ParkingRules.Within(new Vector2(55f, 20f), 0f), 1e-5f, "either way round");
    }

    [Test]
    public void Evening_OnlyOnceThePollingStationHasClosed()
    {
        Assert.IsFalse(ParkingRules.IsEvening(true, false), "open");
        Assert.IsFalse(ParkingRules.IsEvening(false, true), "before it opens");
        Assert.IsTrue(ParkingRules.IsEvening(false, false), "closed for the day");
    }

    [Test]
    public void OneCarAtATime_OnTheLot()
    {
        Assert.IsTrue(ParkingRules.CanStart(false, false));
        Assert.IsFalse(ParkingRules.CanStart(true, false), "somebody is on the way in");
        Assert.IsFalse(ParkingRules.CanStart(false, true), "somebody is between bay and gate");
    }

    [Test]
    public void SpeedAt_SpeedsUp_Cruises_AndStopsAtTheEnd()
    {
        const float length = 30f, max = 3f, accel = 2.5f;
        Assert.AreEqual(ParkingRules.CrawlSpeed, ParkingRules.SpeedAt(0f, length, 0f, max, 0f, accel), 1e-5f, "from a stand it crawls off");
        Assert.AreEqual(max, ParkingRules.SpeedAt(length * 0.5f, length, 0f, max, 0f, accel), 1e-5f, "never faster than its limit");
        Assert.AreEqual(ParkingRules.CrawlSpeed, ParkingRules.SpeedAt(length, length, 0f, max, 0f, accel), 1e-5f, "stopped at the end");
        Assert.Less(ParkingRules.SpeedAt(length - 0.5f, length, 0f, max, 0f, accel), ParkingRules.SpeedAt(length - 2f, length, 0f, max, 0f, accel), "brakes towards the end");
        Assert.AreEqual(9f, ParkingRules.SpeedAt(0f, 100f, 9f, 9f, 3f, accel), 1e-5f, "comes in at road speed");
        Assert.AreEqual(3f, ParkingRules.SpeedAt(100f, 100f, 9f, 9f, 3f, accel), 1e-5f, "and is at lot speed at the gate");
    }

    [Test]
    public void RouteIn_FromTheGate_IntoTheMiddleOfTheBay_NoseFirst()
    {
        var gate = new Vector3(40f, 0f, -9.2f);
        var lane = new Vector3(20f, 0f, -12.8f);
        var bay = new Vector3(6.5f, 0f, -16.5f);
        List<Vector3> route = ParkingRules.RouteIn(gate, lane, Vector3.left, bay, Vector3.back, 4f, 0.6f);

        Assert.AreEqual(gate, route[0]);
        Assert.AreEqual(bay, route[route.Count - 1]);
        Vector3 heading = ParkingRules.HeadingAt(route, ParkingRules.Length(route), 2.6f, false);
        Assert.Greater(Vector3.Dot(heading, Vector3.back), 0.99f, "it ends facing into the bay");
    }

    [Test]
    public void RouteOutOfBay_BackingOut_EndsOnTheLane_FacingTheWayOut()
    {
        var lane = new Vector3(20f, 0f, -9.2f);
        var bay = new Vector3(14.3f, 0f, -5.1f);
        List<Vector3> route = ParkingRules.RouteOutOfBay(bay, Vector3.forward, true, lane, Vector3.left, 4f, 0.6f);
        Vector3 end = route[route.Count - 1];

        Assert.AreEqual(bay, route[0]);
        Assert.AreEqual(-9.2f, end.z, 1e-4f, "on the lane");
        Assert.Less(end.x, bay.x, "the tail swung along the lane, away from the way out");
        Vector3 start = ParkingRules.HeadingAt(route, 0f, 2.6f, true);
        Vector3 heading = ParkingRules.HeadingAt(route, ParkingRules.Length(route), 2.6f, true);
        Assert.Greater(Vector3.Dot(start, Vector3.forward), 0.99f, "backing out it still faces into the bay");
        Assert.Greater(Vector3.Dot(heading, Vector3.right), 0.99f, "and ends facing the way out");
    }

    [Test]
    public void RouteOutOfBay_NoseOut_DrivesStraightOutTowardsTheWayOut()
    {
        var lane = new Vector3(20f, 0f, -12.8f);
        var bay = new Vector3(6.5f, 0f, -16.5f);
        List<Vector3> route = ParkingRules.RouteOutOfBay(bay, Vector3.back, false, lane, Vector3.left, 4f, 0.6f);
        Vector3 end = route[route.Count - 1];
        Assert.Greater(end.x, bay.x, "it turns towards the way out at once");
        Assert.Greater(Vector3.Dot(ParkingRules.HeadingAt(route, ParkingRules.Length(route), 2.6f, false), Vector3.right), 0.99f);
    }

    [Test]
    public void RouteToGate_EndsAtTheGate()
    {
        var gate = new Vector3(40f, 0f, -9.2f);
        List<Vector3> route = ParkingRules.RouteToGate(new Vector3(2f, 0f, -12.8f), new Vector3(20f, 0f, -12.8f), Vector3.left, gate);
        Assert.AreEqual(gate, route[route.Count - 1]);
        for (int i = 1; i < route.Count; i++)
            Assert.GreaterOrEqual(route[i].x, route[i - 1].x - 1e-4f, "always on towards the gate");
    }

    [Test]
    public void Overlap_OfFootprints()
    {
        Vector2[] a = ParkingRules.Footprint(Vector3.zero, Vector3.forward, CarHalf);
        Assert.IsTrue(ParkingRules.Overlap(a, ParkingRules.Footprint(new Vector3(1.5f, 0f, 0f), Vector3.forward, CarHalf)));
        Assert.IsFalse(ParkingRules.Overlap(a, ParkingRules.Footprint(new Vector3(2.6f, 0f, 0f), Vector3.forward, CarHalf)), "the next bay");
        Assert.IsTrue(ParkingRules.Overlap(a, ParkingRules.Footprint(new Vector3(2.6f, 0f, 0f), Vector3.right, CarHalf)), "turned across it");
    }

    [Test]
    public void Lot_HasItsBays_Cars_AndTheOldCarsAreGone()
    {
        GameObject exterior = Exterior();
        ParkingLot lot = exterior.GetComponentInChildren<ParkingLot>(true);
        Assert.IsNotNull(lot, "Exterior/South/Parking/Lot");
        Assert.IsNull(exterior.transform.Find("South/Parking/ParkedCars"), "the cars baked into one mesh are gone");
        Assert.AreEqual(22, lot.Bays.Count);
        Assert.AreEqual(2, lot.Lanes.Count);
        Assert.GreaterOrEqual(lot.ArrivePath.childCount, 2);
        Assert.GreaterOrEqual(lot.LeavePath.childCount, 2);

        int[] home = lot.Cars.Where(c => c.HomeBay >= 0).Select(c => c.HomeBay).ToArray();
        Assert.AreEqual(5, home.Length, "the five that always stood there");
        Assert.AreEqual(home.Length, home.Distinct().Count(), "each in a bay of its own");
        Assert.GreaterOrEqual(lot.Cars.Count(c => c.HomeBay < 0), 4, "and visitors that come and go");

        foreach (ParkingCar car in lot.Cars)
        {
            foreach (Renderer r in car.Body.GetComponentsInChildren<Renderer>(true))
                Assert.AreEqual(64u, r.renderingLayerMask, $"{r.name} of {car.Body.name}: rendering layer Outside (#3555), like the street's cars");
            Assert.IsNotNull(car.Body.Find("Headlights"), car.Body.name);
            Assert.IsNotNull(car.Body.Find("Taillights"), car.Body.name);
        }
    }

    [Test]
    public void RouteIsClear_SeesAnObstacleOnTheWay()
    {
        var route = new List<Vector3> { new(0f, 0f, 0f), new(10f, 0f, 0f) };
        var post = new List<Vector2[]> { ParkingRules.Footprint(new Vector3(5f, 0f, 0.5f), Vector3.forward, new Vector2(0.2f, 0.2f)) };
        Assert.IsFalse(ParkingRules.RouteIsClear(route, false, CarHalf, post));
        var aside = new List<Vector2[]> { ParkingRules.Footprint(new Vector3(5f, 0f, 3f), Vector3.forward, new Vector2(0.2f, 0.2f)) };
        Assert.IsTrue(ParkingRules.RouteIsClear(route, false, CarHalf, aside));
    }

    [Test]
    public void EveryUsedBay_InAndOut_ClearsTheCarsBesideItAndTheMasts()
    {
        // Checked against full neighbouring bays: whatever stands beside it, a car never touches it.
        ParkingLot lot = Exterior().GetComponentInChildren<ParkingLot>(true);
        Assert.AreEqual(2, lot.Obstacles.Count, "the two sodium masts");
        int[] lanes = lot.LanesOfBays();
        Vector3 gateIn = lot.ArrivePath.GetChild(lot.ArrivePath.childCount - 1).position;
        Vector3 gateOut = lot.LeavePath.GetChild(0).position;
        int used = 0;
        for (int b = 0; b < lot.Bays.Count; b++)
        {
            Transform bay = lot.Bays[b];
            if (lanes[b] < 0)
            {
                Assert.Less(lot.Obstacles.Min(m => Mathf.Abs(m.position.x - bay.position.x)), 2.6f, $"{bay.name}: only the bays at a mast are too tight");
                continue;
            }

            used++;
            Transform lane = lot.Lanes[lanes[b]];
            List<Vector2[]> around = lot.ObstaclesAround(b);
            List<Vector3> back = ParkingRules.RouteOutOfBay(bay.position, bay.forward, true, lane.position, lane.forward, lot.Turn, lot.Settle);
            Assert.IsTrue(ParkingRules.RouteIsClear(ParkingRules.RouteIn(gateIn, lane.position, lane.forward, bay.position, bay.forward, lot.Turn, lot.Settle), false, lot.CarHalfSize, around), $"{bay.name}: in");
            Assert.IsTrue(ParkingRules.RouteIsClear(back, true, lot.CarHalfSize, around), $"{bay.name}: backing out");
            var masts = lot.Obstacles.Select(m => ParkingRules.Footprint(m.position, Vector3.forward, Vector2.one * lot.ObstacleHalfSize)).ToList();
            Assert.IsTrue(ParkingRules.RouteIsClear(ParkingRules.RouteToGate(back[back.Count - 1], lane.position, lane.forward, gateOut), false, lot.CarHalfSize, masts), $"{bay.name}: to the gate");
        }

        Assert.GreaterOrEqual(used, 14, "most of the lot is in use");
    }

    [Test]
    public void TheCarsThatStayAllDay_GetOutClear_TheWayTheyStand()
    {
        ParkingLot lot = Exterior().GetComponentInChildren<ParkingLot>(true);
        foreach (ParkingCar car in lot.Cars.Where(c => c.HomeBay >= 0))
        {
            Transform bay = lot.Bays[car.HomeBay];
            Assert.Less(Vector3.Distance(car.Body.position, bay.position), 0.01f, $"{car.Body.name} stands in its bay");
            bool noseIn = Vector3.Dot(car.Body.forward, bay.forward) > 0f;
            Transform lane = lot.Lanes[lot.ExitLane(car.HomeBay, car.Body.forward)];
            List<Vector3> route = ParkingRules.RouteOutOfBay(bay.position, bay.forward, noseIn, lane.position, lane.forward, lot.Turn, lot.Settle);
            Assert.IsTrue(ParkingRules.RouteIsClear(route, noseIn, lot.CarHalfSize, lot.ObstaclesAround(car.HomeBay)), $"{car.Body.name} ({(noseIn ? "nose in" : "nose out")}) in {bay.name}");
        }
    }

    private static GameObject Exterior()
    {
        return AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Prefabs/World/Exterior.prefab");
    }

}
