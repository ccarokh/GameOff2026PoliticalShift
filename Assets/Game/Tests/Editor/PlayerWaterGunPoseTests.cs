using NUnit.Framework;
using PoliticalShift.Tools;
using UnityEngine;

/// <summary>
/// The water pistol in the player's view (#3548): the nozzle is in sight and well in front
/// of the camera, the gun sits in the lower right corner - the tank on top in the picture,
/// the middle of the view clear -, and put away it is below the view.
/// </summary>
public class PlayerWaterGunPoseTests
{
    // The model's box (Tools/CharacterModels/watergun.py): grip top at the origin, barrel along +Z.
    private static readonly Vector3 ModelMin = new(-0.06f, -0.16f, -0.2f);
    private static readonly Vector3 ModelMax = new(0.06f, 0.26f, 0.62f);

    // The player camera (Player.prefab): near clip plane 0.05, vertical field of view 70.
    private const float NearClip = 0.05f;
    private const float HalfFieldOfView = 35f;
    private const float Aspect = 16f / 9f;

    [Test]
    public void Nozzle_IsInSight()
    {
        Vector3 nozzle = PlayerWaterGun.GripPosition + PlayerWaterGun.GripRotation * PlayerWaterGun.NozzleTip;
        float tanVertical = Mathf.Tan(HalfFieldOfView * Mathf.Deg2Rad);

        Assert.That(nozzle.z, Is.GreaterThan(0.8f));
        Assert.That(nozzle.y / nozzle.z, Is.InRange(-tanVertical, 0f));
        Assert.That(nozzle.x / nozzle.z, Is.InRange(0f, tanVertical * Aspect));
    }

    [Test]
    public void Hold_WholeModelInFrontOfTheCamera_InTheLowerRight()
    {
        foreach (Vector3 corner in Corners())
        {
            Vector3 view = PlayerWaterGun.GripPosition + PlayerWaterGun.GripRotation * corner;
            Assert.That(view.z, Is.GreaterThan(NearClip + 0.3f), $"corner {corner}");
        }

        Vector3 middle = PlayerWaterGun.GripPosition + PlayerWaterGun.GripRotation * ((ModelMin + ModelMax) * 0.5f);
        Assert.That(middle.x, Is.GreaterThan(0f));
        Assert.That(middle.y, Is.LessThan(0f));
    }

    [Test]
    public void Hold_TankInThePicture_MiddleOfTheViewClear()
    {
        foreach (Vector3 corner in Corners())
        {
            Vector2 screen = Screen(PlayerWaterGun.GripPosition + PlayerWaterGun.GripRotation * corner);

            // Nothing of the gun in the middle of the view (-1..1 across, -1..1 up).
            Assert.That(screen.x, Is.GreaterThan(0.12f), $"corner {corner} reaches into the middle");
            Assert.That(screen.y, Is.LessThan(-0.1f), $"corner {corner} reaches into the middle");

            // The top of the tank (and the nozzle on it) is all in the picture; only the grip may go out below.
            if (corner.y >= ModelMax.y)
            {
                Assert.That(screen.x, Is.InRange(-1f, 1f), $"top corner {corner}");
                Assert.That(screen.y, Is.InRange(-1f, 1f), $"top corner {corner}");
            }
        }

        // The nozzle is in the lower right quarter, not far from the crosshair, so the stream comes from it.
        Vector2 nozzle = Screen(PlayerWaterGun.GripPosition + PlayerWaterGun.GripRotation * PlayerWaterGun.NozzleTip);
        Assert.That(nozzle.x, Is.InRange(0.12f, 0.45f));
        Assert.That(nozzle.y, Is.InRange(-0.5f, -0.1f));
    }

    [Test]
    public void PutAway_IsBelowTheView()
    {
        float tanVertical = Mathf.Tan(HalfFieldOfView * Mathf.Deg2Rad);
        foreach (Vector3 corner in Corners())
        {
            Vector3 view = PlayerWaterGun.PutAwayGripPosition + PlayerWaterGun.GripRotation * corner;
            Assert.That(view.y / view.z, Is.LessThan(-tanVertical), $"corner {corner}");
        }
    }

    /// <summary>Where a point in camera space shows on the screen: -1..1 across and up.</summary>
    private static Vector2 Screen(Vector3 view)
    {
        float tanVertical = Mathf.Tan(HalfFieldOfView * Mathf.Deg2Rad);
        return new Vector2(view.x / (view.z * tanVertical * Aspect), view.y / (view.z * tanVertical));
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
