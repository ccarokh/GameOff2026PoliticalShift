using UnityEngine;

namespace Recolor
{
    /**
     * Swaps colours in a copy of a texture - for low-poly models that take their colours from a
     * palette texture (one flat cell per colour): a copy of the palette in which one cell has
     * another colour recolours exactly the faces that use that cell, nothing else.
     *
     * The source does not need to be readable: it is copied through the GPU (Blit) and read
     * back, so it works with any imported texture, in the editor and in a build. The copy
     * belongs to the caller (Destroy it with the material that uses it).
     */
    public static class PaletteRecolor
    {
        /// <summary>
        /// A copy of <paramref name="source"/> in which every texel within <paramref name="tolerance"/>
        /// (per channel, 0-255) of <paramref name="from"/> is <paramref name="to"/>; alpha stays.
        /// Filter and wrap mode are the source's; no mipmaps (a palette is sampled at cell centres).
        /// </summary>
        public static Texture2D Recolored(Texture source, Color32 from, Color to, int tolerance = 6)
        {
            Texture2D copy = ReadBack(source);
            Color32 target = to;
            Color32[] pixels = copy.GetPixels32();
            for (int i = 0; i < pixels.Length; i++)
            {
                if (Near(pixels[i], from, tolerance))
                {
                    pixels[i] = new Color32(target.r, target.g, target.b, pixels[i].a);
                }
            }

            copy.SetPixels32(pixels);
            copy.Apply(false, false);
            return copy;
        }

        /// <summary>Whether <paramref name="a"/> lies within <paramref name="tolerance"/> of <paramref name="b"/> in r, g and b.</summary>
        public static bool Near(Color32 a, Color32 b, int tolerance)
        {
            return Mathf.Abs(a.r - b.r) <= tolerance && Mathf.Abs(a.g - b.g) <= tolerance && Mathf.Abs(a.b - b.b) <= tolerance;
        }

        /// <summary>A readable copy of <paramref name="source"/> (sRGB, RGBA32, no mipmaps).</summary>
        public static Texture2D ReadBack(Texture source)
        {
            int width = source.width, height = source.height;
            RenderTexture target = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            RenderTexture previous = RenderTexture.active;
            Graphics.Blit(source, target);
            RenderTexture.active = target;
            var copy = new Texture2D(width, height, TextureFormat.RGBA32, false, false)
            {
                name = source.name + " (copy)",
                filterMode = source.filterMode,
                wrapMode = source.wrapMode,
            };
            copy.ReadPixels(new Rect(0f, 0f, width, height), 0, 0);
            copy.Apply(false, false);
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
            return copy;
        }
    }
}
