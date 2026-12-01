using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PoliticalShift.Menus
{
    /**
     * The focus of a menu button that is not a row (#3629): the buttons of a question card,
     * the tabs of a page. Selected, its frame shows; the pointer selects the button it is
     * over, so mouse, keyboard and gamepad always mark the same one.
     */
    public class MenuFocus : MonoBehaviour, IPointerEnterHandler, ISelectHandler, IDeselectHandler
    {
        // Serialized so a clone of a focused button keeps its own frame (the shop's rows are
        // cloned from a template, #3674).
        [SerializeField, HideInInspector]
        private Graphic m_Frame;

        [SerializeField, HideInInspector]
        private Selectable m_Selectable;

        public static MenuFocus Add(Selectable selectable, Graphic frame)
        {
            var focus = selectable.gameObject.AddComponent<MenuFocus>();
            focus.m_Selectable = selectable;
            focus.m_Frame = frame;
            frame.enabled = false;
            return focus;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (m_Selectable != null && m_Selectable.IsInteractable() && EventSystem.current != null
                && EventSystem.current.currentSelectedGameObject != gameObject)
            {
                EventSystem.current.SetSelectedGameObject(gameObject);
            }
        }

        public void OnSelect(BaseEventData eventData)
        {
            if (m_Frame != null)
            {
                m_Frame.enabled = true;
            }
        }

        public void OnDeselect(BaseEventData eventData)
        {
            if (m_Frame != null)
            {
                m_Frame.enabled = false;
            }
        }

        private void OnEnable()
        {
            if (m_Frame != null)
            {
                m_Frame.enabled = EventSystem.current != null && EventSystem.current.currentSelectedGameObject == gameObject;
            }
        }
    }
}
