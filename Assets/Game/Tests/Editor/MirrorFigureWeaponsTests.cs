using NUnit.Framework;
using PoliticalShift.Characters;
using PoliticalShift.Tools;
using UnityEngine;

/// <summary>
/// The player's weapons and the dressing mirror (#3552): the first-person models are on a layer
/// of their own that the mirror camera leaves out, the figure in the mirror holds the drawn
/// weapon and takes the pose of the player's invisible body (but stands on its own legs), and
/// neither a muzzle through the glass nor the stream's droplets get past a solid surface.
/// Its arms box as a figure seen from the front does (#3579): fists by the chin, the punch straight ahead.
/// </summary>
public class MirrorFigureWeaponsTests
{
    [Test]
    public void TheProject_HasTheFirstPersonLayer()
    {
        int layer = LayerMask.NameToLayer(ToolModels.FirstPersonLayerName);
        Assert.That(layer, Is.GreaterThanOrEqualTo(0), "Tags and Layers: FirstPerson");
        Assert.AreNotEqual(LayerMask.NameToLayer("MirrorOnly"), layer);
        Assert.AreEqual(layer, ToolModels.FirstPersonLayer(-1));
    }

    [Test]
    public void TheMirrorCamera_LeavesOutTheFirstPersonModels_ButShowsTheFigure()
    {
        const int mirror = 8, firstPerson = 9;
        int viewMask = ~(1 << mirror); // the player camera: everything but the mirror figure
        int mask = DressingMirror.MirrorMask(viewMask, mirror, firstPerson);

        Assert.AreEqual(0, mask & (1 << firstPerson), "no fist or gun of the player's view in the mirror");
        Assert.AreNotEqual(0, mask & (1 << mirror), "the figure is");
        Assert.AreNotEqual(0, mask & 1, "the room (Default) is");
        Assert.AreEqual(viewMask | (1 << mirror), DressingMirror.MirrorMask(viewMask, mirror, -1), "without the layer: as before");
    }

    [Test]
    public void TheFigure_HoldsTheDrawnWeapon()
    {
        Assert.AreEqual(MirrorFigureWeapons.Held.Nothing, MirrorFigureWeapons.HeldBy(false, false, false, false));
        Assert.AreEqual(MirrorFigureWeapons.Held.Fists, MirrorFigureWeapons.HeldBy(true, false, false, false));
        Assert.AreEqual(MirrorFigureWeapons.Held.Hammer, MirrorFigureWeapons.HeldBy(false, true, false, false));
        Assert.AreEqual(MirrorFigureWeapons.Held.WaterGun, MirrorFigureWeapons.HeldBy(false, false, true, false));
        Assert.AreEqual(MirrorFigureWeapons.Held.DartBlaster, MirrorFigureWeapons.HeldBy(false, false, false, true));
    }

    [Test]
    public void TheFigure_CopiesArmsAndUpperBody_NotTheLegs()
    {
        Assert.IsTrue(MirrorFigureWeapons.CopiesBone(HumanBodyBones.LeftUpperArm));
        Assert.IsTrue(MirrorFigureWeapons.CopiesBone(HumanBodyBones.RightLowerArm));
        Assert.IsTrue(MirrorFigureWeapons.CopiesBone(HumanBodyBones.RightHand));
        Assert.IsTrue(MirrorFigureWeapons.CopiesBone(HumanBodyBones.Spine));
        Assert.IsFalse(MirrorFigureWeapons.CopiesBone(HumanBodyBones.Hips), "it stands where it stands");
        Assert.IsFalse(MirrorFigureWeapons.CopiesBone(HumanBodyBones.LeftUpperLeg));
        Assert.IsFalse(MirrorFigureWeapons.CopiesBone(HumanBodyBones.RightFoot));
    }

    [Test]
    public void TheModelInTheMirror_ComesOnlyAsCloseAsTheArmIsShort()
    {
        // #3579: the figure's copy of the weapon is where the first-person one is - unless the
        // figure's arm can't reach its grip: then that much nearer the shoulder.
        Vector3 shoulder = new(0.3f, 1.2f, 0f);
        Assert.AreEqual(Vector3.zero, MirrorFigureWeapons.ReachShift(shoulder, shoulder + new Vector3(0f, 0f, 0.4f), 0.6f), "in reach: where it is");

        Vector3 grip = shoulder + new Vector3(0f, -0.3f, 0.9f);
        Vector3 shift = MirrorFigureWeapons.ReachShift(shoulder, grip, 0.6f);
        Assert.AreEqual(0.6f * MirrorFigureWeapons.ReachShare, Vector3.Distance(shoulder, grip + shift), 1e-4f, "just in reach");
        Assert.AreEqual(0f, Vector3.Cross(shift, grip - shoulder).magnitude, 1e-4f, "straight towards the shoulder");
        Assert.That(Vector3.Dot(shift, grip - shoulder), Is.LessThan(0f));
    }

    [Test]
    public void AMuzzleThroughTheGlass_ShootsAlongTheView_NotBackOut()
    {
        // The crosshair is on the mirror 0.5 m ahead, the muzzle 1.2 m ahead: behind the glass.
        Assert.IsTrue(PlayerGun.AimsBehind(new Vector3(0.3f, -0.3f, 1.2f), new Vector3(0f, 0f, 0.5f), Vector3.forward));
        Assert.IsFalse(PlayerGun.AimsBehind(new Vector3(0.3f, -0.3f, 1.2f), new Vector3(0f, 0f, 6f), Vector3.forward), "a target down the room");
    }

    [Test]
    public void SolidThings_AreEverythingButTheUntouchableLayers()
    {
        int mask = ToolModels.SolidMaskOf(2, 9, -1);
        Assert.AreEqual(0, mask & (1 << 2));
        Assert.AreEqual(0, mask & (1 << 9));
        Assert.AreNotEqual(0, mask & 1, "Default (walls, the mirror's glass) is solid");

        int solid = ToolModels.SolidMask;
        Assert.AreEqual(0, solid & (1 << LayerMask.NameToLayer(ToolModels.FirstPersonLayerName)), "not the player's own fists");
        Assert.AreEqual(0, solid & (1 << LayerMask.NameToLayer("MirrorOnly")), "not the mirror figure");
    }

    [Test]
    public void TheFigure_HasACrouchState()
    {
        // The mirror figure crouches with the player (#3570): the figures' controller has the state.
        var controller = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEditor.Animations.AnimatorController>(
            "Assets/Components/CharacterGenerator/Animations/HumanLocomotion.controller");
        Assert.IsNotNull(controller);
        bool found = false;
        foreach (var child in controller.layers[0].stateMachine.states)
            found |= child.state.name == MirrorFigureWeapons.CrouchState && child.state.motion != null;
        Assert.IsTrue(found, "Crouch on the base layer, with a motion");
    }

    [Test]
    public void APunch_CountsFromTheGuard_ToAsFarAsTheBodysFistGoes()
    {
        // #3579: how far the mirror's punch is out follows the player's body.
        Assert.AreEqual(0f, MirrorFigureWeapons.PunchExtension(0.33f, 0.33f, 0.62f), 1e-5f, "in guard");
        Assert.AreEqual(1f, MirrorFigureWeapons.PunchExtension(0.62f, 0.33f, 0.62f), 1e-5f, "at the end of the punch");
        Assert.AreEqual(0.5f, MirrorFigureWeapons.PunchExtension(0.475f, 0.33f, 0.62f), 1e-4f);
        Assert.AreEqual(0f, MirrorFigureWeapons.PunchExtension(0.2f, 0.33f, 0.62f), 1e-5f, "never behind the guard");
        Assert.AreEqual(1f, MirrorFigureWeapons.PunchExtension(0.9f, 0.33f, 0.62f), 1e-5f, "never beyond the punch");
        Assert.AreEqual(0f, MirrorFigureWeapons.PunchExtension(0.5f, 0.5f, 0.5f), 1e-5f, "no punch to speak of");
    }

    [TestCase(1f)]
    [TestCase(-1f)]
    public void ThePunch_GoesStraightAhead_AtChinHeight_TheArmNearlyStraight(float side)
    {
        // A capsule figure (Visual space, kit units): shoulders low at its sides, the chin above them.
        var shoulder = new Vector3(side * 0.48f, 1.1f, 0f);
        var elbow = shoulder + new Vector3(side * 0.35f, 0f, 0f);
        var wrist = elbow + new Vector3(side * 0.35f, 0f, 0f);
        float reach = 0.7f;
        var chin = new Vector3(0f, 1.45f, 0.45f);

        Vector3 goal = MirrorFigureWeapons.PunchGoal(shoulder, reach, chin);
        Vector3 out_ = goal - shoulder;
        Assert.Greater(out_.normalized.z, 0.85f, "ahead, not out to the side");
        Assert.Less(Mathf.Abs(goal.x), Mathf.Abs(shoulder.x), "in towards the middle");
        Assert.Greater(goal.y, shoulder.y, "up, not down at the belly");
        Assert.Less(goal.y, chin.y + 0.05f, "not above the chin");

        // As BoxArms solves it: the wrist short of the mitten's middle, the elbow towards the hint.
        Vector3 wristGoal = goal - out_.normalized * HumanRig.MittenOffset;
        HumanActions.SolveArm(shoulder, elbow, wrist, wristGoal, new Vector3(side, -1f, -0.3f), out Vector3 newElbow, out Vector3 newWrist);
        float angle = Vector3.Angle(shoulder - newElbow, newWrist - newElbow);
        Assert.Greater(angle, 150f, "the punching arm nearly straight");
        Assert.Less(angle, 179f, "not locked stiff");
    }

    [Test]
    public void AFistInTheBelly_GoesInFrontOfIt_OneOutside_StaysWhereItIs()
    {
        // #3579: the guard's fists came out 0.43 off the body's axis, in the 0.5 of the capsule.
        const float radius = 0.5f;
        float need = radius + MirrorFigureWeapons.FistClearance;
        Vector3 guard = new(0.33f, 0.05f, 0.30f);
        Vector3 moved = MirrorFigureWeapons.InFrontOfBody(guard, radius);
        Assert.AreEqual(need, new Vector2(moved.x, moved.z).magnitude, 1e-4f, "just in front of the body, the mitten clear of it");
        Assert.AreEqual(guard.x, moved.x, 1e-6f, "not to the side");
        Assert.AreEqual(guard.y, moved.y, 1e-6f, "not up or down");
        Assert.Greater(moved.z, guard.z, "forward");

        Vector3 punch = new(0.2f, 0.1f, 0.8f);
        Assert.AreEqual(punch, MirrorFigureWeapons.InFrontOfBody(punch, radius), "a punch out in front stays as it is");

        Vector3 behind = new(-0.2f, 0f, -0.1f);
        Vector3 out_ = MirrorFigureWeapons.InFrontOfBody(behind, radius);
        Assert.GreaterOrEqual(new Vector2(out_.x, out_.z).magnitude, need - 1e-4f, "behind the shoulders: out to the side");
        Assert.Less(out_.x, 0f, "on its own side");

        Assert.Greater(MirrorFigureWeapons.FistClearance, 0.085f, "more than the mitten's radius (0.17 wide)");
    }
}
