using UnityEngine;
using UnityEngine.UI;

namespace Versioning
{
    /**
     * A small, faint line in the lower right corner with the build version (#3533).
     * Builds its own overlay canvas, so it needs nothing but an empty GameObject in the
     * scene and stays out of the menu's layout and localization. Hides itself in a
     * player that has no version data.
     */
    public class BuildVersionLabel : MonoBehaviour
    {
        [Tooltip("The font of the line; empty = Unity's built-in font.")]
        [SerializeField]
        private Font m_Font;

        [SerializeField]
        private int m_FontSize = 18;

        [SerializeField]
        private Color m_Color = new(1f, 1f, 1f, 0.35f);

        [SerializeField]
        private Vector2 m_Margin = new(16f, 10f);

        [SerializeField]
        private int m_SortingOrder = 100;

        private void Awake()
        {
            string text = BuildVersion.Current;
            if (string.IsNullOrEmpty(text))
            {
                gameObject.SetActive(false);
                return;
            }

            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = m_SortingOrder;

            // Scaled like every other screen-space UI (#3490), so the margin lines up with the menu's layout.
            UiScaling.UiScale.Configure(gameObject.AddComponent<CanvasScaler>());

            var label = new GameObject("BuildVersionText", typeof(RectTransform)).AddComponent<Text>();
            label.transform.SetParent(transform, false);
            label.font = m_Font != null ? m_Font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.fontSize = m_FontSize;
            label.color = m_Color;
            label.alignment = TextAnchor.LowerRight;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.raycastTarget = false;
            label.text = text;

            RectTransform rect = label.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, 0f);
            rect.anchoredPosition = new Vector2(-m_Margin.x, m_Margin.y);
            rect.sizeDelta = new Vector2(600f, m_FontSize * 1.5f);
        }
    }
}
