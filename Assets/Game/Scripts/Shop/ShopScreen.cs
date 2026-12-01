using System;
using System.Collections.Generic;
using Hud;
using PoliticalShift.Hud;
using PoliticalShift.Menus;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Localization;
using UnityEngine.UI;

namespace PoliticalShift.Shop
{
    /**
     * The shop menu of the upgrade computer: the balance on top, a row of tabs (Upgrades,
     * Weapons, Staff - one per ShopCategory) and the items of the open tab, one row per
     * item with its price and a buy button. A row that can't be bought says why on its
     * button ("Too little money", "Owned", "Coming soon"). Space (CloseKey) / gamepad B or
     * the back button closes it - not Esc, which frees the cursor in the editor and the
     * browser (#3491).
     *
     * Tabs: click them, or Q / E and the gamepad shoulder buttons for the previous / next
     * one. The tab stays open until another one is picked, also when the screen is opened
     * again.
     *
     * A tab with more items than fit (VisibleRows) shows a window of them: the mouse wheel,
     * Page Up / Page Down and the right stick move it, a bar at the right edge shows where
     * it is. Without that the layout squeezed the rows until their texts were cut off.
     *
     * Lives on a world space canvas on the monitor of the UpgradeComputer prefab; the
     * computer opens it (Open) once the camera has arrived at the monitor and waits
     * for Closed.
     *
     * Look (#3674, concept #3629 "Shop"): the CTV 24 colours and Barlow of the HUD and the menus
     * laid over the prefab's plain uGUI when the screen first opens (ApplyLook) - the open tab
     * yellow, the others dark with a border, every row a dark panel with a coloured edge that
     * says its state (ShopRow), the buy and back buttons as yellow blocks with a frame while
     * selected. The prefab keeps its layout; the list and the logic are unchanged.
     */
    public class ShopScreen : MonoBehaviour
    {
        private const string Table = "Menu";

        private static readonly Color TabColor = MenuLook.Row;
        private static readonly Color ActiveTabColor = HudColors.Yellow;
        private static readonly Color TabTextColor = HudColors.Paper;
        private static readonly Color ActiveTabTextColor = HudColors.Ink;

        /// <summary>A fixed text of the screen (title, back button) and its translation.</summary>
        [Serializable]
        private struct Label
        {
            public Text Text;
            public LocalizedString String;
        }

        /// <summary>One tab: which items it lists, its button and its name.</summary>
        [Serializable]
        private struct Tab
        {
            public ShopCategory Category;
            public Button Button;
            public Text Text;

            [Tooltip("Shown under the active tab. Optional.")]
            public Image Underline;

            public LocalizedString Name;
        }

        /// <summary>
        /// Set here and not by a LocalizeTextChildren: that would also translate the rows,
        /// which are cloned at run time, by their object names.
        /// </summary>
        [SerializeField]
        private Label[] m_Labels = Array.Empty<Label>();

        [SerializeField]
        private Text m_Balance;

        [SerializeField]
        private Tab[] m_Tabs = Array.Empty<Tab>();

        /// <summary>Where the rows of the open tab go.</summary>
        [SerializeField]
        private RectTransform m_List;

        /// <summary>Hidden row that is cloned for every item.</summary>
        [SerializeField]
        private ShopRow m_RowTemplate;

        [SerializeField]
        private Button m_BackButton;

        [Tooltip("Rows shown at once. More items than that: the list scrolls (mouse wheel, Page Up / Down, right stick).")]
        [SerializeField, Min(1)]
        private int m_VisibleRows = 6;

        /// <summary>"Balance: {0}" - {0} is the money as the HUD writes it (HudTexts.Money). Not the old ShopBalance, which has a fixed "$".</summary>
        [SerializeField]
        private LocalizedString m_BalanceMoneyFormat = new(Table, "ShopBalanceMoney");

        [SerializeField]
        private LocalizedString m_BuyText = new(Table, "ShopBuy");

        [SerializeField]
        private LocalizedString m_OwnedText = new(Table, "ShopOwned");

        [SerializeField]
        private LocalizedString m_TooPoorText = new(Table, "ShopTooPoor");

        [SerializeField]
        private LocalizedString m_ComingSoonText = new(Table, "ShopComingSoon");

        /// <summary>Button text of a locked row.</summary>
        [SerializeField]
        private LocalizedString m_LockedText = new(Table, "ShopLocked");

        /// <summary>Line of a row locked by its election: "Available from: {0}", {0} = name of the election.</summary>
        [SerializeField]
        private LocalizedString m_LockedFromFormat = new(Table, "ShopLockedFrom");

        /// <summary>Line of a row that needs another item first: "Needs first: {0}", {0} = name of that item.</summary>
        [SerializeField]
        private LocalizedString m_NeedsItemFormat = new(Table, "ShopNeedsItem");

        // Until the localization has answered.
        private string m_BalanceFormatText = "{0}";
        private string m_BuyLabel = "Buy";
        private string m_OwnedLabel = "Owned";
        private string m_TooPoorLabel = "Too little money";
        private string m_ComingSoonLabel = "Coming soon";
        private string m_LockedLabel = "Locked";
        private string m_LockedFromFormatText = "Available from: {0}";
        private string m_NeedsItemFormatText = "Needs first: {0}";

        /// <summary>Money as the HUD writes it - the same format and currency sign.</summary>
        private HudTexts m_HudTexts;

        private readonly List<ShopRow> m_Rows = new();

        private readonly List<(LocalizedString text, LocalizedString.ChangeHandler handler)> m_LabelHandlers = new();

        private ShopCatalog m_Catalog;
        private ShopState m_Shop;
        private Wallet m_Wallet;
        private int m_ActiveTab;
        private int m_FirstRow;
        private RectTransform m_ScrollTrack;
        private RectTransform m_ScrollThumb;

        public bool IsOpen => gameObject.activeSelf;

        /// <summary>
        /// Whether a shop screen is up right now (#3699): the HUD's score bug and the line at the
        /// bottom step aside for it instead of lying over its header and its rows.
        /// </summary>
        public static bool IsAnyOpen => s_OpenScreens > 0;

        private static int s_OpenScreens;

        /// <summary>The category of the open tab.</summary>
        public ShopCategory ActiveCategory => m_Tabs.Length > 0 ? m_Tabs[m_ActiveTab].Category : ShopCategory.Upgrade;

        /// <summary>The key that closes the shop (with gamepad B). Not Enter: that is the UI submit for the buy buttons.</summary>
        public const Key CloseKey = Key.Space;

        /// <summary>Raised when the screen was closed (Space / B, back button, Close).</summary>
        public event Action Closed;

        #region Unity Event Functions

        private void Awake()
        {
            ApplyLook();
            if (m_RowTemplate != null)
            {
                m_RowTemplate.gameObject.SetActive(false);
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOpenScreens()
        {
            s_OpenScreens = 0;
        }

        private void OnEnable()
        {
            s_OpenScreens++;
            m_HudTexts = new HudTexts();
            m_HudTexts.Changed += Refresh;
            m_BalanceMoneyFormat.StringChanged += OnBalanceFormatChanged;
            m_BuyText.StringChanged += OnBuyTextChanged;
            m_OwnedText.StringChanged += OnOwnedTextChanged;
            m_TooPoorText.StringChanged += OnTooPoorTextChanged;
            m_ComingSoonText.StringChanged += OnComingSoonTextChanged;
            m_LockedText.StringChanged += OnLockedTextChanged;
            m_LockedFromFormat.StringChanged += OnLockedFromFormatChanged;
            m_NeedsItemFormat.StringChanged += OnNeedsItemFormatChanged;
            m_BackButton.onClick.AddListener(Close);

            foreach (Label label in m_Labels)
            {
                Listen(label.Text, label.String);
            }

            for (int i = 0; i < m_Tabs.Length; i++)
            {
                Listen(m_Tabs[i].Text, m_Tabs[i].Name);
                int index = i;
                if (m_Tabs[i].Button != null)
                {
                    m_Tabs[i].Button.onClick.AddListener(() => SelectTab(index));
                }
            }
        }

        private void OnDisable()
        {
            s_OpenScreens = Mathf.Max(0, s_OpenScreens - 1);
            m_BalanceMoneyFormat.StringChanged -= OnBalanceFormatChanged;
            m_BuyText.StringChanged -= OnBuyTextChanged;
            m_OwnedText.StringChanged -= OnOwnedTextChanged;
            m_TooPoorText.StringChanged -= OnTooPoorTextChanged;
            m_ComingSoonText.StringChanged -= OnComingSoonTextChanged;
            m_LockedText.StringChanged -= OnLockedTextChanged;
            m_LockedFromFormat.StringChanged -= OnLockedFromFormatChanged;
            m_NeedsItemFormat.StringChanged -= OnNeedsItemFormatChanged;
            m_BackButton.onClick.RemoveListener(Close);
            Unsubscribe();

            if (m_HudTexts != null)
            {
                m_HudTexts.Changed -= Refresh;
                m_HudTexts.Dispose();
                m_HudTexts = null;
            }

            foreach (Tab tab in m_Tabs)
            {
                if (tab.Button != null)
                {
                    tab.Button.onClick.RemoveAllListeners();
                }
            }

            foreach (var (text, handler) in m_LabelHandlers)
            {
                text.StringChanged -= handler;
            }

            m_LabelHandlers.Clear();
        }

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            Gamepad gamepad = Gamepad.current;
            if ((keyboard != null && keyboard[CloseKey].wasPressedThisFrame) || (gamepad != null && gamepad.buttonEast.wasPressedThisFrame))
            {
                Close();
                return;
            }

            if ((keyboard != null && keyboard.qKey.wasPressedThisFrame) || (gamepad != null && gamepad.leftShoulder.wasPressedThisFrame))
            {
                StepTab(-1);
            }
            else if ((keyboard != null && keyboard.eKey.wasPressedThisFrame) || (gamepad != null && gamepad.rightShoulder.wasPressedThisFrame))
            {
                StepTab(1);
            }

            int scroll = ScrollInput(keyboard, gamepad);
            if (scroll != 0)
            {
                Scroll(scroll);
            }
        }

        #endregion

        #region Public Methods

        /// <summary>
        /// Shows the catalog, paid from wallet and booked in shop. eventCamera is the camera
        /// looking at the monitor - the mouse is traced through it.
        /// </summary>
        public void Open(ShopCatalog catalog, ShopState shop, Wallet wallet, Camera eventCamera)
        {
            if (TryGetComponent(out Canvas canvas))
            {
                canvas.worldCamera = eventCamera;
            }

            gameObject.SetActive(true);

            Unsubscribe();
            m_Catalog = catalog;
            m_Shop = shop;
            m_Wallet = wallet;
            m_Shop.Changed += Refresh;
            m_Wallet.Changed += Refresh;

            ShowTab(m_ActiveTab);
        }

        public void Close()
        {
            if (!gameObject.activeSelf)
            {
                return;
            }

            gameObject.SetActive(false);
            Closed?.Invoke();
        }

        /// <summary>Opens the tab with this index (order of the tab buttons).</summary>
        public void SelectTab(int index)
        {
            if (m_Shop == null || index == m_ActiveTab || index < 0 || index >= m_Tabs.Length)
            {
                return;
            }

            ShowTab(index);
        }

        #endregion

        #region Private Methods

        private void Listen(Text text, LocalizedString value)
        {
            if (text == null || value == null || value.IsEmpty)
            {
                return;
            }

            LocalizedString.ChangeHandler handler = s => text.text = s ?? string.Empty;
            value.StringChanged += handler;
            m_LabelHandlers.Add((value, handler));
        }

        private void StepTab(int direction)
        {
            if (m_Tabs.Length == 0)
            {
                return;
            }

            SelectTab(((m_ActiveTab + direction) % m_Tabs.Length + m_Tabs.Length) % m_Tabs.Length);
        }

        private void ShowTab(int index)
        {
            m_ActiveTab = Mathf.Clamp(index, 0, Mathf.Max(0, m_Tabs.Length - 1));
            m_FirstRow = 0;
            for (int i = 0; i < m_Tabs.Length; i++)
            {
                bool active = i == m_ActiveTab;
                Tab tab = m_Tabs[i];
                if (tab.Button != null && tab.Button.targetGraphic != null)
                {
                    tab.Button.targetGraphic.color = active ? ActiveTabColor : TabColor;
                }

                if (tab.Text != null)
                {
                    tab.Text.color = active ? ActiveTabTextColor : TabTextColor;
                }

                if (tab.Underline != null)
                {
                    tab.Underline.enabled = active;
                }
            }

            BuildRows();
            Refresh();
            SelectFirst();
        }

        private void BuildRows()
        {
            foreach (ShopRow row in m_Rows)
            {
                // Out of the layout right away - Destroy only happens at the end of the frame.
                row.gameObject.SetActive(false);
                Destroy(row.gameObject);
            }

            m_Rows.Clear();

            if (m_Catalog == null)
            {
                return;
            }

            // Buyable first, then owned, locked (by election), coming soon - fixed while the tab is open.
            ShopCategory category = ActiveCategory;
            var inTab = new List<ShopItem>();
            foreach (ShopItem item in m_Catalog.Items)
            {
                if (item != null && item.Category == category)
                {
                    inTab.Add(item);
                }
            }

            foreach (ShopItem item in ShopAvailability.Sorted(inTab, m_Shop, UnlockedElection()))
            {
                ShopRow row = Instantiate(m_RowTemplate, m_List);
                row.name = item.name;
                row.gameObject.SetActive(true);
                row.Bind(item, FormatPrice(item), OnBuy, DescriptionValues(item));
                m_Rows.Add(row);
            }

            ShowWindow();
        }

        /// <summary>Rows to move the window by this frame: wheel one row, Page Up / Down and the right stick a page.</summary>
        private int ScrollInput(Keyboard keyboard, Gamepad gamepad)
        {
            Mouse mouse = Mouse.current;
            float wheel = mouse != null ? mouse.scroll.ReadValue().y : 0f;
            if (wheel > 0.01f)
            {
                return -1;
            }

            if (wheel < -0.01f)
            {
                return 1;
            }

            if ((keyboard != null && keyboard.pageDownKey.wasPressedThisFrame) || (gamepad != null && gamepad.rightStick.down.wasPressedThisFrame))
            {
                return m_VisibleRows;
            }

            if ((keyboard != null && keyboard.pageUpKey.wasPressedThisFrame) || (gamepad != null && gamepad.rightStick.up.wasPressedThisFrame))
            {
                return -m_VisibleRows;
            }

            return 0;
        }

        private void Scroll(int rows)
        {
            int first = ShopAvailability.ClampFirstRow(m_FirstRow + rows, m_Rows.Count, m_VisibleRows);
            if (first == m_FirstRow)
            {
                return;
            }

            m_FirstRow = first;
            ShowWindow();
            KeepSelection();
        }

        /// <summary>Shows the rows of the window, hides the others and places the bar at the right edge.</summary>
        private void ShowWindow()
        {
            m_FirstRow = ShopAvailability.ClampFirstRow(m_FirstRow, m_Rows.Count, m_VisibleRows);
            for (int i = 0; i < m_Rows.Count; i++)
            {
                m_Rows[i].gameObject.SetActive(i >= m_FirstRow && i < m_FirstRow + m_VisibleRows);
            }

            bool scrolls = m_Rows.Count > m_VisibleRows;
            if (scrolls && m_ScrollTrack == null)
            {
                BuildScrollBar();
            }

            if (m_ScrollTrack == null)
            {
                return;
            }

            m_ScrollTrack.gameObject.SetActive(scrolls);
            if (scrolls)
            {
                float count = m_Rows.Count;
                m_ScrollThumb.anchorMin = new Vector2(0f, 1f - (m_FirstRow + m_VisibleRows) / count);
                m_ScrollThumb.anchorMax = new Vector2(1f, 1f - m_FirstRow / count);
            }
        }

        /// <summary>A thin bar right of the list (in the margin of the screen), out of the layout.</summary>
        private void BuildScrollBar()
        {
            m_ScrollTrack = new GameObject("ScrollTrack", typeof(RectTransform), typeof(Image), typeof(LayoutElement)).GetComponent<RectTransform>();
            m_ScrollTrack.SetParent(m_List, false);
            m_ScrollTrack.GetComponent<LayoutElement>().ignoreLayout = true;
            m_ScrollTrack.anchorMin = new Vector2(1f, 0f);
            m_ScrollTrack.anchorMax = new Vector2(1f, 1f);
            m_ScrollTrack.pivot = new Vector2(0f, 0.5f);
            m_ScrollTrack.anchoredPosition = new Vector2(8f, 0f);
            m_ScrollTrack.sizeDelta = new Vector2(8f, 0f);
            var track = m_ScrollTrack.GetComponent<Image>();
            track.color = MenuLook.Border;
            track.raycastTarget = false;

            m_ScrollThumb = new GameObject("Thumb", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
            m_ScrollThumb.SetParent(m_ScrollTrack, false);
            m_ScrollThumb.offsetMin = Vector2.zero;
            m_ScrollThumb.offsetMax = Vector2.zero;
            var thumb = m_ScrollThumb.GetComponent<Image>();
            thumb.color = HudColors.Yellow;
            thumb.raycastTarget = false;
        }

        /// <summary>
        /// The CTV look over the prefab (#3674): ground, Barlow, the balance in paper white, the
        /// tabs as dark blocks with a border (the open one yellow, ShowTab), the back button as
        /// the yellow block of the menus, and the row template styled once before it is cloned.
        /// </summary>
        private void ApplyLook()
        {
            if (MenuLook.Heavy == null)
            {
                MenuLook.Init(GameManager.Instance != null ? GameManager.Instance.HudSettings : null);
            }

            Transform background = transform.Find("Background");
            if (background != null && background.TryGetComponent(out Image ground))
            {
                ground.color = MenuLook.Ground;
            }

            foreach (Label label in m_Labels)
            {
                if (label.Text == null)
                {
                    continue;
                }

                bool onBack = m_BackButton != null && label.Text.transform.IsChildOf(m_BackButton.transform);
                label.Text.font = MenuLook.Heavy;
                label.Text.color = onBack ? HudColors.Ink : HudColors.White;
                label.Text.fontSize = onBack ? 30 : 48;

                // Barlow sets a taller line than the prefab's font: truncating would hide the title.
                label.Text.verticalOverflow = VerticalWrapMode.Overflow;
            }

            if (m_Balance != null)
            {
                m_Balance.font = MenuLook.Heavy;
                m_Balance.color = HudColors.Paper;
                m_Balance.fontSize = 36;
                m_Balance.verticalOverflow = VerticalWrapMode.Overflow;
            }

            foreach (Tab tab in m_Tabs)
            {
                if (tab.Text != null)
                {
                    tab.Text.font = MenuLook.Heavy;
                }

                if (tab.Underline != null)
                {
                    tab.Underline.color = HudColors.Ink;
                }

                if (tab.Button != null && tab.Button.targetGraphic is Image tabBack)
                {
                    tabBack.sprite = HudUi.White;
                    tabBack.type = Image.Type.Simple;
                    tab.Button.transition = Selectable.Transition.None;
                    MenuLook.Frame("Border", tabBack.rectTransform, MenuLook.Border, 1.5f);
                    MenuFocus.Add(tab.Button, MenuLook.Frame("Focus", tabBack.rectTransform, HudColors.Paper, 3f));
                }
            }

            if (m_BackButton != null && m_BackButton.targetGraphic is Image backImage)
            {
                ShopRow.Block(m_BackButton, backImage, HudColors.Yellow);
                MenuFocus.Add(m_BackButton, MenuLook.Frame("Focus", backImage.rectTransform, HudColors.Ink, 6f));
            }

            if (m_RowTemplate != null)
            {
                float before = RowHeight(m_RowTemplate);
                m_RowTemplate.ApplyLook();

                // The rows grew to the look's fonts (#3699): show as many as fit where the
                // prefab's VisibleRows did, the rest scrolls - they must not run into the back button.
                float spacing = m_List != null && m_List.TryGetComponent(out VerticalLayoutGroup list) ? list.spacing : 0f;
                m_VisibleRows = ShopAvailability.RowsThatFit(m_VisibleRows, before, RowHeight(m_RowTemplate), spacing);
            }
        }

        private static float RowHeight(ShopRow row)
        {
            return row.TryGetComponent(out LayoutElement layout) ? layout.preferredHeight : 0f;
        }

        private void OnBuy(ShopItem item)
        {
            if (m_Shop == null)
            {
                return;
            }

            // Refresh comes with the Changed events; keep the selection on a pressable button.
            PurchaseResult result = m_Shop.TryBuy(item, m_Wallet, UnlockedElection());

            // The till for a purchase, a dull "nope" for one that didn't go through (#3594).
            PoliticalShift.Sounds.Sfx.PlayUi(result == PurchaseResult.Bought
                ? PoliticalShift.Sounds.SfxSound.Purchase
                : PoliticalShift.Sounds.SfxSound.PurchaseDenied);
            KeepSelection();
        }

        private void Refresh()
        {
            if (m_Wallet != null)
            {
                m_Balance.text = SafeFormat(m_BalanceFormatText, Money(m_Wallet.Balance));
            }

            if (m_Shop == null)
            {
                return;
            }

            int unlocked = UnlockedElection();
            foreach (ShopRow row in m_Rows)
            {
                PurchaseResult state = m_Shop.Check(row.Item, m_Wallet, unlocked);
                string label = state switch
                {
                    PurchaseResult.Bought => m_BuyLabel,
                    PurchaseResult.AlreadyOwned => m_OwnedLabel,
                    PurchaseResult.ComingSoon => m_ComingSoonLabel,
                    PurchaseResult.Locked => m_LockedLabel,
                    _ => m_TooPoorLabel,
                };
                row.Show(state, label);
                row.SetPrice(FormatPrice(row.Item));
                ShowLockNote(row, state == PurchaseResult.Locked ? ShopAvailability.LockOf(row.Item, m_Shop, unlocked) : ShopLock.None);
            }
        }

        /// <summary>Under a locked row: from which election it is available, or which item has to be bought first.</summary>
        private void ShowLockNote(ShopRow row, ShopLock reason)
        {
            switch (reason)
            {
                case ShopLock.Election:
                    ElectionLadder ladder = GameManager.Instance != null ? GameManager.Instance.Ladder : null;
                    ElectionStage stage = ladder != null ? ladder.Stage(row.Item.AvailableFromElection) : null;
                    row.SetLockNote(m_LockedFromFormatText, stage?.Name);
                    break;
                case ShopLock.RequiredItem:
                    row.SetLockNote(m_NeedsItemFormatText, row.Item.RequiredItem.Name);
                    break;
                default:
                    row.SetLockNote(null, null);
                    break;
            }
        }

        /// <summary>
        /// The highest election of the campaign reached; every election once the campaign
        /// is completed (everything stays unlocked), and when there is no campaign.
        /// </summary>
        private static int UnlockedElection()
        {
            GameManager manager = GameManager.Instance;
            var campaign = manager != null ? manager.Campaign : null;
            return campaign == null || campaign.Completed ? ShopAvailability.AllElections : campaign.HighestElection;
        }

        /// <summary>A button to start from for keyboard and gamepad: the first one that can be pressed.</summary>
        private void SelectFirst()
        {
            if (EventSystem.current == null)
            {
                return;
            }

            foreach (ShopRow row in m_Rows)
            {
                if (row.gameObject.activeSelf && row.BuyButton.interactable)
                {
                    EventSystem.current.SetSelectedGameObject(row.BuyButton.gameObject);
                    return;
                }
            }

            Button tab = m_Tabs.Length > 0 ? m_Tabs[m_ActiveTab].Button : null;
            EventSystem.current.SetSelectedGameObject(tab != null ? tab.gameObject : m_BackButton.gameObject);
        }

        /// <summary>After a purchase the pressed button may be disabled - move on so navigation does not get stuck.</summary>
        private void KeepSelection()
        {
            if (EventSystem.current == null)
            {
                return;
            }

            GameObject selected = EventSystem.current.currentSelectedGameObject;
            Selectable selectable = selected != null ? selected.GetComponent<Selectable>() : null;
            if (selectable == null || !selectable.interactable || !selectable.gameObject.activeInHierarchy)
            {
                SelectFirst();
            }
        }

        private void Unsubscribe()
        {
            if (m_Shop != null)
            {
                m_Shop.Changed -= Refresh;
            }

            if (m_Wallet != null)
            {
                m_Wallet.Changed -= Refresh;
            }

            m_Shop = null;
            m_Wallet = null;
        }

        /// <summary>The numbers of the item's description, from its effect value and the base values of the GameSettings.</summary>
        private static object[] DescriptionValues(ShopItem item)
        {
            GameSettings settings = GameManager.Instance != null ? GameManager.Instance.Settings : null;
            int costumes = settings != null ? settings.CostumeCount : GameSettings.DefaultCostumeCount;
            float booth = settings != null ? settings.BoothSeconds : GameSettings.DefaultBoothSeconds;
            if (settings == null)
            {
                return UpgradeEffects.DescriptionValues(item, costumes, booth);
            }

            // The printer's rate and tray, the pocket's base size (#3631).
            return UpgradeEffects.DescriptionValues(item, costumes, booth, settings.PocketSize, settings.PrinterLevels);
        }

        private string FormatPrice(ShopItem item)
        {
            return item.ComingSoon ? string.Empty : Money(item.Price);
        }

        /// <summary>An amount like the HUD shows money ("€37" / "37 €"); empty until the HUD table has loaded.</summary>
        private string Money(int amount)
        {
            return m_HudTexts != null ? m_HudTexts.Money(amount) : amount.ToString();
        }

        private static string SafeFormat(string format, string value)
        {
            try
            {
                return string.Format(format, value);
            }
            catch (FormatException)
            {
                return value.ToString();
            }
        }

        private void OnBalanceFormatChanged(string value)
        {
            m_BalanceFormatText = string.IsNullOrEmpty(value) ? "{0}" : value;
            Refresh();
        }

        private void OnBuyTextChanged(string value)
        {
            m_BuyLabel = value ?? string.Empty;
            Refresh();
        }

        private void OnOwnedTextChanged(string value)
        {
            m_OwnedLabel = value ?? string.Empty;
            Refresh();
        }

        private void OnTooPoorTextChanged(string value)
        {
            m_TooPoorLabel = value ?? string.Empty;
            Refresh();
        }

        private void OnComingSoonTextChanged(string value)
        {
            m_ComingSoonLabel = value ?? string.Empty;
            Refresh();
        }

        private void OnLockedTextChanged(string value)
        {
            m_LockedLabel = value ?? string.Empty;
            Refresh();
        }

        private void OnLockedFromFormatChanged(string value)
        {
            m_LockedFromFormatText = value ?? string.Empty;
            Refresh();
        }

        private void OnNeedsItemFormatChanged(string value)
        {
            m_NeedsItemFormatText = value ?? string.Empty;
            Refresh();
        }

        #endregion
    }
}
