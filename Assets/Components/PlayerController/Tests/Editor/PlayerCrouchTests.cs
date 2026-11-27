using NUnit.Framework;
using Player;

/// <summary>
/// Crouching (#3570): Ctrl held or C toggled; down, the eye sits at 60 % of its height, the
/// capsule just over it, he walks at half speed; he only stands up with room above his head.
/// </summary>
public class PlayerCrouchTests
{
    private const float StandingEye = 1.6f;
    private const float Radius = 0.35f;

    [Test]
    public void Crouched_TheEyeAtSixtyPercent()
    {
        Assert.AreEqual(0.6f, PlayerCrouch.EyeShare, 1e-5f);
        Assert.AreEqual(0.96f, StandingEye * PlayerCrouch.EyeShare, 1e-4f);
    }

    [Test]
    public void TheCrouchedCapsule_JustOverTheEye_AtLeastABall()
    {
        float height = PlayerCrouch.CrouchedHeightFor(StandingEye, Radius);
        Assert.That(height, Is.GreaterThan(StandingEye * PlayerCrouch.EyeShare), "the head fits in");
        Assert.That(height, Is.LessThan(1.8f * 0.7f), "much lower than standing (1.8 m)");
        Assert.AreEqual(2f * Radius, PlayerCrouch.CrouchedHeightFor(0.3f, Radius), 1e-5f, "never thinner than its radius allows");
    }

    [Test]
    public void C_Toggles_Ctrl_Holds()
    {
        Assert.IsTrue(PlayerCrouch.NextToggle(false, true), "C: down");
        Assert.IsFalse(PlayerCrouch.NextToggle(true, true), "C again: up");
        Assert.IsTrue(PlayerCrouch.NextToggle(true, false), "no press: stays");

        Assert.IsTrue(PlayerCrouch.NextCrouching(false, true, true), "Ctrl held: down");
        Assert.IsFalse(PlayerCrouch.NextCrouching(true, false, true), "let go with room: up");
    }

    [Test]
    public void NoRoomAbove_StaysDown()
    {
        Assert.IsTrue(PlayerCrouch.NextCrouching(true, false, false), "under a counter he stays down");
        Assert.IsFalse(PlayerCrouch.NextCrouching(false, false, false), "standing stays standing");
    }

    [Test]
    public void Crouched_HalfSpeed()
    {
        Assert.AreEqual(1f, PlayerCrouch.SpeedAt(0f), 1e-5f);
        Assert.AreEqual(PlayerCrouch.SpeedFactor, PlayerCrouch.SpeedAt(1f), 1e-5f);
        Assert.AreEqual(0.5f, PlayerCrouch.SpeedFactor, 1e-5f);
        Assert.That(PlayerCrouch.SpeedAt(0.5f), Is.InRange(PlayerCrouch.SpeedFactor, 1f), "on the way down");
    }
}
