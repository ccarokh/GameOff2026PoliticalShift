using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Hud
{
    /**
     * The mouse wheel on a ScrollRect (#3681): one notch moves the content by Step - two or
     * three lines of text, one row of a list - and it glides there instead of jumping.
     *
     * The ScrollRect's own wheel scrolling multiplies whatever the platform reports per notch:
     * a tick on the desktop, a hundred-odd pixels or three lines in a browser, each browser its
     * own. On the credits one notch in the WebGL build skipped whole licence texts. So the size
     * of a notch is not read at all: a frame with the wheel turned is one notch, the way the
     * upgrade computer's shop moves one row per notch. A wheel or a touchpad that sends many
     * small steps is held to MinSeconds between notches, so it can't race.
     *
     * Only while the pointer is over the scroll view, as the ScrollRect's own wheel was. Dragging
     * the content or the scrollbar, or the keys of a page, take over at once.
     */
    [RequireComponent(typeof(ScrollRect))]
    public class WheelScroll : MonoBehaviour
    {
        /// <summary>Least time between two notches (s).</summary>
        public const float MinSeconds = 0.04f;

        /// <summary>How long the content takes to glide to where a notch sends it (s, roughly).</summary>
        public const float GlideSeconds = 0.08f;

        [Tooltip("How far one notch of the wheel moves the content (canvas units): two or three lines, one row of a list.")]
        [SerializeField]
        [Min(1f)]
        private float m_Step = 80f;

        private ScrollRect m_Scroll;
        private float m_Target = float.NaN;
        private float m_Velocity;
        private float m_Placed = float.NaN;
        private float m_LastNotch = -10f;

        /// <summary>How far one notch moves the content (canvas units).</summary>
        public float Step
        {
            get => m_Step;
            set => m_Step = Mathf.Max(1f, value);
        }

        /// <summary>One notch up (+1), down (-1) or none, from the wheel's value this frame - whatever its size.</summary>
        public static int Notch(float wheel) => wheel > 0.01f ? 1 : wheel < -0.01f ? -1 : 0;

        /// <summary>
        /// How far from the top the content goes for <paramref name="notch"/> from
        /// <paramref name="offset"/>: up towards 0, down towards <paramref name="max"/> (its overflow).
        /// </summary>
        public static float Next(float offset, int notch, float step, float max) => Mathf.Clamp(offset - notch * step, 0f, Mathf.Max(0f, max));

        private void Awake()
        {
            m_Scroll = GetComponent<ScrollRect>();

            // The ScrollRect's own wheel off: its size per notch is the platform's.
            m_Scroll.scrollSensitivity = 0f;
        }

        private void OnDisable()
        {
            m_Target = float.NaN;
            m_Placed = float.NaN;
        }

        private void LateUpdate()
        {
            RectTransform content = m_Scroll != null ? m_Scroll.content : null;
            if (content == null || !m_Scroll.IsActive())
            {
                return;
            }

            RectTransform view = m_Scroll.viewport != null ? m_Scroll.viewport : (RectTransform)m_Scroll.transform;
            float max = content.rect.height - view.rect.height;
            float offset = content.anchoredPosition.y;

            // Moved by something else since the last frame (drag, scrollbar, keys): that wins.
            if (!float.IsNaN(m_Placed) && Mathf.Abs(offset - m_Placed) > 0.5f)
            {
                m_Target = float.NaN;
            }

            int notch = Notch(WheelOverView(view));
            if (notch != 0 && Time.unscaledTime - m_LastNotch >= MinSeconds)
            {
                m_LastNotch = Time.unscaledTime;
                m_Target = Next(float.IsNaN(m_Target) ? offset : m_Target, notch, m_Step, max);
                m_Scroll.StopMovement();
            }

            if (float.IsNaN(m_Target))
            {
                m_Placed = float.NaN;
                return;
            }

            float next = Mathf.SmoothDamp(offset, m_Target, ref m_Velocity, GlideSeconds, float.PositiveInfinity, Time.unscaledDeltaTime);
            if (Mathf.Abs(next - m_Target) < 0.5f)
            {
                next = m_Target;
                m_Target = float.NaN;
                m_Velocity = 0f;
            }

            content.anchoredPosition = new Vector2(content.anchoredPosition.x, next);
            m_Placed = next;
        }

        /// <summary>The wheel this frame, if the pointer is over the scroll view; else 0.</summary>
        private static float WheelOverView(RectTransform view)
        {
            Mouse mouse = Mouse.current;
            if (mouse == null)
            {
                return 0f;
            }

            float wheel = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(wheel) < 0.01f)
            {
                return 0f;
            }

            Canvas canvas = view.GetComponentInParent<Canvas>();
            Camera eye = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            return RectTransformUtility.RectangleContainsScreenPoint(view, mouse.position.ReadValue(), eye) ? wheel : 0f;
        }
    }
}
