using NUnit.Framework;
using PoliticalShift.Guard;
using UnityEngine;

/**
 * The guard's view on the floor plan (#3530): what lies in the drawn fan is seen,
 * nothing else - not beside it, not beyond its range, not behind a wall that cut a ray.
 */
public class GuardSightFanTests
{
    private const float Half = 45f;

    /// <summary>Five rays over 90 degrees, all of the same length.</summary>
    private static float[] Even(float length) => new[] { length, length, length, length, length };

    [Test]
    public void RayYaw_SpreadsFromLeftEdgeToRightEdge()
    {
        Assert.AreEqual(-45f, GuardSightFan.RayYaw(0f, Half, 0, 5), 1e-4f);
        Assert.AreEqual(0f, GuardSightFan.RayYaw(0f, Half, 2, 5), 1e-4f);
        Assert.AreEqual(45f, GuardSightFan.RayYaw(0f, Half, 4, 5), 1e-4f);
        Assert.AreEqual(135f, GuardSightFan.RayYaw(90f, Half, 4, 5), 1e-4f);
    }

    [Test]
    public void Direction_ZeroLooksAlongZ_NinetyAlongX()
    {
        Vector2 north = GuardSightFan.Direction(0f);
        Vector2 east = GuardSightFan.Direction(90f);
        Assert.AreEqual(0f, north.x, 1e-5f);
        Assert.AreEqual(1f, north.y, 1e-5f);
        Assert.AreEqual(1f, east.x, 1e-5f);
        Assert.AreEqual(0f, east.y, 1e-5f);
    }

    [Test]
    public void Contains_StraightAheadWithinRange()
    {
        Assert.IsTrue(GuardSightFan.Contains(Vector2.zero, 0f, Half, Even(10f), new Vector2(0f, 9f)));
    }

    [Test]
    public void Contains_BeyondRange_IsFalse()
    {
        Assert.IsFalse(GuardSightFan.Contains(Vector2.zero, 0f, Half, Even(10f), new Vector2(0f, 10.5f)));
    }

    [Test]
    public void Contains_OutsideTheAngle_IsFalse()
    {
        // 60 degrees to the right, close by: outside a 45 degree half view.
        Vector2 point = GuardSightFan.Direction(60f) * 2f;
        Assert.IsFalse(GuardSightFan.Contains(Vector2.zero, 0f, Half, Even(10f), point));
    }

    [Test]
    public void Contains_BehindHim_IsFalse()
    {
        Assert.IsFalse(GuardSightFan.Contains(Vector2.zero, 0f, Half, Even(10f), new Vector2(0f, -1f)));
    }

    [Test]
    public void Contains_AtHisFeet_IsTrue()
    {
        Assert.IsTrue(GuardSightFan.Contains(new Vector2(3f, 4f), 0f, Half, Even(10f), new Vector2(3f, 4f)));
    }

    [Test]
    public void Contains_FollowsHisFacingAndPosition()
    {
        var origin = new Vector2(5f, 5f);
        Assert.IsTrue(GuardSightFan.Contains(origin, 90f, Half, Even(10f), new Vector2(12f, 5f)));
        Assert.IsFalse(GuardSightFan.Contains(origin, 90f, Half, Even(10f), new Vector2(5f, 12f)));
    }

    [Test]
    public void Contains_WallCutTheMiddleRay_PointBehindTheWallIsFalse()
    {
        // The middle ray hits a wall at 3 m, the ones beside it reach 10 m.
        var distances = new[] { 10f, 10f, 3f, 10f, 10f };
        Assert.IsTrue(GuardSightFan.Contains(Vector2.zero, 0f, Half, distances, new Vector2(0f, 2.5f)));
        Assert.IsFalse(GuardSightFan.Contains(Vector2.zero, 0f, Half, distances, new Vector2(0f, 6f)));
    }

    [Test]
    public void Contains_ExactlyTheDrawnTriangles_StraightEdgeBetweenTwoRays()
    {
        // Two rays at -45 and +45, both 10 m: the drawn far edge is the straight line between
        // their ends (z = 7.07), not an arc - a point beyond it at 0 degrees is outside.
        var distances = new[] { 10f, 10f };
        Assert.IsTrue(GuardSightFan.Contains(Vector2.zero, 0f, Half, distances, new Vector2(0f, 7f)));
        Assert.IsFalse(GuardSightFan.Contains(Vector2.zero, 0f, Half, distances, new Vector2(0f, 7.2f)));
    }

    [Test]
    public void Contains_NoRays_IsFalse()
    {
        Assert.IsFalse(GuardSightFan.Contains(Vector2.zero, 0f, Half, new float[0], new Vector2(0f, 1f)));
        Assert.IsFalse(GuardSightFan.Contains(Vector2.zero, 0f, Half, null, new Vector2(0f, 1f)));
    }
}
