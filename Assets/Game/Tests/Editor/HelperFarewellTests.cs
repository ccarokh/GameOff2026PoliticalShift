using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PoliticalShift.Counting;
using UnityEngine;

/// <summary>
/// The poll workers' end of the night (#3589): each one with nothing left to count waits in the middle of the
/// counting room; as soon as nothing is left for any of them they chat there,
/// then in the corridor, wave each other goodbye on the sidewalk and go home - in that order, for
/// the times of the settings, standing in a little circle facing each other, and in the end all
/// of them are gone. Short of night they chat less and walk faster, so they still wave before the end.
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
    public void ItBegins_AsSoonAsNothingIsLeftForThePollWorkers_AndThePollsAreClosed()
    {
        var done = new[] { UrnPlace.Counted, UrnPlace.Counted };
        Assert.IsTrue(FarewellRules.NothingLeftForHelpers(done, false));
        Assert.IsFalse(FarewellRules.NothingLeftForHelpers(done, true), "votes may still come in");
        Assert.IsFalse(FarewellRules.NothingLeftForHelpers(new[] { UrnPlace.Counted, UrnPlace.Helper }, false), "one is still being counted");
        Assert.IsFalse(FarewellRules.NothingLeftForHelpers(new[] { UrnPlace.Counted, UrnPlace.Platform }, false), "one still waits");
        Assert.IsFalse(FarewellRules.NothingLeftForHelpers(new[] { UrnPlace.Counted, UrnPlace.VotingRoom }, false), "one is still to come");
        Assert.IsFalse(FarewellRules.NothingLeftForHelpers(new UrnPlace[0], false), "no boxes, no night's work done");

        // The boxes the player has are his to count: they don't keep the poll workers (#3589).
        Assert.IsTrue(FarewellRules.NothingLeftForHelpers(new[] { UrnPlace.Counted, UrnPlace.Player }, false));
        Assert.IsTrue(FarewellRules.NothingLeftForHelpers(new[] { UrnPlace.Counted, UrnPlace.Table }, false));
    }

    /// <summary>
    /// The last box in the player's hands (#3589): it doesn't keep the poll workers, and one of
    /// them still walking back to his seat - from that very box, taken from under his nose -
    /// joins the farewell from where he is instead of keeping them all at their tables.
    /// </summary>
    [Test]
    public void TheLastBoxInThePlayersHands_TheyGo_AlsoOneStillWalkingBack()
    {
        var places = new[] { UrnPlace.Counted, UrnPlace.Counted, UrnPlace.Player };
        Assert.IsTrue(FarewellRules.NothingLeftForHelpers(places, false));

        Assert.IsTrue(FarewellRules.ReadyForFarewell(false, true, null), "sitting at his table");
        Assert.IsTrue(FarewellRules.ReadyForFarewell(false, false, null), "walking back to his seat, empty-handed");
        Assert.IsTrue(FarewellRules.ReadyForFarewell(false, false, UrnPlace.Player), "after the box the player took");
        Assert.IsTrue(FarewellRules.ReadyForFarewell(true, false, UrnPlace.Helper), "out of it");
        Assert.IsFalse(FarewellRules.ReadyForFarewell(false, false, UrnPlace.Helper), "a box at his table: he finishes it first");
        Assert.IsFalse(FarewellRules.ReadyForFarewell(false, false, UrnPlace.Platform), "on his way to a box");
    }

    /// <summary>
    /// Done for now (#3589): a box waits for a poll worker while it is still to come from the
    /// voting room or stands on a platform with nobody on the way to it - not one somebody has
    /// taken, is counting, or the player has.
    /// </summary>
    [Test]
    public void ABoxWaitsForAPollWorker_OnlyIfNobodyHasItYet()
    {
        Assert.IsTrue(FarewellRules.WaitsForAHelper(UrnPlace.VotingRoom, false));
        Assert.IsTrue(FarewellRules.WaitsForAHelper(UrnPlace.Platform, false), "put back by the player, say");
        Assert.IsFalse(FarewellRules.WaitsForAHelper(UrnPlace.Platform, true), "somebody is on the way to it");
        Assert.IsFalse(FarewellRules.WaitsForAHelper(UrnPlace.Helper, false));
        Assert.IsFalse(FarewellRules.WaitsForAHelper(UrnPlace.Player, false));
        Assert.IsFalse(FarewellRules.WaitsForAHelper(UrnPlace.Table, false));
        Assert.IsFalse(FarewellRules.WaitsForAHelper(UrnPlace.Counted, false));
    }

    /// <summary>
    /// Every poll worker with nothing left to count goes to the middle of the room (#3589); one
    /// stays at - or comes back to - his table for every box that waits for them, and while the
    /// polls are open nobody goes.
    /// </summary>
    [Test]
    public void TheOnesNotNeeded_GoToTheMiddle_ABoxCallsOneBack()
    {
        Assert.AreEqual(0, FarewellRules.NeededAtTables(0, false, 3), "nothing left: all three go to the middle");
        Assert.AreEqual(1, FarewellRules.NeededAtTables(1, false, 3), "a box comes back: one goes to his table");
        Assert.AreEqual(3, FarewellRules.NeededAtTables(5, false, 3), "more boxes than free hands: all stay");
        Assert.AreEqual(3, FarewellRules.NeededAtTables(0, true, 3), "votes may still come in");
        Assert.AreEqual(0, FarewellRules.NeededAtTables(2, false, 0), "nobody free");
        Assert.AreEqual(0, FarewellRules.NeededAtTables(-1, false, 2));
    }

    /// <summary>
    /// Reporting a poll worker (#3682): only while a box is still open for them. With the last
    /// one counted - or the last one in the player's hands - there is nobody left to catch, and
    /// the prompt goes without a word. Never while they leave, never twice, never by day.
    /// </summary>
    [Test]
    public void AfterTheLastBox_NoPollWorkerCanBeReported()
    {
        var counting = new[] { UrnPlace.Counted, UrnPlace.Helper };
        Assert.IsTrue(FarewellRules.CanReport(true, false, false, false, counting), "one still at a table");
        Assert.IsTrue(FarewellRules.CanReport(true, false, false, false, new[] { UrnPlace.Platform }), "one still waiting");
        Assert.IsTrue(FarewellRules.CanReport(true, false, false, false, new[] { UrnPlace.VotingRoom }), "one still to come");

        Assert.IsFalse(FarewellRules.CanReport(true, false, false, false, new[] { UrnPlace.Counted, UrnPlace.Counted }), "the last box is counted");
        Assert.IsFalse(FarewellRules.CanReport(true, false, false, false, new[] { UrnPlace.Counted, UrnPlace.Player }), "the last one is the player's");
        Assert.IsFalse(FarewellRules.CanReport(true, false, false, false, new[] { UrnPlace.Counted, UrnPlace.Table }), "on the player's table");
        Assert.IsFalse(FarewellRules.CanReport(true, false, false, false, new UrnPlace[0]), "no boxes at all");

        Assert.IsFalse(FarewellRules.CanReport(true, false, false, true, counting), "on his way home");
        Assert.IsFalse(FarewellRules.CanReport(true, false, true, false, counting), "reported already");
        Assert.IsFalse(FarewellRules.CanReport(true, true, false, false, counting), "out of it");
        Assert.IsFalse(FarewellRules.CanReport(false, false, false, false, counting), "by day");
    }

    [Test]
    public void WithTimeEnough_TheyChatInFull_AndWalkSlowly()
    {
        FarewellPlan plan = Plan(secondsLeft: 300f, walkMetres: 40f);
        Assert.AreEqual(1f, plan.ChatScale);
        Assert.AreEqual(m_Settings.FarewellWalkSpeed, plan.Pace, 1e-5f);
    }

    [TestCase(70f)]
    [TestCase(50f)]
    [TestCase(35f)]
    public void ShortOfTime_TheyChatLessFirst_ThenWalkFaster_AndStillWaveBeforeTheEnd(float secondsLeft)
    {
        const float walk = 40f;
        FarewellPlan plan = Plan(secondsLeft, walk);
        float chats = m_Settings.ChatInRoomSeconds + m_Settings.ChatInCorridorSeconds;
        Assert.Less(plan.ChatScale, 1f, "less chatting");
        Assert.GreaterOrEqual(plan.ChatScale * chats, 2f * FarewellRules.MinChatSeconds - 1e-4f, "but they do chat");
        Assert.LessOrEqual(plan.Pace, m_Settings.HelperWalkSpeed + 1e-5f, "no faster than they walk at work");

        float needed = m_Settings.FarewellDelay + plan.ChatScale * chats + walk / (plan.Pace * FarewellRules.PaceEfficiency) + m_Settings.WaveSeconds;
        bool fits = needed <= secondsLeft - FarewellRules.SpareSeconds + 1e-3f;
        bool atFullSpeed = Mathf.Approximately(plan.Pace, m_Settings.HelperWalkSpeed) && Mathf.Approximately(plan.ChatScale * chats, 2f * FarewellRules.MinChatSeconds);
        Assert.IsTrue(fits || atFullSpeed, $"{secondsLeft} s left: needs {needed:0.0} s - out and waving before the end, or as quick as they can");
        if (plan.ChatScale * chats > 2f * FarewellRules.MinChatSeconds + 1e-3f)
        {
            Assert.AreEqual(m_Settings.FarewellWalkSpeed, plan.Pace, 1e-4f, "the pace goes up only once the chats are as short as they get");
        }
    }

    [Test]
    public void OneChatLeft_ItGetsShorter_ButNotBelowTheLeast()
    {
        FarewellPlan plan = FarewellRules.Plan(20f, 20f, 0f, m_Settings.ChatInCorridorSeconds, m_Settings.WaveSeconds,
            m_Settings.FarewellWalkSpeed, m_Settings.HelperWalkSpeed, 1);
        Assert.GreaterOrEqual(plan.ChatScale * m_Settings.ChatInCorridorSeconds, FarewellRules.MinChatSeconds - 1e-4f);
        Assert.Less(plan.ChatScale, 1f);

        var farewell = new Farewell(m_Settings);
        farewell.Begin();
        farewell.Shorten(1f);
        Assert.AreEqual(Mathf.Min(1f, m_Settings.FarewellDelay), farewell.Left, 1e-5f, "only ever shorter");
        farewell.Shorten(100f);
        Assert.AreEqual(Mathf.Min(1f, m_Settings.FarewellDelay), farewell.Left, 1e-5f);
    }

    [Test]
    public void TheChats_LastTheirShareOfTheTime()
    {
        var farewell = new Farewell(m_Settings) { ChatScale = 0.5f };
        farewell.Begin();
        farewell.Tick(m_Settings.FarewellDelay + 0.01f, true);
        farewell.Tick(0f, true);
        Assert.AreEqual(FarewellStage.ChatInRoom, farewell.Stage);
        Assert.AreEqual(m_Settings.ChatInRoomSeconds * 0.5f, farewell.Left, 1e-4f);
    }

    [Test]
    public void TheyHaveSomethingToSay_AndSayGoodbye()
    {
        Assert.Greater(FarewellRules.ChatLines.Length, 4);
        Assert.Greater(FarewellRules.ByeLines.Length, 2);
        Assert.IsTrue(FarewellRules.ChatLines.Concat(FarewellRules.ByeLines).All(line => !string.IsNullOrWhiteSpace(line)));
    }

    private FarewellPlan Plan(float secondsLeft, float walkMetres)
    {
        return FarewellRules.Plan(secondsLeft, walkMetres, m_Settings.FarewellDelay,
            m_Settings.ChatInRoomSeconds + m_Settings.ChatInCorridorSeconds, m_Settings.WaveSeconds,
            m_Settings.FarewellWalkSpeed, m_Settings.HelperWalkSpeed);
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
