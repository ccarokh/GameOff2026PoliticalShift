using UnityEngine;
using UnityEngine.EventSystems;

namespace Settings
{
    /**
     * Explains one row (or button) of the settings menu. Put it on the row: when the
     * mouse points at any part of it, or keyboard or gamepad select its control, the
     * menu's info box shows the title and the description from the Menu table.
     *
     * With a tab index the row is a tab button: selecting it (moving along the tabs with
     * the keyboard or gamepad) also shows that tab's page.
     */
    public class SettingsInfo : MonoBehaviour, IPointerEnterHandler
    {
        [Tooltip("Key of the title in the Menu table, usually the row's label.")]
        [SerializeField]
        private string m_TitleKey;

        [Tooltip("Key of the explanation in the Menu table.")]
        [SerializeField]
        private string m_DescriptionKey;

        [Tooltip("Tab buttons only: the page this button shows. -1 = not a tab.")]
        [SerializeField]
        private int m_Tab = -1;

        public string TitleKey => m_TitleKey;

        public string DescriptionKey => m_DescriptionKey;

        public int Tab => m_Tab;

        public void OnPointerEnter(PointerEventData eventData)
        {
            SettingsMenuController menu = GetComponentInParent<SettingsMenuController>();
            if (menu != null)
            {
                menu.ShowInfo(this);
            }
        }
    }
}
