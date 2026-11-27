using UnityEngine;
using UnityEngine.UI;

namespace Hud
{
    /**
     * Small helpers to build uGUI from code: canvases, boxes, texts, rows that size to
     * their content, and a few generated sprites (white, circle, frame, radial
     * vignette, stripes). Generated textures are cached and live for the session.
     *
     * Positions are in canvas units of the reference resolution (1920 x 1080).
     */
    public static class HudUi
    {
        public static readonly Vector2 ReferenceResolution = UiScaling.UiScale.ReferenceResolution;

        private static Sprite s_White;
        private static Sprite s_Circle;
        private static Sprite s_Frame;
        private static Texture2D s_Vignette;

        #region Canvas and rects

        /// <summary>A screen-space overlay canvas scaled like the menus (UiScale: 1920 x 1080, Expand).</summary>
        public static Canvas Canvas(string name, int sortingOrder, Transform parent = null, bool raycasts = false)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            if (parent != null)
            {
                go.transform.SetParent(parent, false);
            }

            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            UiScaling.UiScale.Configure(go.GetComponent<CanvasScaler>());
            if (raycasts)
            {
                go.AddComponent<GraphicRaycaster>();
            }

            return canvas;
        }

        public static RectTransform Rect(string name, Transform parent)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            return rect;
        }

        /// <summary>Anchors and pivots <paramref name="rect"/> at <paramref name="anchor"/> (0..1) and places it.</summary>
        public static RectTransform Place(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        /// <summary>Stretches <paramref name="rect"/> over its parent.</summary>
        public static RectTransform Fill(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        #endregion

        #region Graphics

        public static Image Image(string name, Transform parent, Color color, Sprite sprite = null)
        {
            var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.rectTransform.SetParent(parent, false);
            image.sprite = sprite != null ? sprite : White;
            image.color = color;
            image.raycastTarget = false;
            if (sprite != null && sprite.border != Vector4.zero)
            {
                image.type = UnityEngine.UI.Image.Type.Sliced;
            }

            return image;
        }

        public static Text Text(string name, Transform parent, Font font, int size, Color color, TextAnchor alignment = TextAnchor.MiddleLeft)
        {
            var text = new GameObject(name, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            text.rectTransform.SetParent(parent, false);
            text.font = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = size;
            text.color = color;
            text.alignment = alignment;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.supportRichText = true;
            text.raycastTarget = false;
            return text;
        }

        /// <summary>
        /// A horizontal row that sizes itself to its children (each child keeps its
        /// preferred width). Optionally with a background colour and inner padding.
        /// </summary>
        public static HorizontalLayoutGroup Row(string name, Transform parent, float spacing, RectOffset padding = null, Color? background = null,
            bool fitSelf = true, TextAnchor childAlignment = TextAnchor.MiddleLeft)
        {
            GameObject go = background.HasValue
                ? Image(name, parent, background.Value).gameObject
                : Rect(name, parent).gameObject;
            var row = go.AddComponent<HorizontalLayoutGroup>();
            row.spacing = spacing;
            row.padding = padding ?? new RectOffset();
            row.childAlignment = childAlignment;
            row.childControlWidth = true;
            row.childControlHeight = true;
            row.childForceExpandWidth = false;
            row.childForceExpandHeight = true;
            if (fitSelf)
            {
                var fitter = go.AddComponent<ContentSizeFitter>();
                fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            }

            return row;
        }

        /// <summary>
        /// A column whose height follows its children, while its own width stays whatever it was
        /// given. Children keep their own width (a chip stays chip-sized), so this is the shape for
        /// a card: a tag on the first line and a wrapping text under it.
        /// </summary>
        public static VerticalLayoutGroup Column(string name, Transform parent, float spacing, RectOffset padding = null,
            Color? background = null, TextAnchor childAlignment = TextAnchor.UpperLeft)
        {
            GameObject go = background.HasValue
                ? Image(name, parent, background.Value).gameObject
                : Rect(name, parent).gameObject;
            var column = go.AddComponent<VerticalLayoutGroup>();
            column.spacing = spacing;
            column.padding = padding ?? new RectOffset();
            column.childAlignment = childAlignment;
            column.childControlWidth = true;
            column.childControlHeight = true;
            column.childForceExpandWidth = false;
            column.childForceExpandHeight = false;
            var fitter = go.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            return column;
        }

        /// <summary>
        /// A box of text that wraps inside the width it is given and grows downward - unlike
        /// <see cref="Chip"/>, which sizes itself to one line and grows sideways.
        /// </summary>
        public static Text Block(string name, Transform parent, Font font, int size, Color textColor, Color background, int padX, int padY)
        {
            HorizontalLayoutGroup box = Row(name, parent, 0f, new RectOffset(padX, padX, padY, padY), background, false, TextAnchor.UpperLeft);
            box.childForceExpandWidth = true;
            var stretch = box.gameObject.AddComponent<LayoutElement>();
            stretch.flexibleWidth = 1f;
            Text text = Text("Text", box.transform, font, size, textColor, TextAnchor.UpperLeft);
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }

        /// <summary>A coloured box with a text inside that sizes to the text (for rows).</summary>
        public static Text Chip(string name, Transform parent, Font font, int size, Color textColor, Color background, int padX, int padY = 0)
        {
            HorizontalLayoutGroup box = Row(name, parent, 0f, new RectOffset(padX, padX, padY, padY), background, false, TextAnchor.MiddleCenter);
            return Text("Text", box.transform, font, size, textColor, TextAnchor.MiddleCenter);
        }

        #endregion

        #region Generated sprites

        public static Sprite White => s_White != null ? s_White : s_White = MakeSprite(Texture2D.whiteTexture, Vector4.zero);

        /// <summary>A soft-edged white circle (tint it with the image colour).</summary>
        public static Sprite Circle
        {
            get
            {
                if (s_Circle != null)
                {
                    return s_Circle;
                }

                const int size = 64;
                var tex = NewTexture(size, size);
                float r = size * 0.5f;
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r));
                        tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(r - d)));
                    }
                }

                tex.Apply();
                return s_Circle = MakeSprite(tex, Vector4.zero);
            }
        }

        /// <summary>A white frame (4 px of 32) as a 9-sliced sprite, for borders and stamps.</summary>
        public static Sprite Frame
        {
            get
            {
                if (s_Frame != null)
                {
                    return s_Frame;
                }

                const int size = 32, edge = 4;
                var tex = NewTexture(size, size);
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        bool border = x < edge || y < edge || x >= size - edge || y >= size - edge;
                        tex.SetPixel(x, y, border ? Color.white : Color.clear);
                    }
                }

                tex.Apply();
                return s_Frame = MakeSprite(tex, new Vector4(edge + 2, edge + 2, edge + 2, edge + 2));
            }
        }

        /// <summary>Clear in the middle, white towards the edges (tint with RawImage.color).</summary>
        public static Texture2D Vignette
        {
            get
            {
                if (s_Vignette != null)
                {
                    return s_Vignette;
                }

                const int size = 128;
                var tex = NewTexture(size, size);
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        float dx = (x + 0.5f) / size * 2f - 1f;
                        float dy = (y + 0.5f) / size * 2f - 1f;
                        float d = Mathf.Sqrt(dx * dx + dy * dy) / Mathf.Sqrt(2f);
                        float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 1f, d));
                        tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                    }
                }

                tex.Apply();
                return s_Vignette = tex;
            }
        }

        /// <summary>Vertical stripes of the given colours, each <paramref name="widths"/> pixels wide; repeats horizontally.</summary>
        public static Texture2D Stripes(Color[] colors, int[] widths)
        {
            int total = 0;
            foreach (int w in widths)
            {
                total += w;
            }

            var tex = NewTexture(total, 1);
            tex.wrapMode = TextureWrapMode.Repeat;
            int x = 0;
            for (int i = 0; i < colors.Length; i++)
            {
                for (int n = 0; n < widths[i]; n++)
                {
                    tex.SetPixel(x++, 0, colors[i]);
                }
            }

            tex.Apply();
            return tex;
        }

        private static Texture2D NewTexture(int width, int height)
        {
            return new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave,
            };
        }

        private static Sprite MakeSprite(Texture2D tex, Vector4 border)
        {
            Sprite sprite = Sprite.Create(tex, new UnityEngine.Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, border);
            sprite.hideFlags = HideFlags.DontSave;
            return sprite;
        }

        #endregion
    }
}
