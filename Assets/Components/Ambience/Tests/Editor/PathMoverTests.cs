using Ambience;
using NUnit.Framework;
using UnityEngine;

public class PathMoverTests
{
    private static readonly Vector3[] Corner =
    {
        new Vector3(0f, 0f, 0f),
        new Vector3(10f, 0f, 0f),
        new Vector3(10f, 0f, 5f),
    };

    [Test]
    public void LengthOf_AddsTheSegments()
    {
        Assert.AreEqual(15f, PathMover.LengthOf(Corner), 1e-4f);
    }

    [Test]
    public void PositionAt_OnTheFirstSegment()
    {
        Vector3 position = PathMover.PositionAt(Corner, 4f, out Vector3 direction);
        Assert.AreEqual(new Vector3(4f, 0f, 0f), position);
        Assert.AreEqual(Vector3.right, direction);
    }

    [Test]
    public void PositionAt_RoundTheCorner()
    {
        Vector3 position = PathMover.PositionAt(Corner, 12f, out Vector3 direction);
        Assert.AreEqual(new Vector3(10f, 0f, 2f), position);
        Assert.AreEqual(Vector3.forward, direction);
    }

    [Test]
    public void PositionAt_ClampsToTheEnds()
    {
        Assert.AreEqual(Corner[0], PathMover.PositionAt(Corner, -3f, out _));
        Assert.AreEqual(Corner[2], PathMover.PositionAt(Corner, 99f, out Vector3 direction));
        Assert.AreEqual(Vector3.forward, direction);
    }

    [Test]
    public void PositionAt_SkipsDoublePoints()
    {
        Vector3[] points = { Vector3.zero, Vector3.zero, new Vector3(0f, 0f, 2f) };
        Vector3 position = PathMover.PositionAt(points, 1f, out Vector3 direction);
        Assert.AreEqual(new Vector3(0f, 0f, 1f), position);
        Assert.AreEqual(Vector3.forward, direction);
    }
}
