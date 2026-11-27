using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Hud
{
    /**
     * The numbers behind a mirrored bar chart, apart from the drawing so they can be
     * tested: the common scale of both sides, bar heights and a round grid step.
     */
    public static class MirroredBarsMath
    {
        /// <summary>The largest value on either side - both halves share it; at least 1.</summary>
        public static int Scale(IReadOnlyList<UiMirroredBars.Bar> bars)
        {
            int scale = 1;
            if (bars == null)
            {
                return scale;
            }

            foreach (UiMirroredBars.Bar bar in bars)
            {
                scale = Mathf.Max(scale, Mathf.Max(bar.Up, bar.Down));
            }

            return scale;
        }

        /// <summary>
        /// Height of <paramref name="value"/> in a half of <paramref name="halfHeight"/> pixels;
        /// any value above 0 is at least <paramref name="minHeight"/> high, so it never vanishes.
        /// </summary>
        public static float Height(int value, int scale, float halfHeight, float minHeight = 2f)
        {
            if (value <= 0 || scale <= 0)
            {
                return 0f;
            }

            return Mathf.Max(minHeight, value / (float)scale * halfHeight);
        }

        /// <summary>A round grid step (1, 2, 5, 10, 20, 50 ...) that puts one to three lines into a half.</summary>
        public static int GridStep(int scale)
        {
            int step = 1;
            int[] factors = { 1, 2, 5 };
            for (int magnitude = 1; magnitude <= 1000000; magnitude *= 10)
            {
                foreach (int factor in factors)
                {
                    step = factor * magnitude;
                    if (step * 3 >= scale)
                    {
                        return step;
                    }
                }
            }

            return step;
        }

        /// <summary>How far bar <paramref name="index"/> of <paramref name="count"/> has grown at <paramref name="progress"/> (0..1): left first.</summary>
        public static float Grow(int index, int count, float progress, float barShare = 0.3f)
        {
            if (count <= 1)
            {
                return Mathf.Clamp01(progress);
            }

            float start = index / (float)(count - 1) * (1f - barShare);
            float p = Mathf.Clamp01((progress - start) / barShare);
            float q = 1f - p;
            return 1f - q * q * q;
        }
    }

    /**
     * A mirrored bar chart as uGUI: one slot per bar along the x axis, a value growing up
     * from the middle line and one growing down from it - two sides of the same thing
     * (e.g. two parties). Part of the upper value can be marked (UpMarked): it sits at
     * the base of the bar, striped, with a gap to the rest. Both halves share one scale.
     *
     * Build lays out the bars over the rect; Progress (0..1) grows them from left to
     * right, for an intro. Labels, axes and captions are up to the caller: the middle
     * line is half way down the rect, a value v reaches MirroredBarsMath.Height(v, Scale,
     * half height - gap) + gap away from it, and SlotCenter tells where a bar stands.
     */
    public class UiMirroredBars : MonoBehaviour
    {
        public struct Bar
        {
            public int Up;

            /// <summary>The part of Up that is marked (striped, at the base); clamped to Up.</summary>
            public int UpMarked;

            public int Down;
        }

        private struct Built
        {
            public RectTransform Marked;
            public RectTransform Rest;
            public RectTransform Down;
            public float MarkedHeight;
            public float RestHeight;
            public float DownHeight;
        }

        private readonly List<Built> m_Built = new();
        private readonly List<Bar> m_Bars = new();
        private RectTransform m_Rect;
        private float m_Progress = 1f;
        private int m_Scale = 1;
        private float m_Gap = 2f;

        /// <summary>The common scale of both halves (the largest value).</summary>
        public int Scale => m_Scale;

        /// <summary>How far the bars have grown, 0..1 (left to right).</summary>
        public float Progress
        {
            get => m_Progress;
            set
            {
                m_Progress = Mathf.Clamp01(value);
                Apply();
            }
        }

        private RectTransform Rect => m_Rect != null ? m_Rect : m_Rect = (RectTransform)transform;

        private float Half => Rect.rect.height * 0.5f;

        /// <summary>Local x of the middle of slot <paramref name="index"/> (from the left edge).</summary>
        public float SlotCenter(int index)
        {
            float slot = Rect.rect.width / Mathf.Max(1, m_Bars.Count);
            return (index + 0.5f) * slot;
        }

        /// <summary>
        /// Lays the bars out over the rect: <paramref name="barShare"/> of every slot is bar,
        /// <paramref name="gap"/> pixels separate the marked part from the rest and every
        /// bar from the middle line. <paramref name="pattern"/> (optional, repeating) stripes
        /// the marked part. <paramref name="scale"/> is the value of a full half (0 = the
        /// largest value); a bar beyond it is cut at full height and shows a break in
        /// <paramref name="breakColor"/> near its end, so one outlier doesn't flatten the rest.
        /// </summary>
        public void Build(IReadOnlyList<Bar> bars, Color up, Color down, Color marked, Texture2D pattern = null, float barShare = 0.62f, float gap = 2f,
            int scale = 0, Color? breakColor = null)
        {
            foreach (Transform child in transform)
            {
                Destroy(child.gameObject);
            }

            m_Built.Clear();
            m_Bars.Clear();
            if (bars != null)
            {
                m_Bars.AddRange(bars);
            }

            m_Gap = gap;
            m_Scale = scale > 0 ? scale : MirroredBarsMath.Scale(m_Bars);
            float slot = Rect.rect.width / Mathf.Max(1, m_Bars.Count);
            float width = Mathf.Max(2f, slot * Mathf.Clamp01(barShare));
            float half = Half - gap;

            for (int i = 0; i < m_Bars.Count; i++)
            {
                Bar bar = m_Bars[i];
                int markedValue = Mathf.Clamp(bar.UpMarked, 0, Mathf.Max(0, bar.Up));
                int restValue = Mathf.Max(0, bar.Up) - markedValue;
                float x = SlotCenter(i) - width * 0.5f;

                // The whole bar keeps the height of its value (at most a full half); the marked
                // part takes its share from the base, the gap between the parts comes out of the rest.
                float total = MirroredBarsMath.Height(Mathf.Min(bar.Up, m_Scale), m_Scale, half);
                float markedHeight = Mathf.Min(MirroredBarsMath.Height(Mathf.Min(markedValue, m_Scale), m_Scale, half), total);
                float restHeight = restValue > 0 ? Mathf.Max(1f, total - markedHeight - (markedHeight > 0f ? gap : 0f)) : 0f;
                var built = new Built
                {
                    MarkedHeight = markedHeight,
                    RestHeight = restHeight,
                    DownHeight = MirroredBarsMath.Height(Mathf.Min(bar.Down, m_Scale), m_Scale, half),
                };

                built.Marked = Part("Marked " + i, x, width, marked, pattern);
                built.Rest = Part("Up " + i, x, width, up, null);
                built.Down = Part("Down " + i, x, width, down, null);
                Color cut = breakColor ?? Color.black;
                if (bar.Up > m_Scale)
                {
                    AddBreak(restValue > 0 ? built.Rest : built.Marked, true, cut);
                }

                if (bar.Down > m_Scale)
                {
                    AddBreak(built.Down, false, cut);
                }

                m_Built.Add(built);
            }

            Apply();
        }

        /// <summary>A gap across the end of a cut bar (the classic axis break), a few pixels from its tip.</summary>
        private static void AddBreak(RectTransform part, bool up, Color color)
        {
            var image = new GameObject("Break", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.sprite = HudUi.White;
            image.color = color;
            image.raycastTarget = false;
            RectTransform rect = image.rectTransform;
            rect.SetParent(part, false);
            float edge = up ? 1f : 0f;
            rect.anchorMin = new Vector2(0f, edge);
            rect.anchorMax = new Vector2(1f, edge);
            rect.pivot = new Vector2(0.5f, edge);
            rect.anchoredPosition = new Vector2(0f, up ? -10f : 10f);
            rect.sizeDelta = new Vector2(4f, 4f);
        }

        private RectTransform Part(string name, float x, float width, Color color, Texture2D pattern)
        {
            Graphic graphic;
            if (pattern != null)
            {
                var raw = new GameObject(name, typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
                raw.texture = pattern;
                graphic = raw;
            }
            else
            {
                var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                image.sprite = HudUi.White;
                graphic = image;
            }

            graphic.color = color;
            graphic.raycastTarget = false;
            RectTransform rect = graphic.rectTransform;
            rect.SetParent(transform, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, 0f);
            rect.sizeDelta = new Vector2(width, 0f);
            return rect;
        }

        private void Apply()
        {
            float baseline = -Half;
            for (int i = 0; i < m_Built.Count; i++)
            {
                Built built = m_Built[i];
                float grow = MirroredBarsMath.Grow(i, m_Built.Count, m_Progress);

                // Upper side: the marked part sits on the base, the rest above it after the gap.
                float marked = built.MarkedHeight * grow;
                float rest = built.RestHeight * grow;
                float markedBottom = baseline + m_Gap;
                Set(built.Marked, markedBottom + marked, marked);
                float restBottom = markedBottom + marked + (marked > 0f ? m_Gap : 0f);
                Set(built.Rest, restBottom + rest, rest);

                // Lower side: hangs from the line.
                float down = built.DownHeight * grow;
                Set(built.Down, baseline - m_Gap, down);
            }
        }

        private static void Set(RectTransform rect, float top, float height)
        {
            rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, top);
            rect.sizeDelta = new Vector2(rect.sizeDelta.x, height);

            // A RawImage pattern repeats in pixels instead of stretching.
            if (rect.TryGetComponent(out RawImage raw) && raw.texture != null)
            {
                raw.uvRect = new UnityEngine.Rect(0f, 0f, rect.sizeDelta.x / raw.texture.width, Mathf.Max(0.01f, height) / raw.texture.height);
            }

            rect.gameObject.SetActive(height > 0.01f);

            // A break shows only once the bar is long enough to carry it.
            if (rect.childCount > 0)
            {
                rect.GetChild(0).gameObject.SetActive(height > 20f);
            }
        }

        /// <summary>
        /// A repeating diagonal hatch (45°) of two colours, <paramref name="period"/> pixels
        /// apart, for marked parts. Tint with the graphic's colour (white keeps the colours).
        /// </summary>
        public static Texture2D Hatch(Color line, Color fill, int period = 8, int thickness = 3)
        {
            var tex = new Texture2D(period, period, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Point,
                hideFlags = HideFlags.DontSave,
            };

            for (int y = 0; y < period; y++)
            {
                for (int x = 0; x < period; x++)
                {
                    tex.SetPixel(x, y, (x + y) % period < thickness ? line : fill);
                }
            }

            tex.Apply();
            return tex;
        }
    }
}
