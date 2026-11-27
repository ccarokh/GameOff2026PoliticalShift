using System;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.UI;

namespace PoliticalShift.Shop
{
    /**
     * One line of the shop screen: name, description and price of an item, and the
     * buy button. The ShopScreen clones a hidden template row per catalog entry of the
     * open tab and tells it what to show (Show). Owned and coming soon rows are dimmed.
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

        #endregion

        #region Private Methods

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
