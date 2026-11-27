using System;
using System.Collections.Generic;
using UnityEngine;

namespace PoliticalShift.BallotMiniGame
{
    /// <summary>
    /// Druckt Text mit einer Unity-Schrift in ein Pixelfeld (Color32, y nach oben) - für die
    /// Namen auf dem Wahlzettel. Die Zeichen kommen aus dem Atlas der Schrift: erst alle Texte
    /// anmelden (Add), dann einmal den Atlas lesen (Read), dann drucken (Draw). Geht mit
    /// dynamischen Schriften, im Editor wie im Build (auch WebGL), ohne dass der Atlas lesbar
    /// importiert sein muss.
    /// </summary>
    public sealed class BallotText
    {
        public enum Align { Left, Center }

        private readonly Font m_Font;
        private readonly List<KeyValuePair<string, int>> m_Requests = new List<KeyValuePair<string, int>>();
        private Color32[] m_Atlas;
        private int m_AtlasWidth, m_AtlasHeight;
        private bool m_UseRed;

        public BallotText(Font font)
        {
            m_Font = font;
        }

        /// <summary>Die Schrift lässt sich drucken (vorhanden und der Atlas gelesen).</summary>
        public bool IsReady => m_Atlas != null;

        /// <summary>Meldet <paramref name="text"/> in Größe <paramref name="size"/> (Pixel) für den Druck an.</summary>
        public void Add(string text, int size)
        {
            if (m_Font != null && !string.IsNullOrEmpty(text) && size > 0)
            {
                m_Requests.Add(new KeyValuePair<string, int>(text, size));
            }
        }

        /// <summary>
        /// Die größte Schriftgröße zwischen <paramref name="minSize"/> und <paramref name="maxSize"/>,
        /// in der <paramref name="text"/> in <paramref name="maxWidth"/> Pixel passt.
        /// </summary>
        public int Fit(string text, int maxSize, int minSize, float maxWidth)
        {
            if (m_Font == null || string.IsNullOrEmpty(text))
            {
                return maxSize;
            }

            for (int size = maxSize; size > minSize; size--)
            {
                if (Width(text, size) <= maxWidth)
                {
                    return size;
                }
            }

            return minSize;
        }

        /// <summary>Breite von <paramref name="text"/> in Pixeln.</summary>
        public float Width(string text, int size)
        {
            if (m_Font == null || string.IsNullOrEmpty(text))
            {
                return 0f;
            }

            m_Font.RequestCharactersInTexture(text, size, FontStyle.Normal);
            float width = 0f;
            foreach (char c in text)
            {
                if (m_Font.GetCharacterInfo(c, out CharacterInfo info, size, FontStyle.Normal))
                {
                    width += info.advance;
                }
            }

            return width;
        }

        /// <summary>
        /// Legt alle angemeldeten Zeichen in den Atlas der Schrift und liest ihn einmal aus.
        /// False, wenn es keine Schrift gibt oder der Atlas sich nicht lesen lässt.
        /// </summary>
        public bool Read()
        {
            m_Atlas = null;
            if (m_Font == null || m_Requests.Count == 0)
            {
                return false;
            }

            // Baut die Schrift ihren Atlas mittendrin neu, sind frühere Zeichen woanders: nochmal.
            bool rebuilt;
            int tries = 0;
            Action<Font> onRebuilt = f =>
            {
                if (f == m_Font) rebuilt = true;
            };
            Font.textureRebuilt += onRebuilt;
            try
            {
                do
                {
                    rebuilt = false;
                    foreach (KeyValuePair<string, int> request in m_Requests)
                    {
                        m_Font.RequestCharactersInTexture(request.Key, request.Value, FontStyle.Normal);
                    }
                }
                while (rebuilt && ++tries < 4);
            }
            finally
            {
                Font.textureRebuilt -= onRebuilt;
            }

            Texture source = m_Font.material != null ? m_Font.material.mainTexture : null;
            if (source == null || source.width <= 0 || source.height <= 0)
            {
                return false;
            }

            RenderTexture target = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            RenderTexture previous = RenderTexture.active;
            Texture2D copy = null;
            try
            {
                Graphics.Blit(source, target);
                RenderTexture.active = target;
                copy = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false, true);
                copy.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0, false);
                m_Atlas = copy.GetPixels32();
                m_AtlasWidth = source.width;
                m_AtlasHeight = source.height;
            }
            catch (Exception)
            {
                m_Atlas = null;
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                if (copy != null)
                {
                    if (Application.isPlaying) UnityEngine.Object.Destroy(copy);
                    else UnityEngine.Object.DestroyImmediate(copy);
                }
            }

            if (m_Atlas == null)
            {
                return false;
            }

            // Der Atlas einer Schrift ist eine reine Deckkraft-Textur. Kommt sie ohne Alpha an
            // (überall gleich), steht die Deckkraft im Rotkanal.
            byte lo = 255, hi = 0;
            for (int i = 0; i < m_Atlas.Length; i += 7)
            {
                byte a = m_Atlas[i].a;
                if (a < lo) lo = a;
                if (a > hi) hi = a;
            }

            m_UseRed = hi - lo < 8;
            return true;
        }

        /// <summary>
        /// Druckt <paramref name="text"/> in <paramref name="pixels"/> (<paramref name="width"/> breit,
        /// y nach oben): <paramref name="x"/> ist die linke Kante bzw. die Mitte (Align),
        /// <paramref name="centerY"/> die Mitte der Großbuchstaben. Gibt die gedruckte Breite zurück.
        /// </summary>
        public float Draw(Color32[] pixels, int width, int height, string text, int size, float x, float centerY, Color32 color, Align align = Align.Left)
        {
            if (!IsReady || string.IsNullOrEmpty(text))
            {
                return 0f;
            }

            float total = 0f;
            foreach (char c in text)
            {
                if (m_Font.GetCharacterInfo(c, out CharacterInfo info, size, FontStyle.Normal))
                {
                    total += info.advance;
                }
            }

            float pen = align == Align.Center ? x - total * 0.5f : x;
            // Großbuchstaben sind etwa 0,7 der Schriftgröße hoch.
            float baseline = centerY - size * 0.35f;
            foreach (char c in text)
            {
                if (!m_Font.GetCharacterInfo(c, out CharacterInfo info, size, FontStyle.Normal))
                {
                    continue;
                }

                DrawGlyph(pixels, width, height, info, Mathf.Round(pen), Mathf.Round(baseline), color);
                pen += info.advance;
            }

            return total;
        }

        private void DrawGlyph(Color32[] pixels, int width, int height, CharacterInfo info, float penX, float baseline, Color32 color)
        {
            int x0 = Mathf.RoundToInt(penX + info.minX), x1 = Mathf.RoundToInt(penX + info.maxX);
            int y0 = Mathf.RoundToInt(baseline + info.minY), y1 = Mathf.RoundToInt(baseline + info.maxY);
            int w = x1 - x0, h = y1 - y0;
            if (w <= 0 || h <= 0)
            {
                return;
            }

            for (int y = Mathf.Max(0, y0); y < Mathf.Min(height, y1); y++)
            {
                float t = (y + 0.5f - y0) / h;
                for (int x = Mathf.Max(0, x0); x < Mathf.Min(width, x1); x++)
                {
                    float s = (x + 0.5f - x0) / w;
                    // Die Ecken des Zeichens im Atlas - es kann dort gedreht oder gespiegelt liegen.
                    Vector2 bottom = Vector2.Lerp(info.uvBottomLeft, info.uvBottomRight, s);
                    Vector2 top = Vector2.Lerp(info.uvTopLeft, info.uvTopRight, s);
                    Vector2 uv = Vector2.Lerp(bottom, top, t);
                    float a = Sample(uv);
                    if (a <= 0.004f)
                    {
                        continue;
                    }

                    int idx = x + y * width;
                    pixels[idx] = Color32.Lerp(pixels[idx], color, a);
                }
            }
        }

        private float Sample(Vector2 uv)
        {
            float fx = uv.x * m_AtlasWidth - 0.5f, fy = uv.y * m_AtlasHeight - 0.5f;
            int x = Mathf.FloorToInt(fx), y = Mathf.FloorToInt(fy);
            float tx = fx - x, ty = fy - y;
            float a = Mathf.Lerp(Texel(x, y), Texel(x + 1, y), tx);
            float b = Mathf.Lerp(Texel(x, y + 1), Texel(x + 1, y + 1), tx);
            return Mathf.Lerp(a, b, ty);
        }

        private float Texel(int x, int y)
        {
            x = Mathf.Clamp(x, 0, m_AtlasWidth - 1);
            y = Mathf.Clamp(y, 0, m_AtlasHeight - 1);
            Color32 c = m_Atlas[x + y * m_AtlasWidth];
            return (m_UseRed ? c.r : c.a) / 255f;
        }
    }
}
