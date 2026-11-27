using NUnit.Framework;
using PoliticalShift.Guard;
using UnityEngine;

/**
 * The guard on a fixed post looks around (#3530): from the way he was set up he sweeps
 * to both sides and back, never further than his sweep.
 */
public class GuardPostRulesTests
{
    [Test]
    public void LookYaw_StartsAtTheBaseYaw()
    {
        Assert.AreEqual(90f, GuardPostRules.LookYaw(90f, 40f, 12f, 0f), 1e-4f);
    }

    [Test]
    public void LookYaw_QuarterPeriod_FullyToOneSide_ThreeQuarters_ToTheOther()
    {
        Assert.AreEqual(130f, GuardPostRules.LookYaw(90f, 40f, 12f, 3f), 1e-3f);
        Assert.AreEqual(50f, GuardPostRules.LookYaw(90f, 40f, 12f, 9f), 1e-3f);
    }

    [Test]
    public void LookYaw_NeverBeyondTheSweep()
    {
        for (float t = 0f; t < 30f; t += 0.37f)
        {
            float yaw = GuardPostRules.LookYaw(0f, 40f, 12f, t);
            Assert.LessOrEqual(yaw, 40f + 1e-3f);
            Assert.GreaterOrEqual(yaw, -40f - 1e-3f);
        }
    }

    [Test]
    public void LookYaw_RepeatsEveryPeriod()
    {
        Assert.AreEqual(GuardPostRules.LookYaw(10f, 40f, 12f, 2f), GuardPostRules.LookYaw(10f, 40f, 12f, 14f), 1e-3f);
    }

    [TestCase(0f, 12f)]
    [TestCase(40f, 0f)]
    public void LookYaw_NoSweep_StaysAtBase(float sweep, float period)
    {
        Assert.AreEqual(25f, GuardPostRules.LookYaw(25f, sweep, period, 5f), 1e-4f);
    }

    [Test]
    public void Supervisor_LooksAroundAtHisPost_25DegreesIn14Seconds()
    {
        // The user (#3530): the supervisor at the check-in may look left and right, like the post guard.
        GuardDaySettings settings = GuardDaySettings.CreateDefault();
        try
        {
            Assert.AreEqual(25f, settings.SweepHalfAngle, 1e-4f);
            Assert.AreEqual(14f, settings.SweepSeconds, 1e-4f);
            Assert.AreEqual(115f, GuardPostRules.LookYaw(90f, settings.SweepHalfAngle, settings.SweepSeconds, 3.5f), 1e-3f);
        }
        finally
        {
            Object.DestroyImmediate(settings);
        }
    }
}
