using UnityEngine;

namespace Hud
{
    /**
     * Fades a HUD element in and out: alpha over a CanvasGroup, plus a short slide from
     * Hidden Offset to its place. Set Visible; the element follows in real time
     * (unscaled), so it also settles while the game is paused.
     *
     * Call Init after placing the element: its position then is where it shows.
     */
    [RequireComponent(typeof(CanvasGroup))]
    public class HudFader : MonoBehaviour
    {
        private CanvasGroup m_Group;
        private RectTransform m_Rect;
        private Vector2 m_ShownPosition;
        private Vector2 m_HiddenOffset;
        private float m_Amount;
        private bool m_Ready;

        /// <summary>Seconds from hidden to shown (shared by all faders, set from the settings).</summary>
        public static float Duration { get; set; } = 0.25f;

        public bool Visible { get; set; }

        /// <summary>0 hidden, 1 shown.</summary>
        public float Amount => m_Amount;

        /// <summary>Where the element shows (may be moved later, e.g. lifted over another element).</summary>
        public Vector2 ShownPosition
        {
            get => m_ShownPosition;
            set => m_ShownPosition = value;
        }

        public void Init(Vector2 hiddenOffset, bool visible = false)
        {
            m_Group = GetComponent<CanvasGroup>();
            m_Rect = (RectTransform)transform;
            m_ShownPosition = m_Rect.anchoredPosition;
            m_HiddenOffset = hiddenOffset;
            Visible = visible;
            m_Amount = visible ? 1f : 0f;
            m_Group.interactable = false;
            m_Group.blocksRaycasts = false;
            m_Ready = true;
            Apply();
        }

        private void Update()
        {
            if (!m_Ready)
            {
                return;
            }

            float target = Visible ? 1f : 0f;
            m_Amount = Duration <= 0f ? target : Mathf.MoveTowards(m_Amount, target, Time.unscaledDeltaTime / Duration);
            Apply();
        }

        private void Apply()
        {
            float eased = Mathf.SmoothStep(0f, 1f, m_Amount);
            m_Group.alpha = eased;
            m_Rect.anchoredPosition = m_ShownPosition + m_HiddenOffset * (1f - eased);
        }
    }
}
