using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PoliticalShift.Counting;
using UnityEngine;

/// <summary>
/// The poll workers' end of the night (#3589): after the last box they chat in the counting room,
/// then in the corridor, wave each other goodbye on the sidewalk and go home - in that order, for
/// the times of the settings, standing in a little circle facing each other, and in the end all
/// of them are gone.
/// </summary>
public class HelperFarewellTests
{
    private CountingSettings m_Settings;

    [SetUp]
    public void SetUp()
    {
        m_Settings = CountingSettings.CreateDefault();
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(m_Settings);
    }

    [Test]
    public void ItBegins_OnlyWhenEveryBoxIsCounted_AndThePollsAreClosed()
    {
        var done = new[] { UrnPlace.Counted, UrnPlace.Counted };
        Assert.IsTrue(FarewellRules.AllCounted(done, false));
        Assert.IsFalse(FarewellRules.AllCounted(done, true), "votes may still come in");
        Assert.IsFalse(FarewellRules.AllCounted(new[] { UrnPlace.Counted, UrnPlace.Helper }, false), "one is still being counted");
        Assert.IsFalse(FarewellRules.AllCounted(new[] { UrnPlace.Counted, UrnPlace.Platform }, false), "one still waits");
        Assert.IsFalse(FarewellRules.AllCounted(new UrnPlace[0], false), "no boxes, no night's work done");
    }

    [Test]
    public void TheStations_ComeInOrder_RoomCorridorStreet()
    {
        var order = new List<FarewellStage>();
        FarewellStage stage = FarewellStage.Working;
        for (int i = 0; i < 12; i++)
        {
            order.Add(stage);
            stage = FarewellRules.Next(stage);
        }

        CollectionAssert.AreEqual(new[]
        {
            FarewellStage.Working, FarewellStage.Done,
            FarewellStage.ToRoomCircle, FarewellStage.ChatInRoom,
            FarewellStage.ToCorridorCircle, FarewellStage.ChatInCorridor,
            FarewellStage.ToStreetCircle, FarewellStage.Waving,
            FarewellStage.GoingHome, FarewellStage.Gone, FarewellStage.Gone, FarewellStage.Gone,
        }, order);
    }

    [Test]
    public void TheTimes_ComeFromTheSettings_AndTheWalkIsSlow()
    {
        Assert.AreEqual(m_Settings.ChatInRoomSeconds, FarewellRules.Seconds(FarewellStage.ChatInRoom, m_Settings));
        Assert.AreEqual(m_Settings.ChatInCorridorSeconds, FarewellRules.Seconds(FarewellStage.ChatInCorridor, m_Settings));
        Assert.AreEqual(m_Settings.WaveSeconds, FarewellRules.Seconds(FarewellStage.Waving, m_Settings));
        Assert.AreEqual(m_Settings.FarewellDelay, FarewellRules.Seconds(FarewellStage.Done, m_Settings));
        Assert.AreEqual(0f, FarewellRules.Seconds(FarewellStage.ToStreetCircle, m_Settings), "a walk ends when they are there");
        Assert.Greater(m_Settings.ChatInRoomSeconds, 0f);
        Assert.Greater(m_Settings.ChatInCorridorSeconds, 0f);
        Assert.Greater(m_Settings.WaveSeconds, 0f);
        Assert.Less(m_Settings.FarewellWalkSpeed, m_Settings.HelperWalkSpeed, "slower than at work");
    }

    [Test]
    public void TheFarewell_WaitsForEverybody_ChatsForItsTime_AndEndsGone()
    {
        var farewell = new Farewell(m_Settings);
        Assert.IsFalse(farewell.Tick(100f, true), "nothing before the last box");
        farewell.Begin();
        Assert.AreEqual(FarewellStage.Done, farewell.Stage);

        farewell.Tick(m_Settings.FarewellDelay + 0.01f, true);
        Assert.AreEqual(FarewellStage.ToRoomCircle, farewell.Stage);
        Assert.IsFalse(farewell.Tick(100f, false), "somebody is still on his way");
        farewell.Tick(0f, true);
        Assert.AreEqual(FarewellStage.ChatInRoom, farewell.Stage);

        farewell.Tick(m_Settings.ChatInRoomSeconds - 0.5f, true);
        Assert.AreEqual(FarewellStage.ChatInRoom, farewell.Stage, "not before its time");
        farewell.Tick(1f, true);
        Assert.AreEqual(FarewellStage.ToCorridorCircle, farewell.Stage);

        var seen = new List<FarewellStage> { farewell.Stage };
        for (int i = 0; i < 100 && farewell.Stage != FarewellStage.Gone; i++)
        {
            if (farewell.Tick(1f, true))
            {
                seen.Add(farewell.Stage);
            }
        }

        Assert.AreEqual(FarewellStage.Gone, farewell.Stage, "in the end all of them are gone");
        CollectionAssert.AreEqual(new[]
        {
            FarewellStage.ToCorridorCircle, FarewellStage.ChatInCorridor, FarewellStage.ToStreetCircle,
            FarewellStage.Waving, FarewellStage.GoingHome, FarewellStage.Gone,
        }, seen);
    }

    [Test]
    public void TheyStandInALittleCircle_FacingEachOther()
    {
        var middle = new Vector3(3f, 0f, -2f);
        List<Vector3> places = FarewellRules.Circle(middle, 4, 0.75f, 30f);

        Assert.AreEqual(4, places.Count);
        foreach (Vector3 place in places)
        {
            Assert.AreEqual(0.75f, Vector3.Distance(place, middle), 1e-4f);
            Vector3 facing = FarewellRules.FaceIn(place, middle) * Vector3.forward;
            Assert.Greater(Vector3.Dot(facing, (middle - place).normalized), 0.999f, "into the middle");
        }

        Assert.AreEqual(Vector3.Distance(places[0], places[1]), Vector3.Distance(places[1], places[2]), 1e-4f, "evenly spaced");
    }

    [Test]
    public void EverybodyGetsAPlace_InTheOrderTheyComeFrom()
    {
        var middle = Vector3.zero;
        List<Vector3> places = FarewellRules.Circle(middle, 4, 1f, 0f); // north, east, south, west
        var from = new List<Vector3> { new(-5f, 0f, 0f), new(0f, 0f, 5f), new(5f, 0f, 0f), new(0f, 0f, -5f) };

        int[] assigned = FarewellRules.Assign(from, places, middle);

        CollectionAssert.AreEquivalent(new[] { 0, 1, 2, 3 }, assigned, "each place once");
        for (int i = 0; i < from.Count; i++)
        {
            Vector3 nearest = places.OrderBy(p => (p - from[i]).sqrMagnitude).First();
            Assert.AreEqual(nearest, places[assigned[i]], $"walker {i} takes the place on his side");
        }
    }

    [Test]
    public void InTheCorridor_TheyMeetOnTheSideAwayFromTheSupervisor()
    {
        Vector3 door = Vector3.zero;
        Vector3 right = Vector3.right;
        Assert.AreEqual(-1f, FarewellRules.AwaySide(door, right, new Vector3(6f, 0f, 1f)), "he comes from the right");
        Assert.AreEqual(1f, FarewellRules.AwaySide(door, right, new Vector3(-6f, 0f, 1f)), "he comes from the left");
    }
}
