using NUnit.Framework;
using TimeSystem;
using UnityEngine;

public class DayNightProfileTests
{
    private const float Sunrise = 7.75f;
    private const float Sunset = 16.75f;
    private const float MaxElevation = 25f;

    private static Vector2 Sun(float hours)
    {
        return DayNightProfile.SunAngles(hours, Sunrise, Sunset, MaxElevation, 0f, 60f);
    }

    [Test]
    public void Sun_IsOnTheHorizon_AtSunriseAndSunset()
    {
        Assert.AreEqual(0f, Sun(Sunrise).x, 1e-3f);
        Assert.AreEqual(0f, Sun(Sunset).x, 1e-3f);
    }

    [Test]
    public void Sun_IsHighest_HalfwayBetweenSunriseAndSunset()
    {
        Assert.AreEqual(MaxElevation, Sun((Sunrise + Sunset) * 0.5f).x, 1e-3f);
    }

    [Test]
    public void Sun_IsLowest_InTheMiddleOfTheNight()
    {
        float middleOfNight = Mathf.Repeat(Sunset + (24f - (Sunset - Sunrise)) * 0.5f, 24f);

        Assert.AreEqual(-MaxElevation, Sun(middleOfNight).x, 1e-3f);
    }

    [Test]
    public void Sun_IsUpDuringTheDay_AndDownAtNight()
    {
        Assert.Greater(Sun(10f).x, 0f);
        Assert.Greater(Sun(16f).x, 0f);
        Assert.Less(Sun(18f).x, 0f);
        Assert.Less(Sun(0f).x, 0f);
        Assert.Less(Sun(6f).x, 0f);
    }

    [Test]
    public void SunHeading_MovesFromOneSideToTheOther_DuringTheDay()
    {
        Assert.AreEqual(-60f, Sun(Sunrise).y, 1e-3f);
        Assert.AreEqual(0f, Sun((Sunrise + Sunset) * 0.5f).y, 1e-3f);
        Assert.AreEqual(60f, Sun(Sunset).y, 1e-3f);
    }

    [Test]
    public void Profile_HasNoSunlight_BelowTheHorizon_AndMoonlightThen()
    {
        var profile = ScriptableObject.CreateInstance<DayNightProfile>();
        try
        {
            Assert.AreEqual(0f, profile.SunIntensityAt(-0.5f), 1e-4f);
            Assert.Greater(profile.SunIntensityAt(1f), 0f);
            Assert.Greater(profile.MoonIntensityAt(-0.5f), 0f);
            Assert.AreEqual(0f, profile.MoonIntensityAt(0.5f), 1e-4f);
        }
        finally
        {
            Object.DestroyImmediate(profile);
        }
    }
}
