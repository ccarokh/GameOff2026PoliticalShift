using NUnit.Framework;
using PoliticalShift.Tools;
using PoliticalShift.Voters;
using UnityEngine;

/// <summary>
/// The ball fists in the player's view (#3552): they hang on the hands of the invisible body,
/// so where they are comes from the mocap. With the hands of the clips (measured in play mode
/// on a voter-sized body, relative to its head, in body units), the punch played PunchReach of
/// the way over the guard and the body placed under the camera (PlayerFistBody), both fists are
/// in the picture low left and right in guard, a punch lands near the middle of the view no
/// further than about half a metre away, and both fists always stay 0.25-0.9 m in front of the
/// eye - never through the near plane, never far down the corridor. In front of a wall the fist
/// stops at the surface (ReachLimit, PullBack), and the arms run out of the picture at the bottom.
/// </summary>
public class PlayerFistsPoseTests
{
    // Fists relative to the head (body units) on the voter body, measured in play mode: the
    // guard, and at the height of each punch (UAL Punch_Jab / Punch_Cross played PunchReach
    // over the guard) the punching fist and the other one.
    private static readonly Vector3 GuardLeft = new(-0.314f, -0.299f, 0.165f);
    private static readonly Vector3 GuardRight = new(0.315f, -0.528f, 0.112f);
    private static readonly Vector3 JabHand = new(-0.324f, -0.374f, 0.510f);
    private static readonly Vector3 RightHandInJab = new(0.398f, -0.470f, 0.024f);
    private static readonly Vector3 CrossHand = new(0.352f, -0.586f, 0.456f);
    private static readonly Vector3 LeftHandInCross = new(-0.318f, -0.268f, 0.098f);

    private const float NearClip = 0.05f;
    private const float HalfFieldOfView = 35f;
    private const float Aspect = 16f / 9f;

    private static Vector2 Screen(Vector3 view)
    {
        float tan = Mathf.Tan(HalfFieldOfView * Mathf.Deg2Rad);
        return new Vector2(view.x / (view.z * tan * Aspect), view.y / (view.z * tan));
    }

    /// <summary>Camera space of both fists at the height of a punch, after the pull back to MaxReach (LateTick).</summary>
    private static (Vector3 punching, Vector3 other) AtPunch(bool left)
    {
        float shift = left ? PlayerFistBody.JabShift : PlayerFistBody.CrossShift;
        float lift = left ? PlayerFistBody.JabLift : PlayerFistBody.CrossLift;
        Vector3 punching = PlayerFistBody.ViewOf(left ? JabHand : CrossHand, shift, lift);
        Vector3 other = PlayerFistBody.ViewOf(left ? RightHandInJab : LeftHandInCross, shift, lift);
        float pull = PlayerFistBody.PullBack(punching.z, PlayerFistBody.ReachLimit(punching.z, punching.magnitude, -1f),
            other.z, PlayerFistBody.ReachLimit(other.z, other.magnitude, -1f));
        return (punching - Vector3.forward * pull, other - Vector3.forward * pull);
    }

    [Test]
    public void Guard_BothFistsInThePicture_LowLeftAndRight()
    {
        Vector2 left = Screen(PlayerFistBody.ViewOf(GuardLeft, 0f));
        Vector2 right = Screen(PlayerFistBody.ViewOf(GuardRight, 0f));

        Assert.That(left.x, Is.InRange(-0.8f, -0.15f), "left fist on the left");
        Assert.That(right.x, Is.InRange(0.15f, 0.8f), "right fist on the right");
        Assert.That(left.y, Is.InRange(-0.85f, -0.1f), "low in the view, in the picture");
        Assert.That(right.y, Is.InRange(-0.85f, -0.1f), "low in the view, in the picture");
    }

    [Test]
    public void Punches_LandNearTheMiddleOfTheView()
    {
        Vector2 jab = Screen(AtPunch(true).punching);
        Vector2 cross = Screen(AtPunch(false).punching);

        Assert.That(jab.magnitude, Is.LessThan(0.35f), $"jab at {jab}");
        Assert.That(cross.magnitude, Is.LessThan(0.35f), $"cross at {cross}");
        Assert.That(AtPunch(true).punching.z, Is.GreaterThan(PlayerFistBody.ViewOf(GuardLeft, 0f).z + 0.07f), "forward");
        Assert.That(AtPunch(false).punching.z, Is.GreaterThan(PlayerFistBody.ViewOf(GuardRight, 0f).z + 0.07f), "forward");
    }

    [Test]
    public void Punches_StayWithinHalfAMetre()
    {
        // The punching fist reads as the player's own (a fist far down the view looked tiny).
        Assert.That(AtPunch(true).punching.z, Is.LessThanOrEqualTo(PlayerFistBody.MaxReach + 1e-4f), "jab");
        Assert.That(AtPunch(false).punching.z, Is.LessThanOrEqualTo(PlayerFistBody.MaxReach + 1e-4f), "cross");
        Assert.That(PlayerFistBody.MaxReach, Is.LessThanOrEqualTo(0.5f));
    }

    private static Vector3[] AllPoses => new[]
    {
        PlayerFistBody.ViewOf(GuardLeft, 0f), PlayerFistBody.ViewOf(GuardRight, 0f),
        AtPunch(true).punching, AtPunch(true).other, AtPunch(false).punching, AtPunch(false).other,
    };

    [Test]
    public void NoFist_EverThroughTheNearPlane()
    {
        float half = PlayerFistBody.FistDiameter * 0.5f;
        foreach (Vector3 fist in AllPoses)
        {
            Assert.That(fist.z - half, Is.GreaterThan(NearClip + 0.01f), $"{fist}");
        }

        Assert.That(PlayerFistBody.MinReach - half, Is.GreaterThan(NearClip + 0.01f), "pulled back at a wall");
    }

    [Test]
    public void BothFists_AlwaysWithinAQuarterToNineTenthsOfAMetre()
    {
        // Not up at the eye, not floating down the corridor: guard, both punches and the other fist meanwhile.
        foreach (Vector3 fist in AllPoses)
        {
            Assert.That(fist.z, Is.InRange(0.25f, 0.9f), $"{fist}");
        }
    }

    [Test]
    public void TheSlide_WithThePunch_AndBack()
    {
        Assert.AreEqual(0f, PlayerFistBody.ShiftAt(true, 0f), 1e-4f, "starts in place");
        Assert.AreEqual(PlayerFistBody.JabShift, PlayerFistBody.ShiftAt(true, 0.3f), 1e-3f, "with the jab to the right");
        Assert.AreEqual(PlayerFistBody.CrossShift, PlayerFistBody.ShiftAt(false, 0.3f), 1e-3f, "with the cross to the left");
        Assert.AreEqual(0f, PlayerFistBody.ShiftAt(false, 1f), 1e-4f, "back at the end");
        Assert.AreEqual(PlayerFistBody.CrossLift, PlayerFistBody.LiftAt(false, 0.3f), 1e-3f, "the cross up a little");
        Assert.AreEqual(0f, PlayerFistBody.LiftAt(true, 1f), 1e-4f, "and down again");
    }

    [Test]
    public void PutAway_BelowTheView()
    {
        Vector3 fist = PlayerFistBody.ViewOf(GuardLeft, 0f) + PlayerFists.PutAwayDrop + Vector3.up * PlayerFistBody.FistDiameter;
        float tan = Mathf.Tan(HalfFieldOfView * Mathf.Deg2Rad);
        Assert.That(fist.y / fist.z, Is.LessThan(-tan));
    }

    [Test]
    public void TheHit_LandsWhenTheFistIsOut()
    {
        var settings = new FistSettings();
        // Punch_Jab is 0.867 s long, out all the way at about 0.25-0.3 of it.
        float delay = FistRules.HitDelay(0.867f, settings.JabHitAt, settings.ClipSpeed);
        Assert.That(delay, Is.InRange(0.1f, 0.2f));
        Assert.Less(delay, settings.Cooldown, "the hit lands before the next punch may start");
        Assert.AreEqual(0f, FistRules.HitDelay(0f, 0.5f, 1f));
    }

    [Test]
    public void ReachLimit_InTheOpen_HalfAMetre()
    {
        Assert.AreEqual(PlayerFistBody.MaxReach, PlayerFistBody.ReachLimit(0.7f, 0.72f, -1f), 1e-5f, "nothing in the way");
        Assert.AreEqual(PlayerFistBody.MaxReach, PlayerFistBody.ReachLimit(0.4f, 0.42f, 2f), 1e-5f, "the wall beyond the fist");
    }

    [Test]
    public void ReachLimit_AtAWall_StopsAtTheSurface()
    {
        // The fist 0.6 m ahead, 0.62 m from the eye; the sphere stops after 0.31 m: half the way.
        Assert.AreEqual(0.3f, PlayerFistBody.ReachLimit(0.6f, 0.62f, 0.31f), 1e-4f);
    }

    [Test]
    public void PullBack_OnlyAsFarAsNeeded_NeverIntoTheEye()
    {
        Assert.AreEqual(0f, PlayerFistBody.PullBack(0.45f, 0.5f, 0.35f, 0.5f), 1e-5f, "within reach: stays");
        Assert.AreEqual(0.2f, PlayerFistBody.PullBack(0.7f, 0.5f, 0.4f, 0.5f), 1e-5f, "the far fist comes back to the limit");
        Assert.AreEqual(0.3f - PlayerFistBody.MinReach, PlayerFistBody.PullBack(0.6f, 0.1f, 0.3f, 0.5f), 1e-5f,
            "right at a wall: the near fist keeps MinReach");
    }

    [Test]
    public void Arms_RunOutOfThePictureAtTheBottom()
    {
        // The upper arm ends at the shoulder anchor: below the view (and in front of the near plane).
        Vector3 shoulder = PlayerFistBody.ShoulderAnchor;
        float tan = Mathf.Tan(HalfFieldOfView * Mathf.Deg2Rad);
        Assert.That(shoulder.z, Is.GreaterThan(NearClip));
        Assert.That(shoulder.y / shoulder.z, Is.LessThan(-tan * 2f), "well below the bottom edge");
        Assert.That(PlayerFistBody.ForearmDiameter, Is.LessThan(PlayerFistBody.FistDiameter), "the fist is thicker than the arm");
    }
}
