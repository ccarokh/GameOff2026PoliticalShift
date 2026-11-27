using System;

/**
 * The vote count of both parties. Starts at 0:0 - there is no head start and no
 * fixed rate; whatever lead the opponent has comes from the NPC voters, the
 * player's votes come from the voting booths. A count never drops below 0.
 *
 * Next to the two parties it counts the invalid ballots the player cast (Invalid):
 * they count for nobody, the results board shows them in a row of their own.
 *
 * And the ballots the voters spoiled (Spoiled, #3620): crossed both, nothing or scribbled.
 * Whether a voter's ballot is spoiled is rolled the moment it is cast (Cast), not when the
 * boxes are packed at night - so the two party counts are always exactly what an honest
 * count of the boxes will find, and the lead the HUD shows by day is the one the night
 * starts from. The player's own booth ballots never go through Cast: what the mini game
 * judged valid stays valid.
 *
 * Plain C# state, owned by the GameManager (GameManager.Instance.Votes) and reset
 * with every level.
 */
public class VoteCounter
{
    private readonly int[] m_Votes = new int[2];

    private int m_Invalid;

    private int m_Spoiled;

    /// <summary>Raised whenever a count actually changes.</summary>
    public event Action Changed;

    /// <summary>Invalid ballots the player cast and got out with - they count for no party.</summary>
    public int Invalid => m_Invalid;

    /// <summary>Ballots the voters spoiled (#3620) - in the boxes, but valid for nobody.</summary>
    public int Spoiled => m_Spoiled;

    /// <summary>Every ballot that counts for nobody: the player's invalid ones and the spoiled ones.</summary>
    public int AllInvalid => m_Invalid + m_Spoiled;

    #region Public Methods

    public int Get(Party party)
    {
        return m_Votes[(int)party];
    }

    /// <summary>Adds votes for the party; a negative amount takes votes away, down to 0 at most.</summary>
    public void Add(Party party, int amount)
    {
        int index = (int)party;
        int value = Math.Max(0, m_Votes[index] + amount);
        if (value == m_Votes[index])
        {
            return;
        }

        m_Votes[index] = value;
        Changed?.Invoke();
    }

    /// <summary>Adds invalid ballots; a negative amount takes some away, down to 0 at most.</summary>
    public void AddInvalid(int amount)
    {
        int value = Math.Max(0, m_Invalid + amount);
        if (value == m_Invalid)
        {
            return;
        }

        m_Invalid = value;
        Changed?.Invoke();
    }

    /// <summary>
    /// Casts <paramref name="ballots"/> ballots of voters for <paramref name="party"/> (#3620):
    /// each one is spoiled with the chance <paramref name="spoiledShare"/>, rolled with
    /// <paramref name="roll"/> (0 to 1). The valid ones go to the party, the spoiled ones to
    /// Spoiled. Returns how many were spoiled.
    /// </summary>
    public int Cast(Party party, int ballots, float spoiledShare, Func<double> roll)
    {
        int spoiled = SpoiledOf(ballots, spoiledShare, roll);
        int valid = Math.Max(0, ballots) - spoiled;
        if (valid == 0 && spoiled == 0)
        {
            return 0;
        }

        m_Votes[(int)party] += valid;
        m_Spoiled += spoiled;
        Changed?.Invoke();
        return spoiled;
    }

    /// <summary>How many of <paramref name="ballots"/> are spoiled, each with the chance <paramref name="share"/>. Pure rule.</summary>
    public static int SpoiledOf(int ballots, float share, Func<double> roll)
    {
        if (ballots <= 0 || share <= 0f || roll == null)
        {
            return 0;
        }

        int spoiled = 0;
        for (int i = 0; i < ballots; i++)
        {
            if (roll() < share)
            {
                spoiled++;
            }
        }

        return spoiled;
    }

    /// <summary>
    /// How far the opponent is ahead of the other party (the player's): positive while
    /// the opponent leads, negative while the player leads, 0 on a tie.
    /// </summary>
    public int LeadOf(Party opponent)
    {
        Party other = opponent == Party.Red ? Party.Blue : Party.Red;
        return Get(opponent) - Get(other);
    }

    /// <summary>Both parties and the invalid ballots back to 0.</summary>
    public void Reset()
    {
        if (m_Votes[0] == 0 && m_Votes[1] == 0 && m_Invalid == 0 && m_Spoiled == 0)
        {
            return;
        }

        m_Votes[0] = 0;
        m_Votes[1] = 0;
        m_Invalid = 0;
        m_Spoiled = 0;
        Changed?.Invoke();
    }

    #endregion
}
