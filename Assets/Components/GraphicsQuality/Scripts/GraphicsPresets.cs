using System;
using System.Collections.Generic;
using UnityEngine;

namespace GraphicsQuality
{
    /// <summary>What a shadow quality means for the render pipeline.</summary>
    public readonly struct ShadowParameters
    {
        /// <summary>Metres from the camera; 0 = no sun shadows at all.</summary>
        public readonly float Distance;
        public readonly int Cascades;
        public readonly int Resolution;
        public readonly bool Soft;

        /// <summary>0 = low, 1 = medium, 2 = high (only used while Soft).</summary>
        public readonly int SoftQuality;

        public ShadowParameters(float distance, int cascades, int resolution, bool soft, int softQuality)
        {
            Distance = distance;
            Cascades = cascades;
            Resolution = resolution;
            Soft = soft;
            SoftQuality = softQuality;
        }
    }

    /// <summary>What an ambient occlusion quality means for the SSAO renderer feature.</summary>
    public readonly struct AmbientOcclusionParameters
    {
        public readonly bool Enabled;

        /// <summary>Half resolution.</summary>
        public readonly bool Downsample;

        /// <summary>Normals from the depth buffer (true) or from an extra depth-normals pass (false).</summary>
        public readonly bool FromDepth;

        /// <summary>0 = high, 1 = medium, 2 = low (the order of URP's own enums).</summary>
        public readonly int Samples;
        public readonly int Blur;

        public AmbientOcclusionParameters(bool enabled, bool downsample, bool fromDepth, int samples, int blur)
        {
            Enabled = enabled;
            Downsample = downsample;
            FromDepth = fromDepth;
            Samples = samples;
            Blur = blur;
        }
    }

    /**
     * The quality presets and what each setting step means in numbers. Pure functions,
     * so the mapping can be tested and stays in one place.
     *
     * High is the game's own look (the values of the PC render pipeline asset: sun
     * shadows 50 m with four cascades and soft edges, SSAO from depth normals in full
     * resolution, bloom) plus SMAA. Medium is the cheaper variant (two cascades up to
     * 35 m, SSAO from depth in half resolution), Low drops SSAO and bloom, Ultra
     * reaches further and sharper.
     */
    public static class GraphicsPresets
    {
        /// <summary>The presets a player can pick, in the order of the dropdown (Custom is shown only when active).</summary>
        public static readonly QualityPreset[] Selectable = { QualityPreset.Low, QualityPreset.Medium, QualityPreset.High, QualityPreset.Ultra };

        /// <summary>Render resolution steps, largest first.</summary>
        public static readonly float[] RenderScales = { 1f, 0.85f, 0.75f, 0.67f, 0.5f };

        /// <summary>Frame rate limits, 0 = unlimited.</summary>
        public static readonly int[] FrameRateLimits = { 0, 30, 60, 120, 144 };

        public static GraphicsOptions OptionsFor(QualityPreset preset)
        {
            switch (preset)
            {
                case QualityPreset.Low:
                    return new GraphicsOptions(ShadowLevel.Low, AmbientOcclusionQuality.Off, false, AntiAliasingMode.Off);
                case QualityPreset.Medium:
                    return new GraphicsOptions(ShadowLevel.Medium, AmbientOcclusionQuality.Low, true, AntiAliasingMode.Fxaa);
                case QualityPreset.Ultra:
                    return new GraphicsOptions(ShadowLevel.Ultra, AmbientOcclusionQuality.High, true, AntiAliasingMode.Smaa);
                default:
                    return new GraphicsOptions(ShadowLevel.High, AmbientOcclusionQuality.High, true, AntiAliasingMode.Smaa);
            }
        }

        /// <summary>The preset these options belong to, or Custom.</summary>
        public static QualityPreset Match(GraphicsOptions options)
        {
            foreach (QualityPreset preset in Selectable)
            {
                if (OptionsFor(preset).Equals(options))
                {
                    return preset;
                }
            }

            return QualityPreset.Custom;
        }

        public static ShadowParameters ShadowsFor(ShadowLevel quality)
        {
            switch (quality)
            {
                case ShadowLevel.Off:
                    return new ShadowParameters(0f, 1, 512, false, 0);
                case ShadowLevel.Low:
                    return new ShadowParameters(25f, 1, 1024, false, 0);
                case ShadowLevel.Medium:
                    return new ShadowParameters(35f, 2, 2048, true, 1);
                case ShadowLevel.Ultra:
                    return new ShadowParameters(70f, 4, 4096, true, 2);
                default:
                    return new ShadowParameters(50f, 4, 2048, true, 2);
            }
        }

        public static AmbientOcclusionParameters AmbientOcclusionFor(AmbientOcclusionQuality quality)
        {
            switch (quality)
            {
                case AmbientOcclusionQuality.Off:
                    return new AmbientOcclusionParameters(false, true, true, 2, 2);
                case AmbientOcclusionQuality.Low:
                    return new AmbientOcclusionParameters(true, true, true, 2, 1);
                default:
                    return new AmbientOcclusionParameters(true, false, false, 1, 0);
            }
        }

        /// <summary>
        /// VSync count and target frame rate for the given choice. VSync wins over the
        /// limit; where VSync can't work (WebGL: the browser paces the frames) only the
        /// limit counts.
        /// </summary>
        public static (int vSyncCount, int targetFrameRate) FramePacing(bool vSync, int frameRateLimit, bool vSyncAvailable)
        {
            if (vSync && vSyncAvailable)
            {
                return (1, -1);
            }

            return (0, frameRateLimit > 0 ? frameRateLimit : -1);
        }

        /// <summary>Index of the entry closest to <paramref name="value"/> (for showing a stored value in a dropdown).</summary>
        public static int ClosestIndex(IReadOnlyList<float> values, float value)
        {
            int best = 0;
            for (int i = 1; i < values.Count; i++)
            {
                if (Mathf.Abs(values[i] - value) < Mathf.Abs(values[best] - value))
                {
                    best = i;
                }
            }

            return best;
        }

        /// <summary>Index of <paramref name="value"/> in <paramref name="values"/>, or 0 if it isn't one of them.</summary>
        public static int IndexOrFirst(IReadOnlyList<int> values, int value)
        {
            for (int i = 0; i < values.Count; i++)
            {
                if (values[i] == value)
                {
                    return i;
                }
            }

            return 0;
        }

        /// <summary>Clamps a stored enum value into its range (old or edited save data).</summary>
        public static T ClampEnum<T>(int value, T fallback) where T : struct, Enum
        {
            return Enum.IsDefined(typeof(T), value) ? (T)Enum.ToObject(typeof(T), value) : fallback;
        }
    }
}
