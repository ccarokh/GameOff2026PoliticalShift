using NUnit.Framework;
using TimeSystem;
using UnityEngine;

public class ClockFaceTests
{
    [Test]
    public void HandAngles_AtNoon_BothPointAtTwelve()
    {
        Vector2 angles = ClockFace.HandAngles(12 * 60);
        Assert.AreEqual(0f, angles.x, 1e-3f);
        Assert.AreEqual(0f, angles.y, 1e-3f);
    }

    [Test]
    public void HandAngles_QuarterToFive()
    {
        Vector2 angles = ClockFace.HandAngles(16 * 60 + 45);
        Assert.AreEqual(4.75f * 30f, angles.x, 1e-3f);
        Assert.AreEqual(270f, angles.y, 1e-3f);
    }

    [Test]
    public void HandAngles_NinePm_IsLikeNineAm()
    {
        Assert.AreEqual(ClockFace.HandAngles(9 * 60), ClockFace.HandAngles(21 * 60));
        Assert.AreEqual(270f, ClockFace.HandAngles(21 * 60).x, 1e-3f);
    }

    [Test]
    public void HandAngles_HourHandMovesWithTheMinutes()
    {
        Assert.AreEqual(45f, ClockFace.HandAngles(1 * 60 + 30).x, 1e-3f);
    }

    [Test]
    public void SkyDisc_StandsAgainstTheLightDirection()
    {
        Vector3 position = SkyDisc.DiscPosition(new Vector3(10f, 0f, 0f), Vector3.down, 100f);
        Assert.AreEqual(new Vector3(10f, 100f, 0f), position);
    }
}
