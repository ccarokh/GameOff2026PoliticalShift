using Hud;
using PoliticalShift.Hud;
using PoliticalShift.Menus;
using Settings;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/**
 * The pause menu in the CTV 24 look (#3674, concept #3629 "Pause"): Resume, Settings,
 * Controls, then Restart day, Main Menu and Close Game - the three that throw the running
 * day away say "asks first" and put a paper card with the question up before they do it.
 * Lives on the root of the PauseMenu prefab (a screen-space overlay canvas); the
 * GameManager spawns one instance into every level.
 *
 * The menu holds no state of its own and reads no input: the pause button arrives
 * through GameManager.PauseRequested (which comes from the player, so it stays
 * silent in a mini game), and the panel simply follows GameManager.PauseChanged -
 * so anything else that pauses the game brings the menu up as well.
 *
 * Everything but the settings window is built here at start from the menu's building blocks
 * (MenuLook, MenuRow, the main menu's controls page), so pause and main menu look and work
 * alike for mouse, keyboard and gamepad. None of it may be touched by the name-based
 * localization of the settings (it would write "KeyNotFound(name)"), so every text built here
 * is on its ignore list:
 * - the header: channel logo, the game time and "the clock is stopped";
 * - the kicker "PAUSE · election · DAY n" and the title "BE RIGHT BACK";
 * - the rows, Resume selected;
 * - the question (#3623): what is lost, "Cancel" selected, Esc / B answers it with "Cancel";
 * - the controls (#3623): the same page as in the main menu.
 * Not built (concept parts left out for the jam): the score card - the HUD's score bug
 * shows the same numbers -, the "your next step" card and the advert ticker.
 *
 * The settings window is the shared prefab (SettingsMenuController); its texts come from the
 * "Menu" table by the names of its objects (LocalizeTextChildren on this root). Everything
 * built here binds its keys itself (MenuText) or is set from code.
 */
public class PauseMenuController : MonoBehaviour
{
    /// <summary>The rows of the controls page, as keys of the "Menu" table (ControlsKeysNN, ControlsActionNN, ControlsPadNN).</summary>
    public const int ControlRows = 19;

    private const float Margin = 72f;
    private const float ColumnWidth = 840f;

    /// <summary>
    /// The dim over the running picture. The concept's 84 % is blended in sRGB (CSS); the game
    /// blends in linear space, where 84 % leaves the mid-tones about twice as bright - 92 % here
    /// looks like the concept.
    /// </summary>
    private static readonly Color Dim = new(10f / 255f, 15f / 255f, 26f / 255f, 0.92f);

    /// <summary>Everything that is visible - switched with the pause state.</summary>
    [SerializeField]
    private GameObject m_Panel;

    [SerializeField]
    private SettingsMenuController m_SettingsMenu;

    /// <summary>
    /// The prefab brings its own event system because a level usually has none.
    /// Removed again if the scene turns out to have one.
    /// </summary>
    [SerializeField]
    private EventSystem m_EventSystem;

    private GameManager m_GameManager;
    private LocalizeTextChildren m_Localize;

    // --- The menu: header, kicker, title and rows.
    private RectTransform m_Header;
    private RectTransform m_Menu;
    private Text m_Clock;
    private MenuText m_Kicker;
    private MenuRow m_Resume;
    private MenuRow m_Settings;
    private MenuRow m_Controls;
    private MenuRow m_Restart;
    private MenuRow m_MainMenu;
    private MenuRow m_Quit;

    // --- The question (#3623).
    private GameObject m_ConfirmPanel;
    private Text m_QuestionLabel;
    private Button m_ConfirmButton;
    private Text m_ConfirmLabel;
    private Player.PointerLockButton m_ConfirmLock;
    private Button m_CancelButton;
    private MenuRow m_AskedFrom;
    private string m_QuestionKey;
    private System.Action m_OnConfirm;

    // --- The controls (#3623).
    private MenuControlsPage m_ControlsPage;

    #region Unity Event Functions

    private void Awake()
    {
        // Two event systems in one scene fight over the input.
        if (m_EventSystem != null && EventSystem.current != null && EventSystem.current != m_EventSystem)
        {
            Destroy(m_EventSystem.gameObject);
        }

        // The fonts of the HUD; the main menu may have set them already.
        if (MenuLook.Heavy == null)
        {
            GameManager manager = GameManager.Instance;
            MenuLook.Init(manager != null ? manager.HudSettings : null);
        }

        m_Localize = GetComponent<LocalizeTextChildren>();
        if (m_Panel.TryGetComponent(out Image dim))
        {
            dim.color = Dim;
        }

        BuildHeader();
        BuildMenu();
        BuildConfirmPanel();
        m_ControlsPage = MenuControlsPage.Build(m_Panel.transform, ControlRows);
        m_ControlsPage.gameObject.SetActive(false);

        // The name-based localization of the settings would write "KeyNotFound(name)" into every
        // text built here - they bind their own keys (MenuText) or are set from code.
        IgnoreForLocalization(m_Header);
        IgnoreForLocalization(m_Menu);
        IgnoreForLocalization(m_ConfirmPanel.transform);
        IgnoreForLocalization(m_ControlsPage.transform);

        // The settings window lies over everything built here.
        m_SettingsMenu.transform.SetAsLastSibling();
    }

    private void OnEnable()
    {
        m_Resume.Button.onClick.AddListener(OnResumeClicked);
        m_Restart.Button.onClick.AddListener(OnRestartClicked);
        m_Settings.Button.onClick.AddListener(OnSettingsClicked);
        m_Controls.Button.onClick.AddListener(OnControlsClicked);
        m_MainMenu.Button.onClick.AddListener(OnMainMenuClicked);
        m_Quit.Button.onClick.AddListener(OnCloseGameClicked);
        m_ControlsPage.Back.onClick.AddListener(CloseControls);
        m_ConfirmButton.onClick.AddListener(OnConfirmed);
        m_CancelButton.onClick.AddListener(CloseQuestion);

        m_SettingsMenu.Closed += OnSettingsClosed;
        if (m_Localize != null)
        {
            m_Localize.LocalizationFinished += RefreshQuestion;
        }

        m_GameManager = GameManager.Instance;
        if (m_GameManager != null)
        {
            m_GameManager.PauseRequested += OnPauseRequested;
            m_GameManager.PauseChanged += OnPauseChanged;
            m_GameManager.StageNameChanged += RefreshHeader;
            OnPauseChanged(m_GameManager.IsPaused);
        }
        else
        {
            Debug.LogError($"{nameof(PauseMenuController)}: no {nameof(GameManager)} in the scene - the pause menu stays closed.", this);
            m_Panel.SetActive(false);
        }
    }

    private void Start()
    {
        // The settings' texts are filled by name when the table arrives (after this Awake).
        // If the table was there already, once more.
        if (m_Localize != null && m_Localize.StringTable != null)
        {
            m_Localize.RunLocalization();
        }
    }

    private void OnDisable()
    {
        m_Resume.Button.onClick.RemoveListener(OnResumeClicked);
        m_Restart.Button.onClick.RemoveListener(OnRestartClicked);
        m_Settings.Button.onClick.RemoveListener(OnSettingsClicked);
        m_Controls.Button.onClick.RemoveListener(OnControlsClicked);
        m_MainMenu.Button.onClick.RemoveListener(OnMainMenuClicked);
        m_Quit.Button.onClick.RemoveListener(OnCloseGameClicked);
        m_ControlsPage.Back.onClick.RemoveListener(CloseControls);
        m_ConfirmButton.onClick.RemoveListener(OnConfirmed);
        m_CancelButton.onClick.RemoveListener(CloseQuestion);

        m_SettingsMenu.Closed -= OnSettingsClosed;
        if (m_Localize != null)
        {
            m_Localize.LocalizationFinished -= RefreshQuestion;
        }

        if (m_GameManager != null)
        {
            m_GameManager.PauseRequested -= OnPauseRequested;
            m_GameManager.PauseChanged -= OnPauseChanged;
            m_GameManager.StageNameChanged -= RefreshHeader;
            m_GameManager = null;
        }
    }

    #endregion

    #region Private Methods

    private void OnPauseRequested()
    {
        // Escape goes back one step: out of the settings, the question or the controls first,
        // out of the pause after.
        if (m_SettingsMenu.IsOpen)
        {
            m_SettingsMenu.Close();
            return;
        }

        if (m_ConfirmPanel.activeSelf)
        {
            CloseQuestion();
            return;
        }

        if (m_ControlsPage.gameObject.activeSelf)
        {
            CloseControls();
            return;
        }

        m_GameManager.TogglePause();
    }

    private void OnPauseChanged(bool paused)
    {
        m_Panel.SetActive(paused);

        // Always come up on the rows, never on a settings panel, a question or the controls left open.
        m_SettingsMenu.gameObject.SetActive(false);
        m_ConfirmPanel.SetActive(false);
        m_ControlsPage.gameObject.SetActive(false);
        m_Menu.gameObject.SetActive(true);

        if (paused)
        {
            RefreshHeader();
            Select(m_Resume.Button);
        }
    }

    /// <summary>The stopped game time and "PAUSE · election · DAY n".</summary>
    private void RefreshHeader()
    {
        GameManager manager = m_GameManager != null ? m_GameManager : GameManager.Instance;
        if (manager == null)
        {
            return;
        }

        m_Clock.text = manager.Clock != null ? manager.Clock.TimeOfDay.ToString() : string.Empty;
        m_Kicker.Refresh();
    }

    private string KickerText(string format)
    {
        GameManager manager = m_GameManager != null ? m_GameManager : GameManager.Instance;
        string stage = manager != null ? manager.StageName : string.Empty;
        int day = manager != null ? Mathf.Max(1, manager.Campaign.Day) : 1;
        return MenuText.Upper(MenuText.Fill(format, stage, day));
    }

    private void OnResumeClicked()
    {
        m_GameManager.ResumeGame();
    }

    private void OnRestartClicked()
    {
        // Restart in the browser captures the mouse with the confirming click (#3527).
        Ask(m_Restart, "PauseRestartQuestion", true, () => m_GameManager.RestartLevel());
    }

    private void OnSettingsClicked()
    {
        m_Menu.gameObject.SetActive(false);
        m_SettingsMenu.Open();
    }

    private void OnMainMenuClicked()
    {
        Ask(m_MainMenu, "PauseMainMenuQuestion", false, () => m_GameManager.ReturnToMainMenu());
    }

    private void OnCloseGameClicked()
    {
        Ask(m_Quit, "PauseQuitQuestion", false, () => m_GameManager.QuitGame());
    }

    private void OnSettingsClosed()
    {
        m_Menu.gameObject.SetActive(true);
        Select(m_Settings.Button);
    }

    /// <summary>
    /// Puts the question up (#3623): <paramref name="questionKey"/> from the "Menu" table, the
    /// confirm button named like the row that asked, "Cancel" selected - the safe answer is the
    /// one a stray Enter or A gives.
    /// </summary>
    private void Ask(MenuRow from, string questionKey, bool locksPointer, System.Action onConfirm)
    {
        m_AskedFrom = from;
        m_QuestionKey = questionKey;
        m_OnConfirm = onConfirm;
        if (m_ConfirmLock != null)
        {
            m_ConfirmLock.enabled = locksPointer;
        }

        RefreshQuestion();
        m_ConfirmPanel.SetActive(true);
        Select(m_CancelButton);
    }

    /// <summary>The question's texts in the player's language (again when the language changes).</summary>
    private void RefreshQuestion()
    {
        if (m_QuestionLabel == null || string.IsNullOrEmpty(m_QuestionKey) || m_Localize == null)
        {
            return;
        }

        m_QuestionLabel.text = m_Localize.GetLocalizedTextFor(m_QuestionKey) ?? string.Empty;
        m_ConfirmLabel.text = m_AskedFrom != null ? m_AskedFrom.Label.text : string.Empty;
    }

    private void OnConfirmed()
    {
        System.Action confirm = m_OnConfirm;
        m_OnConfirm = null;
        confirm?.Invoke();
    }

    private void CloseQuestion()
    {
        m_ConfirmPanel.SetActive(false);
        Select(m_AskedFrom != null && m_AskedFrom.gameObject.activeInHierarchy ? m_AskedFrom.Button : m_Resume.Button);
        m_OnConfirm = null;
    }

    private void OnControlsClicked()
    {
        m_Menu.gameObject.SetActive(false);
        m_ControlsPage.gameObject.SetActive(true);
        m_ControlsPage.ShowDeviceInUse();
        Select(m_ControlsPage.Back);
    }

    private void CloseControls()
    {
        m_ControlsPage.gameObject.SetActive(false);
        m_Menu.gameObject.SetActive(true);
        Select(m_Controls.Button);
    }

    #endregion

    #region Building (#3674)

    /// <summary>Top left, on every page of the pause: CTV 24, the stopped game time, "the clock is stopped".</summary>
    private void BuildHeader()
    {
        HorizontalLayoutGroup header = HudUi.Row("Header", m_Panel.transform, 12f, null, null, true, TextAnchor.MiddleLeft);
        header.childForceExpandHeight = false;
        m_Header = HudUi.Place((RectTransform)header.transform, new Vector2(0f, 1f), new Vector2(Margin, -54f), new Vector2(0f, 51f));

        MenuLook.Logo(header.transform, 51f, 33);
        m_Clock = MenuLook.Chip("Clock", header.transform, MenuLook.Heavy, 36, HudColors.White, MenuLook.Bar, 18, 4);
        Text stopped = MenuLook.Text("Stopped", header.transform, MenuLook.Bold, 27, MenuLook.TextMuted);
        MenuText.Bind(stopped, "PauseClockStopped", MenuText.Upper);
    }

    /// <summary>The kicker, the title and the rows (concept: 1280 x 720, here x 1.5 on the 1920 x 1080 canvas).</summary>
    private void BuildMenu()
    {
        m_Menu = HudUi.Fill(HudUi.Rect("Menu", m_Panel.transform));

        Text kicker = MenuLook.Chip("Kicker", m_Menu, MenuLook.Heavy, 22, HudColors.Ink, HudColors.Amber, 18, 6);
        HudUi.Place((RectTransform)kicker.transform.parent, new Vector2(0f, 1f), new Vector2(Margin, -177f), Vector2.zero);
        m_Kicker = MenuText.Bind(kicker, "PauseKicker", KickerText);

        HorizontalLayoutGroup title = HudUi.Row("Title", m_Menu, 21f, null, null, true, TextAnchor.MiddleLeft);
        title.childForceExpandHeight = false;
        HudUi.Place((RectTransform)title.transform, new Vector2(0f, 1f), new Vector2(Margin, -222f), new Vector2(0f, 110f));
        Text red = MenuLook.Chip("Red", title.transform, MenuLook.Heavy, 90, HudColors.White, HudColors.Red, 21, 6);
        MenuText.Bind(red, "PauseTitleRed", MenuText.Upper);
        Text white = MenuLook.Text("White", title.transform, MenuLook.Heavy, 90, HudColors.White);
        MenuText.Bind(white, "PauseTitleWhite", MenuText.Upper);

        VerticalLayoutGroup rows = HudUi.Column("Rows", m_Menu, 12f);
        rows.childForceExpandWidth = true;
        HudUi.Place((RectTransform)rows.transform, new Vector2(0f, 1f), new Vector2(Margin, -354f), new Vector2(ColumnWidth, 0f));

        m_Resume = Row(rows.transform, "Resume", "ResumeButtonText", 84f, 42);
        m_Resume.Detail.text = "ESC";
        m_Resume.Detail.font = MenuLook.Heavy;
        m_Settings = Row(rows.transform, "Settings", "SettingsButtonText", 75f, 38);
        m_Controls = Row(rows.transform, "Controls", "ControlsButtonText", 75f, 38);

        RectTransform gap = HudUi.Rect("Gap", rows.transform);
        gap.gameObject.AddComponent<LayoutElement>().preferredHeight = 3f;

        m_Restart = Dangerous(rows.transform, "Restart", "RestartButtonText");
        m_MainMenu = Dangerous(rows.transform, "MainMenu", "MainMenuButtonText");
        m_Quit = Dangerous(rows.transform, "Quit", "CloseGameButtonText");

        // No Close Game in the browser (#3528): the layout closes the gap, navigation skips it.
        m_Quit.gameObject.SetActive(GameManager.CanQuit);
    }

    private static MenuRow Row(Transform parent, string name, string key, float height, int fontSize)
    {
        MenuRow row = MenuRow.Create(name, parent, height, fontSize);
        MenuText.Bind(row.Label, key, MenuText.Upper);
        return row;
    }

    /// <summary>A row that throws the running day away: it says that it asks first.</summary>
    private static MenuRow Dangerous(Transform parent, string name, string key)
    {
        MenuRow row = Row(parent, name, key, 75f, 38);
        MenuText.Bind(row.Detail, "PauseAsksFirst");
        row.DetailColor = HudColors.RedText;
        return row;
    }

    /// <summary>
    /// The question as a paper card over the dimmed menu, like the main menu's before a new
    /// campaign: the warning chip, the question, Cancel (selected, Esc) and the confirm button
    /// in red, named like the row that asked. The confirm button carries the pointer lock of
    /// #3527 for Restart.
    /// </summary>
    private void BuildConfirmPanel()
    {
        RectTransform overlay = HudUi.Fill(HudUi.Rect("Question", m_Panel.transform));
        m_ConfirmPanel = overlay.gameObject;
        Image dim = HudUi.Image("Dim", overlay, new Color(0.02f, 0.03f, 0.05f, 0.66f));
        dim.raycastTarget = true;
        HudUi.Fill(dim.rectTransform);

        VerticalLayoutGroup card = HudUi.Column("Card", overlay, 24f, new RectOffset(56, 56, 50, 46), HudColors.Paper);
        card.childForceExpandWidth = true;
        var cardRect = (RectTransform)card.transform;
        cardRect.anchorMin = cardRect.anchorMax = cardRect.pivot = new Vector2(0.5f, 0.5f);
        cardRect.sizeDelta = new Vector2(940f, 0f);
        cardRect.anchoredPosition = new Vector2(0f, 20f);

        HorizontalLayoutGroup chipRow = HudUi.Row("Warning", card.transform, 0f, null, null, false, TextAnchor.MiddleLeft);
        chipRow.childForceExpandHeight = false;
        Text chip = MenuLook.Chip("Chip", chipRow.transform, MenuLook.Heavy, 22, HudColors.White, HudColors.Red, 16, 5);
        MenuText.Bind(chip, "PauseWarning", MenuText.Upper);

        m_QuestionLabel = MenuLook.Paragraph("PauseQuestionText", card.transform, MenuLook.Heavy, 52, HudColors.Ink, 0.98f);

        Image rule = HudUi.Image("Rule", card.transform, HudColors.Ink);
        rule.gameObject.AddComponent<LayoutElement>().preferredHeight = 3f;

        HorizontalLayoutGroup buttons = HudUi.Row("Buttons", card.transform, 18f, null, null, false, TextAnchor.MiddleCenter);
        buttons.childForceExpandWidth = true;
        buttons.childForceExpandHeight = true;
        buttons.gameObject.AddComponent<LayoutElement>().preferredHeight = 86f;
        m_CancelButton = MenuLook.CardButton(buttons.transform, "Cancel", "NewCampaignCancel", HudColors.Yellow, HudColors.Ink, "ESC", out _);
        m_ConfirmButton = MenuLook.CardButton(buttons.transform, "Confirm", null, HudColors.Red, HudColors.White, null, out m_ConfirmLabel);
        m_ConfirmLock = m_ConfirmButton.gameObject.AddComponent<Player.PointerLockButton>();
        m_ConfirmLock.enabled = false;

        Navigation cancel = m_CancelButton.navigation;
        cancel.mode = Navigation.Mode.Explicit;
        cancel.selectOnRight = m_ConfirmButton;
        m_CancelButton.navigation = cancel;
        Navigation confirm = m_ConfirmButton.navigation;
        confirm.mode = Navigation.Mode.Explicit;
        confirm.selectOnLeft = m_CancelButton;
        m_ConfirmButton.navigation = confirm;

        m_ConfirmPanel.SetActive(false);
    }

    private void IgnoreForLocalization(Transform root)
    {
        if (m_Localize == null || root == null)
        {
            return;
        }

        foreach (Text text in root.GetComponentsInChildren<Text>(true))
        {
            m_Localize.AddIgnoredChild(text);
        }
    }

    private static void Select(Selectable selectable)
    {
        if (EventSystem.current != null && selectable != null)
        {
            EventSystem.current.SetSelectedGameObject(selectable.gameObject);
        }
    }

    #endregion
}
