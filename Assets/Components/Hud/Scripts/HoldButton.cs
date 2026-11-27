using UnityEngine;
using UnityEngine.UI;

namespace Hud
{
    /**
     * The button of an explanation card that closes by holding (HoldToConfirm) - one look for
     * every card in the game: a yellow bar with the text that fills from the left while the
     * left mouse button is held and grows a little, so holding visibly does something.
     * Show updates it every frame.
     */
    public sealed class HoldButton
    {
        public static readonly Vector2 DefaultSize = new(680f, 54f);
        public static readonly Color BoxColor = new Color32(0xFF, 0xD2, 0x3F, 0xFF);
        public static readonly Color FillColor = new Color32(0xE0, 0x8A, 0x1E, 0xFF);
        public static readonly Color TextColor = new Color32(0x11, 0x11, 0x11, 0xFF);

        private readonly Image m_Fill;
        private readonly Text m_Label;

        /// <summary>Builds the button in <paramref name="parent"/>, anchored at the bottom centre <paramref name="bottom"/> pixels up.</summary>
        public HoldButton(Transform parent, Font font, float bottom, int fontSize = 22)
        {
            Image box = HudUi.Image("Hold Button", parent, BoxColor);
            Rect = HudUi.Place(box.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, bottom), DefaultSize);
            m_Fill = HudUi.Image("Fill", Rect, FillColor);
            HudUi.Fill(m_Fill.rectTransform);
            m_Fill.type = Image.Type.Filled;
            m_Fill.fillMethod = Image.FillMethod.Horizontal;
            m_Fill.fillAmount = 0f;
            m_Label = HudUi.Text("Text", Rect, font, fontSize, TextColor, TextAnchor.MiddleCenter);
            HudUi.Fill(m_Label.rectTransform);
        }

        public RectTransform Rect { get; }

        /// <summary>Shows <paramref name="text"/> and how far the hold is (<paramref name="progress"/> 0..1).</summary>
        public void Show(string text, float progress)
        {
            progress = Mathf.Clamp01(progress);
            m_Label.text = text;
            m_Fill.fillAmount = progress;
            Rect.localScale = Vector3.one * (1f + 0.04f * progress);
        }
    }
}
