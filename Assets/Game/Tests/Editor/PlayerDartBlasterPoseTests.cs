using NUnit.Framework;
using PoliticalShift.Tools;
using UnityEngine;

/// <summary>
/// The dart blaster in the player's view (#3550): the muzzle is in sight and well in front
/// of the camera, the blaster sits in the lower right, and put away it is below the view.
/// </summary>
public class PlayerDartBlasterPoseTests
{
    // The model's box (Tools/CharacterModels/dartblaster.py): grip top at the origin, barrel along +Z.
    private static readonly Vector3 ModelMin = new(-0.09f, -0.15f, -0.31f);
    private static readonly Vector3 ModelMax = new(0.09f, 0.24f, 0.42f);

    private const float NearClip = 0.05f;
    private const float HalfFieldOfView = 35f;
    private const float Aspect = 16f / 9f;

    [Test]
    public void Muzzle_IsInSight()
    {
        Vector3 muzzle = PlayerDartBlaster.GripPosition + PlayerDartBlaster.GripRotation * PlayerDartBlaster.MuzzleTip;
        float tan = Mathf.Tan(HalfFieldOfView * Mathf.Deg2Rad);

        Assert.That(muzzle.z, Is.GreaterThan(0.6f));
        Assert.That(muzzle.y / muzzle.z, Is.InRange(-tan, 0f));
        Assert.That(muzzle.x / muzzle.z, Is.InRange(0f, tan * Aspect));
    }

    [Test]
    public void Hold_WholeModelInFrontOfTheCamera_InTheLowerRight()
    {
        foreach (Vector3 corner in Corners())
        {
            Vector3 view = PlayerDartBlaster.GripPosition + PlayerDartBlaster.GripRotation * corner;
            Assert.That(view.z, Is.GreaterThan(NearClip + 0.1f), $"corner {corner}");
        }

        Vector3 middle = PlayerDartBlaster.GripPosition + PlayerDartBlaster.GripRotation * ((ModelMin + ModelMax) * 0.5f);
        Assert.That(middle.x, Is.GreaterThan(0f));
        Assert.That(middle.y, Is.LessThan(0f));
    }

    [Test]
    public void PutAway_IsBelowTheView()
    {
        float tan = Mathf.Tan(HalfFieldOfView * Mathf.Deg2Rad);
        foreach (Vector3 corner in Corners())
        {
            Vector3 view = PlayerDartBlaster.PutAwayGripPosition + PlayerDartBlaster.GripRotation * corner;
            Assert.That(view.y / view.z, Is.LessThan(-tan), $"corner {corner}");
        }
    }

    private static Vector3[] Corners()
    {
        var corners = new Vector3[8];
        for (int i = 0; i < 8; i++)
        {
            corners[i] = new Vector3((i & 1) == 0 ? ModelMin.x : ModelMax.x, (i & 2) == 0 ? ModelMin.y : ModelMax.y,
                (i & 4) == 0 ? ModelMin.z : ModelMax.z);
        }

        return corners;
    }
}
