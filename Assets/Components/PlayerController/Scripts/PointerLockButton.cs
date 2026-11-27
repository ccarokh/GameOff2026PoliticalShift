using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Player
{
    /**
     * For a menu button that starts the game (party selection, Continue): in the
     * browser the click on it captures the mouse right away, so the player doesn't
     * have to click into the game a second time (#3527, see BrowserPointerLock).
     *
     * While the pointer is over the button the next left click is armed, while the
     * button is selected the next Enter. Unity only sees the click a frame after the
     * browser has handled it - if that click did not press one of these buttons after
     * all (pressed elsewhere and released over the button), the lock is given back.
     * Gamepads can't lock in the browser; the game then asks for a click.
     *
     * Does nothing outside WebGL builds.
     */
    [RequireComponent(typeof(Button))]
    public class PointerLockButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
    {
        private static int s_Hovered;
        private static int s_Selected;
        private static int s_ClickedFrame = -1;
        private static int s_CheckedFrame = -1;

        private Button m_Button;
        private bool m_IsHovered;
        private bool m_IsSelected;

        #region Unity Event Functions

        private void Awake()
        {
            m_Button = GetComponent<Button>();
        }

        private void OnEnable()
        {
            m_Button.onClick.AddListener(OnClicked);

            // A request left over from an earlier menu must not count for this one.
            BrowserPointerLock.TakeRequest();
        }

        private void OnDisable()
        {
            m_Button.onClick.RemoveListener(OnClicked);
            SetHovered(false);
            SetSelected(false);
        }

        private void LateUpdate()
        {
            // One check per frame for all buttons. After the EventSystem (Update): a
            // click from this frame's input has reached OnClicked by now.
            if (s_CheckedFrame == Time.frameCount)
            {
                return;
            }

            s_CheckedFrame = Time.frameCount;
            bool requested = BrowserPointerLock.TakeRequest();
            if (ShouldRelease(requested, s_ClickedFrame == Time.frameCount))
            {
                BrowserPointerLock.Release();
            }
        }

        #endregion

        #region Public Methods

        public void OnPointerEnter(PointerEventData eventData) => SetHovered(true);

        public void OnPointerExit(PointerEventData eventData) => SetHovered(false);

        public void OnSelect(BaseEventData eventData) => SetSelected(true);

        public void OnDeselect(BaseEventData eventData) => SetSelected(false);

        /// <summary>
        /// Whether a lock the browser was asked for this frame has to be given back: the
        /// armed click did not press one of the buttons.
        /// </summary>
        public static bool ShouldRelease(bool requested, bool clickedThisFrame) => requested && !clickedThisFrame;

        #endregion

        #region Private Methods

        private void OnClicked()
        {
            s_ClickedFrame = Time.frameCount;
        }

        private void SetHovered(bool hovered)
        {
            if (m_IsHovered == hovered)
            {
                return;
            }

            m_IsHovered = hovered;
            s_Hovered += hovered ? 1 : -1;
            ApplyArmed();
        }

        private void SetSelected(bool selected)
        {
            if (m_IsSelected == selected)
            {
                return;
            }

            m_IsSelected = selected;
            s_Selected += selected ? 1 : -1;
            ApplyArmed();
        }

        private static void ApplyArmed()
        {
            if (BrowserPointerLock.IsAvailable)
            {
                BrowserPointerLock.SetArmed(s_Hovered > 0, s_Selected > 0);
            }
        }

        #endregion
    }
}
