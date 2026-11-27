using System.Collections.Generic;
using NUnit.Framework;
using PoliticalShift.Voters;
using UnityEngine;

/**
 * The rare voter with his own blaster: when he turns up, who joins in when he is hit, when it
 * is over, and that the player's blaster is gone for that day only.
 */
public class FlashmobRulesTests
{
    [Test]
    public void Chance_OnlyOnceThePlayerOwnsABlaster()
    {
        Assert.IsFalse(FlashmobRules.IsBlasterVoter(false, false, false, 0f, 1f), "no blaster bought: never");
        Assert.IsTrue(FlashmobRules.IsBlasterVoter(true, false, false, 0f, 0.01f));
    }

    [Test]
    public void Chance_IsTheSetting()
    {
        Assert.IsTrue(FlashmobRules.IsBlasterVoter(true, false, false, 0.0099f, 0.01f));
        Assert.IsFalse(FlashmobRules.IsBlasterVoter(true, false, false, 0.01f, 0.01f));
        Assert.IsFalse(FlashmobRules.IsBlasterVoter(true, false, false, 0f, 0f), "chance 0: never");
        Assert.AreEqual(0.01f, FlashmobRules.DefaultChance);
    }

    [Test]
    public void AtMostOneAtATime_AndNoneDuringTheBattle()
    {
        Assert.IsFalse(FlashmobRules.IsBlasterVoter(true, true, false, 0f, 1f), "one is around already");
        Assert.IsFalse(FlashmobRules.IsBlasterVoter(true, false, true, 0f, 1f), "the battle runs");
    }

    [Test]
    public void Chance_OverManyVoters_IsAboutOnePercent()
    {
        var random = new System.Random(3);
        int hits = 0;
        const int voters = 20000;
        for (int i = 0; i < voters; i++)
        {
            if (FlashmobRules.IsBlasterVoter(true, false, false, (float)random.NextDouble(), 0.01f))
            {
                hits++;
            }
        }

        Assert.That(hits / (float)voters, Is.InRange(0.008f, 0.012f));
    }

    [Test]
    public void Radius_FlatDistance()
    {
        var origin = new Vector3(0f, 0f, 0f);

        Assert.IsTrue(FlashmobRules.InRadius(origin, new Vector3(12f, 0f, 0f), 12f));
        Assert.IsTrue(FlashmobRules.InRadius(origin, new Vector3(6f, 5f, 6f), 12f), "height doesn't count");
        Assert.IsFalse(FlashmobRules.InRadius(origin, new Vector3(9f, 0f, 9f), 12f));
    }

    [TestCase(VoterState.Waiting, false, true)]
    [TestCase(VoterState.WalkingToBooth, false, true)]
    [TestCase(VoterState.Voting, false, false)]
    [TestCase(VoterState.Leaving, false, false)]
    [TestCase(VoterState.Fleeing, false, false)]
    [TestCase(VoterState.Fighting, false, false)]
    [TestCase(VoterState.KnockedOut, false, false)]
    [TestCase(VoterState.Waiting, true, false)]
    public void WhoJoins(VoterState state, bool nerfedOrWet, bool joins)
    {
        Assert.AreEqual(joins, FlashmobRules.CanJoin(state, nerfedOrWet));
    }

    [Test]
    public void Over_OnceEverybodyIsDisarmed()
    {
        Assert.IsFalse(FlashmobRules.IsOver(3));
        Assert.IsFalse(FlashmobRules.IsOver(1), "the player alone still counts");
        Assert.IsTrue(FlashmobRules.IsOver(0));
    }

    [Test]
    public void PlayerBlaster_TakenForThatDayOnly()
    {
        Assert.IsFalse(FlashmobRules.IsBlasterTaken(null, 3), "never taken");
        Assert.IsTrue(FlashmobRules.IsBlasterTaken(3, 3), "the same day");
        Assert.IsFalse(FlashmobRules.IsBlasterTaken(3, 4), "the next day it is back");
    }

    [Test]
    public void Guard_GoesToTheNearestFirst()
    {
        var points = new List<Vector3> { new(5f, 0f, 0f), new(1f, 0f, 1f), new(-3f, 0f, 0f) };

        Assert.AreEqual(1, FlashmobRules.Nearest(Vector3.zero, points));
        Assert.AreEqual(-1, FlashmobRules.Nearest(Vector3.zero, new List<Vector3>()));
    }

    [Test]
    public void Shots_ComeAMomentApart()
    {
        Assert.AreEqual(0.7f, FlashmobRules.NextShotSeconds(0f, 0.7f, 1.6f), 1e-5f);
        Assert.AreEqual(1.6f, FlashmobRules.NextShotSeconds(1f, 0.7f, 1.6f), 1e-5f);
        Assert.AreEqual(1.6f, FlashmobRules.NextShotSeconds(2f, 0.7f, 1.6f), 1e-5f);
    }

    [Test]
    public void Aim_RisesWithTheDrop()
    {
        var target = new Vector3(0f, 1f, 10f);
        Vector3 aim = FlashmobRules.AimPoint(Vector3.up, target, 10f, -9.81f);

        Assert.AreEqual(target.x, aim.x, 1e-5f);
        Assert.AreEqual(target.z, aim.z, 1e-5f);
        Assert.AreEqual(1f + 0.5f * 9.81f * 1f, aim.y, 1e-3f, "one second of flight");
    }
}
