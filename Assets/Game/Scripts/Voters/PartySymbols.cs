using System.Collections.Generic;
using UnityEngine;

namespace PoliticalShift.Voters
{
    /**
     * The party symbols of the markers (#3506): a star for red, a wave for blue - a shape of
     * their own, so the party reads without telling red from blue. Drawn once per party into
     * small textures: the emblem (a white disc with a ring and the symbol in the party's
     * colour), the scarf's stripes and the balloon's skin (the symbol white on both sides).
     */
    public static class PartySymbols
    {
        private const int EmblemSize = 128;

        private static readonly Dictionary<(Party, Color), Texture2D> s_Emblems = new();
        private static readonly Dictionary<Color, Texture2D> s_Stripes = new();
        private static readonly Dictionary<(Party, Color), Texture2D> s_Balloons = new();

        /// <summary>
        /// True if the point (x, y in -1..1, y up) lies on the symbol of <paramref name="party"/>:
        /// a five-pointed star for red, two waves for blue.
        /// </summary>
        public static bool OnSymbol(Party party, float x, float y)
        {
            return party == Party.Red ? InStar(x, y) : OnWaves(x, y);
        }

        public static Texture2D Emblem(Party party, Color color)
        {
            if (s_Emblems.TryGetValue((party, color), out Texture2D cached) && cached != null)
            {
                return cached;
            }

            Texture2D texture = Draw($"Party {party} Emblem", EmblemSize, EmblemSize, TextureWrapMode.Clamp, (x, y) =>
            {
                float r = Mathf.Sqrt(x * x + y * y);
                if (r > 0.84f)
                {
                    return color;
                }

                return OnSymbol(party, x / 0.7f, y / 0.7f) ? color : Color.white;
            });
            s_Emblems[(party, color)] = texture;
            return texture;
        }

        public static Texture2D Stripes(Color color)
        {
            if (s_Stripes.TryGetValue(color, out Texture2D cached) && cached != null)
            {
                return cached;
            }

            Texture2D texture = Draw("Party Stripes", 32, 8, TextureWrapMode.Repeat, (x, y) => x < 0f ? color : Color.white);
            s_Stripes[color] = texture;
            return texture;
        }

        public static Texture2D Balloon(Party party, Color color)
        {
            if (s_Balloons.TryGetValue((party, color), out Texture2D cached) && cached != null)
            {
                return cached;
            }

            // u 0.25 is the front of the balloon, 0.75 the back (MarkerMesh.AddSphere).
            Texture2D texture = Draw($"Party {party} Balloon", 256, 128, TextureWrapMode.Repeat, (x, y) =>
            {
                float u = (x + 1f) * 0.5f;
                float local = (Mathf.Repeat(u, 0.5f) - 0.25f) * 8f;
                return OnSymbol(party, local / 0.95f, y / 0.55f) ? Color.white : color;
            });
            s_Balloons[(party, color)] = texture;
            return texture;
        }

        private static Texture2D Draw(string name, int width, int height, TextureWrapMode wrap, System.Func<float, float, Color> pixel)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, true)
            {
                name = name,
                wrapMode = wrap,
                filterMode = FilterMode.Bilinear,
                anisoLevel = 2,
            };

            var pixels = new Color32[width * height];
            for (int py = 0; py < height; py++)
            {
                for (int px = 0; px < width; px++)
                {
                    // Two samples per axis against jagged edges.
                    Color sum = Color.clear;
                    for (int sy = 0; sy < 2; sy++)
                    {
                        for (int sx = 0; sx < 2; sx++)
                        {
                            float x = (px + 0.25f + sx * 0.5f) / width * 2f - 1f;
                            float y = (py + 0.25f + sy * 0.5f) / height * 2f - 1f;
                            sum += pixel(x, y);
                        }
                    }

                    pixels[py * width + px] = sum * 0.25f;
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return texture;
        }

        private static bool InStar(float x, float y)
        {
            // Five points, the top one up; inner radius 0.45 of the outer one.
            const float outer = 1f;
            const float inner = 0.45f;
            float angle = Mathf.Atan2(y, x) - Mathf.PI * 0.5f;
            float r = Mathf.Sqrt(x * x + y * y);
            if (r > outer)
            {
                return false;
            }

            float sector = Mathf.PI * 2f / 5f;
            float a = Mathf.Repeat(angle + sector * 0.5f, sector) - sector * 0.5f;
            // Edge from the point (outer, 0) to the notch (inner, half a sector).
            float t = Mathf.Abs(a) / (sector * 0.5f);
            Vector2 tip = new Vector2(outer, 0f);
            Vector2 notch = new Vector2(inner * Mathf.Cos(sector * 0.5f), inner * Mathf.Sin(sector * 0.5f));
            Vector2 p = new Vector2(r * Mathf.Cos(Mathf.Abs(a)), r * Mathf.Sin(Mathf.Abs(a)));
            // Inside if p lies on the centre's side of the line tip-notch.
            Vector2 edge = notch - tip;
            float side = edge.x * (p.y - tip.y) - edge.y * (p.x - tip.x);
            return t <= 1f && side >= 0f;
        }

        private static bool OnWaves(float x, float y)
        {
            if (Mathf.Abs(x) > 0.9f)
            {
                return false;
            }

            const float thickness = 0.13f;
            for (int i = -1; i <= 1; i += 2)
            {
                float middle = i * 0.3f + 0.2f * Mathf.Sin(x * Mathf.PI * 1.6f);
                if (Mathf.Abs(y - middle) < thickness)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
