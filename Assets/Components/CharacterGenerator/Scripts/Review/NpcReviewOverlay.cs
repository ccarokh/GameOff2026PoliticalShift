using UnityEngine;
using UnityEngine.UI;

namespace PoliticalShift.Characters
{
    /// <summary>
    /// What the NPC review shows around the figure (#3654), in German - a tool for the team.
    /// Top centre, large: the kind of figure (voter, helper, guard) and how to switch it.
    /// Top left: the seed, the counts and what the figure wears. In a column at the right,
    /// below the face and clear of the figure: what every button does; above it, while an
    /// earlier figure is shown again, that its verdict is being corrected; and after every
    /// verdict for a second "✓ OK gespeichert" or "✗ Abgelehnt gespeichert", so it is plain the
    /// click arrived. uGUI, not OnGUI: Unity's built-in font has no ✓ and ✗, the font given
    /// here (Barlow Condensed) falls back on the symbol font that has them (#3649).
    /// </summary>
    public class NpcReviewOverlay
    {
        /// <summary>How long the confirmation of a verdict stays on screen.</summary>
        public const float FeedbackSeconds = 1f;

        /// <summary>Every button and what it does.</summary>
        public const string Help =
            "<size=40><color=#5bd96f>Linksklick: OK</color></size>\n" +
            "wird gespeichert, nächste Figur\n" +
            "<size=12> </size>\n" +
            "<size=40><color=#ff5f5f>Rechtsklick: Abgelehnt</color></size>\n" +
            "wird gespeichert, nächste Figur\n" +
            "<size=12> </size>\n" +
            "<color=#ffd54a>Backspace:</color> zurück zur vorigen Figur, um ihr Urteil zu korrigieren. " +
            "Der neue Klick ersetzt das alte Urteil, danach geht es mit der neuesten Figur weiter.\n" +
            "<color=#ffd54a>Leertaste:</color> überspringen, ohne Urteil\n" +
            "<color=#ffd54a>Tab:</color> Art wechseln: Wähler → Wahlhelfer → Wache\n" +
            "<color=#ffd54a>P:</color> Drehen an/aus";

        private const float ColumnWidth = 540f;
        private const float Edge = 16f;
        private const float Gap = 12f;

        private static readonly Color OkColor = new(0.2f, 0.62f, 0.3f, 0.94f);
        private static readonly Color RejectedColor = new(0.78f, 0.2f, 0.2f, 0.94f);
        private static readonly Color CorrectionColor = new(0.85f, 0.65f, 0.1f, 0.94f);
        private static readonly Color PanelColor = new(0f, 0f, 0f, 0.62f);

        private readonly bool m_Symbols;
        private readonly Text m_Info;
        private readonly RectTransform m_InfoBox;
        private readonly RectTransform m_HelpBox;
        private readonly Text m_Correction;
        private readonly RectTransform m_CorrectionBox;
        private readonly Text m_Feedback;
        private readonly Image m_FeedbackBox;
        private readonly Text m_Kind;
        private readonly RectTransform m_KindBox;
        private float m_FeedbackUntil = float.NegativeInfinity;
        private string m_InfoText;

        /// <param name="font">A font with ✓ and ✗ (or a fallback that has them); null = Unity's built-in font, then without the signs.</param>
        public NpcReviewOverlay(Transform parent, Font font)
        {
            m_Symbols = font != null;
            if (font == null)
                font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var root = new GameObject("Review Overlay");
            root.transform.SetParent(parent, false);
            Canvas = root.AddComponent<Canvas>();
            Canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            Canvas.sortingOrder = 100;
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            // Top centre: the kind of figure.
            m_KindBox = Panel("Kind", root.transform, new Vector2(0.5f, 1f), new Vector2(0f, -Edge), PanelColor);
            m_Kind = Label("Text", m_KindBox, font, 44, Color.white, TextAnchor.MiddleCenter, false);

            // Top left: seed, counts, the figure.
            m_InfoBox = Panel("Info", root.transform, new Vector2(0f, 1f), new Vector2(Edge, -Edge), PanelColor);
            m_Info = Label("Text", m_InfoBox, font, 22, Color.white, TextAnchor.UpperLeft, false);

            // The right column, from the bottom up: the buttons, the correction, the confirmation.
            m_HelpBox = Panel("Help", root.transform, new Vector2(1f, 0f), new Vector2(-Edge, Edge), PanelColor);
            Text help = Label("Text", m_HelpBox, font, 26, Color.white, TextAnchor.UpperLeft, true);
            help.text = Help;
            FitColumn(m_HelpBox, help);

            m_CorrectionBox = Panel("Correction", root.transform, new Vector2(1f, 0f), Vector2.zero, CorrectionColor);
            m_Correction = Label("Text", m_CorrectionBox, font, 30, Color.black, TextAnchor.MiddleLeft, true);
            m_CorrectionBox.gameObject.SetActive(false);

            RectTransform feedbackBox = Panel("Feedback", root.transform, new Vector2(1f, 0f), Vector2.zero, OkColor);
            m_FeedbackBox = feedbackBox.GetComponent<Image>();
            m_Feedback = Label("Text", feedbackBox, font, 44, Color.white, TextAnchor.MiddleCenter, true);
            m_FeedbackBox.gameObject.SetActive(false);
            Stack();
        }

        public Canvas Canvas { get; }

        /// <summary>The text top left (rich text).</summary>
        public string Info
        {
            get => m_InfoText;
            set
            {
                if (value == m_InfoText)
                    return;

                m_InfoText = value;
                m_Info.text = value;
                Fit(m_InfoBox, m_Info, 18f, 12f);
            }
        }

        /// <summary>The kind on screen, as shown (upper case, with the key).</summary>
        public string Kind => m_Kind.text;

        /// <summary>Shows the kind of the figures being reviewed, large, with the key to switch it.</summary>
        public void ShowKind(string label)
        {
            string text = $"{label.ToUpperInvariant()}<size=24>    Tab: Art wechseln</size>";
            if (text == m_Kind.text)
                return;

            m_Kind.text = text;
            Fit(m_KindBox, m_Kind, 26f, 6f);
        }

        /// <summary>The confirmation on screen, null when none shows.</summary>
        public string Feedback => m_FeedbackBox.gameObject.activeSelf ? m_Feedback.text : null;

        /// <summary>The note that an earlier figure is being corrected, null when none shows.</summary>
        public string Correction => m_CorrectionBox.gameObject.activeSelf ? m_Correction.text : null;

        /// <summary>What confirms a verdict: "✓ OK gespeichert", "✗ Abgelehnt gespeichert" - a correction says so.</summary>
        public static string VerdictText(bool ok, bool correction, bool symbols)
        {
            string sign = symbols ? (ok ? "✓ " : "✗ ") : string.Empty;
            string what = ok ? "OK" : "Abgelehnt";
            return correction ? $"{sign}Korrigiert: {what} gespeichert" : $"{sign}{what} gespeichert";
        }

        /// <summary>The note while an earlier figure is shown again; <paramref name="verdict"/> is its verdict so far.</summary>
        public static string CorrectionText(string verdict) =>
            $"Korrektur: vorher {(verdict == NpcReviewRecord.Ok ? "OK" : "Abgelehnt")} – neu bewerten mit Links/Rechts";

        /// <summary>Shows the correction note for an earlier figure's verdict so far, or hides it (null).</summary>
        public void ShowCorrection(string verdictSoFar)
        {
            bool show = verdictSoFar != null;
            if (show)
            {
                m_Correction.text = CorrectionText(verdictSoFar);
                FitColumn(m_CorrectionBox, m_Correction, 10f);
            }

            m_CorrectionBox.gameObject.SetActive(show);
            Stack();
        }

        /// <summary>Shows for <see cref="FeedbackSeconds"/> that the verdict was saved.</summary>
        public void ShowVerdict(bool ok, bool correction, float now) =>
            Show(VerdictText(ok, correction, m_Symbols), ok ? OkColor : RejectedColor, now, FeedbackSeconds);

        /// <summary>Shows that a verdict could not be saved - longer, the figure stays.</summary>
        public void ShowNotSaved(float now) => Show("NICHT gespeichert – siehe oben links", RejectedColor, now, 3f);

        /// <summary>Hides the confirmation when its time is up.</summary>
        public void Tick(float now)
        {
            if (m_FeedbackBox.gameObject.activeSelf && now >= m_FeedbackUntil)
                m_FeedbackBox.gameObject.SetActive(false);
        }

        private void Show(string text, Color color, float now, float seconds)
        {
            m_Feedback.text = text;
            m_FeedbackBox.color = color;
            FitColumn((RectTransform)m_FeedbackBox.transform, m_Feedback, 10f);
            m_FeedbackBox.gameObject.SetActive(true);
            m_FeedbackUntil = now + seconds;
            Stack();
        }

        /// <summary>The right column from the bottom up, whatever shows.</summary>
        private void Stack()
        {
            float y = Edge + m_HelpBox.sizeDelta.y + Gap;
            m_CorrectionBox.anchoredPosition = new Vector2(-Edge, y);
            if (m_CorrectionBox.gameObject.activeSelf)
                y += m_CorrectionBox.sizeDelta.y + Gap;
            ((RectTransform)m_FeedbackBox.transform).anchoredPosition = new Vector2(-Edge, y);
        }

        private static RectTransform Panel(string name, Transform parent, Vector2 anchor, Vector2 position, Color color)
        {
            var image = new GameObject(name).AddComponent<Image>();
            image.transform.SetParent(parent, false);
            image.color = color;
            image.raycastTarget = false;
            RectTransform rect = image.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = anchor;
            rect.anchoredPosition = position;
            return rect;
        }

        private static Text Label(string name, RectTransform box, Font font, int size, Color color, TextAnchor alignment, bool wrap)
        {
            var text = new GameObject(name).AddComponent<Text>();
            text.transform.SetParent(box, false);
            text.font = font;
            text.fontSize = size;
            text.color = color;
            text.alignment = alignment;
            text.supportRichText = true;
            text.raycastTarget = false;
            text.horizontalOverflow = wrap ? HorizontalWrapMode.Wrap : HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            RectTransform rect = text.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return text;
        }

        /// <summary>The box around its text, with a margin.</summary>
        private static void Fit(RectTransform box, Text text, float marginX, float marginY)
        {
            box.sizeDelta = new Vector2(text.preferredWidth + 2f * marginX, text.preferredHeight + 2f * marginY);
            text.rectTransform.offsetMin = new Vector2(marginX, marginY);
            text.rectTransform.offsetMax = new Vector2(-marginX, -marginY);
        }

        /// <summary>A box of the column's width, as high as its wrapped text.</summary>
        private static void FitColumn(RectTransform box, Text text, float marginY = 16f)
        {
            const float marginX = 22f;
            box.sizeDelta = new Vector2(ColumnWidth, 100f);
            text.rectTransform.offsetMin = new Vector2(marginX, marginY);
            text.rectTransform.offsetMax = new Vector2(-marginX, -marginY);
            var settings = text.GetGenerationSettings(new Vector2(ColumnWidth - 2f * marginX, 0f));
            float height = text.cachedTextGeneratorForLayout.GetPreferredHeight(text.text, settings) / text.pixelsPerUnit;
            box.sizeDelta = new Vector2(ColumnWidth, height + 2f * marginY);
        }
    }
}
