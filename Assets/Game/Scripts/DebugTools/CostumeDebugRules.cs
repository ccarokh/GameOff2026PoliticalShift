using System.Collections.Generic;
using PoliticalShift.Characters;
using PoliticalShift.Voters;

namespace PoliticalShift.DebugTools
{
    /**
     * The costume debug key (#3536, VoterSpawner, F9): a voter in the banana or the T-rex
     * suit right away, one after the other, so they can be looked at without waiting for the
     * one voter in a hundred who rolls one. Plain C#, tested in EditMode.
     */
    public static class CostumeDebugRules
    {
        /// <summary>Seeds tried at most for one costume; one voter in about a hundred rolls each.</summary>
        public const int DefaultTries = 100000;

        /// <summary>The headwear parts that are costumes around the whole body, in catalog order.</summary>
        public static List<int> Costumes(CharacterPartCatalog catalog)
        {
            var costumes = new List<int>();
            if (catalog == null || catalog.Headwear == null)
            {
                return costumes;
            }

            for (int i = 0; i < catalog.Headwear.Parts.Count; i++)
            {
                CharacterPart part = catalog.Headwear.Parts[i];
                if (part != null && part.Prefab != null && part.Costume)
                {
                    costumes.Add(i);
                }
            }

            return costumes;
        }

        /// <summary>
        /// The first seed from <paramref name="from"/> on whose voter really wears the headwear
        /// part <paramref name="part"/>: rolled by the generator, and not taken off again by a
        /// party cap (VoterPartyMarkers.PrepareGenome) or by an outfit's cowl. -1 if none of
        /// <paramref name="tries"/> seeds does.
        /// </summary>
        public static int SeedWearing(CharacterPartCatalog catalog, int part, int from, int tries = DefaultTries)
        {
            if (catalog == null || part < 0)
            {
                return -1;
            }

            for (int i = 0; i < tries; i++)
            {
                int seed = unchecked(from + i);
                if (seed <= 0)
                {
                    continue;
                }

                CharacterGenome genome = CharacterGenome.Generate(catalog, seed);
                if (genome[CharacterSlot.Headwear].Part != part
                    || VoterPartyMarkers.Roll(seed).Far == VoterPartyMarkers.FarMarker.Cap)
                {
                    continue;
                }

                OutfitSettings outfit = genome.Human.Enabled ? catalog.Human?.FindOutfit(genome.Human.Outfit) : null;
                if (outfit != null && outfit.HasCowl)
                {
                    continue;
                }

                return seed;
            }

            return -1;
        }
    }
}
