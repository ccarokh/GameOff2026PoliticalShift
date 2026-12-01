using UnityEngine;
using UnityEngine.UI;

namespace Hud
{
    /**
     * A news ticker: one long line of text that scrolls from right to left without a
     * gap (two copies one after the other). SetContent replaces the line and starts it
     * from the beginning. Scrolls in real time while Running.
     *
     * The line's width depends on the scale of its canvas: text is laid out in whole pixels at
     * the font size times the scale, so the same line is a few percent wider or narrower once
     * the window changes size (dragged, full screen in the browser on or off). Measured only
     * once, the second copy then sat inside the first or left a gap (#3647). The ticker measures
     * again whenever its canvas scales differently (Refit) and keeps its place in the line.
     *
     * Build it on a RectTransform that is the visible window; it masks its content.
     */
    [RequireComponent(typeof(RectTransform))]
    public class NewsTicker : MonoBehaviour
    {
        private RectTransform m_Track;
        private Text m_First;
        private Text m_Second;
        private float m_X;
        private float m_Width;

        // The scale of the canvas the line was measured at (Refit).
        private float m_MeasuredScale;

        /// <summary>Scroll speed in canvas units per second.</summary>
        public float Speed { get; set; } = 115f;

        public bool Running { get; set; } = true;

        public string Content => m_First != null ? m_First.text : string.Empty;

        public void Build(Font font, int fontSize, Color color)
        {
            gameObject.AddComponent<RectMask2D>();
            m_Track = HudUi.Rect("Track", transform);
            m_Track.anchorMin = new Vector2(0f, 0f);
            m_Track.anchorMax = new Vector2(0f, 1f);
            m_Track.pivot = new Vector2(0f, 0.5f);
            m_Track.offsetMin = m_Track.offsetMax = Vector2.zero;

            m_First = MakeCopy("Copy A", font, fontSize, color);
            m_Second = MakeCopy("Copy B", font, fontSize, color);
        }

        public void SetContent(string line)
        {
            if (m_First == null)
            {
                return;
            }

            m_First.text = line;
            m_Second.text = line;
            Measure();
            m_X = 0f;
            m_Track.anchoredPosition = new Vector2(m_X, 0f);
        }

        /// <summary>
        /// Measures the line again if its canvas now scales differently than when it was measured
        /// (#3647), and puts the second copy right behind the first again. The ticker stays at the
        /// same place in the line. Runs every frame; nothing happens while the scale is the same.
        /// </summary>
        public void Refit()
        {
            if (m_First == null || m_Width <= 0f || Mathf.Approximately(CanvasScale(), m_MeasuredScale))
            {
                return;
            }

            float before = m_Width;
            Measure();
            m_X *= m_Width / before;
            m_Track.anchoredPosition = new Vector2(m_X, 0f);
        }

        private void LateUpdate()
        {
            // After the canvas scaler has set the scale of this frame (in its Update).
            Refit();

            if (!Running || m_Track == null || m_Width <= 1f)
            {
                return;
            }

            m_X -= Speed * Time.unscaledDeltaTime;
            if (m_X <= -m_Width)
            {
                m_X += m_Width;
            }

            m_Track.anchoredPosition = new Vector2(m_X, 0f);
        }

        /// <summary>The line's width at the scale its canvas has now; the copies sized and placed end to end.</summary>
        private void Measure()
        {
            m_MeasuredScale = CanvasScale();
            m_Width = Mathf.Max(1f, m_First.preferredWidth);
            Size(m_First, 0f);
            Size(m_Second, m_Width);
        }

        private float CanvasScale()
        {
            Canvas canvas = m_First != null ? m_First.canvas : null;
            return canvas != null ? canvas.scaleFactor : 1f;
        }

        private Text MakeCopy(string name, Font font, int fontSize, Color color)
        {
            Text text = HudUi.Text(name, m_Track, font, fontSize, color);
            text.rectTransform.anchorMin = new Vector2(0f, 0f);
            text.rectTransform.anchorMax = new Vector2(0f, 1f);
            text.rectTransform.pivot = new Vector2(0f, 0.5f);
            return text;
        }

        private void Size(Text text, float x)
        {
            text.rectTransform.anchoredPosition = new Vector2(x, 0f);
            text.rectTransform.sizeDelta = new Vector2(m_Width, 0f);
        }
    }
}
