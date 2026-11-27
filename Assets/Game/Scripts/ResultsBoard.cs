using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.UI;

/**
 * The results board of the polling station: a title, one row per party and one for
 * the invalid ballots, each its (localized) name in capitals and the count chalked
 * as a tally (VoteTally). The party rows carry the names and colours of the
 * candidates (GameSettings via GameManager.CandidateNameOf / PartyColorOf), the
 * same ones the party selection shows.
 * Shows the official result (GameManager.Official, what was counted at night) live -
 * every change of the count (VoteCounter.Changed) is
 * written at once, the reset at level start included.
 *
 * Sits on the board; the rows are the board's existing Text labels.
 */
public class ResultsBoard : MonoBehaviour
{
    private const string Table = "Interaction";

    /// <summary>Between the row name and the tally, like the chalk lettering had it.</summary>
    private const string Separator = "   ";

    [SerializeField]
    private Text m_Title;

    [SerializeField]
    private Text m_RedRow;

    [SerializeField]
    private Text m_BlueRow;

    [SerializeField]
    private Text m_InvalidRow;

    [SerializeField]
    private LocalizedString m_TitleText = new(Table, "results_board_title");

    [SerializeField]
    private LocalizedString m_InvalidName = new(Table, "results_board_invalid");

    /// <summary>From this many votes on a row shows the number instead of the tally, so it does not run off the board.</summary>
    [SerializeField]
    [Min(0)]
    private int m_NumberThreshold = 25;

    // Until the localization has answered.
    private string m_InvalidText = "INVALID";

    private VoteCounter m_Votes;

    #region Unity Event Functions

    private void OnEnable()
    {
        m_TitleText.StringChanged += OnTitleChanged;
        m_InvalidName.StringChanged += OnInvalidNameChanged;

        // The GameManager of a level started in the editor may wake after the board;
        // Start tries again.
        Subscribe();
        Refresh();
    }

    private void Start()
    {
        Subscribe();
        Refresh();
    }

    private void OnDisable()
    {
        m_TitleText.StringChanged -= OnTitleChanged;
        m_InvalidName.StringChanged -= OnInvalidNameChanged;

        if (m_Votes != null)
        {
            m_Votes.Changed -= Refresh;
            m_Votes = null;
        }
    }

    #endregion

    #region Private Methods

    private void Subscribe()
    {
        if (m_Votes != null || GameManager.Instance == null)
        {
            return;
        }

        m_Votes = GameManager.Instance.Official;
        m_Votes.Changed += Refresh;
    }

    private void Refresh()
    {
        int red = m_Votes != null ? m_Votes.Get(Party.Red) : 0;
        int blue = m_Votes != null ? m_Votes.Get(Party.Blue) : 0;
        int invalid = m_Votes != null ? m_Votes.Invalid : 0;

        Write(m_RedRow, GameManager.CandidateNameOf(Party.Red), red);
        Write(m_BlueRow, GameManager.CandidateNameOf(Party.Blue), blue);
        Write(m_InvalidRow, m_InvalidText, invalid);

        Colour(m_RedRow, GameManager.PartyColorOf(Party.Red));
        Colour(m_BlueRow, GameManager.PartyColorOf(Party.Blue));
    }

    private void Write(Text row, string rowName, int count)
    {
        if (row != null)
        {
            row.text = rowName.ToUpperInvariant() + Separator + VoteTally.Format(count, m_NumberThreshold);
        }
    }

    private static void Colour(Text row, Color colour)
    {
        if (row != null)
        {
            row.color = colour;
        }
    }

    private void OnTitleChanged(string value)
    {
        if (m_Title != null)
        {
            m_Title.text = (value ?? string.Empty).ToUpperInvariant();
        }
    }

    private void OnInvalidNameChanged(string value)
    {
        m_InvalidText = value ?? string.Empty;
        Refresh();
    }

    #endregion
}
