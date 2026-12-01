using System;
using System.Collections.Generic;
using UnityEngine;

namespace PoliticalShift.Characters
{
    /// <summary>
    /// The complete description of one capsule character: which part sits in which slot,
    /// in which palette color, and how the shape varies. Small and serializable, so it can
    /// go into a savegame as is - or only its seed, since <see cref="Generate"/> gives the
    /// same genome for the same seed and catalog.
    /// </summary>
    [Serializable]
    public class CharacterGenome
    {
        public int Seed;

        /// <summary>Scale of the whole character: x = width (X and Z), y = height.</summary>
        public Vector2 BodyScale = Vector2.one;

        /// <summary>How far the eyes were moved down to stay below the hat (KeepEyesBelowHat, #3679); 0 if they weren't.</summary>
        public float EyesDropped;

        /// <summary>One entry per <see cref="CharacterSlot"/>, in enum order.</summary>
        public SlotChoice[] Slots = new SlotChoice[CharacterPartCatalog.Slots.Length];

        /// <summary>The procedural human body, nose, ears and hair (#3493); not Enabled = the kit body.</summary>
        public HumanLook Human;

        public SlotChoice this[CharacterSlot slot] => Slots[(int)slot];

        // Where the kit's face parts sit when a slot is empty (kit units).
        const float DefaultEyesBottom = 1.46f;
        const float DefaultEyesTop = 1.62f;
        const float DefaultMouthBottom = 1.12f;
        const float DefaultMouthTop = 1.24f;

        public static CharacterGenome Generate(CharacterPartCatalog catalog, int seed)
        {
            var random = new System.Random(seed);
            var genome = new CharacterGenome
            {
                Seed = seed,
                BodyScale = new Vector2(
                    Lerp(catalog.WidthRange, random),
                    Lerp(catalog.HeightRange, random)),
            };

            foreach (CharacterSlot slot in CharacterPartCatalog.Slots)
                genome.Slots[(int)slot] = PickSlot(catalog.GetSlot(slot), random, slot == CharacterSlot.Headwear);

            // Parts that don't go together (#3535): after all slots, from streams of their own.
            ResolveClashes(catalog, genome, seed);
            DropGlassesOffCyclops(catalog, genome);

            // The eyes below the brim of the hat (#3656): no draw, only a shift down.
            KeepEyesBelowHat(catalog, genome);

            // Rolled last and from a stream of its own (see HumanLook.Generate): the kit slots stay as they were.
            Vector2 eyes = FaceEyeHeights(catalog, genome);
            Vector2 mouth = PartHeights(catalog, genome, CharacterSlot.Mouth, new Vector2(DefaultMouthBottom, DefaultMouthTop));
            genome.Human = HumanLook.Generate(catalog.Human ?? new HumanBodySettings(), seed, eyes.x, eyes.y, mouth.x, mouth.y);
            genome.Human.Eyes = FaceEyeStyle(PartName(catalog, genome, CharacterSlot.Eyes), genome.Human.Eyes);
            FitCyclopsFace(catalog, genome, seed);
            DropHatOffOutfitGlasses(catalog, genome);

            // The eyes below the hat the figure really wears (#3679): an outfit with a hat or a cowl
            // of its own leaves the slot's hat off - under the gat they had gone down for nothing.
            FitEyesToHeadwear(catalog, genome);
            return genome;
        }

        /// <summary>Where the procedural face's eyes sit when the kit eye part doesn't say (the middle of the kit's usual eyes).</summary>
        public const float UsualEyeHeight = (DefaultEyesBottom + DefaultEyesTop) * 0.5f;

        /// <summary>How far the top of the eyes stays below a hat's edge in front of the face (#3656).</summary>
        public const float HatClearance = 0.016f;

        /// <summary>The gaps around a cyclops' nose (#3656): below the eye, above the mouth.</summary>
        public const float CyclopsNoseGap = 0.02f;
        public const float NoseAboveMouth = 0.03f;

        /// <summary>
        /// The eye style the face will get for the kit eye part of <paramref name="genome"/> -
        /// round for the basic eyes, the biggest of the two it may roll (#3656).
        /// </summary>
        static EyeStyle KitEyeStyle(CharacterPartCatalog catalog, CharacterGenome genome) =>
            FaceEyeStyle(PartName(catalog, genome, CharacterSlot.Eyes), EyeStyle.Round);

        /// <summary>
        /// Whether the face's eyes of <paramref name="style"/> sit at the usual height instead of
        /// the kit part's: the kit's one-eyed part (#3656) and its googly part (#3675) sit low in
        /// the face, and the face's eyes there pushed the nose into the mouth.
        /// </summary>
        public static bool AtUsualEyeHeight(EyeStyle style) => style == EyeStyle.Cyclops || style == EyeStyle.Googly;

        /// <summary>
        /// The middle of the face's eyes for the kit eye part of <paramref name="genome"/>: the
        /// middle of the part, shifted - but the cyclops' one eye (#3656) and the googly eyes
        /// (#3675) at the usual height of the eyes. The kit's parts for them sit low in the face;
        /// the face's eyes are as big as any, and so low they ran into the nose and the mouth.
        /// </summary>
        public static float FaceEyeCenter(CharacterPartCatalog catalog, CharacterGenome genome)
        {
            SlotChoice choice = genome[CharacterSlot.Eyes];
            EyeStyle style = KitEyeStyle(catalog, genome);
            if (style == EyeStyle.Googly)
            {
                // Their tops where round eyes' tops would be: bigger, they ran into the bat's cowl.
                return UsualEyeHeight + choice.OffsetY - (FaceRig.EyeRadius(EyeStyle.Googly) - FaceRig.EyeRadius(EyeStyle.Round));
            }

            if (style == EyeStyle.Cyclops)
                return UsualEyeHeight + choice.OffsetY;

            Vector2 heights = PartHeights(catalog, genome, CharacterSlot.Eyes, new Vector2(DefaultEyesBottom, DefaultEyesTop));
            return (heights.x + heights.y) * 0.5f;
        }

        /// <summary>Bottom and top of the eyes for the face: the kit part's - the cyclops' and the googly eyes at the usual height (#3656, #3675).</summary>
        public static Vector2 FaceEyeHeights(CharacterPartCatalog catalog, CharacterGenome genome)
        {
            EyeStyle style = KitEyeStyle(catalog, genome);
            if (!AtUsualEyeHeight(style))
                return PartHeights(catalog, genome, CharacterSlot.Eyes, new Vector2(DefaultEyesBottom, DefaultEyesTop));

            float center = FaceEyeCenter(catalog, genome);
            float radius = FaceRig.EyeRadius(style);
            return new Vector2(center - radius, center + radius);
        }

        /// <summary>
        /// The cyclops wears no glasses from the eyewear slot (#3675): two lenses over one eye
        /// looked odd. The slot stays empty; nothing is drawn again, everything else stays.
        /// </summary>
        public static void DropGlassesOffCyclops(CharacterPartCatalog catalog, CharacterGenome genome)
        {
            if (KitEyeStyle(catalog, genome) == EyeStyle.Cyclops && !genome[CharacterSlot.Eyewear].IsEmpty)
                genome.Slots[(int)CharacterSlot.Eyewear] = new SlotChoice { Part = -1, Scale = 1f };
        }

        /// <summary>
        /// Under a hat with a brim or a rim in front of the face (CharacterPart.FaceEdge), the
        /// eyes are moved down until their top is below it (#3656): high eyes under a cap were
        /// hidden by its brim or poked through it. Only the eyes' shift changes, no number is
        /// drawn - every other look stays as it was. Costumes around the whole body have no edge.
        /// </summary>
        public static void KeepEyesBelowHat(CharacterPartCatalog catalog, CharacterGenome genome)
        {
            CharacterPart hat = PartOf(catalog, genome, CharacterSlot.Headwear);
            SlotChoice eyes = genome[CharacterSlot.Eyes];
            if (hat == null || hat.Costume || hat.FaceEdge <= 0f || eyes.IsEmpty)
                return;

            float highest = MaxEyeCenterBelow(hat, KitEyeStyle(catalog, genome));
            float center = FaceEyeCenter(catalog, genome);
            if (center <= highest)
                return;

            eyes.OffsetY -= center - highest;
            genome.EyesDropped += center - highest;
            genome.Slots[(int)CharacterSlot.Eyes] = eyes;
        }

        /// <summary>
        /// The eyes for the headwear the figure ends up wearing (#3679): called when it is dressed
        /// anew (HelperShirt, VoterNpc with an outfit) and at the end of Generate. Undoes the shift
        /// below the slot's hat, and does it again only if that hat is worn - not when an outfit
        /// brings a hat or a cowl of its own. The face's heights that follow the eyes (nose, ears,
        /// fringe) come from the same draws again (HumanLook.Generate with the seed): no new random
        /// number, everything else of the look - colours, outfit - stays as it is.
        /// </summary>
        public static void FitEyesToHeadwear(CharacterPartCatalog catalog, CharacterGenome genome)
        {
            if (catalog == null || genome == null || !genome.Human.Enabled)
                return;

            float before = genome[CharacterSlot.Eyes].OffsetY;
            SlotChoice eyes = genome[CharacterSlot.Eyes];
            eyes.OffsetY += genome.EyesDropped;
            genome.EyesDropped = 0f;
            genome.Slots[(int)CharacterSlot.Eyes] = eyes;

            OutfitSettings outfit = catalog.Human?.FindOutfit(genome.Human.Outfit);
            bool ownHeadwear = outfit != null && (outfit.HasHat || outfit.HasCowl);
            if (!ownHeadwear)
                KeepEyesBelowHat(catalog, genome);

            if (Mathf.Abs(genome[CharacterSlot.Eyes].OffsetY - before) < 1e-6f)
                return;

            Vector2 heights = FaceEyeHeights(catalog, genome);
            Vector2 mouth = PartHeights(catalog, genome, CharacterSlot.Mouth, new Vector2(DefaultMouthBottom, DefaultMouthTop));
            HumanLook fresh = HumanLook.Generate(catalog.Human ?? new HumanBodySettings(), genome.Seed, heights.x, heights.y, mouth.x, mouth.y);
            HumanLook look = genome.Human;
            look.EyesBottom = fresh.EyesBottom;
            look.EyesTop = fresh.EyesTop;
            look.NoseY = fresh.NoseY;
            look.NoseSize = fresh.NoseSize;
            look.EarY = fresh.EarY;
            look.FringeY = fresh.FringeY;
            genome.Human = look;
            FitCyclopsFace(catalog, genome, genome.Seed);
        }

        /// <summary>The highest middle of eyes of <paramref name="style"/> whose top stays below the edge of <paramref name="hat"/> over them (#3656).</summary>
        public static float MaxEyeCenterBelow(CharacterPart hat, EyeStyle style)
        {
            float radius = FaceRig.EyeRadius(style);
            return hat.EdgeOver(FaceRig.EyeSpacing(style), radius) - HatClearance - radius;
        }

        /// <summary>
        /// The cyclops' face (#3656) and the googly eyes' (#3675): the nose between the mouth and
        /// the big eyes, never into them - lower, and smaller if there is no room. The cyclops
        /// never gets the gap-toothed mouth, which looked odd with it every time; that one is
        /// rolled again, from a stream of its own, among the others. Nothing else of the look changes.
        /// </summary>
        public static void FitCyclopsFace(CharacterPartCatalog catalog, CharacterGenome genome, int seed)
        {
            HumanLook look = genome.Human;
            if (!look.Enabled || !AtUsualEyeHeight(look.Eyes))
                return;

            float eyeBottom = FaceRig.EyeHeight(look) - FaceRig.EyeRadius(look.Eyes);
            float top = eyeBottom - CyclopsNoseGap;
            float bottom = FaceRig.MouthHeight(look) + NoseAboveMouth;
            float room = Mathf.Max(0f, (top - bottom) * 0.5f);
            float half = look.NoseHalfHeight;
            if (half > room && half > 0f)
            {
                look.NoseSize *= room / half;
                half = look.NoseHalfHeight;
            }

            look.NoseY = Mathf.Clamp(look.NoseY, bottom + half, Mathf.Max(bottom + half, top - half));

            if (look.Eyes == EyeStyle.Cyclops && look.Mouth == MouthStyle.Gap)
            {
                float[] weights = (float[])(catalog.Human ?? new HumanBodySettings()).MouthStyleWeights.Clone();
                if ((int)MouthStyle.Gap < weights.Length)
                    weights[(int)MouthStyle.Gap] = 0f;
                var random = new System.Random(unchecked(seed * 486187739 + 0x4359434C));
                look.Mouth = (MouthStyle)Mathf.Max(0, PickWeighted(weights, x => x, random.NextDouble()));
            }

            genome.Human = look;
        }

        static CharacterPart PartOf(CharacterPartCatalog catalog, CharacterGenome genome, CharacterSlot slot)
        {
            SlotChoice choice = genome[slot];
            PartSlot partSlot = catalog.GetSlot(slot);
            return choice.IsEmpty || partSlot == null || choice.Part >= partSlot.Parts.Count ? null : partSlot.Parts[choice.Part];
        }

        /// <summary>
        /// An outfit that brings its own glasses (OutfitSettings.HasGlasses) wears no hat that
        /// the ban list keeps off glasses (CharacterPartCatalog.Incompatible): such a hat is
        /// left out, the headwear slot stays empty. Any other hat - and every look without
        /// such an outfit - stays as it is. Called again by whoever dresses a genome in an
        /// outfit afterwards (HumanLook.Dressed).
        /// </summary>
        public static void DropHatOffOutfitGlasses(CharacterPartCatalog catalog, CharacterGenome genome)
        {
            if (catalog == null || genome == null || !genome.Human.Enabled)
                return;

            OutfitSettings outfit = catalog.Human?.FindOutfit(genome.Human.Outfit);
            SlotChoice hat = genome[CharacterSlot.Headwear];
            PartSlot headwear = catalog.Headwear;
            if (outfit == null || !outfit.HasGlasses || hat.IsEmpty || headwear == null || hat.Part >= headwear.Parts.Count)
                return;

            if (HatClashesWithGlasses(catalog, headwear.Parts[hat.Part]?.Prefab, outfit.Head))
                genome.Slots[(int)CharacterSlot.Headwear] = new SlotChoice { Part = -1, Scale = 1f };
        }

        /// <summary>Whether <paramref name="hat"/> must not be worn with glasses: the outfit's own, or any pair of the catalog's eyewear.</summary>
        static bool HatClashesWithGlasses(CharacterPartCatalog catalog, GameObject hat, GameObject outfitGlasses)
        {
            if (hat == null)
                return false;
            if (catalog.Clashes(hat, outfitGlasses))
                return true;

            foreach (CharacterPart glasses in catalog.Eyewear.Parts)
            {
                if (glasses != null && catalog.Clashes(hat, glasses.Prefab))
                    return true;
            }

            return false;
        }

        /// <summary>
        /// The eye style of the procedural face (#3516) for the kit eye part a genome got - the
        /// face replaces the kit's eyes but keeps their variety: the one-eyed part becomes the
        /// cyclops, the googly part the googly eyes; the basic eyes stay round or button eyes
        /// (<paramref name="rolled"/>, or round if that rolled one of the other two).
        /// </summary>
        public static EyeStyle FaceEyeStyle(string kitEyes, EyeStyle rolled)
        {
            if (!string.IsNullOrEmpty(kitEyes))
            {
                if (kitEyes.Contains("One_Eyed"))
                    return EyeStyle.Cyclops;
                if (kitEyes.Contains("Woble"))
                    return EyeStyle.Googly;
            }

            return rolled == EyeStyle.Round || rolled == EyeStyle.Button ? rolled : EyeStyle.Round;
        }

        /// <summary>The prefab name of the part a slot got, null if empty.</summary>
        public static string PartName(CharacterPartCatalog catalog, CharacterGenome genome, CharacterSlot slot)
        {
            SlotChoice choice = genome[slot];
            PartSlot partSlot = catalog.GetSlot(slot);
            if (choice.IsEmpty || partSlot == null || choice.Part >= partSlot.Parts.Count || partSlot.Parts[choice.Part].Prefab == null)
                return null;
            return partSlot.Parts[choice.Part].Prefab.name;
        }

        /// <summary>Bottom (x) and top (y) of the part a slot got, after its scale and shift; the fallback if empty.</summary>
        public static Vector2 PartHeights(CharacterPartCatalog catalog, CharacterGenome genome, CharacterSlot slot, Vector2 fallback)
        {
            SlotChoice choice = genome[slot];
            PartSlot partSlot = catalog.GetSlot(slot);
            if (choice.IsEmpty || partSlot == null || choice.Part >= partSlot.Parts.Count)
                return fallback;

            Bounds bounds = partSlot.Parts[choice.Part].Bounds;
            if (bounds.size == Vector3.zero)
                return fallback;

            float center = bounds.center.y + choice.OffsetY;
            float half = bounds.extents.y * choice.Scale;
            return new Vector2(center - half, center + half);
        }

        /// <summary>
        /// The ban list of the catalog (#3535, CharacterPartCatalog.Incompatible): a part that
        /// clashes with the part of an earlier slot is rolled again among the parts of its slot
        /// that fit, or the slot stays empty if none does. The new roll comes from a stream of
        /// its own per seed and slot, so it is the same every time, and every other genome -
        /// and every other slot of this one - stays exactly as it was. Keeps scale and shift;
        /// the colour only if the new part can be recoloured. Besides the list, a costume around
        /// the whole body (CharacterPart.Costume) clashes with every pair of glasses.
        /// </summary>
        public static void ResolveClashes(CharacterPartCatalog catalog, CharacterGenome genome, int seed)
        {
            // Not skipped with an empty ban list: a costume keeps the glasses off all the same.
            if (catalog == null || genome == null)
                return;

            CharacterSlot[] slots = CharacterPartCatalog.Slots;
            for (int i = 1; i < slots.Length; i++)
            {
                PartSlot partSlot = catalog.GetSlot(slots[i]);
                SlotChoice choice = genome.Slots[(int)slots[i]];
                if (choice.IsEmpty || partSlot == null || choice.Part >= partSlot.Parts.Count
                    || !ClashesWithEarlier(catalog, genome, i, partSlot.Parts[choice.Part]?.Prefab))
                    continue;

                var random = new System.Random(unchecked(seed * 486187739 + (i + 1) * 16777619));
                int part = PickWeighted(partSlot.Parts,
                    p => p?.Prefab != null && !ClashesWithEarlier(catalog, genome, i, p.Prefab) ? p.Weight : 0f,
                    random.NextDouble());

                choice.Part = part;
                choice.Recolored = part >= 0 && choice.Recolored && partSlot.Parts[part].CanRecolor;
                genome.Slots[(int)slots[i]] = choice;
            }
        }

        /// <summary>Whether <paramref name="prefab"/> clashes with the part of a slot before slot number <paramref name="index"/>.</summary>
        static bool ClashesWithEarlier(CharacterPartCatalog catalog, CharacterGenome genome, int index, GameObject prefab)
        {
            if (prefab == null)
                return false;

            CharacterSlot[] slots = CharacterPartCatalog.Slots;
            for (int j = 0; j < index; j++)
            {
                SlotChoice earlier = genome.Slots[(int)slots[j]];
                PartSlot earlierSlot = catalog.GetSlot(slots[j]);
                if (earlier.IsEmpty || earlierSlot == null || earlier.Part >= earlierSlot.Parts.Count)
                    continue;

                CharacterPart earlierPart = earlierSlot.Parts[earlier.Part];
                if (catalog.Clashes(earlierPart?.Prefab, prefab))
                    return true;

                // A costume around the whole body (banana, T-rex) leaves no room for glasses:
                // they would poke out of its face hole (#3535).
                if (earlierPart != null && earlierPart.Costume && slots[index] == CharacterSlot.Eyewear)
                    return true;
            }

            return false;
        }

        /// <param name="clothing">A hat: never in party red or blue (ReservedColors, #3506).</param>
        static SlotChoice PickSlot(PartSlot slot, System.Random random, bool clothing)
        {
            // Always draw the same amount of numbers per slot, so a change in one slot
            // (e.g. a new hat) doesn't reshuffle the slots after it.
            double fill = random.NextDouble();
            double partRoll = random.NextDouble();
            double colorRoll = random.NextDouble();
            var colorRandom = new System.Random(random.Next());
            double offsetRoll = random.NextDouble();
            double scaleRoll = random.NextDouble();

            var choice = new SlotChoice { Part = -1, Scale = 1f };
            if (slot == null || fill >= slot.Chance)
                return choice;

            choice.Part = PickWeighted(slot.Parts, p => p?.Prefab != null ? p.Weight : 0f, partRoll);
            if (choice.Part < 0)
                return choice;

            int colorIndex = PickWeighted(slot.Colors, c => c?.Weight ?? 0f, colorRoll);
            if (colorIndex >= 0 && slot.Parts[choice.Part].CanRecolor)
            {
                choice.Recolored = true;
                PaletteColor color = slot.Colors[colorIndex].PickColor(colorRandom);
                choice.Color = (clothing ? ReservedColors.Avoid(color) : color).ToUv();
            }

            choice.OffsetY = ((float)offsetRoll * 2f - 1f) * slot.OffsetYJitter;
            choice.Scale = Mathf.Lerp(slot.ScaleRange.x, slot.ScaleRange.y, (float)scaleRoll);
            return choice;
        }

        /// <summary>Index picked by weight with <paramref name="roll"/> in [0, 1), or -1 if nothing has weight.</summary>
        public static int PickWeighted<T>(IReadOnlyList<T> items, Func<T, float> weight, double roll)
        {
            if (items == null)
                return -1;

            float total = 0f;
            foreach (T item in items)
                total += Mathf.Max(0f, weight(item));
            if (total <= 0f)
                return -1;

            double target = roll * total;
            int last = -1;
            for (int i = 0; i < items.Count; i++)
            {
                float w = Mathf.Max(0f, weight(items[i]));
                if (w <= 0f)
                    continue;
                last = i;
                if (target < w)
                    return i;
                target -= w;
            }
            return last; // rounding at the very end of the range
        }

        static float Lerp(Vector2 range, System.Random random) =>
            Mathf.Lerp(range.x, range.y, (float)random.NextDouble());
    }

    [Serializable]
    public struct SlotChoice
    {
        /// <summary>Index into the slot's parts, -1 = slot stays empty.</summary>
        public int Part;

        /// <summary>When true the part is moved to <see cref="Color"/> on the palette.</summary>
        public bool Recolored;

        /// <summary>Target palette coordinate, see <see cref="CapsulePalette"/>.</summary>
        public Vector2 Color;

        public float OffsetY;
        public float Scale;

        public bool IsEmpty => Part < 0;
    }
}
