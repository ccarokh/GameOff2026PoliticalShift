using System.Collections.Generic;
using Settings;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/**
 * The pause menu: Resume, Restart, Settings, Controls, Main Menu and Close Game. Lives on the
 * root of the PauseMenu prefab (a screen-space overlay canvas); the GameManager
 * spawns one instance into every level.
 *
 * The menu holds no state of its own and reads no input: the pause button arrives
 * through GameManager.PauseRequested (which comes from the player, so it stays
 * silent in a mini game), and the panel simply follows GameManager.PauseChanged -
 * so anything else that pauses the game brings the menu up as well.
 *
 * Two pages are made from the button panel at runtime, so they look exactly like it (#3623):
 * - the question before Restart, Main Menu and Close Game. Each of them throws the running day
 *   away - the campaign is only saved at the end of a day - so one click must not do it. The
 *   question names what is lost, "Cancel" is selected first, Esc / B answers it with "Cancel".
 * - the controls: every key the game reads, with the gamepad beside it. It used to be nowhere
 *   in the game; the README's table was out of date.
 *
 * Their texts come from the "Menu" table like the rest of the menu: the static ones by the name
 * of their object (LocalizeTextChildren), the question by key.
 */
public class PauseMenuController : MonoBehaviour
{
    /// <summary>The rows of the controls page, as keys of the "Menu" table (ControlsKeysNN, ControlsActionNN, ControlsPadNN).</summary>
    public const int ControlRows = 19;

    /// <summary>The rows after which a section title stands (ControlsSectionNN): on the move, then booth and counting table.</summary>
    private static readonly int[] s_SectionBefore = { 1, 15 };

    /// <summary>Everything that is visible - switched with the pause state.</summary>
    [SerializeField]
    private GameObject m_Panel;

    /// <summary>The buttons, hidden while the settings panel is open.</summary>
    [SerializeField]
    private GameObject m_ButtonPanel;

    [SerializeField]
    private Button m_ResumeButton;

    [SerializeField]
    private Button m_RestartButton;

    [SerializeField]
    private Button m_SettingsButton;

    [SerializeField]
    private Button m_MainMenuButton;

    [SerializeField]
    private Button m_CloseGameButton;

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

    // --- The question (#3623).
    private GameObject m_ConfirmPanel;
    private Text m_QuestionLabel;
    private Button m_ConfirmButton;
    private Text m_ConfirmLabel;
    private Player.PointerLockButton m_ConfirmLock;
    private Button m_CancelButton;
    private Button m_AskedFrom;
    private string m_QuestionKey;
    private System.Action m_OnConfirm;

    // --- The controls (#3623).
    private Button m_ControlsButton;
    private GameObject m_ControlsPanel;
    private Button m_ControlsBack;

    #region Unity Event Functions

    private void Awake()
    {
        // Two event systems in one scene fight over the input.
        if (m_EventSystem != null && EventSystem.current != null && EventSystem.current != m_EventSystem)
        {
            Destroy(m_EventSystem.gameObject);
        }

        // No Close Game in the browser (#3528): the layout group closes the gap, navigation skips it.
        m_CloseGameButton.gameObject.SetActive(GameManager.CanQuit);

        // Restart loads the level right away: in the browser its click captures the mouse (#3527).
        // Since #3623 the click that loads is the one on the question's confirm button - the copy of
        // this one carries the component along.
        m_RestartButton.gameObject.AddComponent<Player.PointerLockButton>();

        m_Localize = GetComponent<LocalizeTextChildren>();
        BuildConfirmPanel();
        BuildControlsButton();
        BuildControlsPanel();
        m_RestartButton.GetComponent<Player.PointerLockButton>().enabled = false;
    }

    private void OnEnable()
    {
        m_ResumeButton.onClick.AddListener(OnResumeClicked);
        m_RestartButton.onClick.AddListener(OnRestartClicked);
        m_SettingsButton.onClick.AddListener(OnSettingsClicked);
        m_MainMenuButton.onClick.AddListener(OnMainMenuClicked);
        m_CloseGameButton.onClick.AddListener(OnCloseGameClicked);
        m_ControlsButton.onClick.AddListener(OnControlsClicked);
        m_ControlsBack.onClick.AddListener(CloseControls);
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
        // The menu's localization fills its texts by name when its table arrives (after this Awake,
        // so the new pages are in). If the table was there already, once more for the new texts.
        if (m_Localize != null && m_Localize.StringTable != null)
        {
            m_Localize.RunLocalization();
        }
    }

    private void OnDisable()
    {
        m_ResumeButton.onClick.RemoveListener(OnResumeClicked);
        m_RestartButton.onClick.RemoveListener(OnRestartClicked);
        m_SettingsButton.onClick.RemoveListener(OnSettingsClicked);
        m_MainMenuButton.onClick.RemoveListener(OnMainMenuClicked);
        m_CloseGameButton.onClick.RemoveListener(OnCloseGameClicked);
        m_ControlsButton.onClick.RemoveListener(OnControlsClicked);
        m_ControlsBack.onClick.RemoveListener(CloseControls);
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

        if (m_ControlsPanel.activeSelf)
        {
            CloseControls();
            return;
        }

        m_GameManager.TogglePause();
    }

    private void OnPauseChanged(bool paused)
    {
        m_Panel.SetActive(paused);

        // Always come up on the buttons, never on a settings panel, a question or the controls left open.
        m_SettingsMenu.gameObject.SetActive(false);
        m_ConfirmPanel.SetActive(false);
        m_ControlsPanel.SetActive(false);
        m_ButtonPanel.SetActive(true);

        if (paused)
        {
            Select(m_ResumeButton);
        }
    }

    private void OnResumeClicked()
    {
        m_GameManager.ResumeGame();
    }

    private void OnRestartClicked()
    {
        // Restart in the browser captures the mouse with the confirming click (#3527).
        Ask(m_RestartButton, "PauseRestartQuestion", true, () => m_GameManager.RestartLevel());
    }

    private void OnSettingsClicked()
    {
        m_ButtonPanel.SetActive(false);
        m_SettingsMenu.Open();
    }

    private void OnMainMenuClicked()
    {
        Ask(m_MainMenuButton, "PauseMainMenuQuestion", false, () => m_GameManager.ReturnToMainMenu());
    }

    private void OnCloseGameClicked()
    {
        Ask(m_CloseGameButton, "PauseQuitQuestion", false, () => m_GameManager.QuitGame());
    }

    private void OnSettingsClosed()
    {
        m_ButtonPanel.SetActive(true);
        Select(m_SettingsButton);
    }

    /// <summary>
    /// Puts the question up (#3623): <paramref name="questionKey"/> from the "Menu" table, the
    /// confirm button named like the button that asked, "Cancel" selected - the safe answer is the
    /// one a stray Enter or A gives.
    /// </summary>
    private void Ask(Button from, string questionKey, bool locksPointer, System.Action onConfirm)
    {
        m_AskedFrom = from;
        m_QuestionKey = questionKey;
        m_OnConfirm = onConfirm;
        if (m_ConfirmLock != null)
        {
            m_ConfirmLock.enabled = locksPointer;
        }

        RefreshQuestion();
        m_ButtonPanel.SetActive(false);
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
        Text asked = m_AskedFrom != null ? m_AskedFrom.GetComponentInChildren<Text>(true) : null;
        m_ConfirmLabel.text = asked != null ? asked.text : string.Empty;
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
        m_ButtonPanel.SetActive(true);
        Select(m_AskedFrom != null && m_AskedFrom.gameObject.activeInHierarchy ? m_AskedFrom : m_ResumeButton);
        m_OnConfirm = null;
    }

    private void OnControlsClicked()
    {
        m_ButtonPanel.SetActive(false);
        m_ControlsPanel.SetActive(true);
        Select(m_ControlsBack);
    }

    private void CloseControls()
    {
        m_ControlsPanel.SetActive(false);
        m_ButtonPanel.SetActive(true);
        Select(m_ControlsButton);
    }

    #endregion

    #region Building (#3623)

    /// <summary>
    /// The question is a copy of the button panel: its title (smaller) asks, its first two buttons
    /// answer - the copy of Restart confirms (it brings the pointer lock of #3527 along), the copy
    /// of Resume cancels and comes second, like "Cancel" in the main menu's question.
    /// </summary>
    private void BuildConfirmPanel()
    {
        m_ConfirmPanel = Instantiate(m_ButtonPanel, m_ButtonPanel.transform.parent);
        m_ConfirmPanel.name = "PauseQuestionPanel";
        m_ConfirmPanel.SetActive(false);

        Text title = null;
        var buttons = new List<Button>();
        SplitPanel(m_ConfirmPanel.transform, ref title, buttons);
        for (int i = 2; i < buttons.Count; i++)
        {
            Destroy(buttons[i].gameObject);
        }

        m_ConfirmButton = buttons[1];
        m_ConfirmButton.name = "PauseConfirmButton";
        m_ConfirmLock = m_ConfirmButton.GetComponent<Player.PointerLockButton>();
        m_ConfirmLabel = Rename(m_ConfirmButton.GetComponentInChildren<Text>(true), "PauseConfirmText", true);
        m_CancelButton = buttons[0];
        m_CancelButton.name = "PauseCancelButton";
        // Named after its key: the menu's localization fills it in (the main menu's "Cancel").
        Rename(m_CancelButton.GetComponentInChildren<Text>(true), "NewCampaignCancel", false);
        m_CancelButton.transform.SetAsLastSibling();

        if (title != null)
        {
            // The title's style, smaller, so the question fits in a few lines.
            m_QuestionLabel = Rename(title, "PauseQuestion", true);
            m_QuestionLabel.fontSize = Mathf.Max(28, title.fontSize / 2);
            m_QuestionLabel.horizontalOverflow = HorizontalWrapMode.Wrap;
            m_QuestionLabel.verticalOverflow = VerticalWrapMode.Overflow;
            if (m_QuestionLabel.TryGetComponent(out LayoutElement size))
            {
                size.preferredHeight = 150f;
            }
        }
    }

    /// <summary>"Controls" between Settings and Main Menu: a copy of the Settings button.</summary>
    private void BuildControlsButton()
    {
        m_ControlsButton = Instantiate(m_SettingsButton, m_SettingsButton.transform.parent);
        m_ControlsButton.name = "ControlsButton";
        m_ControlsButton.transform.SetSiblingIndex(m_SettingsButton.transform.GetSiblingIndex() + 1);
        Rename(m_ControlsButton.GetComponentInChildren<Text>(true), "ControlsButtonText", false);
    }

    /// <summary>
    /// The controls page: a copy of the button panel, wider, its title says "Controls", its one
    /// button goes back, and between them a row per key - the key, what it does, the gamepad's.
    /// </summary>
    private void BuildControlsPanel()
    {
        m_ControlsPanel = Instantiate(m_ButtonPanel, m_ButtonPanel.transform.parent);
        m_ControlsPanel.name = "ControlsPanel";
        m_ControlsPanel.SetActive(false);
        var panelRect = (RectTransform)m_ControlsPanel.transform;
        panelRect.sizeDelta = new Vector2(980f, panelRect.sizeDelta.y);
        if (m_ControlsPanel.TryGetComponent(out VerticalLayoutGroup column))
        {
            column.spacing = 4f;
        }

        Text title = null;
        var buttons = new List<Button>();
        SplitPanel(m_ControlsPanel.transform, ref title, buttons);
        for (int i = 1; i < buttons.Count; i++)
        {
            Destroy(buttons[i].gameObject);
        }

        m_ControlsBack = buttons[0];
        m_ControlsBack.name = "ControlsBackButton";
        Rename(m_ControlsBack.GetComponentInChildren<Text>(true), "BackButtonText", false);
        if (m_ControlsBack.TryGetComponent(out LayoutElement backSize))
        {
            backSize.preferredHeight = 60f;
        }

        Font font = title != null ? title.font : null;
        if (title != null)
        {
            Rename(title, "ControlsTitle", false);
            title.fontSize = Mathf.Max(40, title.fontSize * 2 / 3);
            if (title.TryGetComponent(out LayoutElement titleSize))
            {
                titleSize.preferredHeight = 84f;
            }
        }

        int index = title != null ? title.transform.GetSiblingIndex() + 1 : 0;
        int section = 0;
        for (int row = 1; row <= ControlRows; row++)
        {
            if (section < s_SectionBefore.Length && s_SectionBefore[section] == row)
            {
                section++;
                Text head = MakeText("ControlsSection" + section.ToString("00"), m_ControlsPanel.transform, font, 22,
                    new Color(0.95f, 0.82f, 0.45f, 1f), TextAnchor.LowerLeft);
                head.gameObject.AddComponent<LayoutElement>().preferredHeight = 40f;
                head.transform.SetSiblingIndex(index++);
            }

            RectTransform line = new GameObject("ControlsRow" + row.ToString("00"), typeof(RectTransform)).GetComponent<RectTransform>();
            line.SetParent(m_ControlsPanel.transform, false);
            line.SetSiblingIndex(index++);
            line.gameObject.AddComponent<LayoutElement>().preferredHeight = 30f;
            HorizontalLayoutGroup cells = line.gameObject.AddComponent<HorizontalLayoutGroup>();
            cells.spacing = 16f;
            cells.childControlWidth = cells.childControlHeight = true;
            cells.childForceExpandWidth = false;
            cells.childForceExpandHeight = true;

            string id = row.ToString("00");
            Cell(MakeText("ControlsKeys" + id, line, font, 22, Color.white, TextAnchor.MiddleLeft), 300f, 0f);
            Cell(MakeText("ControlsAction" + id, line, font, 22, new Color(0.82f, 0.84f, 0.88f, 1f), TextAnchor.MiddleLeft), 0f, 1f);
            Cell(MakeText("ControlsPad" + id, line, font, 20, new Color(0.62f, 0.65f, 0.72f, 1f), TextAnchor.MiddleRight), 190f, 0f);
        }

        m_ControlsBack.transform.SetAsLastSibling();
    }

    /// <summary>The title and the buttons of a copied panel, in order.</summary>
    private static void SplitPanel(Transform panel, ref Text title, List<Button> buttons)
    {
        foreach (Transform child in panel)
        {
            if (child.TryGetComponent(out Button button))
            {
                buttons.Add(button);
            }
            else if (title == null)
            {
                title = child.GetComponent<Text>();
            }
        }
    }

    /// <summary>
    /// Renames a copied text. <paramref name="byKey"/>: its text comes from code, so the name-based
    /// localization must leave it alone; otherwise the new name is its key and it is filled in.
    /// </summary>
    private Text Rename(Text text, string name, bool byKey)
    {
        if (text == null)
        {
            return null;
        }

        text.name = name;
        if (byKey)
        {
            text.text = string.Empty;
            if (m_Localize != null)
            {
                m_Localize.AddIgnoredChild(text);
            }
        }

        return text;
    }

    private static Text MakeText(string name, Transform parent, Font font, int size, Color color, TextAnchor anchor)
    {
        Text text = new GameObject(name, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
        text.transform.SetParent(parent, false);
        text.font = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = size;
        text.color = color;
        text.alignment = anchor;
        text.raycastTarget = false;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Truncate;
        text.resizeTextForBestFit = true;
        text.resizeTextMinSize = Mathf.Max(12, size - 8);
        text.resizeTextMaxSize = size;
        return text;
    }

    private static void Cell(Text text, float width, float flexible)
    {
        LayoutElement cell = text.gameObject.AddComponent<LayoutElement>();
        if (width > 0f)
        {
            cell.preferredWidth = width;
            cell.minWidth = width;
        }

        cell.flexibleWidth = flexible;
    }

    private static void Select(Button button)
    {
        if (EventSystem.current != null)
        {
            EventSystem.current.SetSelectedGameObject(button.gameObject);
        }
    }

    #endregion
}
