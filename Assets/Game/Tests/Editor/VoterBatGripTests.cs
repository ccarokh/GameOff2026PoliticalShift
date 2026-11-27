using NUnit.Framework;
using PoliticalShift.Characters;
using PoliticalShift.Voters;
using UnityEngine;

/// <summary>
/// A humanoid voter holds the bat with both hands (#3496): both hands sit on the grip,
/// in front of the body and never in it, and wherever the bat goes - drawn, held, wound up,
/// striking - both arms reach the grip if their length allows it at all.
/// </summary>
public class VoterBatGripTests
{
    private static readonly Vector3[] Offsets =
    {
        new(0.08f, -1f, 0.15f), // sheathed
        new(0.05f, -0.55f, 0.85f), // hold
        new(0.08f, 1f, 0.25f), // wind-up
        new(0f, -0.35f, 1f), // strike
    };

    [Test]
    public void BothHandsSitOnTheRibbedGrip()
    {
        // The squeaky hammer's grip runs from its end up to GripLength (#3547, hammer.py).
        float top = VoterBat.GripHandHeight;
        Assert.That(top, Is.InRange(0f, VoterBat.GripLength));
        Assert.That(top - HumanActions.SecondHandOffset, Is.InRange(0f, VoterBat.GripLength));
    }

    [Test]
    public void LongArms_ReachTheGripInEveryPose()
    {
        var right = new Vector3(0.18f, 1.2f, 0f);
        var left = new Vector3(-0.18f, 1.2f, 0f);
        const float arm = 0.55f;
        foreach (Vector3 offset in Offsets)
        {
            Vector3 hands = VoterBat.HandsPoint(right, left, arm, 0.19f, offset);
            float spare = HumanActions.SecondHandOffset * 0.5f;
            Assert.That(Vector3.Distance(hands, right) + spare, Is.LessThanOrEqualTo(arm), $"right arm, {offset}");
            Assert.That(Vector3.Distance(hands, left) + spare, Is.LessThanOrEqualTo(arm), $"left arm, {offset}");
        }
    }

    [TestCase(0.68f)]
    [TestCase(0.75f)]
    public void KitProportions_HandsInFrontOfTheBody_AtMostAFewCentimetresOutOfReach(float scale)
    {
        // The generated human: capsule radius 0.5, shoulders at 0.95 of it, arms 0.7 (kit units).
        float half = 0.475f * scale;
        var right = new Vector3(half, 1.1f, 0f);
        var left = new Vector3(-half, 1.1f, 0f);
        float arm = 0.7f * scale;
        float radius = 0.5f * scale;
        foreach (Vector3 offset in Offsets)
        {
            Vector3 hands = VoterBat.HandsPoint(right, left, arm, radius, offset);
            Assert.That(new Vector2(hands.x, hands.z).magnitude, Is.GreaterThanOrEqualTo(radius), $"not in the belly, {offset}");
            Assert.That(hands.z, Is.GreaterThan(0f), $"in front, {offset}");
            Assert.That(Vector3.Distance(hands, right) - arm, Is.LessThan(0.03f), $"right arm, {offset}");
            Assert.That(Vector3.Distance(hands, left) - arm, Is.LessThan(0.03f), $"left arm, {offset}");
        }
    }

    [Test]
    public void TwistedUpperBody_TurnsTheGripAlong()
    {
        // The walk turns the shoulders 30 degrees to the left: the hold stays in front of the chest.
        Quaternion twist = Quaternion.Euler(0f, -30f, 0f);
        var right = twist * new Vector3(0.18f, 0f, 0f) + Vector3.up * 1.2f;
        var left = twist * new Vector3(-0.18f, 0f, 0f) + Vector3.up * 1.2f;

        Vector3 hold = VoterBat.HandsPoint(right, left, 0.55f, 0.19f, Offsets[1]);
        Vector3 straight = VoterBat.HandsPoint(new Vector3(0.18f, 1.2f, 0f), new Vector3(-0.18f, 1.2f, 0f), 0.55f, 0.19f, Offsets[1]);
        Assert.That(Vector3.Distance(hold, (twist * (straight - Vector3.up * 1.2f)) + Vector3.up * 1.2f), Is.LessThan(1e-4f));
        Assert.AreEqual(Vector3.Distance(hold, right), Vector3.Distance(straight, new Vector3(0.18f, 1.2f, 0f)), 1e-4f, "as far from the shoulder as without the twist");
    }

    [Test]
    public void HoldIsLow_WindUpHigh_StrikeFurthestForward()
    {
        var right = new Vector3(0.18f, 1.2f, 0f);
        var left = new Vector3(-0.18f, 1.2f, 0f);

        Vector3 hold = VoterBat.HandsPoint(right, left, 0.55f, 0.19f, Offsets[1]);
        Vector3 windUp = VoterBat.HandsPoint(right, left, 0.55f, 0.19f, Offsets[2]);
        Vector3 strike = VoterBat.HandsPoint(right, left, 0.55f, 0.19f, Offsets[3]);
        Assert.That(hold.y, Is.LessThan(1.2f), "held below the shoulders");
        Assert.That(windUp.y, Is.GreaterThan(1.2f), "raised above them");
        Assert.That(windUp.x, Is.GreaterThan(0f), "a little to the right");
        Assert.That(strike.z, Is.GreaterThan(hold.z), "the strike goes further forward than the hold");
    }
}
