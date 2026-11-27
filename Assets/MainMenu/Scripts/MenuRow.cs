using Hud;
using PoliticalShift.Hud;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PoliticalShift.Menus
{
    /**
     * One row of a menu in the CTV look (#3629, concept "Styleguide"): a dark panel with a
     * thin border; selected, it fills with yellow from the left, gets the black edge bar and
     * its label moves in a little - the same for mouse, keyboard and gamepad, because the
     * pointer selects the row it is over. A locked row is faded, can't be selected and shows
     * why in a grey chip ("AFTER ELECTION 5").
     *
     * Every row has the same height selected or not, so moving the selection never shifts
     * the column.
     */
    [RequireComponent(typeof(Button))]
    public class MenuRow : MonoBehaviour, IPointerEnterHandler, ISelectHandler, IDeselectHandler
    {
        private const float LabelX = 30f;
        private const float LabelShift = 10f;
        private const float AnimateSeconds = 0.12f;

        private Button m_Button;
        private Image m_Back;
        private Image m_Fill;
        private Image m_Edge;
        private Image m_Border;
        private Text m_Label;
        private Text m_Detail;
        private Text m_Lock;
        private GameObject m_LockBox;
        private bool m_Selected;
        private bool m_Locked;
        private float m_Amount;
        private Color m_DetailColor = MenuLook.TextMuted;

        public Button Button => m_Button;

        public Text Label => m_Label;

        /// <summary>The small text at the right end (what the row leads to, "asks first").</summary>
        public Text Detail => m_Detail;

        /// <summary>The text of the grey chip of a locked row.</summary>
        public Text LockText => m_Lock;

        public bool IsSelected => m_Selected;

        /// <summary>Locked: faded, not selectable, with its chip.</summary>
        public bool Locked
        {
            get => m_Locked;
            set
            {
                m_Locked = value;
                m_Button.interactable = !value;
                m_LockBox.SetActive(value);
                m_Detail.gameObject.SetActive(!value);
                Apply();
            }
        }

        /// <summary>The colour of the detail text while the row is not selected.</summary>
        public Color DetailColor
        {
            get => m_DetailColor;
            set
            {
                m_DetailColor = value;
                Apply();
            }
        }

        /// <summary>A row of <paramref name="height"/> canvas units in <paramref name="parent"/> (a vertical layout).</summary>
        public static MenuRow Create(string name, Transform parent, float height, int fontSize = 36)
        {
            Image back = HudUi.Image(name, parent, MenuLook.Row);
            back.raycastTarget = true;
            var size = back.gameObject.AddComponent<LayoutElement>();
            size.preferredHeight = size.minHeight = height;
            size.flexibleWidth = 1f;

            var button = back.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.targetGraphic = back;

            var row = back.gameObject.AddComponent<MenuRow>();
            row.m_Button = button;
            row.m_Back = back;
            row.m_Border = MenuLook.Frame("Border", back.rectTransform, MenuLook.Border, 1.5f);

            row.m_Fill = HudUi.Image("Fill", back.transform, HudColors.Yellow);
            row.m_Fill.type = Image.Type.Filled;
            row.m_Fill.fillMethod = Image.FillMethod.Horizontal;
            row.m_Fill.fillOrigin = (int)Image.OriginHorizontal.Left;
            row.m_Fill.fillAmount = 0f;
            HudUi.Fill(row.m_Fill.rectTransform);

            row.m_Edge = HudUi.Image("Edge", back.transform, HudColors.Ink);
            RectTransform edge = row.m_Edge.rectTransform;
            edge.anchorMin = new Vector2(0f, 0f);
            edge.anchorMax = new Vector2(0f, 1f);
            edge.pivot = new Vector2(0f, 0.5f);
            edge.sizeDelta = new Vector2(12f, 0f);
            edge.anchoredPosition = Vector2.zero;

            row.m_Label = MenuLook.Text("Label", back.transform, MenuLook.Bold, fontSize, HudColors.Paper);
            RectTransform label = row.m_Label.rectTransform;
            label.anchorMin = new Vector2(0f, 0f);
            label.anchorMax = new Vector2(1f, 1f);
            label.pivot = new Vector2(0f, 0.5f);
            label.offsetMin = new Vector2(LabelX, 0f);
            label.offsetMax = new Vector2(-24f, 0f);

            row.m_Detail = MenuLook.Text("Detail", back.transform, MenuLook.Body, 24, MenuLook.TextMuted, TextAnchor.MiddleRight);
            RectTransform detail = row.m_Detail.rectTransform;
            detail.anchorMin = new Vector2(0f, 0f);
            detail.anchorMax = new Vector2(1f, 1f);
            detail.offsetMin = new Vector2(LabelX, 0f);
            detail.offsetMax = new Vector2(-24f, 0f);

            row.m_Lock = MenuLook.Chip("Lock", back.transform, MenuLook.Heavy, 20, MenuLook.LockInk, MenuLook.LockChip, 14, 3);
            row.m_LockBox = row.m_Lock.transform.parent.gameObject;
            var lockRect = (RectTransform)row.m_LockBox.transform;
            lockRect.anchorMin = lockRect.anchorMax = lockRect.pivot = new Vector2(1f, 0.5f);
            lockRect.anchoredPosition = new Vector2(-22f, 0f);
            row.m_LockBox.SetActive(false);

            row.Apply();
            return row;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (m_Button.IsInteractable() && EventSystem.current != null && EventSystem.current.currentSelectedGameObject != gameObject)
            {
                EventSystem.current.SetSelectedGameObject(gameObject);
            }
        }

        public void OnSelect(BaseEventData eventData)
        {
            m_Selected = true;
        }

        public void OnDeselect(BaseEventData eventData)
        {
            m_Selected = false;
        }

        /// <summary>Jumps to the look of the current state without animating (a page that just opened).</summary>
        public void Snap()
        {
            m_Amount = m_Selected ? 1f : 0f;
            Apply();
        }

        private void OnEnable()
        {
            // A hidden row hears no deselect: when its page comes back, ask who is selected now.
            m_Selected = EventSystem.current != null && EventSystem.current.currentSelectedGameObject == gameObject;
            Snap();
        }

        private void Update()
        {
            float target = m_Selected && !m_Locked ? 1f : 0f;
            if (Mathf.Approximately(m_Amount, target))
            {
                return;
            }

            m_Amount = Mathf.MoveTowards(m_Amount, target, Time.unscaledDeltaTime / AnimateSeconds);
            Apply();
        }

        private void Apply()
        {
            if (m_Back == null)
            {
                return;
            }

            float p = MenuLook.EaseOut(m_Amount);
            m_Back.color = m_Locked ? MenuLook.RowLocked : MenuLook.Row;
            m_Border.color = m_Locked ? MenuLook.BorderLocked : Color.Lerp(MenuLook.Border, HudColors.Yellow, p);
            m_Fill.fillAmount = p;
            m_Edge.color = new Color(HudColors.Ink.r, HudColors.Ink.g, HudColors.Ink.b, p);
            m_Edge.rectTransform.sizeDelta = new Vector2(12f * p, 0f);

            Color ink = m_Locked ? MenuLook.TextFaint : Color.Lerp(HudColors.Paper, HudColors.Ink, p);
            m_Label.color = ink;
            m_Label.font = p > 0.5f ? MenuLook.Heavy : MenuLook.Bold;
            RectTransform label = m_Label.rectTransform;
            label.offsetMin = new Vector2(LabelX + LabelShift * p, 0f);

            Color detail = Color.Lerp(m_DetailColor, new Color(HudColors.Ink.r, HudColors.Ink.g, HudColors.Ink.b, 0.78f), p);
            m_Detail.color = detail;
        }
    }
}
