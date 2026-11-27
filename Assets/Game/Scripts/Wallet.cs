using System;

/**
 * The player's money. Earned and lost at the voting booths (VotingBooth.PayVotes:
 * reward for every ballot for the own party, penalty for every one for the other party;
 * invalid ones are neutral), spent in the shop (TrySpend, M3). Votes for the other party
 * can put the player into debt - the balance
 * may drop below 0; nothing can be bought then.
 *
 * Plain C# state, owned by the GameManager (GameManager.Instance.Wallet) and set back
 * to the starting money (GameSettings) with every level.
 */
public class Wallet
{
    private int m_Balance;

    /// <summary>Raised whenever the balance actually changes.</summary>
    public event Action Changed;

    public int Balance => m_Balance;

    #region Public Methods

    /// <summary>Adds money; a negative amount takes money away, into debt if need be.</summary>
    public void Add(int amount)
    {
        Set(m_Balance + amount);
    }

    /// <summary>
    /// Pays amount if the balance stays at 0 or above, and says whether it did - so
    /// nothing is bought on debt. Nothing is paid for an amount of 0 or less.
    /// </summary>
    public bool TrySpend(int amount)
    {
        if (amount <= 0 || m_Balance - amount < 0)
        {
            return false;
        }

        Set(m_Balance - amount);
        return true;
    }

    /// <summary>Back to the starting money of a level.</summary>
    public void Reset(int startingMoney)
    {
        Set(startingMoney);
    }

    #endregion

    #region Private Methods

    private void Set(int value)
    {
        if (value == m_Balance)
        {
            return;
        }

        m_Balance = value;
        Changed?.Invoke();
    }

    #endregion
}
