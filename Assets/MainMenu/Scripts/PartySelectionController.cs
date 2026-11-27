using System;
using Player;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/**
 * The party selection of the main menu: one button per party, showing the candidate
 * of the party (name and colour from the GameSettings, GameManager.CandidateNameOf /
 * PartyColorOf), and a back button. Lives
 * on the root of the PartySelection prefab, a plain panel without a canvas of its
 * own like the settings panel; the main menu shows it in place of its buttons after
 * "Play Game".
 *
 * The panel only reports the choice (Chosen) - starting the game is the main menu's
 * job. Closing without a choice is announced through Closed. The party buttons start
 * the game, so in the browser their click already captures the mouse (PointerLockButton,
 * #3527).
 */
public class PartySelectionController : MonoBehaviour
{
    [Serializable]
    private struct PartyButton
    {
        public Party Party;
        public Button Button;

        /// <summary>Gets the candidate's name - not localized, so it must be on the ignore list of the canvas' LocalizeTextChildren.</summary>
        public Text CandidateName;

        /// <summary>Take the candidate's colour (colour bar, party name).</summary>
        public Graphic[] Coloured;
    }

    /// <summary>One entry per party; the first one is selected when the panel opens.</summary>
    [SerializeField]
    private PartyButton[] m_PartyButtons = Array.Empty<PartyButton>();

    [SerializeField]
    private Button m_BackButton;

    private bool m_HasChosen;

    public bool IsOpen => gameObject.activeSelf;

    /// <summary>Raised once with the party the player picked.</summary>
    public event Action<Party> Chosen;

    /// <summary>Raised after the panel was closed without a choice, by the back button or by Close.</summary>
    public event Action Closed;

    #region Unity Event Functions

    private void Awake()
    {
        foreach (PartyButton entry in m_PartyButtons)
        {
            if (entry.Button != null && !entry.Button.TryGetComponent(out PointerLockButton _))
            {
                entry.Button.gameObject.AddComponent<PointerLockButton>();
            }
        }
    }

    private void OnEnable()
    {
        m_HasChosen = false;

        foreach (PartyButton entry in m_PartyButtons)
        {
            Party party = entry.Party;
            entry.Button.onClick.AddListener(() => Choose(party));
            entry.Button.interactable = true;
        }

        m_BackButton.onClick.AddListener(Close);
        m_BackButton.interactable = true;

        ShowCandidates();

        // Something has to be selected for gamepad and keyboard navigation.
        if (EventSystem.current != null && m_PartyButtons.Length > 0)
        {
            EventSystem.current.SetSelectedGameObject(m_PartyButtons[0].Button.gameObject);
        }
    }

    private void OnDisable()
    {
        foreach (PartyButton entry in m_PartyButtons)
        {
            entry.Button.onClick.RemoveAllListeners();
        }

        m_BackButton.onClick.RemoveListener(Close);
    }

    #endregion

    #region Public Methods

    public void Open()
    {
        gameObject.SetActive(true);
    }

    /// <summary>Closes the panel without a choice. Ignored once a party was picked - the level is loading.</summary>
    public void Close()
    {
        if (!gameObject.activeSelf || m_HasChosen)
        {
            return;
        }

        gameObject.SetActive(false);

        Closed?.Invoke();
    }

    #endregion

    #region Private Methods

    private void ShowCandidates()
    {
        foreach (PartyButton entry in m_PartyButtons)
        {
            if (entry.CandidateName != null)
            {
                entry.CandidateName.text = GameManager.CandidateNameOf(entry.Party);
            }

            if (entry.Coloured == null)
            {
                continue;
            }

            Color color = GameManager.PartyColorOf(entry.Party);
            foreach (Graphic graphic in entry.Coloured)
            {
                if (graphic != null)
                {
                    graphic.color = color;
                }
            }
        }
    }

    private void Choose(Party party)
    {
        if (m_HasChosen)
        {
            return;
        }

        // The scene loads a frame later - a second click or Escape must not get in between.
        m_HasChosen = true;
        foreach (PartyButton entry in m_PartyButtons)
        {
            entry.Button.interactable = false;
        }

        m_BackButton.interactable = false;

        Chosen?.Invoke(party);
    }

    #endregion
}
