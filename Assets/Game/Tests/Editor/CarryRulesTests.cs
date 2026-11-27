using NUnit.Framework;
using PoliticalShift.Counting;
using UnityEngine;

/**
 * #3564: a counting helper carries the box in both hands in front of his belly - as low as
 * his arms reach to its sides, never above his shoulders.
 */
public class CarryRulesTests
{
    private static readonly Vector3 Shoulder = new(0.4f, 1.2f, 0f);

    [Test]
    public void Height_IsWhereTheArmReachesTheSideOfTheBox()
    {
        float reach = 0.7f, halfGrip = 0.18f, forward = 0.55f;
        float y = CarryRules.Height(Shoulder, halfGrip, forward, reach);
        var hand = new Vector3(halfGrip, y, forward);
        Assert.AreEqual(reach, Vector3.Distance(Shoulder, hand), 1e-4f, "the arm ends at the box");
        Assert.Less(y, Shoulder.y, "below the shoulder");
    }

    [Test]
    public void Height_LongerArms_CarryLower()
    {
        Assert.Less(CarryRules.Height(Shoulder, 0.18f, 0.55f, 0.9f), CarryRules.Height(Shoulder, 0.18f, 0.55f, 0.7f));
    }

    [Test]
    public void Height_ArmsTooShort_AtShoulderHeight()
    {
        Assert.AreEqual(Shoulder.y, CarryRules.Height(Shoulder, 0.18f, 0.9f, 0.3f), 1e-5f);
    }
}
