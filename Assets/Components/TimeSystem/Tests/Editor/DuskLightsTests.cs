using NUnit.Framework;
using TimeSystem;
using UnityEngine;

public class DuskLightsTests
{
    private const float Sunset = 16.75f;
    private const float Sunrise = 7.75f;

    [Test]
    public void IsOn_InTheEvening_AfterTheOnTime()
    {
        Assert.IsTrue(DuskLights.IsOn(18f, 17f, 7f));
        Assert.IsFalse(DuskLights.IsOn(16.9f, 17f, 7f));
    }

    [Test]
    public void IsOn_WrapsOverMidnight()
    {
        Assert.IsTrue(DuskLights.IsOn(23.5f, 17f, 7f));
        Assert.IsTrue(DuskLights.IsOn(0.5f, 17f, 7f));
        Assert.IsTrue(DuskLights.IsOn(6.9f, 17f, 7f));
        Assert.IsFalse(DuskLights.IsOn(7f, 17f, 7f));
        Assert.IsFalse(DuskLights.IsOn(12f, 17f, 7f));
    }

    [Test]
    public void IsOn_WithoutWrap_IsOnlyOnBetweenTheTimes()
    {
        Assert.IsTrue(DuskLights.IsOn(3f, 1f, 5f));
        Assert.IsFalse(DuskLights.IsOn(6f, 1f, 5f));
        Assert.IsFalse(DuskLights.IsOn(0.5f, 1f, 5f));
    }

    [Test]
    public void OnTime_SpreadsTargetsAfterTheOffset()
    {
        Assert.AreEqual(Sunset - 0.25f, DuskLights.OnTime(Sunset, -0.25f, 1f, 0f), 1e-4f);
        Assert.AreEqual(Sunset + 0.75f, DuskLights.OnTime(Sunset, -0.25f, 1f, 1f), 1e-4f);
    }

    [Test]
    public void OffTime_FirstOnIsLastOff()
    {
        float early = DuskLights.OffTime(Sunrise, 0.25f, 1f, 1f);
        float late = DuskLights.OffTime(Sunrise, 0.25f, 1f, 0f);
        Assert.Less(early, late);
        Assert.AreEqual(Sunrise - 0.25f, late, 1e-4f);
    }

    [Test]
    public void Delay01_IsStableAndInRange()
    {
        for (int i = 0; i < 200; i++)
        {
            float delay = DuskLights.Delay01(7, i);
            Assert.That(delay, Is.InRange(0f, 1f));
            Assert.AreEqual(delay, DuskLights.Delay01(7, i));
        }
    }

    [Test]
    public void Delay01_SpreadsOverTheWholeRange()
    {
        int low = 0, high = 0;
        for (int i = 0; i < 400; i++)
        {
            float delay = DuskLights.Delay01(3, i);
            if (delay < 0.25f) low++;
            if (delay > 0.75f) high++;
        }

        Assert.Greater(low, 50);
        Assert.Greater(high, 50);
    }
}
