using GraphicsQuality;
using NUnit.Framework;

/**
 * Graphics settings (#3513): what the presets set, how a changed single option becomes
 * Custom, and what the steps mean for the render pipeline.
 */
public class GraphicsPresetsTests
{
    [Test]
    public void EverySelectablePreset_MatchesItsOwnOptions()
    {
        foreach (QualityPreset preset in GraphicsPresets.Selectable)
        {
            Assert.AreEqual(preset, GraphicsPresets.Match(GraphicsPresets.OptionsFor(preset)), preset.ToString());
        }
    }

    [Test]
    public void ThePresetsAreAllDifferent()
    {
        for (int a = 0; a < GraphicsPresets.Selectable.Length; a++)
        {
            for (int b = a + 1; b < GraphicsPresets.Selectable.Length; b++)
            {
                Assert.AreNotEqual(GraphicsPresets.OptionsFor(GraphicsPresets.Selectable[a]), GraphicsPresets.OptionsFor(GraphicsPresets.Selectable[b]));
            }
        }
    }

    [Test]
    public void High_IsTheGamesOwnLook()
    {
        GraphicsOptions high = GraphicsPresets.OptionsFor(QualityPreset.High);
        ShadowParameters shadows = GraphicsPresets.ShadowsFor(high.Shadows);
        AmbientOcclusionParameters ao = GraphicsPresets.AmbientOcclusionFor(high.AmbientOcclusion);

        Assert.AreEqual(50f, shadows.Distance);
        Assert.AreEqual(4, shadows.Cascades);
        Assert.IsTrue(shadows.Soft);
        Assert.IsTrue(ao.Enabled);
        Assert.IsFalse(ao.FromDepth, "High keeps the depth-normals SSAO of the renderer");
        Assert.IsFalse(ao.Downsample);
        Assert.IsTrue(high.Bloom);
    }

    [Test]
    public void Medium_UsesTheCheaperShadowsAndSsao()
    {
        GraphicsOptions medium = GraphicsPresets.OptionsFor(QualityPreset.Medium);
        ShadowParameters shadows = GraphicsPresets.ShadowsFor(medium.Shadows);
        AmbientOcclusionParameters ao = GraphicsPresets.AmbientOcclusionFor(medium.AmbientOcclusion);

        Assert.AreEqual(35f, shadows.Distance);
        Assert.AreEqual(2, shadows.Cascades);
        Assert.IsTrue(ao.Enabled);
        Assert.IsTrue(ao.FromDepth);
        Assert.IsTrue(ao.Downsample);
    }

    [Test]
    public void ShadowsOff_HaveNoDistance()
    {
        Assert.AreEqual(0f, GraphicsPresets.ShadowsFor(ShadowLevel.Off).Distance);
    }

    [Test]
    public void ShadowSteps_ReachFurtherAsTheyGoUp()
    {
        float last = -1f;
        foreach (ShadowLevel quality in new[] { ShadowLevel.Off, ShadowLevel.Low, ShadowLevel.Medium, ShadowLevel.High, ShadowLevel.Ultra })
        {
            float distance = GraphicsPresets.ShadowsFor(quality).Distance;
            Assert.Greater(distance, last, quality.ToString());
            last = distance;
        }
    }

    [Test]
    public void ChangingOneOption_MakesItCustom()
    {
        var data = new GraphicsSettingsData();
        GraphicsOptions options = data.Options;
        options.Bloom = !options.Bloom;

        data.SetOptions(options);

        Assert.AreEqual(QualityPreset.Custom, data.Preset);
    }

    [Test]
    public void ChangingBackToPresetValues_FindsThePresetAgain()
    {
        var data = new GraphicsSettingsData();
        data.SetOptions(GraphicsPresets.OptionsFor(QualityPreset.Low));

        Assert.AreEqual(QualityPreset.Low, data.Preset);
    }

    [Test]
    public void SelectingCustom_KeepsTheOptions()
    {
        var data = new GraphicsSettingsData();
        data.SelectPreset(QualityPreset.Low);
        GraphicsOptions before = data.Options;

        data.SelectPreset(QualityPreset.Custom);

        Assert.AreEqual(before, data.Options);
        Assert.AreEqual(QualityPreset.Low, data.Preset);
    }

    [Test]
    public void SelectingAPreset_KeepsTheFrameOptions()
    {
        var data = new GraphicsSettingsData { RenderScale = 0.75f, VSync = false, FrameRateLimit = 60 };

        data.SelectPreset(QualityPreset.Ultra);

        Assert.AreEqual(0.75f, data.RenderScale);
        Assert.IsFalse(data.VSync);
        Assert.AreEqual(60, data.FrameRateLimit);
    }

    [Test]
    public void Defaults_AreHighWithVSync()
    {
        var data = new GraphicsSettingsData();

        Assert.AreEqual(QualityPreset.High, data.Preset);
        Assert.AreEqual(GraphicsPresets.OptionsFor(QualityPreset.High), data.Options);
        Assert.AreEqual(1f, data.RenderScale);
        Assert.IsTrue(data.VSync);
        Assert.AreEqual(0, data.FrameRateLimit);
    }

    [Test]
    public void Resets_GoBackToTheDefaults()
    {
        var data = new GraphicsSettingsData { RenderScale = 0.5f, VSync = false, FrameRateLimit = 30 };
        data.SelectPreset(QualityPreset.Low);

        data.ResetQuality();
        data.ResetFrameOptions();

        Assert.AreEqual(QualityPreset.High, data.Preset);
        Assert.AreEqual(1f, data.RenderScale);
        Assert.IsTrue(data.VSync);
        Assert.AreEqual(0, data.FrameRateLimit);
    }

    [Test]
    public void FramePacing_VSyncWinsOverTheLimit()
    {
        Assert.AreEqual((1, -1), GraphicsPresets.FramePacing(true, 60, true));
    }

    [Test]
    public void FramePacing_LimitWithoutVSync()
    {
        Assert.AreEqual((0, 60), GraphicsPresets.FramePacing(false, 60, true));
        Assert.AreEqual((0, -1), GraphicsPresets.FramePacing(false, 0, true));
    }

    [Test]
    public void FramePacing_WithoutVSyncSupport_OnlyTheLimitCounts()
    {
        Assert.AreEqual((0, 30), GraphicsPresets.FramePacing(true, 30, false));
    }

    [Test]
    public void ClosestIndex_FindsTheNearestStep()
    {
        Assert.AreEqual(0, GraphicsPresets.ClosestIndex(GraphicsPresets.RenderScales, 1f));
        Assert.AreEqual(2, GraphicsPresets.ClosestIndex(GraphicsPresets.RenderScales, 0.74f));
        Assert.AreEqual(4, GraphicsPresets.ClosestIndex(GraphicsPresets.RenderScales, 0.1f));
    }

    [Test]
    public void IndexOrFirst_UnknownLimit_IsUnlimited()
    {
        Assert.AreEqual(2, GraphicsPresets.IndexOrFirst(GraphicsPresets.FrameRateLimits, 60));
        Assert.AreEqual(0, GraphicsPresets.IndexOrFirst(GraphicsPresets.FrameRateLimits, 75));
    }

    [Test]
    public void ClampEnum_KeepsStoredValuesInRange()
    {
        Assert.AreEqual(ShadowLevel.Medium, GraphicsPresets.ClampEnum(2, ShadowLevel.High));
        Assert.AreEqual(ShadowLevel.High, GraphicsPresets.ClampEnum(17, ShadowLevel.High));
    }
}
