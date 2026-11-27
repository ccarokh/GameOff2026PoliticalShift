using System;
using UnityEngine;

namespace PoliticalShift.Characters
{
    /// <summary>
    /// Layout of the AssetHunts capsule palette texture (Color_Palette_01.png, 2048²).
    /// Every vertex of the capsule kit points into this texture with its UV; there are no
    /// other textures. The usable part is the strip at the bottom:
    /// - u 0 .. 0.96875: hue (red - yellow - green - cyan - blue - magenta - red),
    /// - u 0.96875 .. 1: a grayscale column,
    /// - v 0 .. ~0.219: shade, black (0) - fully saturated (~0.11) - white (top).
    ///
    /// A part is recolored by changing its texture transform (_BaseMap_ST) so its UVs land
    /// on another spot of the strip. The vertical spread of its UVs - the baked shading of
    /// a body, for example - stays the same.
    /// </summary>
    public static class CapsulePalette
    {
        /// <summary>First u of the grayscale column; everything left of it is the hue strip.</summary>
        public const float HueStripEndU = 0.96875f;

        /// <summary>Center of the grayscale column.</summary>
        public const float GrayColumnU = 0.985f;

        /// <summary>Top of the shade gradient (white). The grayscale column ends here.</summary>
        public const float ShadeTopV = 0.2187f;

        /// <summary>Kept away from the region borders so bilinear filtering and mipmaps don't bleed.</summary>
        public const float Margin = 0.004f;

        /// <summary>Palette coordinate of a hue (0..1, wraps) at a shade (0 black, 0.5 saturated, 1 white).</summary>
        public static Vector2 Hue(float hue01, float shade01)
        {
            float u = Mathf.Lerp(Margin, HueStripEndU - Margin, Mathf.Repeat(hue01, 1f));
            return new Vector2(u, ShadeToV(shade01));
        }

        /// <summary>Palette coordinate of a gray (0 black, 1 white).</summary>
        public static Vector2 Gray(float shade01) => new(GrayColumnU, ShadeToV(shade01));

        public static float ShadeToV(float shade01) => Mathf.Lerp(Margin, ShadeTopV - Margin, Mathf.Clamp01(shade01));

        public static bool IsGray(float u) => u >= HueStripEndU;

        /// <summary>
        /// Texture transform (_BaseMap_ST: scale xy, offset zw) that moves the UVs of
        /// <paramref name="footprint"/> onto <paramref name="target"/>.
        /// - u collapses onto the target (scale 0): a single-colored part only has a tiny
        ///   hue spread, and the grayscale column is too narrow to take it.
        /// - v keeps its spread (the baked shading) and is centered on the target, pushed
        ///   inwards as far as needed to stay inside the gradient.
        /// </summary>
        public static Vector4 TextureTransformFor(PaletteFootprint footprint, Vector2 target)
        {
            float u = IsGray(target.x)
                ? GrayColumnU
                : Mathf.Clamp(target.x, Margin, HueStripEndU - Margin);

            float v = ClampCentered(target.y, footprint.Size.y * 0.5f, Margin, ShadeTopV - Margin);
            return new Vector4(0f, 1f, u, v - footprint.Center.y);
        }

        /// <summary>Applies <paramref name="transform"/> like the shader does.</summary>
        public static Vector2 Transform(Vector2 uv, Vector4 transform) =>
            new(uv.x * transform.x + transform.z, uv.y * transform.y + transform.w);

        static float ClampCentered(float value, float halfSize, float min, float max)
        {
            float lo = min + halfSize, hi = max - halfSize;
            return lo <= hi ? Mathf.Clamp(value, lo, hi) : (min + max) * 0.5f;
        }
    }

    /// <summary>The UV rectangle a part covers on the palette.</summary>
    [Serializable]
    public struct PaletteFootprint
    {
        public Vector2 Min;
        public Vector2 Max;

        public Vector2 Center => (Min + Max) * 0.5f;
        public Vector2 Size => Max - Min;
        public bool IsValid => Max.x >= Min.x && Max.y >= Min.y;

        /// <summary>
        /// True when all UVs share one hue (or are all gray) - only then the part can be
        /// recolored as a whole. Parts with several colors (a red tongue in a dark mouth)
        /// would get all of them shifted.
        /// </summary>
        public bool IsSingleColor =>
            IsValid && Size.x < 0.03f && CapsulePalette.IsGray(Min.x) == CapsulePalette.IsGray(Max.x);

        public static PaletteFootprint FromUVs(Vector2[] uvs)
        {
            var footprint = new PaletteFootprint
            {
                Min = new Vector2(float.MaxValue, float.MaxValue),
                Max = new Vector2(float.MinValue, float.MinValue),
            };
            footprint.Encapsulate(uvs);
            return footprint;
        }

        public void Encapsulate(Vector2[] uvs)
        {
            foreach (Vector2 uv in uvs)
            {
                Min = Vector2.Min(Min, uv);
                Max = Vector2.Max(Max, uv);
            }
        }
    }
}
