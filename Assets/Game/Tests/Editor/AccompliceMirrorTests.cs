using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using PoliticalShift.Voters;
using UnityEngine;

/// <summary>
/// A complice votes again and again (#3601): after a vote whoever sent him to the mirror keeps
/// him (he does not walk out on top of it), the walk to the mirror lets go of the booth he voted
/// in, and his next visit is a new vote. Voters and booths are made on the fly - no scene.
/// </summary>
public class AccompliceMirrorTests
{
    private readonly List<GameObject> m_Made = new();

    [TearDown]
    public void TearDown()
    {
        foreach (GameObject go in m_Made)
        {
            Object.DestroyImmediate(go);
        }

        m_Made.Clear();
    }

    [Test]
    public void AfterTheVote_OnlyWhoStillStandsInTheBooth_WalksOut()
    {
        Assert.IsTrue(VoterNpc.LeavesAfterVote(VoterState.Voting), "nobody sent him on: home");
        Assert.IsFalse(VoterNpc.LeavesAfterVote(VoterState.WalkingToBooth), "on his way to the mirror");
        Assert.IsFalse(VoterNpc.LeavesAfterVote(VoterState.Waiting), "back in the queue");
        Assert.IsFalse(VoterNpc.LeavesAfterVote(VoterState.Leaving), "already on his way out");
    }

    [Test]
    public void TheWalkToTheMirror_LetsGoOfTheBooth()
    {
        VoterNpc voter = Voter();
        VotingBooth booth = Booth();
        Assert.IsTrue(booth.TryReserve(voter));
        SetBooth(voter, booth);
        Assert.AreEqual(voter, booth.ReservedBy);

        voter.GoTo(new Vector3(1000f, 0f, 1000f)); // no NavMesh here: the walk itself fails, the booth is free anyway

        Assert.IsNull(booth.ReservedBy, "the next voter can have it");
        Assert.IsNull(typeof(VoterNpc).GetField("m_Booth", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(voter),
            "and he would not vote at the mirror");
    }

    [Test]
    public void ANewVisit_IsANewVote()
    {
        VoterNpc voter = Voter();
        typeof(VoterNpc).GetProperty(nameof(VoterNpc.HasVoted)).SetValue(voter, true);
        Assert.IsTrue(voter.HasVoted);

        voter.Visit(null); // no booth: he does not get one, but the visit starts afresh

        Assert.IsFalse(voter.HasVoted, "his second visit counts his second vote");
    }

    private VoterNpc Voter()
    {
        var go = new GameObject("Complice");
        m_Made.Add(go);
        return go.AddComponent<VoterNpc>();
    }

    private VotingBooth Booth()
    {
        var go = new GameObject("Booth");
        m_Made.Add(go);
        return go.AddComponent<VotingBooth>();
    }

    private static void SetBooth(VoterNpc voter, VotingBooth booth)
    {
        typeof(VoterNpc).GetField("m_Booth", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(voter, booth);
    }
}
