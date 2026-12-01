using System.Collections.Generic;
using NUnit.Framework;
using PoliticalShift.Guard;
using UnityEditor;
using UnityEngine;

/// <summary>
/// A guard who walks over to a noise (#3577): after turning to it he stands a moment, walks
/// towards it over the NavMesh, brisk but below his own pace - at most WalkDistance, never
/// through a door, never right up to it - looks around there and walks back to where he set
/// off, then turns back.
/// </summary>
public class GuardWalkToNoiseTests
{
    private static GuardHearingSettings Defaults => new();

    [Test]
    public void TheSettings_HaveTheWalk_BriskButNoChase_AndFarEnoughToSee()
    {
        // Tested by the user (#3577): he could come a little quicker and further towards the noise.
        GuardHearingSettings settings = Defaults;
        Assert.That(settings.WalkDistance, Is.InRange(6f, 8f), "far enough to come and see");
        Assert.That(settings.WalkSpeedFactor, Is.InRange(0.6f, 0.7f), "quicker than a cautious look, still below his walk: no chase");
        Assert.Greater(settings.LookAroundSeconds, 0f);
        Assert.That(settings.StopShort, Is.InRange(0.5f, 1f), "close, but not right up to it");

        // A noise 7 m off in the open: he comes up to StopShort of it - with 4 m he stopped halfway.
        var noise = new Vector3(0f, 0f, 7f);
        List<Vector3> way = GuardHearingRules.ApproachPath(new List<Vector3> { Vector3.zero, noise }, noise, settings.WalkDistance, settings.StopShort, null);
        Assert.AreEqual(7f - settings.StopShort, GuardHearingRules.Length(way), 1e-3f);
        var far = new Vector3(0f, 0f, 12f);
        way = GuardHearingRules.ApproachPath(new List<Vector3> { Vector3.zero, far }, far, settings.WalkDistance, settings.StopShort, null);
        Assert.AreEqual(settings.WalkDistance, GuardHearingRules.Length(way), 1e-3f, "further off: as far as he walks");

        var asset = AssetDatabase.LoadAssetAtPath<GuardDaySettings>("Assets/Config/Guards/GuardDaySettings.asset");
        Assert.IsNotNull(asset);
        Assert.Greater(asset.Hearing.WalkDistance, 0f, "the asset has the walk too");
    }

    [Test]
    public void TheWay_IsCutAtTheWalkDistance()
    {
        var path = new List<Vector3> { Vector3.zero, new(10f, 0f, 0f) };
        List<Vector3> way = GuardHearingRules.ApproachPath(path, new Vector3(10f, 0f, 0f), 4f, 1f, null);

        Assert.AreEqual(4f, GuardHearingRules.Length(way), 1e-3f);
        Assert.AreEqual(Vector3.zero, way[0], "it starts where he stands");
    }

    [Test]
    public void TheWay_StopsShortOfTheNoise_AtMostToIt()
    {
        var path = new List<Vector3> { Vector3.zero, new(1.5f, 0f, 0f), new(3f, 0f, 0f) };
        List<Vector3> way = GuardHearingRules.ApproachPath(path, new Vector3(3f, 0f, 0f), 10f, 1f, null);

        Assert.AreEqual(2f, way[way.Count - 1].x, 1e-3f, "1 m short of where it was");
        Assert.AreEqual(2f, GuardHearingRules.Length(way), 1e-3f);
    }

    [Test]
    public void TheWay_DoesNotGoThroughADoor()
    {
        // A door across the corridor at x = 2, 1 m to either side.
        var door = new Doorway(new Vector3(2f, 0f, 0f), Vector3.right, 1f);
        var path = new List<Vector3> { Vector3.zero, new(6f, 0f, 0f) };
        List<Vector3> way = GuardHearingRules.ApproachPath(path, new Vector3(6f, 0f, 0f), 10f, 1f, new[] { door });

        Assert.AreEqual(2f - GuardHearingRules.DoorStop, way[way.Count - 1].x, 1e-3f, "he stops before the door");

        // Past the door's edge the way is free.
        var aside = new List<Vector3> { new(0f, 0f, 3f), new(6f, 0f, 3f) };
        List<Vector3> free = GuardHearingRules.ApproachPath(aside, new Vector3(6f, 0f, 3f), 4f, 1f, new[] { door });
        Assert.AreEqual(4f, GuardHearingRules.Length(free), 1e-3f);
    }

    [Test]
    public void AWayTooShort_IsNoWay()
    {
        var path = new List<Vector3> { Vector3.zero, new(1.2f, 0f, 0f) };
        Assert.IsEmpty(GuardHearingRules.ApproachPath(path, new Vector3(1.2f, 0f, 0f), 4f, 1f, null), "the noise is right next to him");
        Assert.IsEmpty(GuardHearingRules.ApproachPath(path, new Vector3(1.2f, 0f, 0f), 0f, 1f, null), "no distance left");
        Assert.IsEmpty(GuardHearingRules.ApproachPath(null, Vector3.zero, 4f, 1f, null));
    }

    [Test]
    public void ADoorway_IsCrossed_OnlyFromOneSideToTheOther_WithinItsWidth()
    {
        var door = new Doorway(Vector3.zero, Vector3.forward, 1f);
        Assert.IsTrue(door.Crosses(new Vector3(0.5f, 0f, -1f), new Vector3(0.5f, 0f, 1f), out Vector3 at));
        Assert.AreEqual(0f, at.z, 1e-4f);
        Assert.IsFalse(door.Crosses(new Vector3(2f, 0f, -1f), new Vector3(2f, 0f, 1f), out _), "beside it");
        Assert.IsFalse(door.Crosses(new Vector3(0f, 0f, -2f), new Vector3(0f, 0f, -1f), out _), "on one side");
    }

    [Test]
    public void HeLooksAround_ToBothSides_AndEndsFacingTheWay()
    {
        Assert.AreEqual(90f, GuardHearingRules.LookAroundYaw(90f, 60f, 0f, 3f), 1e-3f);
        Assert.AreEqual(150f, GuardHearingRules.LookAroundYaw(90f, 60f, 0.75f, 3f), 1e-3f);
        Assert.AreEqual(30f, GuardHearingRules.LookAroundYaw(90f, 60f, 2.25f, 3f), 1e-3f);
        Assert.AreEqual(90f, GuardHearingRules.LookAroundYaw(90f, 60f, 3f, 3f), 1e-3f);
    }

    [Test]
    public void AWalkingGuard_Hesitates_WalksOver_LooksAround_GoesBack_ThenTurns()
    {
        GuardHearingSettings settings = Defaults;
        var listen = new GuardListen(settings, true);
        var post = new Vector3(1f, 0f, 1f);
        listen.Hear(new Vector3(5f, 0f, 1f), post);

        Assert.AreEqual(ListenPhase.Looking, listen.Phase);
        Assert.AreEqual(post, listen.Origin);
        listen.Tick(settings.HesitateSeconds * 0.5f, true);
        Assert.AreEqual(ListenPhase.Looking, listen.Phase, "a moment facing it first");
        listen.Tick(settings.HesitateSeconds, true);
        Assert.AreEqual(ListenPhase.Approaching, listen.Phase);
        Assert.IsTrue(listen.IsAway);

        listen.Arrived();
        Assert.AreEqual(ListenPhase.LookingAround, listen.Phase);
        listen.Tick(settings.LookAroundSeconds + 0.1f, false);
        Assert.AreEqual(ListenPhase.WalkingBack, listen.Phase, "looking around runs whichever way he faces");

        listen.ReachedOrigin();
        Assert.AreEqual(ListenPhase.Returning, listen.Phase);
        Assert.IsFalse(listen.IsAway);
        listen.Back();
        Assert.AreEqual(ListenPhase.Idle, listen.Phase);
    }

    [Test]
    public void ANewNoiseOnTheWay_KeepsWhereHeSetOff()
    {
        var listen = new GuardListen(Defaults, true);
        var post = new Vector3(1f, 0f, 1f);
        listen.Hear(new Vector3(5f, 0f, 1f), post);
        listen.Tick(10f, true);
        Assert.AreEqual(ListenPhase.Approaching, listen.Phase);

        listen.Hear(new Vector3(5f, 0f, 4f), new Vector3(3f, 0f, 1f));
        Assert.AreEqual(ListenPhase.Looking, listen.Phase);
        Assert.AreEqual(post, listen.Origin, "back to his post in the end, not to where he heard the second one");
    }

    [Test]
    public void OffDutyOnTheWay_HeStillWalksBack_ACancel_LeavesHimToHisRoutine()
    {
        var listen = new GuardListen(Defaults, true);
        listen.Hear(new Vector3(5f, 0f, 1f), Vector3.zero);
        listen.Tick(10f, true);
        listen.GoBack();
        Assert.AreEqual(ListenPhase.WalkingBack, listen.Phase);

        listen.Cancel();
        Assert.AreEqual(ListenPhase.Idle, listen.Phase, "a chase or an errand takes him from where he is");
    }

    [Test]
    public void AGuardWhoStays_OnlyTurns_AsBefore()
    {
        GuardHearingSettings settings = Defaults;
        var listen = new GuardListen(settings);
        listen.Hear(new Vector3(5f, 0f, 1f));
        listen.Tick(settings.LookSeconds + 0.1f, true);
        Assert.AreEqual(ListenPhase.Returning, listen.Phase);
        Assert.IsFalse(listen.IsAway);
    }

    [Test]
    public void TheGuard_WalksAlongHisWay_SlowlyThere_AtHisPaceBack()
    {
        var go = new GameObject("Guard");
        try
        {
            GuardHearing hearing = GuardHearing.Apply(go.transform, Defaults, () => true);
            hearing.WalksToNoise = true;
            hearing.WalkSpeed = 1.2f;
            Assert.IsTrue(hearing.Listen.Walks);

            // Without a NavMesh the way is straight; a noise 5 m ahead.
            hearing.Listen.Hear(new Vector3(0f, 0f, 5f), Vector3.zero);
            Assert.IsTrue(hearing.Steer(null, 2f), "he turns and hesitates");
            Assert.AreEqual(ListenPhase.Approaching, hearing.Listen.Phase);

            hearing.Steer(null, 1f);
            float slow = go.transform.position.z;
            Assert.AreEqual(1.2f * Defaults.WalkSpeedFactor, slow, 1e-3f, "one second at the slow pace");

            for (int i = 0; i < 40 && hearing.Listen.Phase == ListenPhase.Approaching; i++)
            {
                hearing.Steer(null, 0.5f);
            }

            Assert.AreEqual(ListenPhase.LookingAround, hearing.Listen.Phase);
            Assert.AreEqual(5f - Defaults.StopShort, go.transform.position.z, 1e-3f, "short of the noise");

            for (int i = 0; i < 40 && hearing.Listen.Phase != ListenPhase.Returning; i++)
            {
                hearing.Steer(null, 0.25f);
            }

            Assert.AreEqual(ListenPhase.Returning, hearing.Listen.Phase);
            Assert.AreEqual(0f, go.transform.position.z, 1e-3f, "back where he set off");
            Assert.IsFalse(hearing.Steer(null, 0.1f), "without a way to turn back the routine has him");
            Assert.AreEqual(ListenPhase.Idle, hearing.Listen.Phase);
        }
        finally
        {
            Object.DestroyImmediate(go);
        }
    }
}
