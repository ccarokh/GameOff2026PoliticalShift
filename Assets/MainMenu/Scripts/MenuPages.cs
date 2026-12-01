using System.Collections.Generic;
using Hud;
using PoliticalShift.Hud;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace PoliticalShift.Menus
{
    /**
     * The frame of a full page of the main menu (#3629): a title at the top, the content in
     * between, a yellow "Back [Esc]" over the whole width at the bottom. The back button is
     * the only thing that can be selected on a page of text, so up and down are free to
     * scroll it.
     */
    public static class MenuPage
    {
        public const float BackHeight = 76f;

        /// <summary>A page over the area between the channel's header and its ticker.</summary>
        public static RectTransform Create(string name, Transform parent, out CanvasGroup group)
        {
            RectTransform page = HudUi.Rect(name, parent);
            page.anchorMin = new Vector2(0f, 0f);
            page.anchorMax = new Vector2(1f, 1f);
            page.pivot = new Vector2(0.5f, 0.5f);
            page.offsetMin = new Vector2(72f, 78f);
            page.offsetMax = new Vector2(-72f, -124f);
            group = page.gameObject.AddComponent<CanvasGroup>();
            return page;
        }

        /// <summary>The big title in the page's top left corner.</summary>
        public static Text Title(RectTransform page, string key)
        {
            Text title = MenuLook.Text("Title", page, MenuLook.Heavy, 64, HudColors.White);
            HudUi.Place(title.rectTransform, new Vector2(0f, 1f), Vector2.zero, new Vector2(900f, 76f));
            MenuText.Bind(title, key, MenuText.Upper);
            return title;
        }

        /// <summary>The area between title and back button.</summary>
        public static RectTransform Body(RectTransform page, string name)
        {
            RectTransform body = HudUi.Rect(name, page);
            body.anchorMin = new Vector2(0f, 0f);
            body.anchorMax = new Vector2(1f, 1f);
            body.offsetMin = new Vector2(0f, BackHeight + 24f);
            body.offsetMax = new Vector2(0f, -100f);
            return body;
        }

        /// <summary>"BACK [ESC]" over the page's whole width.</summary>
        public static Button Back(RectTransform page, string key)
        {
            Image back = HudUi.Image("Back", page, HudColors.Yellow);
            back.raycastTarget = true;
            RectTransform rect = back.rectTransform;
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(1f, 0f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.sizeDelta = new Vector2(0f, BackHeight);
            rect.anchoredPosition = Vector2.zero;

            var button = back.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.ColorTint;
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = Color.white;
            colors.selectedColor = Color.white;
            colors.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
            button.colors = colors;
            button.targetGraphic = back;
            Navigation none = button.navigation;
            none.mode = Navigation.Mode.None;
            button.navigation = none;

            HorizontalLayoutGroup content = HudUi.Row("Content", rect, 16f, null, null, true, TextAnchor.MiddleCenter);
            content.childForceExpandHeight = false;
            var contentRect = (RectTransform)content.transform;
            contentRect.anchorMin = contentRect.anchorMax = contentRect.pivot = new Vector2(0.5f, 0.5f);
            contentRect.anchoredPosition = Vector2.zero;
            Text label = MenuLook.Text("Label", content.transform, MenuLook.Heavy, 38, HudColors.Ink, TextAnchor.MiddleCenter);
            MenuText.Bind(label, key, MenuText.Upper);
            Text esc = MenuLook.Chip("Esc", content.transform, MenuLook.Heavy, 20, HudColors.Yellow, HudColors.Ink, 10, 3);
            esc.text = "ESC";

            Image frame = MenuLook.Frame("Focus", rect, HudColors.Ink, 6f);
            MenuFocus.Add(button, frame);
            return button;
        }

        /// <summary>Up / down from keyboard and gamepad: -1 .. 1 (up positive).</summary>
        public static float ScrollInput()
        {
            float value = 0f;
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.upArrowKey.isPressed || keyboard.wKey.isPressed || keyboard.pageUpKey.isPressed)
                {
                    value += 1f;
                }

                if (keyboard.downArrowKey.isPressed || keyboard.sKey.isPressed || keyboard.pageDownKey.isPressed)
                {
                    value -= 1f;
                }
            }

            Gamepad pad = Gamepad.current;
            if (pad != null)
            {
                float stick = pad.leftStick.ReadValue().y + pad.rightStick.ReadValue().y;
                if (pad.dpad.up.isPressed)
                {
                    stick += 1f;
                }

                if (pad.dpad.down.isPressed)
                {
                    stick -= 1f;
                }

                if (Mathf.Abs(stick) > 0.25f)
                {
                    value += stick;
                }
            }

            return Mathf.Clamp(value, -1f, 1f);
        }
    }

    /**
     * The credits (#3615): who made the game and everything in it that we did not make
     * ourselves - the music with the attribution its licence asks for on an easy-to-find
     * credits screen, models, animations, fonts - and at the end the licence texts the fonts
     * (SIL OFL 1.1) and the soundfont of some sounds (MIT) ask to go along (#3645). Derived
     * from CREDITS.md; its texts are in the "Menu" table, the licence lines stay English in
     * both languages.
     */
    public class MenuCreditsPage : MonoBehaviour
    {
        private const float ScrollSpeed = 900f;

        /// <summary>The height of a line of the body text (26 px, line spacing 1.05) on the canvas.</summary>
        public const float BodyLine = 26f * 1.05f * 1.15f;

        /// <summary>Lines one notch of the mouse wheel moves the credits (#3681): readable, not a jump.</summary>
        public const float LinesPerNotch = 2.5f;

        /// <summary>The sections: a heading key and its lines; the music is set on paper.</summary>
        private static readonly (string head, string[] lines, bool paper)[] s_Sections =
        {
            ("CreditsTeamHead", new[] { "CreditsTeam01", "CreditsTeam02", "CreditsTeam03" }, false),
            ("CreditsMusicHead", new[] { "CreditsMusic01", "CreditsMusic02", "CreditsMusic03", "CreditsMusic04" }, true),
            ("CreditsModelsHead", new[] { "CreditsModels01", "CreditsModels02" }, false),
            ("CreditsAnimationsHead", new[] { "CreditsAnimations01", "CreditsAnimations02", "CreditsAnimations03" }, false),
            ("CreditsFontsHead", new[] { "CreditsFonts01", "CreditsFonts02", "CreditsFonts03", "CreditsFonts04", "CreditsFonts05" }, false),
            ("CreditsArtHead", new[] { "CreditsArt01" }, false),
            ("CreditsSoundsHead", new[] { "CreditsSounds01", "CreditsSounds02" }, false),
            ("CreditsToolsHead", new[] { "CreditsTools01", "CreditsTools02" }, false),
            // The licence texts the fonts and the soundfont ask to go along (#3645).
            ("CreditsLicencesHead", new[] { "CreditsLicences01", "CreditsLicences02", "CreditsLicences03", "CreditsLicences04" }, false),
        };

        private ScrollRect m_Scroll;
        private RectTransform m_Content;

        public Button Back { get; private set; }

        public CanvasGroup Group { get; private set; }

        public static MenuCreditsPage Build(Transform parent)
        {
            RectTransform page = MenuPage.Create("Credits", parent, out CanvasGroup group);
            var credits = page.gameObject.AddComponent<MenuCreditsPage>();
            credits.Group = group;
            MenuPage.Title(page, "CreditsTitle");

            RectTransform body = MenuPage.Body(page, "Body");
            Image panel = HudUi.Image("Panel", body, MenuLook.Row);
            HudUi.Fill(panel.rectTransform);
            panel.raycastTarget = true;

            RectTransform viewport = HudUi.Rect("Viewport", panel.rectTransform);
            HudUi.Fill(viewport).offsetMax = new Vector2(-34f, 0f);
            viewport.gameObject.AddComponent<RectMask2D>();

            VerticalLayoutGroup content = HudUi.Column("Content", viewport, 14f, new RectOffset(44, 44, 36, 44));
            content.childForceExpandWidth = true;
            credits.m_Content = (RectTransform)content.transform;
            credits.m_Content.anchorMin = new Vector2(0f, 1f);
            credits.m_Content.anchorMax = new Vector2(1f, 1f);
            credits.m_Content.pivot = new Vector2(0.5f, 1f);
            credits.m_Content.sizeDelta = Vector2.zero;
            credits.m_Content.anchoredPosition = Vector2.zero;

            Text intro = MenuLook.Paragraph("Intro", content.transform, MenuLook.Body, 30, HudColors.Paper, 1.05f);
            MenuText.Bind(intro, "CreditsIntro");

            foreach (var (head, lines, paper) in s_Sections)
            {
                Spacer(content.transform, 14f);
                Text heading = MenuLook.Text(head, content.transform, MenuLook.Heavy, 24, HudColors.Amber);
                MenuText.Bind(heading, head, MenuText.Upper);
                foreach (string line in lines)
                {
                    if (paper)
                    {
                        Text text = HudUi.Block(line, content.transform, MenuLook.Body, 28, HudColors.Ink, HudColors.Paper, 22, 16);
                        text.lineSpacing = 1.05f;
                        MenuText.Bind(text, line);
                    }
                    else
                    {
                        Text text = MenuLook.Paragraph(line, content.transform, MenuLook.Body, 26, MenuLook.TextSoft, 1.05f);
                        MenuText.Bind(text, line);
                    }
                }
            }

            // The bar at the right: there is more below.
            Image track = HudUi.Image("Track", panel.rectTransform, MenuLook.Border);
            RectTransform trackRect = track.rectTransform;
            trackRect.anchorMin = new Vector2(1f, 0f);
            trackRect.anchorMax = new Vector2(1f, 1f);
            trackRect.pivot = new Vector2(1f, 0.5f);
            trackRect.sizeDelta = new Vector2(8f, -48f);
            trackRect.anchoredPosition = new Vector2(-14f, 0f);
            track.raycastTarget = true;
            Image handle = HudUi.Image("Handle", trackRect, HudColors.Yellow);
            handle.raycastTarget = true;
            HudUi.Fill(handle.rectTransform);
            var bar = track.gameObject.AddComponent<Scrollbar>();
            bar.direction = Scrollbar.Direction.BottomToTop;
            bar.handleRect = handle.rectTransform;
            bar.targetGraphic = handle;
            Navigation none = bar.navigation;
            none.mode = Navigation.Mode.None;
            bar.navigation = none;

            credits.m_Scroll = panel.gameObject.AddComponent<ScrollRect>();
            credits.m_Scroll.viewport = viewport;
            credits.m_Scroll.content = credits.m_Content;
            credits.m_Scroll.horizontal = false;
            credits.m_Scroll.vertical = true;
            credits.m_Scroll.movementType = ScrollRect.MovementType.Clamped;
            // The wheel by notches of a few lines (#3681), the same in the browser as on the desktop.
            panel.gameObject.AddComponent<global::Hud.WheelScroll>().Step = LinesPerNotch * BodyLine;
            credits.m_Scroll.verticalScrollbar = bar;
            credits.m_Scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHideAndExpandViewport;

            credits.Back = MenuPage.Back(page, "BackButtonText");
            return credits;
        }

        /// <summary>Back to the top - every visit starts at the beginning.</summary>
        public void Rewind()
        {
            Canvas.ForceUpdateCanvases();
            m_Scroll.verticalNormalizedPosition = 1f;
            m_Scroll.velocity = Vector2.zero;
        }

        private void Update()
        {
            if (Group == null || !Group.interactable)
            {
                return;
            }

            float input = MenuPage.ScrollInput();
            if (Mathf.Abs(input) < 0.01f)
            {
                return;
            }

            float overflow = m_Content.rect.height - m_Scroll.viewport.rect.height;
            if (overflow <= 0f)
            {
                return;
            }

            float step = input * ScrollSpeed * Time.unscaledDeltaTime / overflow;
            m_Scroll.verticalNormalizedPosition = Mathf.Clamp01(m_Scroll.verticalNormalizedPosition + step);
        }

        private static void Spacer(Transform parent, float height)
        {
            RectTransform spacer = HudUi.Rect("Spacer", parent);
            spacer.gameObject.AddComponent<LayoutElement>().preferredHeight = height;
        }
    }

    /**
     * The controls (#3623 in the main menu, concept "Steuerung"): every key the game reads in
     * two columns - on the move, booth and counting table - as key caps, switchable between
     * keyboard and gamepad. The same entries of the "Menu" table as the pause menu's page.
     */
    public class MenuControlsPage : MonoBehaviour
    {
        /// <summary>Rows of the "on the move" column; the rest is booth and counting table.</summary>
        private const int MoveRows = 14;

        private readonly List<(MenuText keys, Text cap)> m_Caps = new();
        private Button m_KeyboardTab;
        private Button m_PadTab;
        private Image m_KeyboardBack;
        private Image m_PadBack;
        private Text m_KeyboardLabel;
        private Text m_PadLabel;
        private bool m_Gamepad;

        public Button Back { get; private set; }

        public CanvasGroup Group { get; private set; }

        public static MenuControlsPage Build(Transform parent, int rows)
        {
            RectTransform page = MenuPage.Create("Controls", parent, out CanvasGroup group);
            var controls = page.gameObject.AddComponent<MenuControlsPage>();
            controls.Group = group;
            MenuPage.Title(page, "ControlsTitle");

            // Keyboard or gamepad, top right.
            HorizontalLayoutGroup tabs = HudUi.Row("Device", page, 6f, null, null, true, TextAnchor.MiddleRight);
            tabs.childForceExpandHeight = true;
            HudUi.Place((RectTransform)tabs.transform, new Vector2(1f, 1f), new Vector2(0f, -10f), new Vector2(0f, 56f));
            controls.m_KeyboardTab = Tab(tabs.transform, "ControlsKeyboardTab", out controls.m_KeyboardBack, out controls.m_KeyboardLabel);
            controls.m_PadTab = Tab(tabs.transform, "ControlsGamepadTab", out controls.m_PadBack, out controls.m_PadLabel);
            controls.m_KeyboardTab.onClick.AddListener(() => controls.SetGamepad(false));
            controls.m_PadTab.onClick.AddListener(() => controls.SetGamepad(true));

            RectTransform body = MenuPage.Body(page, "Body");
            RectTransform left = Column("Move", body, 0f, 0.5f, -20f);
            RectTransform right = Column("Desk", body, 0.5f, 1f, 20f);

            Section(left, "ControlsSection01");
            Section(right, "ControlsSection02");
            for (int row = 1; row <= rows; row++)
            {
                controls.Line(row <= MoveRows ? left : right, row);
            }

            RectTransform note = HudUi.Rect("Spacer", right);
            note.gameObject.AddComponent<LayoutElement>().preferredHeight = 18f;
            HorizontalLayoutGroup card = HudUi.Row("Note", right, 16f, new RectOffset(20, 22, 16, 16), HudColors.Paper, false, TextAnchor.UpperLeft);
            card.childForceExpandHeight = false;
            Text mark = MenuLook.Chip("Mark", card.transform, MenuLook.Heavy, 26, HudColors.White, HudColors.Ink, 14, 2);
            mark.text = "i";
            Text noteText = MenuLook.Paragraph("Text", card.transform, MenuLook.Body, 26, HudColors.Ink, 1.05f);
            MenuText.Bind(noteText, "ControlsNote");

            controls.Back = MenuPage.Back(page, "BackButtonText");

            // Back is where the page starts; up reaches the device tabs.
            controls.Link(controls.m_KeyboardTab, null, controls.m_PadTab, controls.Back);
            controls.Link(controls.m_PadTab, controls.m_KeyboardTab, null, controls.Back);
            Navigation back = controls.Back.navigation;
            back.mode = Navigation.Mode.Explicit;
            back.selectOnUp = controls.m_KeyboardTab;
            controls.Back.navigation = back;

            controls.SetGamepad(false);
            return controls;
        }

        /// <summary>Opens on the device that was used last.</summary>
        public void ShowDeviceInUse()
        {
            Gamepad pad = Gamepad.current;
            Keyboard keyboard = Keyboard.current;
            bool gamepad = pad != null && (keyboard == null || pad.lastUpdateTime > keyboard.lastUpdateTime + 0.01);
            SetGamepad(gamepad);
        }

        private void SetGamepad(bool gamepad)
        {
            m_Gamepad = gamepad;
            m_KeyboardBack.color = gamepad ? MenuLook.Row : HudColors.Yellow;
            m_KeyboardLabel.color = gamepad ? HudColors.Paper : HudColors.Ink;
            m_PadBack.color = gamepad ? HudColors.Yellow : MenuLook.Row;
            m_PadLabel.color = gamepad ? HudColors.Ink : HudColors.Paper;
            foreach (var (keys, _) in m_Caps)
            {
                keys.Refresh();
            }
        }

        private void Line(RectTransform column, int row)
        {
            string id = row.ToString("00");
            HorizontalLayoutGroup line = HudUi.Row("Row " + id, column, 16f, null, null, false, TextAnchor.MiddleLeft);
            line.childForceExpandHeight = false;
            line.gameObject.AddComponent<LayoutElement>().preferredHeight = 44f;

            RectTransform cell = HudUi.Rect("Keys", line.transform);
            var cellSize = cell.gameObject.AddComponent<LayoutElement>();
            cellSize.preferredWidth = cellSize.minWidth = 330f;
            cellSize.preferredHeight = 44f;
            HorizontalLayoutGroup capRow = HudUi.Row("Cap", cell, 0f, null, null, true, TextAnchor.MiddleLeft);
            HudUi.Place((RectTransform)capRow.transform, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(0f, 36f));
            capRow.childForceExpandHeight = true;
            Text cap = MenuLook.Keycap(capRow.transform, 22, 36f);

            // One binding per row for both devices: the gamepad's text replaces the keys' when switched.
            Text hidden = MenuLook.Text("Pad", cell, MenuLook.Body, 10, Color.clear);
            hidden.enabled = false;
            MenuText keys = null;
            MenuText pad = MenuText.Bind(hidden, "ControlsPad" + id, value =>
            {
                if (keys != null)
                {
                    keys.Refresh();
                }

                return value;
            });
            keys = MenuText.Bind(cap, "ControlsKeys" + id, value => m_Gamepad ? Dash(pad.Value) : value);
            m_Caps.Add((keys, cap));

            Text action = MenuLook.Text("Action", line.transform, MenuLook.Body, 26, HudColors.Paper);
            action.horizontalOverflow = HorizontalWrapMode.Wrap;
            action.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            MenuText.Bind(action, "ControlsAction" + id);
        }

        private static string Dash(string value)
        {
            return string.IsNullOrEmpty(value) ? "–" : value;
        }

        private static RectTransform Column(string name, RectTransform body, float from, float to, float inset)
        {
            RectTransform column = HudUi.Rect(name, body);
            column.anchorMin = new Vector2(from, 1f);
            column.anchorMax = new Vector2(to, 1f);
            column.pivot = new Vector2(0.5f, 1f);
            column.offsetMin = new Vector2(inset > 0f ? inset : 0f, 0f);
            column.offsetMax = new Vector2(inset < 0f ? inset : 0f, 0f);
            VerticalLayoutGroup layout = column.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 2f;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            var fitter = column.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            return column;
        }

        private static void Section(RectTransform column, string key)
        {
            HorizontalLayoutGroup holder = HudUi.Row("Section", column, 0f, new RectOffset(0, 0, 0, 8), null, false, TextAnchor.MiddleLeft);
            holder.childForceExpandHeight = false;
            Text chip = MenuLook.Chip(key, holder.transform, MenuLook.Heavy, 22, HudColors.Ink, HudColors.Amber, 14, 4);
            MenuText.Bind(chip, key, MenuText.Upper);
        }

        private static Button Tab(Transform parent, string key, out Image back, out Text label)
        {
            HorizontalLayoutGroup row = HudUi.Row(key, parent, 0f, new RectOffset(24, 24, 0, 0), MenuLook.Row, true, TextAnchor.MiddleCenter);
            back = row.GetComponent<Image>();
            back.raycastTarget = true;
            label = MenuLook.Text("Label", row.transform, MenuLook.Heavy, 26, HudColors.Paper, TextAnchor.MiddleCenter);
            MenuText.Bind(label, key, MenuText.Upper);
            var button = row.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.targetGraphic = back;
            Image frame = MenuLook.Frame("Focus", (RectTransform)row.transform, HudColors.Paper, 3f);
            MenuFocus.Add(button, frame);
            return button;
        }

        private void Link(Button button, Selectable left, Selectable right, Selectable down)
        {
            Navigation nav = button.navigation;
            nav.mode = Navigation.Mode.Explicit;
            nav.selectOnLeft = left;
            nav.selectOnRight = right;
            nav.selectOnDown = down;
            nav.selectOnUp = null;
            button.navigation = nav;
        }
    }
}
