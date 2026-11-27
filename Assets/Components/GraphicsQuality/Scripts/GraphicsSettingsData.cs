using System;

namespace GraphicsQuality
{
    /// <summary>The quality presets; Custom = the single options don't match any preset.</summary>
    public enum QualityPreset
    {
        Low,
        Medium,
        High,
        Ultra,
        Custom,
    }

    /// <summary>Sun shadows: how far they reach, how sharp they are.</summary>
    public enum ShadowLevel
    {
        Off,
        Low,
        Medium,
        High,
        Ultra,
    }

    /// <summary>Screen space ambient occlusion (darkened corners and contact points).</summary>
    public enum AmbientOcclusionQuality
    {
        Off,
        Low,
        High,
    }

    /// <summary>Edge smoothing of the game camera.</summary>
    public enum AntiAliasingMode
    {
        Off,
        Fxaa,
        Smaa,
    }

    /// <summary>
    /// The options a quality preset sets. Render resolution, VSync and the frame rate
    /// limit are not part of it - they depend on the computer and the monitor, not on
    /// the look, and are kept when the player picks a preset.
    /// </summary>
    [Serializable]
    public struct GraphicsOptions : IEquatable<GraphicsOptions>
    {
        public ShadowLevel Shadows;
        public AmbientOcclusionQuality AmbientOcclusion;
        public bool Bloom;
        public AntiAliasingMode AntiAliasing;

        public GraphicsOptions(ShadowLevel shadows, AmbientOcclusionQuality ambientOcclusion, bool bloom, AntiAliasingMode antiAliasing)
        {
            Shadows = shadows;
            AmbientOcclusion = ambientOcclusion;
            Bloom = bloom;
            AntiAliasing = antiAliasing;
        }

        public bool Equals(GraphicsOptions other)
        {
            return Shadows == other.Shadows && AmbientOcclusion == other.AmbientOcclusion && Bloom == other.Bloom && AntiAliasing == other.AntiAliasing;
        }

        public override bool Equals(object obj) => obj is GraphicsOptions other && Equals(other);

        public override int GetHashCode() => HashCode.Combine((int)Shadows, (int)AmbientOcclusion, Bloom, (int)AntiAliasing);

        public override string ToString() => $"Shadows {Shadows}, AO {AmbientOcclusion}, Bloom {Bloom}, AA {AntiAliasing}";
    }

    /**
     * Everything the graphics settings hold: the preset with its options, and the
     * frame options that stay out of the presets (render resolution, VSync, frame rate
     * limit). Plain data - GraphicsApplier puts it on the render pipeline, the game's
     * settings system stores it.
     */
    [Serializable]
    public class GraphicsSettingsData
    {
        public const QualityPreset DefaultPreset = QualityPreset.High;
        public const float DefaultRenderScale = 1f;
        public const bool DefaultVSync = true;
        public const int DefaultFrameRateLimit = 0;

        public QualityPreset Preset = DefaultPreset;
        public GraphicsOptions Options = GraphicsPresets.OptionsFor(DefaultPreset);

        /// <summary>Share of the screen resolution the 3D world is rendered at (0.5 .. 1).</summary>
        public float RenderScale = DefaultRenderScale;

        public bool VSync = DefaultVSync;

        /// <summary>Frames per second while VSync is off; 0 = unlimited.</summary>
        public int FrameRateLimit = DefaultFrameRateLimit;

        /// <summary>Picks a preset: its options replace the current ones (Custom keeps them).</summary>
        public void SelectPreset(QualityPreset preset)
        {
            if (preset == QualityPreset.Custom)
            {
                return;
            }

            Preset = preset;
            Options = GraphicsPresets.OptionsFor(preset);
        }

        /// <summary>Sets the single options; the preset follows (the matching one, or Custom).</summary>
        public void SetOptions(GraphicsOptions options)
        {
            Options = options;
            Preset = GraphicsPresets.Match(options);
        }

        /// <summary>The preset options back to the default preset.</summary>
        public void ResetQuality()
        {
            SelectPreset(DefaultPreset);
        }

        /// <summary>Render resolution, VSync and frame rate limit back to their defaults.</summary>
        public void ResetFrameOptions()
        {
            RenderScale = DefaultRenderScale;
            VSync = DefaultVSync;
            FrameRateLimit = DefaultFrameRateLimit;
        }
    }
}
