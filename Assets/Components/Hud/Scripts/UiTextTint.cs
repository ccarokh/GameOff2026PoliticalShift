using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Hud
{
    /**
     * Gives the texts of a button a second colour while it is selected or the pointer is over
     * it - for buttons whose background turns light then (a yellow selection under dark-on-light
     * text) and whose label would otherwise vanish. The background is the Selectable's own
     * colour tint; this only follows it with the text. Mouse, keyboard and gamepad look the
     * same: the pointer selects the button it is over.
     */
    [RequireComponent(typeof(Selectable))]
    public class UiTextTint : MonoBehaviour, ISelectHandler, IDeselectHandler, IPointerEnterHandler, IPointerExitHandler
    {
        [SerializeField]
        private Color m_Normal = new(0.953f, 0.945f, 0.918f, 1f);

        [SerializeField]
        private Color m_Selected = new(0.067f, 0.067f, 0.067f, 1f);

        [Tooltip("Selects the button when the pointer comes over it, so the mouse marks like the keyboard.")]
        [SerializeField]
        private bool m_SelectOnHover = true;

        private Selectable m_Selectable;
        private bool m_IsSelected;

        public void OnSelect(BaseEventData eventData)
        {
            m_IsSelected = true;
            Apply();
        }

        public void OnDeselect(BaseEventData eventData)
        {
            m_IsSelected = false;
            Apply();
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (m_SelectOnHover && m_Selectable != null && m_Selectable.IsInteractable() && EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(gameObject);
            }
        }

        public void OnPointerExit(PointerEventData eventData)
        {
        }

        private void Awake()
        {
            m_Selectable = GetComponent<Selectable>();
        }

        private void OnEnable()
        {
            m_IsSelected = EventSystem.current != null && EventSystem.current.currentSelectedGameObject == gameObject;
            Apply();
        }

        private void Apply()
        {
            Color color = m_IsSelected ? m_Selected : m_Normal;
            foreach (Text text in GetComponentsInChildren<Text>(true))
            {
                text.color = color;
            }
        }
    }
}
