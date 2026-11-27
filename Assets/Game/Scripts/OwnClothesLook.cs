using PoliticalShift.Characters;

/**
 * The player's own clothes (DisguiseState.OwnClothes, #3557): a new look every day, but always
 * plain clothes - the costumes of the character generator are for the costume rack. Plain means
 * no outfit (tailcoat, bat, long coat), and of the headwear only hats and caps: no costume around
 * the body (banana, T-rex) and no helmet (melon, drinking, viking, knight).
 *
 * GameManager rolls a day seed at every day start; PlainSeed turns it into the seed of the first
 * plain look after it, the same one every time for the same day seed.
 */
public static class OwnClothesLook
{
    /// <summary>How many looks are tried before giving up (a plain one comes long before).</summary>
    public const int MaxTries = 256;

    /// <summary>Headwear whose prefab name contains this is a helmet, not a hat.</summary>
    private const string HelmetName = "Helmet";

    /// <summary>True if <paramref name="genome"/> (rolled from <paramref name="catalog"/>) is plain clothes.</summary>
    public static bool IsPlain(CharacterGenome genome, CharacterPartCatalog catalog)
    {
        if (genome == null || catalog == null)
        {
            return false;
        }

        if (genome.Human.Enabled && genome.Human.Outfit != Outfit.None)
        {
            return false;
        }

        SlotChoice hat = genome[CharacterSlot.Headwear];
        if (hat.IsEmpty)
        {
            return true;
        }

        PartSlot headwear = catalog.Headwear;
        if (headwear == null || hat.Part < 0 || hat.Part >= headwear.Parts.Count)
        {
            return true;
        }

        var part = headwear.Parts[hat.Part];
        return !part.Costume && (part.Prefab == null || !part.Prefab.name.Contains(HelmetName));
    }

    /// <summary>
    /// The seed of the first plain look for <paramref name="daySeed"/> (deterministic). Without a
    /// catalog nothing can be checked: the day seed itself.
    /// </summary>
    public static int PlainSeed(int daySeed, CharacterPartCatalog catalog)
    {
        if (catalog == null)
        {
            return daySeed;
        }

        for (int i = 0; i < MaxTries; i++)
        {
            int seed = Candidate(daySeed, i);
            if (IsPlain(CharacterGenome.Generate(catalog, seed), catalog))
            {
                return seed;
            }
        }

        return Candidate(daySeed, 0);
    }

    /// <summary>The <paramref name="index"/>-th look to try for a day: the day seed first, then well mixed ones.</summary>
    public static int Candidate(int daySeed, int index)
    {
        if (index == 0)
        {
            return daySeed;
        }

        unchecked
        {
            uint x = (uint)daySeed ^ ((uint)index * 0x9E3779B9u);
            x ^= x >> 16;
            x *= 0x7FEB352Du;
            x ^= x >> 15;
            x *= 0x846CA68Bu;
            x ^= x >> 16;
            return (int)x;
        }
    }
}
