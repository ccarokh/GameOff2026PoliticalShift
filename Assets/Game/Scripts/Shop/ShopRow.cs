using System;
using Hud;
using PoliticalShift.Hud;
using PoliticalShift.Menus;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.UI;

namespace PoliticalShift.Shop
{
    /**
     * One line of the shop screen: name, description and price of an item, and the
     * buy button. The ShopScreen clones a hidden template row per catalog entry of the
     * open tab and tells it what to show (Show). Owned and coming soon rows are dimmed.
     *
     * Look (#3674, concept #3629 "Shop"): a dark panel with a thin border and an edge on the
     * left whose colour says the state - green owned, red too little money, dark locked - and
     * the buy button as a block in the same language (yellow: press now). ApplyLook styles the
     * template once; its clones carry the look along.
     */
    public class ShopRow : MonoBehaviour
    {
        [SerializeField]
        private Text m_Title;

        [SerializeField]
        private Text m_Description;

        [SerializeField]
        private Text m_Price;

        [SerializeField]
        private Button m_Buy;

        [SerializeField]
        private Text m_BuyLabel;

        [Tooltip("Dims owned and coming soon rows. Optional.")]
        [SerializeField]
        private CanvasGroup m_Group;

        /// <summary>The coloured edge on the left (#3674), made by ApplyLook; serialized so clones keep theirs.</summary>
        [SerializeField, HideInInspector]
        private Image m_Edge;

        private static readonly Color PoorButton = new Color32(0x3A, 0x22, 0x26, 0xFF);

        private ShopItem m_Item;
        private Action<ShopItem> m_OnBuy;
        private object[] m_DescriptionValues = Array.Empty<object>();
        private string m_DescriptionText = string.Empty;
        private string m_LockFormat;
        private LocalizedString m_LockSubject;
        private string m_LockSubjectText = string.Empty;

        public ShopItem Item => m_Item;

        public Button BuyButton => m_Buy;

        #region Unity Event Functions

        private void OnDestroy()
        {
            Unbind();
        }

        #endregion

        #region Public Methods

        /// <summary>
        /// Shows item in this row; onBuy runs when its button is pressed. descriptionValues
        /// fill the {0} / {1} placeholders of the description (UpgradeEffects.DescriptionValues).
        /// </summary>
        public void Bind(ShopItem item, string price, Action<ShopItem> onBuy, object[] descriptionValues = null)
        {
            Unbind();

            m_Item = item;
            m_DescriptionValues = descriptionValues ?? Array.Empty<object>();
            m_OnBuy = onBuy;
            m_Price.text = price;

            m_Item.Name.StringChanged += OnNameChanged;
            m_Item.Description.StringChanged += OnDescriptionChanged;
            m_Buy.onClick.AddListener(OnBuyClicked);
        }

        /// <summary>The button for the state of the item: label, and whether it can be pressed.</summary>
        public void Show(PurchaseResult state, string label)
        {
            m_BuyLabel.text = label;
            m_Buy.interactable = state == PurchaseResult.Bought;
            ShowState(state);
            if (m_Group != null)
            {
                m_Group.alpha = state == PurchaseResult.ComingSoon ? 0.45f
                    : state == PurchaseResult.Locked ? 0.55f
                    : state == PurchaseResult.AlreadyOwned ? 0.7f
                    : 1f;
            }
        }

        /// <summary>
        /// Replaces the description line with a note why the row is locked: format filled
        /// with the text of subject (the name of the election, or of the item to buy first).
        /// A null or empty format brings the description back. Safe to call on every refresh.
        /// </summary>
        public void SetLockNote(string format, LocalizedString subject)
        {
            if (format == m_LockFormat && ReferenceEquals(subject, m_LockSubject))
            {
                return;
            }

            if (m_LockSubject != null)
            {
                m_LockSubject.StringChanged -= OnLockSubjectChanged;
            }

            m_LockFormat = format;
            m_LockSubject = string.IsNullOrEmpty(format) ? null : subject;
            m_LockSubjectText = string.Empty;

            if (m_LockSubject != null)
            {
                // Calls the handler once the text is there (at once when it is loaded already).
                m_LockSubject.StringChanged += OnLockSubjectChanged;
            }

            ShowDescription();
        }

        public void SetPrice(string price)
        {
            m_Price.text = price;
        }

        /// <summary>
        /// The CTV look on this row (#3674): panel, border, edge, Barlow, the buy button as a block.
        /// Called once on the template, before it is cloned.
        /// </summary>
        public void ApplyLook()
        {
            if (TryGetComponent(out Image back))
            {
                back.sprite = HudUi.White;
                back.type = Image.Type.Simple;
                back.color = MenuLook.Row;
            }

            var rect = (RectTransform)transform;
            MenuLook.Frame("Border", rect, MenuLook.Border, 1.5f);
            m_Edge = HudUi.Image("Edge", transform, MenuLook.Border);
            m_Edge.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            RectTransform edge = m_Edge.rectTransform;
            edge.anchorMin = new Vector2(0f, 0f);
            edge.anchorMax = new Vector2(0f, 1f);
            edge.pivot = new Vector2(0f, 0.5f);
            edge.sizeDelta = new Vector2(8f, 0f);
            edge.anchoredPosition = Vector2.zero;
            if (TryGetComponent(out HorizontalLayoutGroup layout))
            {
                layout.padding.left += 10;
            }

            Style(m_Title, MenuLook.Heavy, 30, HudColors.Paper);
            Style(m_Description, MenuLook.Body, 22, MenuLook.TextSoft);
            Style(m_Price, MenuLook.Heavy, 30, HudColors.Paper);
            Style(m_BuyLabel, MenuLook.Heavy, 24, HudColors.Ink);
            FitToLook();

            if (m_Buy != null && m_Buy.targetGraphic is Image button)
            {
                Block(m_Buy, button, HudColors.Yellow);
                MenuFocus.Add(m_Buy, MenuLook.Frame("Focus", button.rectTransform, HudColors.Ink, 5f));
            }
        }

        /// <summary>
        /// A button as a flat block of <paramref name="color"/>: no sprite edges, no tint - its state
        /// colours are set as they are, also while it can't be pressed. Shared with the back button.
        /// </summary>
        public static void Block(Button button, Image image, Color color)
        {
            image.sprite = HudUi.White;
            image.type = Image.Type.Simple;
            image.color = color;
            button.transition = Selectable.Transition.ColorTint;
            ColorBlock colors = button.colors;
            colors.normalColor = colors.highlightedColor = colors.selectedColor = colors.disabledColor = Color.white;
            colors.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
            button.colors = colors;
        }

        #endregion

        #region Private Methods

        /// <summary>The colours of <paramref name="state"/>: edge, panel and buy button (concept "Shop").</summary>
        private void ShowState(PurchaseResult state)
        {
            if (m_Edge == null)
            {
                return;
            }

            bool locked = state == PurchaseResult.Locked || state == PurchaseResult.ComingSoon;
            m_Edge.color = state switch
            {
                PurchaseResult.Bought => HudColors.Yellow,
                PurchaseResult.AlreadyOwned => HudColors.GreenText,
                PurchaseResult.ComingSoon or PurchaseResult.Locked => MenuLook.BorderLocked,
                _ => HudColors.RedText,
            };

            if (TryGetComponent(out Image back))
            {
                back.color = locked ? MenuLook.RowLocked : MenuLook.Row;
            }

            if (m_Buy.targetGraphic is Image button)
            {
                button.color = state switch
                {
                    PurchaseResult.Bought => HudColors.Yellow,
                    PurchaseResult.AlreadyOwned => HudColors.GreenBox,
                    PurchaseResult.ComingSoon or PurchaseResult.Locked => MenuLook.LockChip,
                    _ => PoorButton,
                };
            }

            m_BuyLabel.color = state switch
            {
                PurchaseResult.Bought => HudColors.Ink,
                PurchaseResult.AlreadyOwned => HudColors.White,
                PurchaseResult.ComingSoon or PurchaseResult.Locked => MenuLook.LockInk,
                _ => HudColors.RedText,
            };
        }

        /// <summary>
        /// The row as the look's fonts need it (#3699): the prefab was laid out for smaller ones, so with
        /// a two-line description the name got less than its line and UI.Text (Truncate) drew nothing.
        /// The name keeps one full line and never vanishes, the row grows to the name plus two
        /// description lines at full size; a longer description still shrinks (best fit).
        /// </summary>
        public void FitToLook()
        {
            if (m_Title == null || m_Description == null)
            {
                return;
            }

            float nameLine = LineHeight(m_Title, m_Title.fontSize);
            m_Title.verticalOverflow = VerticalWrapMode.Overflow;
            LayoutElement name = m_Title.GetComponent<LayoutElement>();
            if (name == null)
            {
                name = m_Title.gameObject.AddComponent<LayoutElement>();
            }

            name.minHeight = Mathf.Max(name.minHeight, nameLine);

            m_Description.resizeTextMaxSize = Mathf.Max(m_Description.resizeTextMaxSize, m_Description.fontSize);
            float descriptionLines = 2f * LineHeight(m_Description, m_Description.resizeTextMaxSize);

            if (TryGetComponent(out LayoutElement row) && TryGetComponent(out HorizontalLayoutGroup layout))
            {
                row.preferredHeight = Mathf.Max(row.preferredHeight, Mathf.Ceil(layout.padding.vertical + name.minHeight + descriptionLines));
            }
        }

        /// <summary>The height of one line of <paramref name="text"/> at <paramref name="size"/>, in canvas units.</summary>
        public static float LineHeight(Text text, int size)
        {
            TextGenerationSettings settings = text.GetGenerationSettings(new Vector2(10000f, 0f));
            settings.fontSize = size;
            settings.resizeTextForBestFit = false;
            settings.scaleFactor = 1f;
            settings.verticalOverflow = VerticalWrapMode.Overflow;
            return Mathf.Ceil(text.cachedTextGeneratorForLayout.GetPreferredHeight("\u00C4g", settings));
        }

        private static void Style(Text text, Font font, int size, Color color)
        {
            if (text == null)
            {
                return;
            }

            text.font = font;
            text.fontSize = size;
            text.color = color;
        }

        private void Unbind()
        {
            if (m_Item == null)
            {
                return;
            }

            m_Item.Name.StringChanged -= OnNameChanged;
            m_Item.Description.StringChanged -= OnDescriptionChanged;
            m_Buy.onClick.RemoveListener(OnBuyClicked);
            if (m_LockSubject != null)
            {
                m_LockSubject.StringChanged -= OnLockSubjectChanged;
                m_LockSubject = null;
            }

            m_LockFormat = null;
            m_Item = null;
            m_OnBuy = null;
        }

        /// <summary>The lock note while the row is locked, else the description of the item.</summary>
        private void ShowDescription()
        {
            if (m_Description == null)
            {
                return;
            }

            if (string.IsNullOrEmpty(m_LockFormat))
            {
                m_Description.text = m_DescriptionText;
                return;
            }

            try
            {
                m_Description.text = string.Format(m_LockFormat, m_LockSubjectText);
            }
            catch (FormatException)
            {
                m_Description.text = m_LockFormat;
            }
        }

        private void OnLockSubjectChanged(string value)
        {
            m_LockSubjectText = value ?? string.Empty;
            ShowDescription();
        }

        private void OnBuyClicked()
        {
            m_OnBuy?.Invoke(m_Item);
        }

        private void OnNameChanged(string value)
        {
            m_Title.text = value ?? string.Empty;
        }

        private void OnDescriptionChanged(string value)
        {
            value ??= string.Empty;
            if (m_DescriptionValues.Length > 0)
            {
                try
                {
                    value = string.Format(value, m_DescriptionValues);
                }
                catch (FormatException)
                {
                    // A translation with a broken placeholder still shows its text.
                }
            }

            m_DescriptionText = value;
            ShowDescription();
        }

        #endregion
    }
}
