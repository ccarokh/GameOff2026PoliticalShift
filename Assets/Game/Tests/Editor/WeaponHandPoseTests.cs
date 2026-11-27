using NUnit.Framework;
using PoliticalShift.Tools;
using UnityEngine;

/// <summary>
/// The hand on a weapon in the player's view (#3579): a ball hand round the grip of the
/// hammer, the water pistol and the dart blaster - in the picture at least at its bottom
/// edge - and the arm from it down to a shoulder below the view, long enough to reach the
/// grip, the elbow bent out and down.
/// </summary>
public class WeaponHandPoseTests
{
    // The player camera (Player.prefab): vertical field of view 70, 16:9.
    private const float HalfFieldOfView = 35f;
    private const float Aspect = 16f / 9f;

    private static readonly (string name, Vector3 grip)[] Weapons =
    {
        ("hammer", PlayerBat.HoldPosition + PlayerBat.RestRotation * PlayerBat.HandGrip),
        ("water pistol", PlayerWaterGun.GripPosition + PlayerWaterGun.GripRotation * PlayerWaterGun.GripHold),
        ("dart blaster", PlayerDartBlaster.GripPosition + PlayerDartBlaster.GripRotation * PlayerDartBlaster.GripHold),
    };

    private static float Tan => Mathf.Tan(HalfFieldOfView * Mathf.Deg2Rad);

    [Test]
    public void TheHand_ShowsInThePicture_LowerRight()
    {
        foreach ((string name, Vector3 grip) in Weapons)
        {
            float top = (grip.y + PlayerFistBody.FistDiameter * 0.5f) / (grip.z * Tan);
            Assert.That(top, Is.GreaterThan(-1f), $"{name}: at least the top of the hand is in the picture");
            Assert.That(grip.x / (grip.z * Tan * Aspect), Is.InRange(0f, 1f), $"{name}: on the right");
            Assert.That(grip.z, Is.GreaterThan(0.4f), $"{name}: well in front of the eye");
        }
    }

    [Test]
    public void TheArm_ReachesEveryGrip_FromBelowTheView()
    {
        Vector3 shoulder = PlayerFistBody.ShoulderAnchor;
        Assert.That(shoulder.y / Mathf.Max(0.01f, shoulder.z), Is.LessThan(-Tan), "the shoulder is out of the picture, below");
        foreach ((string name, Vector3 grip) in Weapons)
        {
            WeaponHand.ArmOf(shoulder, grip, WeaponHand.ElbowHint, out Vector3 wrist, out Vector3 elbow);
            Vector3 expected = grip - (grip - shoulder).normalized * (PlayerFistBody.FistDiameter * 0.5f);
            Assert.That(Vector3.Distance(wrist, expected), Is.LessThan(1e-3f), $"{name}: the wrist reaches the grip");
            Assert.AreEqual(WeaponHand.UpperArmLength, Vector3.Distance(shoulder, elbow), 1e-3f, $"{name}: upper arm keeps its length");
            Assert.AreEqual(WeaponHand.ForearmLength, Vector3.Distance(elbow, wrist), 1e-3f, $"{name}: forearm keeps its length");

            // Bent out to the right and down from the straight line shoulder - wrist.
            Vector3 middle = (shoulder + wrist) * 0.5f;
            Vector3 bend = Vector3.ProjectOnPlane(elbow - middle, (wrist - shoulder).normalized);
            Assert.That(Vector3.Dot(bend, WeaponHand.ElbowHint), Is.GreaterThan(0f), $"{name}: the elbow bends out and down");
        }
    }

    [Test]
    public void OutOfReach_TheArmPointsStraightAtTheGrip()
    {
        Vector3 shoulder = Vector3.zero;
        Vector3 grip = new(0f, 0f, 2f);
        WeaponHand.ArmOf(shoulder, grip, WeaponHand.ElbowHint, out Vector3 wrist, out Vector3 elbow);
        Assert.That(Vector3.Cross((elbow - shoulder).normalized, grip.normalized).magnitude, Is.LessThan(0.05f), "(nearly) straight");
        Assert.That(wrist.z, Is.LessThan(grip.z), "short of it");
    }
}
