using System;
using UnityEngine;

namespace PoliticalShift.Voters
{
    /**
     * How big voters are, in metres. The character kit's capsule is 1 m wide and 2 m
     * high and the catalog scales it further (WidthRange, HeightRange) - far bigger than
     * the player (1.8 m, radius 0.35) and wider than one leaf of the entrance door. So
     * a voter maps the catalog's body scale onto these human sizes instead: the
     * narrowest body in the catalog gets Width.x, the widest Width.y, likewise for the
     * height. Headwear may stick out on top; if the whole voter ends up taller than
     * MaxHeight, it is scaled down evenly to fit - but never below MinHeight: children
     * don't vote, so no voter ends up childlike small.
     *
     * The catalog stays as it is, because the dressing mirror uses it too.
     */
    [Serializable]
    public struct VoterBodySize
    {
        /// <summary>Width and height of the character kit's capsule at body scale 1.</summary>
        public static readonly Vector2 KitSize = new(1f, 2f);

        /// <summary>The smallest voter (m) when MinHeight is not set (0, e.g. in a scene saved before it existed).</summary>
        public const float DefaultMinHeight = 1.65f;

        public static VoterBodySize Default => new()
        {
            Width = new Vector2(0.6f, 0.7f),
            Height = new Vector2(DefaultMinHeight, 1.85f),
            MaxHeight = 1.98f,
            MinHeight = DefaultMinHeight,
        };

        [Tooltip("Width of the body (m): narrowest to widest body of the catalog.")]
        public Vector2 Width;

        [Tooltip("Height of the body without headwear (m): shortest to tallest body of the catalog.")]
        public Vector2 Height;

        [Tooltip("Nobody is taller than this, headwear included (m).")]
        public float MaxHeight;

        [Tooltip("Nobody's body is shorter than this (m), not even when headwear makes it shrink - children don't vote. 0 = 1.65.")]
        public float MinHeight;

        /// <summary>The smallest body height (m) in effect.</summary>
        public float MinBodyHeight => MinHeight > 0f ? MinHeight : DefaultMinHeight;

        /// <summary>
        /// Width and height (m) of a body with <paramref name="bodyScale"/> from a catalog
        /// with <paramref name="widthRange"/> and <paramref name="heightRange"/>.
        /// </summary>
        public Vector2 SizeFor(Vector2 bodyScale, Vector2 widthRange, Vector2 heightRange)
        {
            return new Vector2(
                Mathf.Lerp(Width.x, Width.y, InverseLerp(widthRange, bodyScale.x)),
                Mathf.Lerp(Mathf.Max(Height.x, MinBodyHeight), Mathf.Max(Height.y, MinBodyHeight), InverseLerp(heightRange, bodyScale.y)));
        }

        /// <summary>
        /// Factor that brings a voter <paramref name="totalHeight"/> high (headwear included)
        /// down to MaxHeight; 1 if it already fits.
        /// </summary>
        public float FitFactor(float totalHeight)
        {
            return MaxHeight > 0f && totalHeight > MaxHeight ? MaxHeight / totalHeight : 1f;
        }

        /// <summary>
        /// Like FitFactor(totalHeight), but a body <paramref name="bodyHeight"/> high (m, without
        /// headwear) never shrinks below MinBodyHeight - a tall hat may then stick out a little.
        /// </summary>
        public float FitFactor(float totalHeight, float bodyHeight)
        {
            float fit = FitFactor(totalHeight);
            if (bodyHeight > 0f && bodyHeight * fit < MinBodyHeight)
            {
                fit = Mathf.Min(1f, MinBodyHeight / bodyHeight);
            }

            return fit;
        }

        // Unlike Mathf.InverseLerp, a range with min == max gives the middle, not 0.
        private static float InverseLerp(Vector2 range, float value)
        {
            return Mathf.Approximately(range.x, range.y) ? 0.5f : Mathf.InverseLerp(range.x, range.y, value);
        }
    }
}
