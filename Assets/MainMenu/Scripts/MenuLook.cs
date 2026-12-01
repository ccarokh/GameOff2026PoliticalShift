using Hud;
using PoliticalShift.Hud;
using UnityEngine;
using UnityEngine.UI;

namespace PoliticalShift.Menus
{
    /**
     * The CTV 24 look of the menus (#3629, concept "Styleguide"): the colours of the HUD
     * (HudColors), Barlow Condensed in the HUD's three cuts, and the building blocks the
     * concept names - kicker chip, menu row, key cap, paper card, the channel logo.
     *
     * Rules of the look: yellow always means "press now" (the selected row, the main
     * button), red is the channel and danger, never decoration; paper carries
     * explanations, the dark panel carries numbers and rows.
     */
    public static class MenuLook
    {
        public static readonly Color Ground = new Color32(0x0A, 0x0F, 0x1A, 0xFF);
        public static readonly Color Bar = new Color32(0x09, 0x0D, 0x16, 0xFF);
        public static readonly Color Row = new(9f / 255f, 13f / 255f, 22f / 255f, 0.86f);
        public static readonly Color RowLocked = new(9f / 255f, 13f / 255f, 22f / 255f, 0.6f);
        public static readonly Color Border = new Color32(0x2A, 0x31, 0x42, 0xFF);
        public static readonly Color BorderLocked = new Color32(0x1E, 0x24, 0x33, 0xFF);
        public static readonly Color LockChip = new Color32(0x2A, 0x31, 0x42, 0xFF);
        public static readonly Color LockInk = new Color32(0xC9, 0xCE, 0xD8, 0xFF);
        public static readonly Color KeycapEdge = new Color32(0xB9, 0xB4, 0xA6, 0xFF);
        public static readonly Color PaperRule = new Color32(0x8A, 0x84, 0x75, 0xFF);

        /// <summary>Paper-white text in three strengths: body, labels, hints.</summary>
        public static readonly Color TextSoft = new(0xF3 / 255f, 0xF1 / 255f, 0xEA / 255f, 0.82f);
        public static readonly Color TextMuted = new(0xF3 / 255f, 0xF1 / 255f, 0xEA / 255f, 0.72f);
        public static readonly Color TextFaint = new(0xF3 / 255f, 0xF1 / 255f, 0xEA / 255f, 0.62f);

        /// <summary>Body text: SemiBold.</summary>
        public static Font Body { get; private set; }

        /// <summary>Labels and rows: Bold.</summary>
        public static Font Bold { get; private set; }

        /// <summary>Titles, chips, the selected row: ExtraBold.</summary>
        public static Font Heavy { get; private set; }

        /// <summary>Takes the fonts of the HUD; the built-in font stands in for a missing one.</summary>
        public static void Init(HudSettings settings)
        {
            Font fallback = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Body = settings != null && settings.Font != null ? settings.Font : fallback;
            Bold = settings != null && settings.BoldFont != null ? settings.BoldFont : Body;
            Heavy = settings != null && settings.HeavyFont != null ? settings.HeavyFont : Bold;
        }

        public static Text Text(string name, Transform parent, Font font, int size, Color color, TextAnchor anchor = TextAnchor.MiddleLeft)
        {
            return HudUi.Text(name, parent, font, size, color, anchor);
        }

        /// <summary>A wrapping text that takes the width its parent layout gives it.</summary>
        public static Text Paragraph(string name, Transform parent, Font font, int size, Color color, float lineSpacing = 1f)
        {
            Text text = HudUi.Text(name, parent, font, size, color, TextAnchor.UpperLeft);
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.lineSpacing = lineSpacing;
            var size2 = text.gameObject.AddComponent<LayoutElement>();
            size2.flexibleWidth = 1f;
            return text;
        }

        /// <summary>A coloured box that sizes itself to its one line of text - in a layout row or on its own.</summary>
        public static Text Chip(string name, Transform parent, Font font, int size, Color ink, Color background, int padX, int padY = 4)
        {
            Text text = HudUi.Chip(name, parent, font, size, ink, background, padX, padY);
            GameObject box = text.transform.parent.gameObject;
            var fitter = box.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            return text;
        }

        /// <summary>The channel logo: CTV in red, 24 on paper - the same in every language.</summary>
        public static RectTransform Logo(Transform parent, float height, int fontSize)
        {
            HorizontalLayoutGroup row = HudUi.Row("Logo", parent, 0f, null, null, true, TextAnchor.MiddleLeft);
            row.childForceExpandHeight = false;
            Box(row.transform, "CTV", HudColors.Red, HudColors.White, height * 1.65f, height, fontSize);
            Box(row.transform, "24", HudColors.Paper, HudColors.Ink, height * 1.06f, height, fontSize);
            var rect = (RectTransform)row.transform;
            rect.sizeDelta = new Vector2(rect.sizeDelta.x, height);
            return rect;
        }

        /// <summary>A key cap: paper with a darker bottom edge, the key's name on it.</summary>
        public static Text Keycap(Transform parent, int fontSize, float height)
        {
            HorizontalLayoutGroup cap = HudUi.Row("Keycap", parent, 0f, new RectOffset(Mathf.RoundToInt(height * 0.3f), Mathf.RoundToInt(height * 0.3f), 0, 0),
                HudColors.Paper, false, TextAnchor.MiddleCenter);
            cap.childForceExpandHeight = true;
            var size = cap.gameObject.AddComponent<LayoutElement>();
            size.minWidth = height;
            size.minHeight = size.preferredHeight = height;
            size.flexibleWidth = 0f;
            var fitter = cap.gameObject.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;

            Image edge = HudUi.Image("Edge", cap.transform, KeycapEdge);
            edge.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            RectTransform edgeRect = edge.rectTransform;
            edgeRect.anchorMin = new Vector2(0f, 0f);
            edgeRect.anchorMax = new Vector2(1f, 0f);
            edgeRect.pivot = new Vector2(0.5f, 0f);
            edgeRect.sizeDelta = new Vector2(0f, Mathf.Max(3f, height * 0.1f));
            edgeRect.anchoredPosition = Vector2.zero;

            return HudUi.Text("Key", cap.transform, Heavy, fontSize, HudColors.Ink, TextAnchor.MiddleCenter);
        }

        /// <summary>
        /// A big button of a paper card (the question before something is lost): its colour, its
        /// label from <paramref name="key"/> of the Menu table in upper case (none: the caller sets
        /// <paramref name="label"/>), an optional key cap beside it and a frame while selected.
        /// Shared by the main menu and the pause menu (#3674).
        /// </summary>
        public static Button CardButton(Transform parent, string name, string key, Color background, Color ink, string keycap, out Text label)
        {
            Image back = HudUi.Image(name, parent, background);
            back.raycastTarget = true;
            var button = back.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.ColorTint;
            ColorBlock colors = button.colors;
            colors.normalColor = colors.highlightedColor = colors.selectedColor = Color.white;
            colors.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
            button.colors = colors;
            button.targetGraphic = back;

            HorizontalLayoutGroup content = HudUi.Row("Content", back.transform, 14f, null, null, true, TextAnchor.MiddleCenter);
            content.childForceExpandHeight = false;
            var rect = (RectTransform)content.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            label = Text("Label", content.transform, Heavy, 38, ink, TextAnchor.MiddleCenter);
            if (!string.IsNullOrEmpty(key))
            {
                MenuText.Bind(label, key, MenuText.Upper);
            }

            if (keycap != null)
            {
                Text cap = Chip("Key", content.transform, Heavy, 20, background, ink, 10, 3);
                cap.text = keycap;
            }

            Image frame = Frame("Focus", back.rectTransform, HudColors.Ink, 6f);
            MenuFocus.Add(button, frame);
            return button;
        }

        /// <summary>A thin frame over <paramref name="target"/> (canvas units thick).</summary>
        public static Image Frame(string name, RectTransform target, Color color, float thickness)
        {
            Image frame = HudUi.Image(name, target, color, HudUi.Frame);
            frame.type = Image.Type.Sliced;
            frame.pixelsPerUnitMultiplier = 4f / Mathf.Max(0.5f, thickness);
            HudUi.Fill(frame.rectTransform);
            frame.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            return frame;
        }

        /// <summary>A horizontal gradient: <paramref name="left"/> alpha on the left, <paramref name="right"/> on the right (white, tint it).</summary>
        public static Texture2D HorizontalGradient(float left, float right, float holdUntil, int width = 256)
        {
            var texture = new Texture2D(width, 1, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave,
            };
            for (int x = 0; x < width; x++)
            {
                float u = (x + 0.5f) / width;
                float p = Mathf.Clamp01((u - holdUntil) / Mathf.Max(0.001f, 1f - holdUntil));
                float a = Mathf.Lerp(left, right, Mathf.SmoothStep(0f, 1f, p));
                texture.SetPixel(x, 0, new Color(1f, 1f, 1f, a));
            }

            texture.Apply();
            return texture;
        }

        /// <summary>A vertical gradient: <paramref name="bottom"/> alpha at the bottom, <paramref name="top"/> at the top.</summary>
        public static Texture2D VerticalGradient(float bottom, float top, int height = 128)
        {
            var texture = new Texture2D(1, height, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave,
            };
            for (int y = 0; y < height; y++)
            {
                float v = (y + 0.5f) / height;
                texture.SetPixel(0, y, new Color(1f, 1f, 1f, Mathf.Lerp(bottom, top, Mathf.SmoothStep(0f, 1f, v))));
            }

            texture.Apply();
            return texture;
        }

        /// <summary>Thin dark lines every few pixels, for the picture of a TV feed (tile it).</summary>
        public static Texture2D Scanlines()
        {
            var texture = new Texture2D(1, 4, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Point,
                hideFlags = HideFlags.DontSave,
            };
            texture.SetPixel(0, 0, new Color(0f, 0f, 0f, 1f));
            texture.SetPixel(0, 1, new Color(0f, 0f, 0f, 0f));
            texture.SetPixel(0, 2, new Color(0f, 0f, 0f, 0f));
            texture.SetPixel(0, 3, new Color(0f, 0f, 0f, 0f));
            texture.Apply();
            return texture;
        }

        public static float EaseOut(float p)
        {
            p = Mathf.Clamp01(p);
            return 1f - (1f - p) * (1f - p) * (1f - p);
        }

        public static float EaseInOut(float p)
        {
            p = Mathf.Clamp01(p);
            return p * p * p * (p * (6f * p - 15f) + 10f);
        }

        /// <summary>Overshoots a little before it settles - for things that slam in.</summary>
        public static float EaseOutBack(float p)
        {
            p = Mathf.Clamp01(p);
            const float c1 = 1.70158f, c3 = c1 + 1f;
            float q = p - 1f;
            return 1f + c3 * q * q * q + c1 * q * q;
        }

        /// <summary>0 before <paramref name="from"/>, 1 after <paramref name="to"/>, linear between.</summary>
        public static float Phase(float t, float from, float to)
        {
            return to <= from ? (t >= to ? 1f : 0f) : Mathf.Clamp01((t - from) / (to - from));
        }

        private static void Box(Transform parent, string label, Color background, Color ink, float width, float height, int fontSize)
        {
            Image box = HudUi.Image(label, parent, background);
            var size = box.gameObject.AddComponent<LayoutElement>();
            size.preferredWidth = size.minWidth = width;
            size.preferredHeight = size.minHeight = height;
            Text text = HudUi.Text("Text", box.transform, Heavy, fontSize, ink, TextAnchor.MiddleCenter);
            HudUi.Fill(text.rectTransform);
            text.text = label;
        }
    }
}
