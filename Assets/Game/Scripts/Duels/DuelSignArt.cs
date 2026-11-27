using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PoliticalShift.Duels
{
    /**
     * Shared pieces of the duel's outdoor signs (#3512) - the billboard and the name boards of
     * the campaign stands. They used to be painted into the sign atlas (T_Ext_Signs) in red and
     * blue with Joey's and the Don's names; while a duel runs they are drawn anew in the
     * candidates' party colours (Recolor.UiSnapshot) and laid over the same part of the atlas,
     * so the sign mesh and its lit material stay as they are.
     */
    public static class DuelSignArt
    {
        private static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
        private static readonly int MainTex = Shader.PropertyToID("_MainTex");

        /// <summary>The cream of the lettering, as on the atlas signs.</summary>
        public static readonly Color Ink = new Color32(0xF2, 0xEB, 0xDD, 0xFF);

        /// <summary>
        /// A copy of <paramref name="source"/> that shows <paramref name="texture"/> where the
        /// mesh's UVs point into <paramref name="region"/> of the atlas (UV space, origin bottom left).
        /// </summary>
        public static Material OnRegion(Material source, Texture texture, Rect region)
        {
            var material = new Material(source) { name = source.name + " (duel)" };
            var scale = new Vector2(1f / Mathf.Max(0.0001f, region.width), 1f / Mathf.Max(0.0001f, region.height));
            var offset = new Vector2(-region.x * scale.x, -region.y * scale.y);
            foreach (int id in new[] { BaseMap, MainTex })
            {
                if (material.HasProperty(id))
                {
                    material.SetTexture(id, texture);
                    material.SetTextureScale(id, scale);
                    material.SetTextureOffset(id, offset);
                }
            }

            return material;
        }

        /// <summary>The second line of a sign: the party colour lifted towards white, as the atlas did it.</summary>
        public static Color LineColour(Color party)
        {
            Color colour = Color.Lerp(party, Color.white, 0.55f);
            colour.a = 1f;
            return colour;
        }

        /// <summary>A flat rectangle in <paramref name="colour"/>.</summary>
        public static RectTransform Field(RectTransform parent, string name, Color colour)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            Image image = go.AddComponent<Image>();
            image.color = colour;
            image.raycastTarget = false;
            return (RectTransform)go.transform;
        }

        /// <summary>
        /// One line of lettering centred on <paramref name="centre"/> (canvas pixels, origin bottom
        /// left) in a box of <paramref name="size"/>: one line, shrinking from <paramref name="max"/>
        /// down to <paramref name="min"/> until it fits.
        /// </summary>
        public static TextMeshProUGUI Line(RectTransform parent, string name, TMP_FontAsset font, string text, Color colour,
            Vector2 centre, Vector2 size, float max, float min, float spacing)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = Vector2.zero;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = centre;
            rect.sizeDelta = size;

            TextMeshProUGUI line = go.AddComponent<TextMeshProUGUI>();
            if (font != null)
            {
                line.font = font;
            }

            line.text = text;
            line.color = colour;
            line.alignment = TextAlignmentOptions.Center;
            line.textWrappingMode = TextWrappingModes.NoWrap;
            line.overflowMode = TextOverflowModes.Overflow;
            line.enableAutoSizing = true;
            line.fontSizeMax = max;
            line.fontSizeMin = min;
            line.fontSize = max;
            line.characterSpacing = spacing;
            line.raycastTarget = false;
            return line;
        }

        /// <summary>The candidate's name as it stands on a sign: in capitals, in the game's language.</summary>
        public static string Upper(string text)
        {
            return string.IsNullOrEmpty(text) ? string.Empty : text.ToUpper(Hud.HudTexts.Culture);
        }
    }
}
