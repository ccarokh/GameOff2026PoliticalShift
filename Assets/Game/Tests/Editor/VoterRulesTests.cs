using UnityEngine;
using NUnit.Framework;
using PoliticalShift.Voters;

public class VoterRulesTests
{
    [TestCase(0, false)]
    [TestCase(1, false)]
    [TestCase(2, false)]
    [TestCase(3, true)]
    [TestCase(10, true)]
    public void CanTakeBooth_KeepsTwoFree(int freeBooths, bool canTake)
    {
        Assert.AreEqual(canTake, VoterRules.CanTakeBooth(freeBooths, VoterRules.DefaultKeepFreeBooths));
    }

    [Test]
    public void CanTakeBooth_TenBooths_AtMostEightVoters()
    {
        int free = 10, taken = 0;
        while (VoterRules.CanTakeBooth(free, 2))
        {
            free--;
            taken++;
        }

        Assert.AreEqual(8, taken);
        Assert.AreEqual(2, free);
    }

    [Test]
    public void CanTakeBooth_KeepFreeIsAdjustable()
    {
        Assert.IsTrue(VoterRules.CanTakeBooth(1, 0));
        Assert.IsFalse(VoterRules.CanTakeBooth(0, 0));
        Assert.IsFalse(VoterRules.CanTakeBooth(3, 3));
        Assert.IsTrue(VoterRules.CanTakeBooth(4, 3));
        Assert.IsTrue(VoterRules.CanTakeBooth(1, -1), "negative counts as 0");
    }

    [TestCase(false, false, true)]
    [TestCase(true, false, false)]
    [TestCase(false, true, false)]
    [TestCase(true, true, false)]
    public void ShouldSpawn_OnlyWithNobodyOutsideAndRoomInTheQueue(bool outsideWaiting, bool queueFull, bool spawn)
    {
        Assert.AreEqual(spawn, VoterRules.ShouldSpawn(outsideWaiting, queueFull));
    }

    [TestCase(true, false, false, true)]
    [TestCase(false, false, false, false)]
    [TestCase(false, true, false, false)]
    [TestCase(true, true, false, false)]
    [TestCase(true, false, true, false)]
    public void ShouldSpawn_OnlyWhileThePollingStationIsOpen(bool open, bool outsideWaiting, bool queueFull, bool spawn)
    {
        Assert.AreEqual(spawn, VoterRules.ShouldSpawn(open, outsideWaiting, queueFull));
    }

    [Test]
    public void StartCount_StaysInTheRange()
    {
        var range = new UnityEngine.Vector2Int(3, 6);

        Assert.AreEqual(3, VoterRules.StartCount(range, 0f, 10));
        Assert.AreEqual(4, VoterRules.StartCount(range, 0.3f, 10));
        Assert.AreEqual(6, VoterRules.StartCount(range, 0.999f, 10));
        Assert.AreEqual(6, VoterRules.StartCount(range, 1f, 10), "roll 1 must not give 7");
    }

    [Test]
    public void StartCount_LimitedByThePlaces()
    {
        Assert.AreEqual(5, VoterRules.StartCount(new UnityEngine.Vector2Int(3, 6), 0.999f, 5));
        Assert.AreEqual(2, VoterRules.StartCount(new UnityEngine.Vector2Int(3, 6), 0f, 2));
        Assert.AreEqual(0, VoterRules.StartCount(new UnityEngine.Vector2Int(3, 6), 0.5f, 0));
    }

    [Test]
    public void StartCount_SwappedOrNegativeRange()
    {
        Assert.AreEqual(3, VoterRules.StartCount(new UnityEngine.Vector2Int(6, 3), 0f, 10));
        Assert.AreEqual(0, VoterRules.StartCount(new UnityEngine.Vector2Int(-2, 0), 0f, 10));
    }

    [TestCase(0f, Party.Blue)]
    [TestCase(0.64f, Party.Blue)]
    [TestCase(0.65f, Party.Red)]
    [TestCase(0.99f, Party.Red)]
    public void RollParty_OpponentBelowTheShare(float roll, Party expected)
    {
        // Player Red, opponent Blue, 65 % for the opponent.
        Assert.AreEqual(expected, VoterRules.RollParty(0.65f, roll, Party.Red, Party.Blue));
    }

    [Test]
    public void RollParty_ShareZeroOrOne()
    {
        Assert.AreEqual(Party.Red, VoterRules.RollParty(0f, 0f, Party.Red, Party.Blue));
        Assert.AreEqual(Party.Blue, VoterRules.RollParty(1f, 0.999f, Party.Red, Party.Blue));
        Assert.AreEqual(Party.Blue, VoterRules.RollParty(2f, 0.999f, Party.Red, Party.Blue), "clamped to 1");
    }

    [Test]
    public void RollParty_PlayerBlue_OpponentIsRed()
    {
        Assert.AreEqual(Party.Red, VoterRules.RollParty(0.65f, 0.1f, Party.Blue, Party.Red));
        Assert.AreEqual(Party.Blue, VoterRules.RollParty(0.65f, 0.9f, Party.Blue, Party.Red));
    }

    [Test]
    public void RollParty_ShareMatchesOverManyRolls()
    {
        var random = new System.Random(1234);
        int opponent = 0;
        const int Rolls = 10000;
        for (int i = 0; i < Rolls; i++)
        {
            if (VoterRules.RollParty(0.65f, (float)random.NextDouble(), Party.Red, Party.Blue) == Party.Blue)
            {
                opponent++;
            }
        }

        Assert.AreEqual(0.65, opponent / (double)Rolls, 0.02);
    }

    [Test]
    public void CountsVote_OnlyWhenStillVotingAtTheEnd()
    {
        Assert.IsTrue(VoterRules.CountsVote(VoterState.Voting, 4f, 4f));
        Assert.IsTrue(VoterRules.CountsVote(VoterState.Voting, 4.1f, 4f));
        Assert.IsFalse(VoterRules.CountsVote(VoterState.Voting, 3.9f, 4f), "time not over yet");
    }

    [TestCase(VoterState.KnockedOut)]
    [TestCase(VoterState.Fleeing)]
    [TestCase(VoterState.Leaving)]
    [TestCase(VoterState.Fighting)]
    [TestCase(VoterState.WalkingToBooth)]
    public void CountsVote_NeverWhenNotVoting(VoterState state)
    {
        Assert.IsFalse(VoterRules.CountsVote(state, 10f, 4f));
    }

    [Test]
    public void PickStreetEnd_EachEndAsLikely()
    {
        // #3563: voters come from either end of the sidewalk.
        Assert.AreEqual(-1, VoterRules.PickStreetEnd(0, 0.5f), "no ends");
        Assert.AreEqual(0, VoterRules.PickStreetEnd(2, 0f));
        Assert.AreEqual(0, VoterRules.PickStreetEnd(2, 0.49f));
        Assert.AreEqual(1, VoterRules.PickStreetEnd(2, 0.5f));
        Assert.AreEqual(1, VoterRules.PickStreetEnd(2, 1f), "roll 1 stays in range");
        Assert.AreEqual(0, VoterRules.PickStreetEnd(1, 0.99f));
    }

    [Test]
    public void ShouldSendWalker_OnlyWhileOpen_AndWhileThereArePlaces()
    {
        // #3563: voters set off along the sidewalk; whoever arrives at the gate finds a place.
        Assert.IsTrue(VoterRules.ShouldSendWalker(true, 0, 16, 0, 11));
        Assert.IsFalse(VoterRules.ShouldSendWalker(false, 0, 16, 0, 11), "closed");
        Assert.IsFalse(VoterRules.ShouldSendWalker(true, 16, 16, 0, 40), "enough on their way");
        Assert.IsFalse(VoterRules.ShouldSendWalker(true, 6, 16, 5, 11), "the ones coming fill the places left");
        Assert.IsTrue(VoterRules.ShouldSendWalker(true, 5, 16, 5, 11));

        // The line on the sidewalk in front of the gate counts as places too: 14 at the door + 36.
        Assert.IsTrue(VoterRules.ShouldSendWalker(true, 30, 32, 14, 50), "the door is full, the street line is not");
        Assert.IsFalse(VoterRules.ShouldSendWalker(true, 30, 32, 20, 50), "every place taken or promised");
    }

    [Test]
    public void UpdateEvery_SlowerOnlyFarAndUnseen()
    {
        // #3563: the walkers on the far stretches of the sidewalk.
        Assert.AreEqual(VoterRules.FarUpdateEvery, VoterRules.UpdateEvery(VoterRules.FarDistance + 1f, false));
        Assert.Greater(VoterRules.FarUpdateEvery, 1);
        Assert.AreEqual(1, VoterRules.UpdateEvery(VoterRules.FarDistance + 1f, true), "a camera sees it (a window, the CCTV)");
        Assert.AreEqual(1, VoterRules.UpdateEvery(VoterRules.FarDistance - 1f, false), "near the player");
        Assert.AreEqual(1, VoterRules.UpdateEvery(0f, false));
    }

    [Test]
    public void CastsShadow_OnlyNearThePlayer()
    {
        // #3563: no shadow pass for the far walkers.
        Assert.IsTrue(VoterRules.CastsShadow(0f));
        Assert.IsTrue(VoterRules.CastsShadow(VoterRules.ShadowDistance));
        Assert.IsFalse(VoterRules.CastsShadow(VoterRules.ShadowDistance + 0.5f));
        Assert.Less(VoterRules.ShadowDistance, VoterRules.FarDistance, "a far voter casts none");
    }

    [Test]
    public void PointAlong_IsThatShareOfTheWay_FacingAlongIt()
    {
        var way = new[] { new Vector3(0f, 0f, 100f), new Vector3(0f, 0f, 20f), new Vector3(4f, 0f, 20f) };
        Assert.AreEqual(new Vector3(0f, 0f, 100f), VoterRules.PointAlong(way, 0f, out _));
        Vector3 half = VoterRules.PointAlong(way, 0.5f, out Vector3 heading);
        Assert.AreEqual(58f, half.z, 1e-3f, "42 of 84 m");
        Assert.AreEqual(Vector3.back, heading);
        Assert.AreEqual(new Vector3(4f, 0f, 20f), VoterRules.PointAlong(way, 1f, out heading));
        Assert.AreEqual(Vector3.right, heading);
    }

    // #3578: after closing nobody lines up at the gate.
    [Test]
    public void ArrivalAtGate_Closed_GoesHome_WhateverIsFree()
    {
        Assert.AreEqual(GateArrival.Home, VoterRules.ArrivalAtGate(false, true, true, false, false, false));
        Assert.AreEqual(GateArrival.Home, VoterRules.ArrivalAtGate(false, false, false, false, false, false));
    }

    [Test]
    public void ArrivalAtGate_Open_InsideOutsideStreet_ThenHome()
    {
        Assert.AreEqual(GateArrival.Queue, VoterRules.ArrivalAtGate(true, true, true, false, false, false));
        Assert.AreEqual(GateArrival.Outside, VoterRules.ArrivalAtGate(true, true, false, false, false, false), "somebody waits outside");
        Assert.AreEqual(GateArrival.Outside, VoterRules.ArrivalAtGate(true, true, true, false, true, false), "the queue inside is full");
        Assert.AreEqual(GateArrival.Street, VoterRules.ArrivalAtGate(true, false, false, false, false, false), "a line on the sidewalk");
        Assert.AreEqual(GateArrival.Street, VoterRules.ArrivalAtGate(true, true, false, true, true, false), "outside full");
        Assert.AreEqual(GateArrival.Home, VoterRules.ArrivalAtGate(true, false, false, true, true, true), "no place at all");
    }

    [Test]
    public void LinesMove_OnlyWhileOpen()
    {
        Assert.IsTrue(VoterRules.LinesMove(true));
        Assert.IsFalse(VoterRules.LinesMove(false));
    }
}
