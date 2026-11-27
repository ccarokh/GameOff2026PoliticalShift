using UnityEngine;

namespace PoliticalShift.Characters
{
    /// <summary>
    /// The strong party red and party blue belong to the party markers (#3506): clothes never
    /// roll them, or every third voter would show a party by accident and the player would
    /// read the wrong signal. A clothing colour in one of the reserved zones - a saturated
    /// hue near red or near blue - moves out of it to the nearer neighbouring hue (orange or
    /// magenta, cyan or violet). Pale, dark and gray tones stay as they are.
    ///
    /// The guard's uniform belongs to the guards (#3530): a dark gray shirt over dark
    /// trousers (GuardOutfit.Uniform). A voter who rolls a dark shirt and dark trousers
    /// together gets the light mirror of his shirt shade instead, so nobody in the crowd
    /// passes for a guard without the cap.
    /// </summary>
    public static class ReservedColors
    {
        /// <summary>Reserved hue zones (palette hue, see PaletteColor): red wraps around 0.</summary>
        public static readonly Vector2 RedHues = new(0.95f, 0.04f);
        public static readonly Vector2 BlueHues = new(0.56f, 0.7f);

        /// <summary>Only strong tones are reserved: from this shade ...</summary>
        public const float ShadeMin = 0.38f;

        /// <summary>... to this one (0 black, 0.5 saturated, 1 white).</summary>
        public const float ShadeMax = 0.66f;

        /// <summary>A moved colour lands this far outside the zone.</summary>
        public const float Margin = 0.02f;

        /// <summary>True if <paramref name="color"/> could be read as a party colour.</summary>
        public static bool IsReserved(PaletteColor color)
        {
            if (color.Gray || color.Shade < ShadeMin || color.Shade > ShadeMax)
                return false;
            return InZone(color.Hue, RedHues) || InZone(color.Hue, BlueHues);
        }

        /// <summary><paramref name="color"/>, or the nearest hue outside a reserved zone.</summary>
        public static PaletteColor Avoid(PaletteColor color)
        {
            if (!IsReserved(color))
                return color;

            Vector2 zone = InZone(color.Hue, RedHues) ? RedHues : BlueHues;
            float toStart = Mathf.Repeat(color.Hue - zone.x, 1f);
            float toEnd = Mathf.Repeat(zone.y - color.Hue, 1f);
            color.Hue = toStart <= toEnd
                ? Mathf.Repeat(zone.x - Margin, 1f)
                : Mathf.Repeat(zone.y + Margin, 1f);
            return color;
        }

        /// <summary>A gray this dark or darker counts as a uniform tone ...</summary>
        public const float UniformGrayMax = 0.45f;

        /// <summary>... and so does a hue this close to black (0 black, 0.5 saturated).</summary>
        public const float UniformHueMax = 0.2f;

        /// <summary>True if <paramref name="color"/> could pass for the black or dark gray of the uniform.</summary>
        public static bool IsUniformTone(PaletteColor color) =>
            color.Shade <= (color.Gray ? UniformGrayMax : UniformHueMax);

        /// <summary>True if a shirt and trousers in these colours look like the guard's uniform.</summary>
        public static bool IsUniform(PaletteColor shirt, PaletteColor pants) => IsUniformTone(shirt) && IsUniformTone(pants);

        /// <summary>
        /// <paramref name="shirt"/>, or - if it makes a uniform with <paramref name="pants"/> -
        /// the same colour mirrored to the light side (shade 0.2 becomes 0.8): no extra draw,
        /// and the trousers stay as rolled.
        /// </summary>
        public static PaletteColor AvoidUniform(PaletteColor shirt, PaletteColor pants)
        {
            if (!IsUniform(shirt, pants))
                return shirt;

            shirt.Shade = 1f - shirt.Shade;
            return shirt;
        }

        static bool InZone(float hue, Vector2 zone)
        {
            hue = Mathf.Repeat(hue, 1f);
            return zone.x <= zone.y ? hue >= zone.x && hue <= zone.y : hue >= zone.x || hue <= zone.y;
        }
    }
}
