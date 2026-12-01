using System;
using System.Collections.Generic;
using Hud;
using PoliticalShift.Characters;
using PoliticalShift.Hud;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace PoliticalShift.Menus
{
    /**
     * The character editor (#3666): after "New Campaign", before the first day. One row per
     * PlayerFeature - left / right (arrow keys, A / D, d-pad, stick) or the < > on the row change
     * it, a click on the row goes on to the next option - beside a turning preview (drag it, or
     * Q / E and the right stick, to turn it by hand). "Random" (R, gamepad Y) rolls a whole new
     * character, "Start campaign" starts it; Back / Esc goes back to the menu. The character
     * is kept for the whole campaign (GameManager.Character, in the savegame); the costumes at
     * the mirror only change its clothes and headwear.
     */
    public class MenuCharacterPage : MonoBehaviour
    {
        private const float RowHeight = 42f;
        private const float RowSpacing = 4f;
        private const float StickRepeat = 0.28f;

        private readonly List<MenuRow> m_Rows = new();
        private readonly List<MenuText> m_Details = new();
        private CharacterPartCatalog m_Catalog;
        private CharacterPreview m_Preview;
        private PlayerCharacter m_Character;
        private float m_StickHeld;
        private int m_StickDirection;

        public Button Back { get; private set; }

        public Button Random { get; private set; }

        public Button StartButton { get; private set; }

        public CanvasGroup Group { get; private set; }

        /// <summary>The first row, selected when the page opens.</summary>
        public GameObject FirstRow => m_Rows.Count > 0 ? m_Rows[0].gameObject : StartButton.gameObject;

        /// <summary>The character as it is built now.</summary>
        public PlayerCharacter Character => m_Character;

        /// <summary>"Start campaign" was pressed.</summary>
        public event Action Started;

        public static MenuCharacterPage Build(Transform parent, CharacterPartCatalog catalog)
        {
            RectTransform page = MenuPage.Create("Character", parent, out CanvasGroup group);
            var editor = page.gameObject.AddComponent<MenuCharacterPage>();
            editor.Group = group;
            editor.m_Catalog = catalog;
            MenuPage.Title(page, "CharacterTitle");

            RectTransform body = MenuPage.Body(page, "Body");

            // The rows, left.
            VerticalLayoutGroup column = HudUi.Column("Features", body, RowSpacing);
            var columnRect = (RectTransform)column.transform;
            columnRect.anchorMin = columnRect.anchorMax = columnRect.pivot = new Vector2(0f, 1f);
            columnRect.anchoredPosition = Vector2.zero;
            columnRect.sizeDelta = new Vector2(780f, 0f);
            column.childForceExpandWidth = true;
            foreach (PlayerFeature feature in Enum.GetValues(typeof(PlayerFeature)))
                editor.AddRow(column.transform, feature);

            // The preview, right of the rows.
            RawImage picture = new GameObject("Preview", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            picture.transform.SetParent(body, false);
            HudUi.Place(picture.rectTransform, new Vector2(0.5f, 1f), new Vector2(120f, 0f), new Vector2(392f, 588f));
            MenuLook.Frame("Frame", picture.rectTransform, MenuLook.Border, 2f);
            picture.gameObject.AddComponent<PreviewDrag>().Dragged = dx => editor.m_Preview?.Turn(-dx * 0.5f);

            // Random and start, right of the preview; a hint under them.
            RectTransform side = HudUi.Rect("Actions", body);
            HudUi.Place(side, new Vector2(1f, 1f), Vector2.zero, new Vector2(470f, 588f));
            editor.Random = MenuLook.CardButton(side, "Random", "CharacterRandom", HudColors.Paper, HudColors.Ink, "R", out _);
            HudUi.Place((RectTransform)editor.Random.transform, new Vector2(0.5f, 1f), Vector2.zero, new Vector2(470f, 86f));
            editor.StartButton = MenuLook.CardButton(side, "Start", "CharacterStart", HudColors.Red, HudColors.White, null, out _);
            HudUi.Place((RectTransform)editor.StartButton.transform, new Vector2(0.5f, 1f), new Vector2(0f, -106f), new Vector2(470f, 86f));
            Text hint = MenuLook.Paragraph("Hint", side, MenuLook.Body, 24, MenuLook.TextSoft, 1.05f);
            HudUi.Place(hint.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -222f), new Vector2(470f, 360f));
            MenuText.Bind(hint, "CharacterHint");

            editor.Back = MenuPage.Back(page, "BackButtonText");

            editor.Random.onClick.AddListener(editor.Randomize);
            editor.StartButton.onClick.AddListener(() => editor.Started?.Invoke());
            editor.LinkAll();

            editor.m_Preview = CharacterPreview.Create(catalog, 392, 588);
            picture.texture = editor.m_Preview.Texture;
            return editor;
        }

        /// <summary>Opens the page with a new random character.</summary>
        public void Open()
        {
            m_Character = PlayerCharacter.Random(UnityEngine.Random.Range(1, int.MaxValue), m_Catalog);
            m_Preview?.SetRendering(true);
            Refresh();
        }

        /// <summary>The page goes away: the preview stops rendering.</summary>
        public void Close()
        {
            m_Preview?.SetRendering(false);
        }

        /// <summary>A whole new character.</summary>
        public void Randomize()
        {
            m_Character = PlayerCharacter.Random(UnityEngine.Random.Range(1, int.MaxValue), m_Catalog);
            Refresh();
        }

        /// <summary>The next (1) or previous (-1) option of <paramref name="feature"/>.</summary>
        public void Step(PlayerFeature feature, int direction)
        {
            if (m_Character == null)
                return;

            m_Character.Step(feature, direction, m_Catalog);
            Refresh();
        }

        private void AddRow(Transform parent, PlayerFeature feature)
        {
            MenuRow row = MenuRow.Create(feature.ToString(), parent, RowHeight, 28);
            MenuText.Bind(row.Label, "Character" + feature, MenuText.Upper);
            row.Button.onClick.AddListener(() => Step(feature, 1));

            // < value >: the arrows are buttons of their own for the mouse; the value sits between them.
            RectTransform detail = row.Detail.rectTransform;
            detail.offsetMax = new Vector2(-64f, 0f);
            row.Detail.alignment = TextAnchor.MiddleRight;
            row.Detail.fontSize = 24;
            m_Details.Add(MenuText.Bind(row.Detail, "CharacterNone", value => DetailText(feature, value)));
            Arrow(row, "Prev", "<", -150f, () => Step(feature, -1));
            Arrow(row, "Next", ">", -16f, () => Step(feature, 1));
            m_Rows.Add(row);
        }

        private static void Arrow(MenuRow row, string name, string sign, float x, Action onClick)
        {
            Text text = MenuLook.Chip(name, row.transform, MenuLook.Heavy, 22, HudColors.Paper, MenuLook.LockChip, 10, 2);
            text.text = sign;
            var box = (RectTransform)text.transform.parent;
            box.anchorMin = box.anchorMax = box.pivot = new Vector2(1f, 0.5f);
            box.anchoredPosition = new Vector2(x, 0f);
            Image back = box.GetComponent<Image>();
            if (back != null)
                back.raycastTarget = true;
            var button = box.gameObject.AddComponent<Button>();
            button.targetGraphic = back;
            Navigation none = button.navigation;
            none.mode = Navigation.Mode.None;
            button.navigation = none;
            button.onClick.AddListener(() => onClick());
        }

        /// <summary>"3 / 9", or "NONE" for no glasses and no hat.</summary>
        private string DetailText(PlayerFeature feature, string none)
        {
            if (m_Character == null || m_Catalog == null)
                return string.Empty;

            int choice = m_Character.Choice(feature, m_Catalog);
            int count = PlayerCharacter.OptionCount(m_Catalog, feature);
            if ((feature == PlayerFeature.Glasses || feature == PlayerFeature.Hat) && choice == 0)
                return MenuText.Upper(none);
            if (feature == PlayerFeature.Glasses || feature == PlayerFeature.Hat)
                return $"{choice} / {count - 1}";
            return $"{choice + 1} / {count}";
        }

        private void Refresh()
        {
            foreach (MenuText detail in m_Details)
                detail.Refresh();
            if (m_Character != null && m_Preview != null)
                m_Preview.Show(m_Character.Build(m_Catalog));
        }

        /// <summary>Up and down through the rows, then random, start and back - and around.</summary>
        private void LinkAll()
        {
            var chain = new List<Selectable>();
            foreach (MenuRow row in m_Rows)
                chain.Add(row.Button);
            chain.Add(Random);
            chain.Add(StartButton);
            chain.Add(Back);
            for (int i = 0; i < chain.Count; i++)
            {
                Navigation nav = chain[i].navigation;
                nav.mode = Navigation.Mode.Explicit;
                nav.selectOnUp = chain[(i - 1 + chain.Count) % chain.Count];
                nav.selectOnDown = chain[(i + 1) % chain.Count];
                nav.selectOnLeft = null;
                nav.selectOnRight = null;
                chain[i].navigation = nav;
            }
        }

        private void Update()
        {
            if (m_Character == null || Group == null || !Group.interactable)
                return;

            Keyboard keyboard = Keyboard.current;
            Gamepad pad = Gamepad.current;

            if (keyboard != null && keyboard.rKey.wasPressedThisFrame || pad != null && pad.buttonNorth.wasPressedThisFrame)
                Randomize();

            float turn = 0f;
            if (keyboard != null && keyboard.qKey.isPressed)
                turn -= 1f;
            if (keyboard != null && keyboard.eKey.isPressed)
                turn += 1f;
            if (pad != null)
                turn += pad.rightStick.ReadValue().x;
            if (Mathf.Abs(turn) > 0.2f)
                m_Preview?.Turn(turn * 120f * Time.unscaledDeltaTime);

            int row = SelectedRow();
            if (row < 0)
            {
                m_StickDirection = 0;
                return;
            }

            int step = 0;
            if (keyboard != null && (keyboard.leftArrowKey.wasPressedThisFrame || keyboard.aKey.wasPressedThisFrame))
                step = -1;
            else if (keyboard != null && (keyboard.rightArrowKey.wasPressedThisFrame || keyboard.dKey.wasPressedThisFrame))
                step = 1;
            else if (pad != null && pad.dpad.left.wasPressedThisFrame)
                step = -1;
            else if (pad != null && pad.dpad.right.wasPressedThisFrame)
                step = 1;
            else if (pad != null)
                step = StickStep(pad.leftStick.ReadValue().x);

            if (step != 0)
                Step((PlayerFeature)row, step);
        }

        /// <summary>The left stick held sideways: one step at once, then one every StickRepeat seconds.</summary>
        private int StickStep(float x)
        {
            int direction = x > 0.6f ? 1 : x < -0.6f ? -1 : 0;
            if (direction == 0 || direction != m_StickDirection)
            {
                m_StickDirection = direction;
                m_StickHeld = 0f;
                return direction;
            }

            m_StickHeld += Time.unscaledDeltaTime;
            if (m_StickHeld < StickRepeat)
                return 0;

            m_StickHeld = 0f;
            return direction;
        }

        private int SelectedRow()
        {
            GameObject selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            for (int i = 0; i < m_Rows.Count; i++)
            {
                if (m_Rows[i].gameObject == selected)
                    return i;
            }

            return -1;
        }

        private void OnDestroy()
        {
            if (m_Preview != null)
                Destroy(m_Preview.gameObject);
        }
    }
}
