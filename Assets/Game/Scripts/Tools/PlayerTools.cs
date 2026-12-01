using Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace PoliticalShift.Tools
{
    /**
     * The player's four tool slots (ToolSlots) with their keys and a small slot bar at
     * the bottom of the screen. The GameManager adds it to the spawned player at runtime.
     * The bought weapons are in their slots - right after the purchase at the upgrade computer
     * (Weapons tab), and in every later level of the campaign; without a GameManager (test
     * scenes) they are always there:
     * - slot 1: the fists (PlayerFists, #3552) - always, from day 1, nothing to buy
     * - slot 2: the hammer (PlayerBat, ShopEffect.Bat)
     * - slot 3: the water pistol (PlayerWaterGun, ShopEffect.WaterGun, #3548)
     * - slot 4: the foam dart blaster (PlayerDartBlaster, ShopEffect.DartBlaster, #3550)
     * The other slots stay empty until something is put in with Put. A level starts with
     * empty hands. A weapon a guard took today (#3677, GameManager.Confiscated) stays out of
     * its slot until the next day; was it in hand, the fists are taken instead.
     *
     * Keys (input actions created in code, like the player's):
     * - 1-4: take the tool of that slot, the same key again puts it away, an empty slot
     *   empties the hands
     * - Q / gamepad Y: put the tool in hand away, or take the one used last again
     * - gamepad d-pad left/right: previous/next slot with a tool, d-pad down: put away
     * Nothing switches in a booth, the pause menu or during a fade (ToolSlots.CanSwitch).
     *
     * The slot bar is an overlay of its own, in the look of the HUD (ElectionHud): four
     * boxes with their number, the active one lifted and yellow, each tool draws its icon
     * (IPlayerTool.BuildIcon), a weapon with ammo its shots left in the corner ("6/8"), and a
     * Q hint. Taking a tool shows its name above the bar for a moment (string table "Hud",
     * key "tool_" + the tool's name); the same place shows hints (ShowHint), e.g. an empty
     * water pistol. The HUD lifts the
     * bar over its ticker (BarLift). It hides while the view belongs to a booth, in the
     * pause and while knocked out.
     */
    [DefaultExecutionOrder(50)] // Before PlayerBat (100): a tool taken this frame doesn't swing on the same press.
    [RequireComponent(typeof(PlayerController))]
    public class PlayerTools : MonoBehaviour
    {
        public const int SlotCount = 4;

        /// <summary>Slot of the fists (index 0 = key 1) - always there.</summary>
        public const int FistsSlot = 0;

        /// <summary>Slot of the hammer (index 1 = key 2).</summary>
        public const int BatSlot = 1;

        /// <summary>Slot of the water pistol (index 2 = key 3).</summary>
        public const int WaterGunSlot = 2;

        /// <summary>Slot of the dart blaster (index 3 = key 4).</summary>
        public const int DartBlasterSlot = 3;

        private static readonly Color BoxColor = new(9f / 255f, 13f / 255f, 22f / 255f, 0.62f);
        private static readonly Color ActiveBoxColor = new(1f, 0.82f, 0.25f, 0.85f);
        private static readonly Color FrameColor = new(0.95f, 0.94f, 0.92f, 0.25f);
        private static readonly Color ActiveFrameColor = new(1f, 0.82f, 0.25f, 1f);
        private static readonly Color NumberColor = new(1f, 1f, 1f, 0.85f);
        private static readonly Color ActiveAmmoColor = new(0.07f, 0.07f, 0.07f, 1f);
        private static readonly Color EmptyAmmoColor = new(1f, 0.35f, 0.29f, 1f);
        private const float BoxSize = 64f;
        private const float BoxGap = 10f;
        private const float BottomMargin = 24f;
        private const float ActiveLift = 8f;

        private readonly Image[] m_Frames = new Image[SlotCount];
        private readonly Text[] m_Numbers = new Text[SlotCount];
        private readonly Text[] m_AmmoLabels = new Text[SlotCount];
        private readonly int[] m_AmmoShown = { -1, -1, -1, -1 };
        private RectTransform m_BarRoot;
        private CanvasGroup m_BarGroup;
        private CanvasGroup m_TipGroup;
        private Text m_Tip;
        private float m_TipLeft;
        private float m_Lift;
        private PoliticalShift.Hud.HudTexts m_Texts;
        private PoliticalShift.Health.PlayerHealth m_Health;

        /// <summary>How far the bar sits above its usual place (canvas units); the HUD lifts it over its ticker.</summary>
        public float BarLift { get; set; }

        /// <summary>No tool can be taken in hand, e.g. while the player sits (#3503) - put the active one away first.</summary>
        public bool Blocked { get; set; }

        /// <summary>
        /// The dart blaster was taken away for the rest of the day: slot 4 stays empty even if
        /// it is bought. Set it to refresh the slots; a level started on that same day asks
        /// Flashmob.PlayerBlasterTaken. The next day the blaster is back.
        /// </summary>
        public bool DartBlasterTaken
        {
            get => m_DartBlasterTaken;
            set
            {
                m_DartBlasterTaken = value;
                SyncWeapons();
            }
        }

        private bool m_DartBlasterTaken;

        private readonly ToolSlots<IPlayerTool> m_Slots = new(SlotCount);
        private readonly InputAction[] m_SlotActions = new InputAction[SlotCount];
        private readonly Image[] m_Boxes = new Image[SlotCount];
        private readonly RectTransform[] m_IconHolders = new RectTransform[SlotCount];
        private InputAction m_QuickAction;
        private InputAction m_NextAction;
        private InputAction m_PreviousAction;
        private InputAction m_PutAwayAction;
        private PlayerController m_Player;
        private Canvas m_Bar;
        private PlayerFists m_Fists;
        private PlayerBat m_Bat;
        private PlayerWaterGun m_WaterGun;
        private PlayerDartBlaster m_DartBlaster;
        private PoliticalShift.Shop.ShopState m_Shop;
        private ConfiscatedWeapons m_Confiscated;
        private bool m_FistsNext;

        public ToolSlots<IPlayerTool> Slots => m_Slots;

        #region Unity Event Functions

        private void Awake()
        {
            m_Player = GetComponent<PlayerController>();
            m_Slots.Changed += OnActiveChanged;
            CreateInputActions();
        }

        private void Start()
        {
            BuildBar();

            if (!TryGetComponent(out m_Fists))
            {
                m_Fists = gameObject.AddComponent<PlayerFists>();
            }

            if (!TryGetComponent(out m_Bat))
            {
                m_Bat = gameObject.AddComponent<PlayerBat>();
            }

            if (!TryGetComponent(out m_WaterGun))
            {
                m_WaterGun = gameObject.AddComponent<PlayerWaterGun>();
            }

            m_WaterGun.DryFired += OnWaterGunEmpty;

            if (!TryGetComponent(out m_DartBlaster))
            {
                m_DartBlaster = gameObject.AddComponent<PlayerDartBlaster>();
            }

            m_DartBlaster.DryFired += OnDartBlasterEmpty;
            m_DartBlaster.ReloadStarted += OnDartBlasterReloading;

            if (GameManager.Instance != null)
            {
                m_Shop = GameManager.Instance.Shop;
                m_Shop.Changed += SyncWeapons;
                m_Confiscated = GameManager.Instance.Confiscated;
                m_Confiscated.Taken += OnWeaponTaken;
            }

            SyncWeapons();
        }

        private void OnEnable()
        {
            foreach (InputAction action in AllActions())
            {
                action.Enable();
            }
        }

        private void OnDisable()
        {
            foreach (InputAction action in AllActions())
            {
                action.Disable();
            }
        }

        private void OnDestroy()
        {
            m_Slots.Changed -= OnActiveChanged;
            if (m_Shop != null)
            {
                m_Shop.Changed -= SyncWeapons;
            }

            if (m_Confiscated != null)
            {
                m_Confiscated.Taken -= OnWeaponTaken;
            }

            if (m_WaterGun != null)
            {
                m_WaterGun.DryFired -= OnWaterGunEmpty;
            }

            if (m_DartBlaster != null)
            {
                m_DartBlaster.DryFired -= OnDartBlasterEmpty;
                m_DartBlaster.ReloadStarted -= OnDartBlasterReloading;
            }

            foreach (InputAction action in AllActions())
            {
                action.Dispose();
            }

            if (m_Bar != null)
            {
                Destroy(m_Bar.gameObject);
            }

            m_Texts?.Dispose();
        }

        private void Update()
        {
            m_Slots.Locked = Blocked || !ToolSlots<IPlayerTool>.CanSwitch(m_Player.InputEnabled, m_Player.IsCameraFocused, IsFading, IsPaused);

            // The weapon in hand was taken (#3677): the fists, as soon as the player can switch again (he lies tasered first).
            if (ConfiscatedWeapons.TakesFists(m_FistsNext, m_Slots.Active == ToolSlots<IPlayerTool>.NoSlot, m_Slots.Locked))
            {
                m_Slots.Press(FistsSlot);
            }

            m_FistsNext &= m_Slots.Active == ToolSlots<IPlayerTool>.NoSlot && m_Slots.Locked;

            for (int slot = 0; slot < SlotCount; slot++)
            {
                if (m_SlotActions[slot].WasPressedThisFrame())
                {
                    m_Slots.Press(slot);
                }
            }

            if (m_QuickAction.WasPressedThisFrame())
            {
                m_Slots.QuickToggle();
            }

            if (m_NextAction.WasPressedThisFrame())
            {
                m_Slots.Next();
            }

            if (m_PreviousAction.WasPressedThisFrame())
            {
                m_Slots.Previous();
            }

            if (m_PutAwayAction.WasPressedThisFrame())
            {
                m_Slots.PutAway();
            }

            UpdateBar();
        }

        #endregion

        #region Public Methods

        /// <summary>
        /// Puts <paramref name="tool"/> into <paramref name="slot"/> (0-3), e.g. from the shop; the
        /// tool starts put away. Replaces what was there (that one is put away first).
        /// </summary>
        public bool Put(int slot, IPlayerTool tool)
        {
            IPlayerTool previous = m_Slots[slot];
            if (!m_Slots.Put(slot, tool))
            {
                return false;
            }

            if (previous != null && previous != tool)
            {
                previous.SetEquipped(false);
            }

            tool?.SetEquipped(m_Slots.Active == slot);
            RefreshIcon(slot);
            return true;
        }

        /// <summary>Takes the tool of <paramref name="slot"/> in hand like its key would (respects the lock).</summary>
        public bool Press(int slot)
        {
            return m_Slots.Press(slot);
        }

        /// <summary>Whether <paramref name="tool"/> is in one of the slots (bought, for a weapon).</summary>
        public bool Holds(IPlayerTool tool)
        {
            if (tool == null)
            {
                return false;
            }

            for (int slot = 0; slot < SlotCount; slot++)
            {
                if (m_Slots[slot] == tool)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Shows the text of <paramref name="hudKey"/> (Hud table) above the bar for a moment.</summary>
        public void ShowHint(string hudKey)
        {
            if (m_Tip == null)
            {
                return;
            }

            string text = m_Texts != null ? m_Texts.Get(hudKey) : string.Empty;
            m_Tip.text = string.IsNullOrEmpty(text) ? hudKey : text;
            m_TipLeft = GameManager.Instance != null ? GameManager.Instance.HudSettings.ToolNameSeconds : 1.4f;
        }

        #endregion

        #region Private Methods

        /// <summary>Every weapon is in its slot while it is owned (always without a shop).</summary>
        private void SyncWeapons()
        {
            // The fists need no purchase: always in slot 1.
            if (m_Fists != null && m_Slots[FistsSlot] != (IPlayerTool)m_Fists)
            {
                Put(FistsSlot, m_Fists);
            }

            Sync(BatSlot, m_Bat, PoliticalShift.Shop.ShopEffect.Bat, IsConfiscated(PlayerAttack.Hammer));
            Sync(WaterGunSlot, m_WaterGun, PoliticalShift.Shop.ShopEffect.WaterGun, IsConfiscated(PlayerAttack.Water));
            Sync(DartBlasterSlot, m_DartBlaster, PoliticalShift.Shop.ShopEffect.DartBlaster,
                m_DartBlasterTaken || PoliticalShift.Voters.Flashmob.PlayerBlasterTaken || IsConfiscated(PlayerAttack.Dart));
        }

        /// <summary>A guard took the weapon of <paramref name="attack"/> today (#3677).</summary>
        private bool IsConfiscated(PlayerAttack attack) => m_Confiscated != null && m_Confiscated.IsTaken(attack);

        /// <summary>A guard took a weapon (#3677): out of its slot, out of the hands - the fists come next.</summary>
        private void OnWeaponTaken(PlayerAttack attack)
        {
            bool inHand = ConfiscatedWeapons.WasInHand(attack, m_Slots.Active, m_Slots.LastUsed);
            SyncWeapons();
            m_FistsNext |= inHand;
        }

        private void Sync(int slot, IPlayerTool tool, string effect, bool taken = false)
        {
            bool owned = !taken && (m_Shop == null || PoliticalShift.Shop.UpgradeEffects.Has(m_Shop, effect));
            IPlayerTool wanted = owned ? tool : null;
            if (m_Slots[slot] != wanted)
            {
                Put(slot, wanted);
            }
        }

        private void OnWaterGunEmpty()
        {
            ShowHint(PlayerWaterGun.EmptyHintKey);
        }

        private void OnDartBlasterEmpty()
        {
            ShowHint(PlayerDartBlaster.EmptyHintKey);
        }

        private void OnDartBlasterReloading()
        {
            ShowHint(PlayerDartBlaster.ReloadingHintKey);
        }

        private bool IsPaused => Time.timeScale <= 0f || (GameManager.Instance != null && GameManager.Instance.IsPaused);

        private bool IsFading
        {
            get
            {
                PlayerCamera playerCamera = m_Player.Camera;
                return playerCamera != null && (playerCamera.IsFading || playerCamera.FadeAlpha > 0.01f);
            }
        }

        private void OnActiveChanged(int previous, int current)
        {
            m_Slots[previous]?.SetEquipped(false);
            m_Slots[current]?.SetEquipped(true);
            RefreshBoxes();

            IPlayerTool tool = m_Slots[current];
            if (tool != null && m_Tip != null)
            {
                m_Tip.text = ToolLabel(tool);
                m_TipLeft = GameManager.Instance != null ? GameManager.Instance.HudSettings.ToolNameSeconds : 1.4f;
            }
            else
            {
                m_TipLeft = 0f;
            }
        }

        /// <summary>The tool's name in the current language; its plain name while the table loads.</summary>
        private string ToolLabel(IPlayerTool tool)
        {
            string text = m_Texts != null ? m_Texts.Get("tool_" + tool.ToolName.ToLowerInvariant()) : string.Empty;
            return string.IsNullOrEmpty(text) ? tool.ToolName.ToUpperInvariant() : text;
        }

        /// <summary>Shows or hides the bar, moves it to its height and fades the tool name.</summary>
        private void UpdateBar()
        {
            if (m_Bar == null)
            {
                return;
            }

            if (m_Health == null)
            {
                TryGetComponent(out m_Health);
            }

            bool hidden = m_Player.IsCameraFocused || IsPaused || (m_Health != null && m_Health.IsKnockedOut);
            float dt = Time.unscaledDeltaTime;
            m_BarGroup.alpha = Mathf.MoveTowards(m_BarGroup.alpha, hidden ? 0f : 1f, dt / 0.25f);
            m_Lift = Mathf.MoveTowards(m_Lift, BarLift, dt * 200f);
            m_BarRoot.anchoredPosition = new Vector2(0f, BottomMargin + m_Lift);

            m_TipLeft = hidden ? 0f : Mathf.Max(0f, m_TipLeft - dt);
            m_TipGroup.alpha = Mathf.MoveTowards(m_TipGroup.alpha, m_TipLeft > 0f ? 1f : 0f, dt / 0.2f);

            // Shots left of the weapons with ammo.
            for (int slot = 0; slot < SlotCount; slot++)
            {
                Text label = m_AmmoLabels[slot];
                if (label == null)
                {
                    continue;
                }

                WeaponAmmo ammo = (m_Slots[slot] as IPlayerWeapon)?.Ammo;
                int shots = ammo != null ? ammo.Count : -1;
                if (shots != m_AmmoShown[slot])
                {
                    // Only on a change: no new string every frame.
                    m_AmmoShown[slot] = shots;
                    label.text = ammo != null ? ammo.Label : string.Empty;
                }

                label.color = ammo != null && ammo.IsEmpty ? EmptyAmmoColor : (slot == m_Slots.Active ? ActiveAmmoColor : NumberColor);
            }
        }

        private void CreateInputActions()
        {
            for (int slot = 0; slot < SlotCount; slot++)
            {
                var action = new InputAction($"ToolSlot{slot + 1}", InputActionType.Button);
                action.AddBinding($"<Keyboard>/{slot + 1}");
                m_SlotActions[slot] = action;
            }

            m_QuickAction = new InputAction("ToolQuickToggle", InputActionType.Button);
            m_QuickAction.AddBinding("<Keyboard>/q");
            m_QuickAction.AddBinding("<Gamepad>/buttonNorth");

            m_NextAction = new InputAction("ToolNext", InputActionType.Button, "<Gamepad>/dpad/right");
            m_PreviousAction = new InputAction("ToolPrevious", InputActionType.Button, "<Gamepad>/dpad/left");
            m_PutAwayAction = new InputAction("ToolPutAway", InputActionType.Button, "<Gamepad>/dpad/down");
        }

        private System.Collections.Generic.IEnumerable<InputAction> AllActions()
        {
            foreach (InputAction action in m_SlotActions)
            {
                if (action != null)
                {
                    yield return action;
                }
            }

            if (m_QuickAction != null)
            {
                yield return m_QuickAction;
                yield return m_NextAction;
                yield return m_PreviousAction;
                yield return m_PutAwayAction;
            }
        }

        private void BuildBar()
        {
            var barObject = new GameObject("Tool Slot Bar", typeof(Canvas), typeof(CanvasScaler));
            m_Bar = barObject.GetComponent<Canvas>();
            m_Bar.renderMode = RenderMode.ScreenSpaceOverlay;
            m_Bar.sortingOrder = 40;
            UiScaling.UiScale.Apply(m_Bar);

            PoliticalShift.Hud.HudSettings settings = GameManager.Instance != null ? GameManager.Instance.HudSettings : null;
            Font font = settings != null && settings.BoldFont != null ? settings.BoldFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            m_Texts = new PoliticalShift.Hud.HudTexts();

            m_BarRoot = new GameObject("Slots", typeof(RectTransform), typeof(CanvasGroup)).GetComponent<RectTransform>();
            m_BarRoot.SetParent(barObject.transform, false);
            m_BarRoot.anchorMin = m_BarRoot.anchorMax = new Vector2(0.5f, 0f);
            m_BarRoot.pivot = new Vector2(0.5f, 0f);
            m_BarRoot.sizeDelta = new Vector2(0f, BoxSize);
            m_BarRoot.anchoredPosition = new Vector2(0f, BottomMargin);
            m_BarGroup = m_BarRoot.GetComponent<CanvasGroup>();
            m_BarGroup.blocksRaycasts = false;

            float width = SlotCount * BoxSize + (SlotCount - 1) * BoxGap;
            for (int slot = 0; slot < SlotCount; slot++)
            {
                var box = new GameObject($"Slot {slot + 1}", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
                box.SetParent(m_BarRoot, false);
                box.anchorMin = box.anchorMax = new Vector2(0.5f, 0f);
                box.pivot = new Vector2(0.5f, 0f);
                box.sizeDelta = new Vector2(BoxSize, BoxSize);
                box.anchoredPosition = new Vector2(-width * 0.5f + BoxSize * 0.5f + slot * (BoxSize + BoxGap), 0f);
                m_Boxes[slot] = box.GetComponent<Image>();
                m_Boxes[slot].raycastTarget = false;

                var frame = new GameObject("Frame", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                frame.rectTransform.SetParent(box, false);
                frame.rectTransform.anchorMin = Vector2.zero;
                frame.rectTransform.anchorMax = Vector2.one;
                frame.rectTransform.offsetMin = frame.rectTransform.offsetMax = Vector2.zero;
                frame.sprite = global::Hud.HudUi.Frame;
                frame.type = Image.Type.Sliced;
                frame.raycastTarget = false;
                m_Frames[slot] = frame;

                var holder = new GameObject("Icon", typeof(RectTransform)).GetComponent<RectTransform>();
                holder.SetParent(box, false);
                holder.anchorMin = Vector2.zero;
                holder.anchorMax = Vector2.one;
                holder.offsetMin = holder.offsetMax = Vector2.zero;
                m_IconHolders[slot] = holder;

                var number = new GameObject("Number", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
                number.rectTransform.SetParent(box, false);
                number.rectTransform.anchorMin = number.rectTransform.anchorMax = new Vector2(0f, 1f);
                number.rectTransform.pivot = new Vector2(0f, 1f);
                number.rectTransform.anchoredPosition = new Vector2(5f, -2f);
                number.rectTransform.sizeDelta = new Vector2(24f, 22f);
                number.font = font;
                number.fontSize = 18;
                number.color = NumberColor;
                number.text = (slot + 1).ToString();
                number.raycastTarget = false;
                m_Numbers[slot] = number;

                var ammo = new GameObject("Ammo", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
                ammo.rectTransform.SetParent(box, false);
                ammo.rectTransform.anchorMin = ammo.rectTransform.anchorMax = new Vector2(1f, 0f);
                ammo.rectTransform.pivot = new Vector2(1f, 0f);
                ammo.rectTransform.anchoredPosition = new Vector2(-4f, 1f);
                ammo.rectTransform.sizeDelta = new Vector2(44f, 18f);
                ammo.alignment = TextAnchor.LowerRight;
                ammo.font = font;
                ammo.fontSize = 14;
                ammo.color = NumberColor;
                ammo.raycastTarget = false;
                m_AmmoLabels[slot] = ammo;
            }

            // Q puts the tool away / takes the last one again.
            var quick = new GameObject("Quick Key", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            quick.rectTransform.SetParent(m_BarRoot, false);
            quick.rectTransform.anchorMin = quick.rectTransform.anchorMax = new Vector2(0.5f, 0f);
            quick.rectTransform.pivot = new Vector2(0f, 0.5f);
            quick.rectTransform.sizeDelta = new Vector2(30f, 28f);
            quick.rectTransform.anchoredPosition = new Vector2(width * 0.5f + 14f, BoxSize * 0.5f);
            quick.color = new Color(9f / 255f, 13f / 255f, 22f / 255f, 0.55f);
            quick.raycastTarget = false;
            Text q = global::Hud.HudUi.Text("Text", quick.rectTransform, font, 18, NumberColor, TextAnchor.MiddleCenter);
            global::Hud.HudUi.Fill(q.rectTransform);
            q.text = "Q";

            // The tool's name, for a moment after taking it.
            var tip = new GameObject("Tool Name", typeof(RectTransform), typeof(Image), typeof(CanvasGroup)).GetComponent<Image>();
            tip.rectTransform.SetParent(m_BarRoot, false);
            tip.rectTransform.anchorMin = tip.rectTransform.anchorMax = new Vector2(0.5f, 0f);
            tip.rectTransform.pivot = new Vector2(0.5f, 0f);
            tip.rectTransform.anchoredPosition = new Vector2(0f, BoxSize + 18f);
            tip.color = new Color(9f / 255f, 13f / 255f, 22f / 255f, 0.8f);
            tip.raycastTarget = false;
            var tipRow = tip.gameObject.AddComponent<HorizontalLayoutGroup>();
            tipRow.padding = new RectOffset(12, 12, 3, 3);
            tipRow.childControlWidth = tipRow.childControlHeight = true;
            var tipFit = tip.gameObject.AddComponent<ContentSizeFitter>();
            tipFit.horizontalFit = tipFit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            m_Tip = global::Hud.HudUi.Text("Text", tip.rectTransform, font, 21, Color.white, TextAnchor.MiddleCenter);
            m_TipGroup = tip.GetComponent<CanvasGroup>();
            m_TipGroup.alpha = 0f;
            m_TipGroup.blocksRaycasts = false;

            RefreshBoxes();
        }

        private void RefreshBoxes()
        {
            for (int slot = 0; slot < SlotCount; slot++)
            {
                if (m_Boxes[slot] == null)
                {
                    continue;
                }

                bool active = slot == m_Slots.Active;
                RectTransform box = m_Boxes[slot].rectTransform;
                m_Boxes[slot].color = active ? ActiveBoxColor : BoxColor;
                box.localScale = Vector3.one * (active ? 1.08f : 1f);
                box.anchoredPosition = new Vector2(box.anchoredPosition.x, active ? ActiveLift : 0f);
                if (m_Frames[slot] != null)
                {
                    m_Frames[slot].color = active ? ActiveFrameColor : FrameColor;
                }

                if (m_Numbers[slot] != null)
                {
                    m_Numbers[slot].color = active ? new Color(0.07f, 0.07f, 0.07f, 1f) : NumberColor;
                }
            }
        }

        private void RefreshIcon(int slot)
        {
            RectTransform holder = slot >= 0 && slot < SlotCount ? m_IconHolders[slot] : null;
            if (holder == null)
            {
                return;
            }

            for (int i = holder.childCount - 1; i >= 0; i--)
            {
                Destroy(holder.GetChild(i).gameObject);
            }

            m_Slots[slot]?.BuildIcon(holder);
        }

        #endregion
    }
}
