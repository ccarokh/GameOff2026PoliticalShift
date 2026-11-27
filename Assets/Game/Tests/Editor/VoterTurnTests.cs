using NUnit.Framework;
using PoliticalShift.Voters;
using UnityEngine;

/// <summary>
/// A voter whose way lies behind it walked backwards for a moment while its agent turned
/// it round (#3494 follow-up). Now it keeps full speed only when it roughly faces its way
/// and creeps while it still turns round.
/// </summary>
public class VoterTurnTests
{
    [Test]
    public void FacingTheWay_FullSpeed()
    {
        Assert.AreEqual(1f, VoterNpc.TurnSpeedFactor(Vector3.forward, Vector3.forward * 1.4f), 1e-5f);
        Assert.AreEqual(1f, VoterNpc.TurnSpeedFactor(Vector3.forward, Quaternion.Euler(0f, VoterNpc.TurnFullSpeedAngle, 0f) * Vector3.forward), 1e-5f);
    }

    [Test]
    public void WayBehind_OnlyCreeps()
    {
        Assert.AreEqual(VoterNpc.TurnMinSpeed, VoterNpc.TurnSpeedFactor(Vector3.forward, Vector3.back), 1e-5f);
        Assert.AreEqual(VoterNpc.TurnMinSpeed, VoterNpc.TurnSpeedFactor(Vector3.forward, Quaternion.Euler(0f, VoterNpc.TurnSlowestAngle, 0f) * Vector3.forward), 1e-5f);
    }

    [Test]
    public void InBetween_SlowsDownSteadily_AndIgnoresHeight()
    {
        float sideways = VoterNpc.TurnSpeedFactor(Vector3.forward, Vector3.right);
        Assert.Greater(sideways, VoterNpc.TurnMinSpeed);
        Assert.Less(sideways, 1f);
        Assert.Greater(VoterNpc.TurnSpeedFactor(Vector3.forward, new Vector3(0.5f, 0f, 1f)), sideways);
        Assert.AreEqual(1f, VoterNpc.TurnSpeedFactor(Vector3.forward, new Vector3(0f, -3f, 1f)), 1e-5f, "a slope is no turn");
    }

    [Test]
    public void StandingStill_NoChange()
    {
        Assert.AreEqual(1f, VoterNpc.TurnSpeedFactor(Vector3.forward, Vector3.zero), 1e-5f);
    }
}
