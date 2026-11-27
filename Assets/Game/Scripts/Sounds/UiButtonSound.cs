using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PoliticalShift.Sounds
{
    /**
     * The sounds of a button (#3594), on every uGUI Button of the menus, the settings, the
     * pause and the upgrade computer (UiButtonSounds puts it there):
     *
     * - pressed (mouse or submit key): a soft click - played at the end of the frame, so it
     *   gives way to a till or a "nope" the press itself set off (Sfx.UiGivesWay);
     * - clicked while it can't be pressed (too little money for an item, a locked row): the
     *   short, dull "nope";
     * - the pointer moves onto it: a very quiet tick, at most every HoverGap seconds.
     *
     * It listens to the pointer and submit events, not to onClick: the shop clears the
     * listeners of its tabs when it rebuilds them. Whether the button could be pressed is
     * taken when it goes down: by the time of the click the button has done its work - the
     * main menu is hidden behind the settings, a bought item's row is locked - and would
     * otherwise say "nope" to its own press.
     */
    public class UiButtonSound : MonoBehaviour, IPointerEnterHandler, IPointerDownHandler, IPointerClickHandler, ISubmitHandler
    {
        /// <summary>Seconds (unscaled) at least between two hover ticks, so sweeping over a list doesn't rattle.</summary>
        public const float HoverGap = 0.08f;

        private static float s_LastHover = -1f;

        private Selectable m_Button;
        private bool m_Down;
        private bool m_DownPressable;

        private bool CanPress
        {
            get
            {
                if (m_Button == null)
                {
                    m_Button = GetComponent<Selectable>();
                }

                return m_Button != null && m_Button.IsInteractable() && m_Button.isActiveAndEnabled;
            }
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            float now = Time.unscaledTime;
            if (!CanPress || now - s_LastHover < HoverGap)
            {
                return;
            }

            s_LastHover = now;
            Sfx.PlayUi(SfxSound.UiHover);
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (eventData != null && eventData.button != PointerEventData.InputButton.Left)
            {
                return;
            }

            m_Down = true;
            m_DownPressable = CanPress;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData != null && eventData.button != PointerEventData.InputButton.Left)
            {
                return;
            }

            bool pressable = m_Down ? m_DownPressable : CanPress;
            m_Down = false;
            if (pressable)
            {
                UiButtonSounds.ClickAtEndOfFrame();
            }
            else
            {
                Sfx.PlayUi(SfxSound.PurchaseDenied);
            }
        }

        /// <summary>The submit key on the selected button: a locked one can't be selected, so it always clicks.</summary>
        public void OnSubmit(BaseEventData eventData)
        {
            UiButtonSounds.ClickAtEndOfFrame();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_LastHover = -1f;
        }
    }
}
