using NUnit.Framework;
using PoliticalShift.Voters;
using UnityEngine;

/// <summary>#3563: in view is inside the frustum of an enabled camera - in front of it, not behind it.</summary>
public class CameraViewsTests
{
    // Far from whatever else the test scene holds.
    private static readonly Vector3 Spot = new(5000f, 5000f, 5000f);

    private GameObject m_Camera;

    [SetUp]
    public void SetUp()
    {
        m_Camera = new GameObject("TestCamera", typeof(Camera));
        m_Camera.transform.SetPositionAndRotation(Spot, Quaternion.identity);
        m_Camera.GetComponent<Camera>().farClipPlane = 50f;
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(m_Camera);
        CameraViews.Refresh();
    }

    [Test]
    public void InFront_IsSeen_BehindOrBeyond_IsNot()
    {
        CameraViews.Refresh();
        Assert.IsTrue(CameraViews.AnySees(new Bounds(Spot + Vector3.forward * 10f, Vector3.one)));
        Assert.IsFalse(CameraViews.AnySees(new Bounds(Spot - Vector3.forward * 10f, Vector3.one)), "behind the camera");
        Assert.IsFalse(CameraViews.AnySees(new Bounds(Spot + Vector3.forward * 80f, Vector3.one)), "beyond the far plane");
    }

    [Test]
    public void ADisabledCamera_SeesNothing()
    {
        m_Camera.GetComponent<Camera>().enabled = false;
        CameraViews.Refresh();
        Assert.IsFalse(CameraViews.AnySees(new Bounds(Spot + Vector3.forward * 10f, Vector3.one)));
    }
}
