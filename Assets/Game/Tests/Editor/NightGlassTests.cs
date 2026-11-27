using System.Linq;
using NUnit.Framework;
using PoliticalShift.Lighting;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/**
 * #3551: by day the window glass stays as it is; at night it mirrors the lit room - a baked
 * reflection probe per room fades in after sunset and out before sunrise - without lamp spots.
 */
public class NightGlassTests
{
    // The profile's sun (DayNightProfile defaults): up 07:45, down 16:45.
    private const float Sunrise = 7.75f, Sunset = 16.75f;

    [Test]
    public void NightFactor_NothingByDay_FullAtNight()
    {
        Assert.AreEqual(0f, NightGlassRules.NightFactor(12f, Sunrise, Sunset, 1f));
        Assert.AreEqual(0f, NightGlassRules.NightFactor(16.7f, Sunrise, Sunset, 1f), "just before sunset");
        Assert.AreEqual(1f, NightGlassRules.NightFactor(22f, Sunrise, Sunset, 1f));
        Assert.AreEqual(1f, NightGlassRules.NightFactor(2f, Sunrise, Sunset, 1f), "past midnight");
        Assert.AreEqual(0f, NightGlassRules.NightFactor(8f, Sunrise, Sunset, 1f), "the morning");
    }

    [Test]
    public void NightFactor_FadesInAfterSunset_AndOutBeforeSunrise()
    {
        Assert.AreEqual(0.5f, NightGlassRules.NightFactor(Sunset + 0.5f, Sunrise, Sunset, 1f), 1e-4f);
        Assert.AreEqual(0.5f, NightGlassRules.NightFactor(Sunrise - 0.5f, Sunrise, Sunset, 1f), 1e-4f);
        Assert.Less(NightGlassRules.NightFactor(Sunset + 0.25f, Sunrise, Sunset, 1f), NightGlassRules.NightFactor(Sunset + 0.75f, Sunrise, Sunset, 1f));
    }

    [Test]
    public void Lighting_HasARoomProbePerWindowedRoom_OffByDay()
    {
        var lighting = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Prefabs/World/Lighting.prefab");
        NightGlass glass = lighting.GetComponentInChildren<NightGlass>(true);
        Assert.IsNotNull(glass);
        Assert.AreEqual(5, glass.Probes.Count, "corridor, voting, counting, management and guard room");
        foreach (ReflectionProbe probe in glass.Probes)
        {
            Assert.AreEqual(ReflectionProbeMode.Custom, probe.mode, probe.name);
            Assert.IsNotNull(probe.customBakedTexture, $"{probe.name}: its baked room");
            Assert.IsTrue(probe.boxProjection, probe.name);
            Assert.IsFalse(probe.enabled, $"{probe.name}: off until the night (the day stays as it is)");
        }

        var so = new SerializedObject(glass);
        var material = (Material)so.FindProperty("m_Glass").objectReferenceValue;
        Assert.AreEqual("M_GS_Glass", material.name);
        Assert.AreEqual(0f, material.GetFloat("_SpecularHighlights"), "no lamp spots on the glass");
        Assert.AreEqual(1f, material.GetFloat("_EnvironmentReflections"), "it mirrors");
    }
}
