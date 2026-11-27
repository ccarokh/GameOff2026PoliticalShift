using System;

/**
 * The player's disguise during one election. Every booth visit gets the player
 * recognized; while recognized, the voting booths refuse him until he puts on the
 * next costume at the dressing mirror. He starts in his own clothes, unrecognized,
 * and has a fixed number of costumes, each worn once, in a fixed order - so with
 * n costumes he can vote at most n + 1 times.
 *
 * Plain C# state, owned by the GameManager (GameManager.Instance.Disguise).
 */
public class DisguiseState
{
    /// <summary>CurrentOutfit while the player wears his own clothes.</summary>
    public const int OwnClothes = -1;

    public DisguiseState(int costumeCount)
    {
        CostumeCount = Math.Max(0, costumeCount);
    }

    /// <summary>True after a booth visit, until the player changed into the next costume.</summary>
    public bool IsRecognized { get; private set; }

    /// <summary>What the player wears: OwnClothes (-1) or the index of the costume (0..CostumeCount-1).</summary>
    public int CurrentOutfit { get; private set; } = OwnClothes;

    /// <summary>Costumes the player has put on so far.</summary>
    public int CostumesUsed { get; private set; }

    /// <summary>Costumes available in this election (more with the More Costumes upgrade, SetCostumeCount).</summary>
    public int CostumeCount { get; private set; }

    public int CostumesLeft => CostumeCount - CostumesUsed;

    /// <summary>Recognized and no costume left - he can't vote any more.</summary>
    public bool IsOutOfOutfits => IsRecognized && CostumesLeft <= 0;

    /// <summary>Raised whenever IsRecognized or CurrentOutfit changes.</summary>
    public event Action Changed;

    #region Public Methods

    /// <summary>The player was seen voting - booths refuse him from now on.</summary>
    public void MarkRecognized()
    {
        if (IsRecognized)
        {
            return;
        }

        IsRecognized = true;
        Changed?.Invoke();
    }

    /// <summary>
    /// Puts on the next costume: only while recognized and with a costume left.
    /// Returns true if the player wears a new costume and is unrecognized now,
    /// false if there was nothing to do.
    /// </summary>
    public bool TryWearNext()
    {
        if (!IsRecognized || CostumesLeft <= 0)
        {
            return false;
        }

        CurrentOutfit = CostumesUsed;
        CostumesUsed++;
        IsRecognized = false;
        Changed?.Invoke();
        return true;
    }

    /// <summary>
    /// Changes how many costumes the election has - also in the middle of it (an upgrade
    /// bought at the computer). Costumes already worn stay worn; never below them.
    /// </summary>
    public void SetCostumeCount(int count)
    {
        count = Math.Max(CostumesUsed, Math.Max(0, count));
        if (count == CostumeCount)
        {
            return;
        }

        CostumeCount = count;
        Changed?.Invoke();
    }

    /// <summary>
    /// Back to the start of an election: own clothes, unrecognized, no costume used.
    /// Keeps the instance (and its listeners) - for a level that is started again.
    /// </summary>
    public void Reset()
    {
        bool changed = IsRecognized || CurrentOutfit != OwnClothes || CostumesUsed != 0;

        IsRecognized = false;
        CurrentOutfit = OwnClothes;
        CostumesUsed = 0;

        if (changed)
        {
            Changed?.Invoke();
        }
    }

    #endregion
}
