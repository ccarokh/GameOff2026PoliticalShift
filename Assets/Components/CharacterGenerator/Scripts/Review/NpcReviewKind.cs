using System;
using UnityEngine;

namespace PoliticalShift.Characters
{
    /// <summary>
    /// What kind of figure the NPC review shows (#3654): a voter as the voters roll, an
    /// election helper in his shirt with a slogan (HelperShirt), or a guard in uniform with his
    /// gear (GuardOutfit) - the three looks the game builds from the character generator.
    /// </summary>
    public enum NpcReviewKind
    {
        Voter,
        Helper,
        Guard,
    }

    /// <summary>One shirt of the election helpers, as the game's helpers wear them (Counter, Helper_Voting).</summary>
    [Serializable]
    public class NpcReviewHelperStyle
    {
        public PaletteColor Colour;
        public bool LongSleeves;
        public GameObject Lettering;

        /// <summary>The slogan's name, for the review file: the lettering prefab without "Helper_Shirt_".</summary>
        public string Name => Lettering != null ? Lettering.name.Replace("Helper_Shirt_", string.Empty) : "plain";
    }

    public static class NpcReviewKinds
    {
        public static readonly NpcReviewKind[] All = (NpcReviewKind[])Enum.GetValues(typeof(NpcReviewKind));

        /// <summary>The kind in the review file: voter, helper, guard.</summary>
        public static string Id(NpcReviewKind kind) => kind.ToString().ToLowerInvariant();

        /// <summary>The kind of a line of the file; a line without one (written before kinds came) is a voter.</summary>
        public static NpcReviewKind Parse(string id)
        {
            foreach (NpcReviewKind kind in All)
            {
                if (Id(kind) == id)
                    return kind;
            }

            return NpcReviewKind.Voter;
        }

        /// <summary>The kind's name on screen and in the evaluation.</summary>
        public static string Label(NpcReviewKind kind) => kind switch
        {
            NpcReviewKind.Helper => "Wahlhelfer",
            NpcReviewKind.Guard => "Wache",
            _ => "Wähler",
        };

        /// <summary>The kind after <paramref name="kind"/>, round.</summary>
        public static NpcReviewKind Next(NpcReviewKind kind) => All[((int)kind + 1) % All.Length];

        /// <summary>Which of <paramref name="count"/> helper shirts the figure of <paramref name="seed"/> wears; -1 if there are none.</summary>
        public static int StyleFor(int seed, int count) => count > 0 ? (int)((uint)seed % (uint)count) : -1;

        /// <summary>
        /// The look of a figure of <paramref name="kind"/> from <paramref name="seed"/>, as the
        /// game dresses it: a voter as rolled, a helper in <paramref name="style"/>'s shirt
        /// (HelperShirt.Dress), a guard in uniform (GuardOutfit.Uniform). The same seed and kind
        /// give the same figure.
        /// </summary>
        public static CharacterGenome Genome(CharacterPartCatalog catalog, NpcReviewKind kind, int seed, NpcReviewHelperStyle style)
        {
            CharacterGenome genome = CharacterGenome.Generate(catalog, seed);
            switch (kind)
            {
                case NpcReviewKind.Helper when style != null:
                    HelperShirt.Dress(genome, catalog, style.Colour, style.LongSleeves);
                    break;
                case NpcReviewKind.Guard:
                    GuardOutfit.Uniform(genome);
                    break;
            }

            return genome;
        }
    }
}
