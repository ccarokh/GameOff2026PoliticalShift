using System;
using System.Collections.Generic;
using PoliticalShift.Characters;
using UnityEngine;

/// <summary>What the character editor lets the player choose (#3666), in the order of its rows.</summary>
public enum PlayerFeature
{
    Skin,
    Hair,
    HairColor,
    Eyes,
    Brows,
    Nose,
    Mouth,
    Glasses,
    Hat,
    Shirt,
    Pants,
    Height,
    Width,
}

/**
 * The player's own character (#3666): built once in the character editor at the start of a
 * campaign, kept in the savegame and worn the whole campaign long. It is a seed - the plain
 * look everything the editor doesn't offer comes from (OwnClothesLook.PlainSeed: no outfit,
 * no costume, no helmet) - and one choice per PlayerFeature, an index into that feature's
 * options in the catalog (Options). Build turns it into the genome the mirror, the fists and
 * the hands show; Dress puts a costume on it: only the clothes and the headwear (and with it
 * the hands of a costume) change, the face and the body stay the player's.
 *
 * A savegame from before the editor has no character (Made is false): it gets the fixed one
 * of LegacySeed, the same every time.
 */
[Serializable]
public class PlayerCharacter
{
    /// <summary>The character of a savegame from before the editor - and of a level started without the main menu.</summary>
    public const int LegacySeed = 52017;

    /// <summary>The steps of Height and Width over the catalog's range.</summary>
    public const int SizeSteps = 5;

    public static readonly int FeatureCount = Enum.GetValues(typeof(PlayerFeature)).Length;

    /// <summary>False in a savegame from before the editor (JsonUtility fills a missing field with a blank one).</summary>
    public bool Made;

    /// <summary>The look all that the editor doesn't choose comes from (stripes, sleeves, ears, the nose's size ...).</summary>
    public int Seed;

    /// <summary>One option index per PlayerFeature, in enum order.</summary>
    public int[] Choices = new int[0];

    // The kit's mouth heights when the mouth slot is empty (as in CharacterGenome).
    private const float DefaultMouthBottom = 1.12f;
    private const float DefaultMouthTop = 1.24f;

    // Seed -> plain seed, per catalog: PlainSeed may roll a few looks.
    private static CharacterPartCatalog s_PlainCatalog;
    private static readonly Dictionary<int, int> s_PlainSeeds = new();

    #region Making

    /// <summary>A character from <paramref name="seed"/>: the plain look and a random choice for every feature, the same for the same seed.</summary>
    public static PlayerCharacter Random(int seed, CharacterPartCatalog catalog)
    {
        var character = new PlayerCharacter { Made = true, Seed = seed, Choices = new int[FeatureCount] };
        var random = new System.Random(unchecked(seed * 486187739 + 0x3666));
        for (int i = 0; i < FeatureCount; i++)
        {
            int count = OptionCount(catalog, (PlayerFeature)i);
            character.Choices[i] = count > 0 ? random.Next(count) : 0;
        }

        // Height and width around the middle more often than at the ends.
        int middle = SizeSteps / 2;
        character.Choices[(int)PlayerFeature.Height] = Mathf.Clamp(middle + random.Next(3) - 1, 0, SizeSteps - 1);
        character.Choices[(int)PlayerFeature.Width] = Mathf.Clamp(middle + random.Next(3) - 1, 0, SizeSteps - 1);

        // A face without glasses and a bare head more often than not.
        if (random.NextDouble() < 0.6)
            character.Choices[(int)PlayerFeature.Glasses] = 0;
        if (random.NextDouble() < 0.5)
            character.Choices[(int)PlayerFeature.Hat] = 0;

        character.MakeFit(catalog);
        return character;
    }

    /// <summary>The fixed character of a savegame without one.</summary>
    public static PlayerCharacter Legacy(CharacterPartCatalog catalog) => Random(LegacySeed, catalog);

    /// <summary>A copy that the editor may change without touching this one.</summary>
    public PlayerCharacter Clone() => new()
    {
        Made = Made,
        Seed = Seed,
        Choices = Choices != null ? (int[])Choices.Clone() : new int[0],
    };

    /// <summary>The option of <paramref name="feature"/>, always a valid index (an older or broken savegame wraps around).</summary>
    public int Choice(PlayerFeature feature, CharacterPartCatalog catalog)
    {
        int count = OptionCount(catalog, feature);
        int i = (int)feature;
        int value = Choices != null && i < Choices.Length ? Choices[i] : 0;
        return count > 0 ? (int)Mathf.Repeat(value, count) : 0;
    }

    /// <summary>
    /// The next (<paramref name="direction"/> 1) or previous (-1) option of <paramref name="feature"/>,
    /// skipping what doesn't go together (Fits): glasses under a hat that keeps them off, glasses on a cyclops.
    /// </summary>
    public void Step(PlayerFeature feature, int direction, CharacterPartCatalog catalog)
    {
        int count = OptionCount(catalog, feature);
        if (count <= 0)
            return;

        EnsureChoices();
        int start = Choice(feature, catalog);
        for (int n = 1; n <= count; n++)
        {
            Choices[(int)feature] = (int)Mathf.Repeat(start + direction * n, count);
            if (Fits(catalog))
                return;
        }

        Choices[(int)feature] = start;
    }

    /// <summary>Whether the choices go together: no glasses on the cyclops' one eye, none under a hat the ban list keeps off glasses.</summary>
    public bool Fits(CharacterPartCatalog catalog)
    {
        if (catalog == null)
            return true;

        CharacterPart glasses = GlassesPart(catalog);
        if (glasses == null)
            return true;
        if (EyeOptions(catalog)[Choice(PlayerFeature.Eyes, catalog)] == EyeStyle.Cyclops)
            return false;

        CharacterPart hat = HatPart(catalog);
        return hat == null || !catalog.Clashes(hat.Prefab, glasses.Prefab);
    }

    /// <summary>Takes off what doesn't fit: the glasses first.</summary>
    private void MakeFit(CharacterPartCatalog catalog)
    {
        EnsureChoices();
        if (!Fits(catalog))
            Choices[(int)PlayerFeature.Glasses] = 0;
    }

    private void EnsureChoices()
    {
        if (Choices != null && Choices.Length >= FeatureCount)
            return;

        var choices = new int[FeatureCount];
        if (Choices != null)
            Array.Copy(Choices, choices, Choices.Length);
        Choices = choices;
    }

    #endregion

    #region Options

    /// <summary>How many options <paramref name="feature"/> has in <paramref name="catalog"/>.</summary>
    public static int OptionCount(CharacterPartCatalog catalog, PlayerFeature feature)
    {
        if (catalog == null)
            return 0;

        HumanBodySettings human = catalog.Human ?? new HumanBodySettings();
        return feature switch
        {
            PlayerFeature.Skin => SkinOptions(human).Count,
            PlayerFeature.Hair => Enum.GetValues(typeof(HairStyle)).Length,
            PlayerFeature.HairColor => ColorOptions(human.HairColors, false).Count,
            PlayerFeature.Eyes => EyeOptions(catalog).Count,
            PlayerFeature.Brows => Enum.GetValues(typeof(BrowStyle)).Length,
            PlayerFeature.Nose => Enum.GetValues(typeof(NoseShape)).Length,
            PlayerFeature.Mouth => Enum.GetValues(typeof(MouthStyle)).Length,
            PlayerFeature.Glasses => 1 + PartOptions(catalog.Eyewear, false).Count,
            PlayerFeature.Hat => 1 + PartOptions(catalog.Headwear, true).Count,
            PlayerFeature.Shirt => ColorOptions(human.ShirtColors, true).Count,
            PlayerFeature.Pants => ColorOptions(human.PantsColors, true).Count,
            PlayerFeature.Height or PlayerFeature.Width => SizeSteps,
            _ => 0,
        };
    }

    /// <summary>The skin colours: two shades of every natural range, then the middle of every fantasy range (green, blue ...).</summary>
    public static List<PaletteColor> SkinOptions(HumanBodySettings human)
    {
        var options = new List<PaletteColor>();
        foreach (PaletteColorRange range in human.SkinColors ?? new List<PaletteColorRange>())
        {
            if (range == null)
                continue;
            options.Add(ColorIn(range, 0.25f));
            options.Add(ColorIn(range, 0.75f));
        }

        options.AddRange(ColorOptions(human.FantasySkinColors, false));
        if (options.Count == 0)
            options.Add(new PaletteColor { Hue = 0.06f, Shade = 0.7f });
        return options;
    }

    /// <summary>The middle of every range; clothes never in party red or blue (ReservedColors, #3506).</summary>
    public static List<PaletteColor> ColorOptions(List<PaletteColorRange> ranges, bool clothing)
    {
        var options = new List<PaletteColor>();
        foreach (PaletteColorRange range in ranges ?? new List<PaletteColorRange>())
        {
            if (range == null || range.Weight <= 0f)
                continue;
            PaletteColor color = ColorIn(range, 0.5f);
            options.Add(clothing ? ReservedColors.Avoid(color) : color);
        }

        if (options.Count == 0)
            options.Add(new PaletteColor { Gray = true, Shade = 0.5f });
        return options;
    }

    /// <summary>The colour at <paramref name="shade"/> (0..1) of the range's shades, in the middle of its hues (a range may wrap over red).</summary>
    public static PaletteColor ColorIn(PaletteColorRange range, float shade)
    {
        float value = Mathf.Lerp(range.ShadeMin, range.ShadeMax, shade);
        if (range.Grayscale)
            return new PaletteColor { Gray = true, Shade = value };

        float hueMax = range.HueMax < range.HueMin ? range.HueMax + 1f : range.HueMax;
        return new PaletteColor { Hue = Mathf.Repeat((range.HueMin + hueMax) * 0.5f, 1f), Shade = value };
    }

    /// <summary>The eyes: round and button always, googly and the cyclops if the catalog has their kit part.</summary>
    public static List<EyeStyle> EyeOptions(CharacterPartCatalog catalog)
    {
        var options = new List<EyeStyle> { EyeStyle.Round, EyeStyle.Button };
        if (EyePart(catalog, EyeStyle.Googly) >= 0)
            options.Add(EyeStyle.Googly);
        if (EyePart(catalog, EyeStyle.Cyclops) >= 0)
            options.Add(EyeStyle.Cyclops);
        return options;
    }

    /// <summary>
    /// The parts of a slot that may be chosen, as indices into it - for the headwear only the
    /// plain ones the own clothes may wear (no costume, no helmet, OwnClothesLook).
    /// </summary>
    public static List<int> PartOptions(PartSlot slot, bool plainOnly)
    {
        var options = new List<int>();
        if (slot == null)
            return options;

        for (int i = 0; i < slot.Parts.Count; i++)
        {
            CharacterPart part = slot.Parts[i];
            if (part == null || part.Prefab == null || part.Weight <= 0f)
                continue;
            if (plainOnly && (part.Costume || part.Prefab.name.Contains("Helmet")))
                continue;
            options.Add(i);
        }

        return options;
    }

    /// <summary>The kit eye part the face takes <paramref name="style"/> from (CharacterGenome.FaceEyeStyle), -1 if there is none.</summary>
    public static int EyePart(CharacterPartCatalog catalog, EyeStyle style, int preferred = -1)
    {
        PartSlot eyes = catalog != null ? catalog.Eyes : null;
        if (eyes == null)
            return -1;

        bool Matches(int i)
        {
            CharacterPart part = i >= 0 && i < eyes.Parts.Count ? eyes.Parts[i] : null;
            if (part == null || part.Prefab == null)
                return false;
            EyeStyle kit = CharacterGenome.FaceEyeStyle(part.Prefab.name, EyeStyle.Round);
            return style is EyeStyle.Googly or EyeStyle.Cyclops ? kit == style : kit == EyeStyle.Round;
        }

        if (Matches(preferred))
            return preferred;

        for (int i = 0; i < eyes.Parts.Count; i++)
        {
            if (eyes.Parts[i] != null && eyes.Parts[i].Weight > 0f && Matches(i))
                return i;
        }

        return -1;
    }

    private CharacterPart GlassesPart(CharacterPartCatalog catalog)
    {
        int choice = Choice(PlayerFeature.Glasses, catalog);
        List<int> parts = PartOptions(catalog.Eyewear, false);
        return choice > 0 && choice <= parts.Count ? catalog.Eyewear.Parts[parts[choice - 1]] : null;
    }

    private CharacterPart HatPart(CharacterPartCatalog catalog)
    {
        int choice = Choice(PlayerFeature.Hat, catalog);
        List<int> parts = PartOptions(catalog.Headwear, true);
        return choice > 0 && choice <= parts.Count ? catalog.Headwear.Parts[parts[choice - 1]] : null;
    }

    #endregion

    #region Genome

    /// <summary>The character in its own clothes, as a genome of <paramref name="catalog"/> (a new one every call).</summary>
    public CharacterGenome Build(CharacterPartCatalog catalog)
    {
        if (catalog == null)
            return null;

        CharacterGenome genome = CharacterGenome.Generate(catalog, PlainSeed(Seed, catalog));
        if (!genome.Human.Enabled)
            return genome;

        HumanBodySettings human = catalog.Human ?? new HumanBodySettings();
        UndoEyesDropped(genome);

        // The kit parts: the eye part the face's eyes come from, glasses and hat.
        EyeStyle eyes = EyeOptions(catalog)[Choice(PlayerFeature.Eyes, catalog)];
        SetPart(genome, CharacterSlot.Eyes, EyePart(catalog, eyes, genome[CharacterSlot.Eyes].Part));
        SetPart(genome, CharacterSlot.Eyewear, Fits(catalog) ? PartIndex(catalog.Eyewear, Choice(PlayerFeature.Glasses, catalog), false) : -1);
        SetPart(genome, CharacterSlot.Headwear, PartIndex(catalog.Headwear, Choice(PlayerFeature.Hat, catalog), true));

        HumanLook look = genome.Human;
        look.Skin = SkinOptions(human)[Choice(PlayerFeature.Skin, catalog)];
        look.Hair = (HairStyle)Choice(PlayerFeature.Hair, catalog);
        look.HairColor = ColorOptions(human.HairColors, false)[Choice(PlayerFeature.HairColor, catalog)];
        look.Brows = (BrowStyle)Choice(PlayerFeature.Brows, catalog);
        look.Shirt = ColorOptions(human.ShirtColors, true)[Choice(PlayerFeature.Shirt, catalog)];
        look.Pants = ColorOptions(human.PantsColors, true)[Choice(PlayerFeature.Pants, catalog)];
        // The uniform is for the guards only (#3530).
        look.Shirt = ReservedColors.AvoidUniform(look.Shirt, look.Pants);
        look.Nose = (NoseShape)Choice(PlayerFeature.Nose, catalog);
        look.Mouth = (MouthStyle)Choice(PlayerFeature.Mouth, catalog);
        genome.Human = look;

        genome.BodyScale = new Vector2(
            Mathf.Lerp(catalog.WidthRange.x, catalog.WidthRange.y, Choice(PlayerFeature.Width, catalog) / (float)(SizeSteps - 1)),
            Mathf.Lerp(catalog.HeightRange.x, catalog.HeightRange.y, Choice(PlayerFeature.Height, catalog) / (float)(SizeSteps - 1)));

        FitFace(catalog, genome, eyes);
        return genome;
    }

    /// <summary>
    /// <paramref name="player"/> (Build) in the costume of <paramref name="costume"/> (a genome of
    /// the costume's seed): its outfit, clothes and headwear - with the headwear the hands of a
    /// costume (#3536). Face, skin, hair, size and the player's glasses stay; the glasses come
    /// off only where the costume leaves no room for them.
    /// </summary>
    public static CharacterGenome Dress(CharacterGenome player, CharacterGenome costume, CharacterPartCatalog catalog)
    {
        if (player == null || costume == null || catalog == null || !player.Human.Enabled || !costume.Human.Enabled)
            return player;

        CharacterGenome genome = Copy(player);
        HumanBodySettings human = catalog.Human ?? new HumanBodySettings();
        EyeStyle eyes = genome.Human.Eyes;
        UndoEyesDropped(genome);

        genome.Slots[(int)CharacterSlot.Headwear] = costume[CharacterSlot.Headwear];

        HumanLook look = genome.Human;
        HumanLook worn = costume.Human;
        look.Outfit = worn.Outfit;
        look.Shirt = worn.Shirt;
        look.Pants = worn.Pants;
        look.StripeTop = worn.StripeTop;
        look.StripeBottom = worn.StripeBottom;
        look.StripeTopWidth = worn.StripeTopWidth;
        look.StripeBottomWidth = worn.StripeBottomWidth;
        look.LongSleeves = worn.LongSleeves;
        look.Shoes = worn.Shoes;

        // The collar below the player's mouth, not the costume's.
        look.ShirtTop = Mathf.Min(worn.ShirtTop, look.MouthBottom - human.MinGapBelowMouth);
        look.ShirtBottom = look.Outfit != Outfit.None ? look.ShirtTop - HumanLook.OutfitLength : Mathf.Min(worn.ShirtBottom, look.ShirtTop - 0.1f);
        genome.Human = look;

        // No room for the glasses in a costume around the body or under a hat that keeps them off.
        CharacterPart hat = PartOf(catalog.Headwear, genome[CharacterSlot.Headwear]);
        CharacterPart glasses = PartOf(catalog.Eyewear, genome[CharacterSlot.Eyewear]);
        if (glasses != null && hat != null && (hat.Costume || catalog.Clashes(hat.Prefab, glasses.Prefab)))
            SetPart(genome, CharacterSlot.Eyewear, -1);

        CharacterGenome.DropHatOffOutfitGlasses(catalog, genome);
        FitFace(catalog, genome, eyes);
        return genome;
    }

    /// <summary>
    /// The face for the parts the genome got now (as CharacterGenome.FitEyesToHeadwear does it):
    /// the eyes below the hat it wears, the heights that follow the eyes from the same draws
    /// again, the nose's shape and the cyclops' face. No new random number.
    /// </summary>
    private static void FitFace(CharacterPartCatalog catalog, CharacterGenome genome, EyeStyle eyes)
    {
        HumanBodySettings human = catalog.Human ?? new HumanBodySettings();
        HumanLook look = genome.Human;
        look.Eyes = eyes;
        genome.Human = look;

        OutfitSettings outfit = human.FindOutfit(look.Outfit);
        if (outfit == null || !(outfit.HasHat || outfit.HasCowl))
            CharacterGenome.KeepEyesBelowHat(catalog, genome);

        Vector2 heights = CharacterGenome.FaceEyeHeights(catalog, genome);
        Vector2 mouth = CharacterGenome.PartHeights(catalog, genome, CharacterSlot.Mouth, new Vector2(DefaultMouthBottom, DefaultMouthTop));
        HumanLook fresh = HumanLook.Generate(human, genome.Seed, heights.x, heights.y, mouth.x, mouth.y);

        look = genome.Human;
        look.EyesBottom = fresh.EyesBottom;
        look.EyesTop = fresh.EyesTop;
        look.MouthBottom = fresh.MouthBottom;
        look.MouthTop = fresh.MouthTop;
        look.EarY = fresh.EarY;
        look.FringeY = fresh.FringeY;

        // The nose of the rolled shape, turned into the chosen one (as HumanLook.Generate shapes it).
        float size = fresh.NoseSize / NoseFactor(fresh.Nose);
        float y = fresh.NoseY + (fresh.Nose == NoseShape.Bulb ? 0.02f : 0f);
        look.NoseSize = size * NoseFactor(look.Nose);
        look.NoseY = y - (look.Nose == NoseShape.Bulb ? 0.02f : 0f);

        // The cyclops never with the gap-toothed mouth (CharacterGenome.FitCyclopsFace).
        if (look.Eyes == EyeStyle.Cyclops && look.Mouth == MouthStyle.Gap)
            look.Mouth = MouthStyle.Normal;
        genome.Human = look;

        CharacterGenome.FitCyclopsFace(catalog, genome, genome.Seed);
    }

    private static float NoseFactor(NoseShape shape) => shape switch
    {
        NoseShape.Bulb => 1.2f,
        NoseShape.Button => 0.7f,
        _ => 1f,
    };

    /// <summary>Puts the eyes back where they were before the shift below a hat (KeepEyesBelowHat does it again).</summary>
    private static void UndoEyesDropped(CharacterGenome genome)
    {
        SlotChoice eyes = genome[CharacterSlot.Eyes];
        eyes.OffsetY += genome.EyesDropped;
        genome.EyesDropped = 0f;
        genome.Slots[(int)CharacterSlot.Eyes] = eyes;
    }

    /// <summary>The slot index of option <paramref name="choice"/> of a part feature (0 = none), -1 for none.</summary>
    private static int PartIndex(PartSlot slot, int choice, bool plainOnly)
    {
        List<int> parts = PartOptions(slot, plainOnly);
        return choice > 0 && choice <= parts.Count ? parts[choice - 1] : -1;
    }

    /// <summary>Another part in a slot; keeps the shift, the size and - if it can be recoloured - the colour the slot rolled.</summary>
    private static void SetPart(CharacterGenome genome, CharacterSlot slot, int part)
    {
        SlotChoice choice = genome[slot];
        if (part == choice.Part)
            return;

        if (part < 0)
        {
            genome.Slots[(int)slot] = new SlotChoice { Part = -1, Scale = 1f };
            return;
        }

        if (choice.IsEmpty)
            choice = new SlotChoice { Scale = 1f };
        choice.Part = part;
        genome.Slots[(int)slot] = choice;
    }

    private static CharacterPart PartOf(PartSlot slot, SlotChoice choice) =>
        slot == null || choice.IsEmpty || choice.Part >= slot.Parts.Count ? null : slot.Parts[choice.Part];

    private static CharacterGenome Copy(CharacterGenome genome) => new()
    {
        Seed = genome.Seed,
        BodyScale = genome.BodyScale,
        EyesDropped = genome.EyesDropped,
        Slots = (SlotChoice[])genome.Slots.Clone(),
        Human = genome.Human,
    };

    /// <summary>The plain look of <paramref name="seed"/> (OwnClothesLook.PlainSeed), remembered per catalog.</summary>
    private static int PlainSeed(int seed, CharacterPartCatalog catalog)
    {
        if (s_PlainCatalog != catalog)
        {
            s_PlainCatalog = catalog;
            s_PlainSeeds.Clear();
        }

        if (!s_PlainSeeds.TryGetValue(seed, out int plain))
        {
            plain = OwnClothesLook.PlainSeed(seed, catalog);
            s_PlainSeeds[seed] = plain;
        }

        return plain;
    }

    #endregion

    #region The player's look in the game

    /// <summary>
    /// The genome of the look the player wears in <paramref name="outfit"/> (DisguiseState.OwnClothes
    /// or a costume): the character of the campaign (GameManager.Character), dressed in the costume.
    /// Without a GameManager the fixed character in its own clothes.
    /// </summary>
    public static CharacterGenome LookOf(CharacterPartCatalog catalog, int outfit)
    {
        GameManager manager = GameManager.Instance;
        if (manager == null)
            return Legacy(catalog).Build(catalog);

        CharacterGenome own = manager.CharacterFor(catalog).Build(catalog);
        return outfit == DisguiseState.OwnClothes ? own : Dress(own, CostumeOf(catalog, outfit, own, manager.GetOutfitSeed), catalog);
    }

    /// <summary>How many looks of a costume's seed are tried for one that is clearly a costume (one comes long before).</summary>
    public const int CostumeTries = 256;

    /// <summary>
    /// The costume number <paramref name="outfit"/> (0, 1, ...) for <paramref name="own"/> (Build):
    /// the look of its seed (<paramref name="seedOf"/>, GameManager.GetOutfitSeed) if that is clearly
    /// a costume - an outfit or a headwear - and looks other than the own clothes and the costume
    /// before; otherwise the first look after it that does (OwnClothesLook.Candidate, the same every
    /// time). The player is never the same after the mirror. Only the costume is drawn again,
    /// nothing of the player.
    /// </summary>
    public static CharacterGenome CostumeOf(CharacterPartCatalog catalog, int outfit, CharacterGenome own, Func<int, int> seedOf)
    {
        if (catalog == null || seedOf == null || outfit < 0)
            return null;

        (Outfit, int) ownKey = CostumeKey(own);
        (Outfit, int) before = ownKey;
        CharacterGenome costume = null;
        for (int i = 0; i <= outfit; i++)
        {
            costume = PickCostume(catalog, seedOf(i), own, ownKey, before);
            before = CostumeKey(Dress(own, costume, catalog));
        }

        return costume;
    }

    /// <summary>What makes a look a costume: its outfit and its headwear part (-1 = none).</summary>
    public static (Outfit outfit, int hat) CostumeKey(CharacterGenome genome)
    {
        if (genome == null)
            return (Outfit.None, -1);
        return (genome.Human.Enabled ? genome.Human.Outfit : Outfit.None, genome[CharacterSlot.Headwear].Part);
    }

    /// <summary>Whether <paramref name="genome"/> is clearly a costume: an outfit or a headwear.</summary>
    public static bool IsCostume(CharacterGenome genome)
    {
        (Outfit outfit, int hat) = CostumeKey(genome);
        return outfit != Outfit.None || hat >= 0;
    }

    /// <summary>The first look of <paramref name="seed"/> that, worn by <paramref name="player"/>, is a costume and other than the own clothes and the costume before.</summary>
    private static CharacterGenome PickCostume(CharacterPartCatalog catalog, int seed, CharacterGenome player, (Outfit, int) own, (Outfit, int) before)
    {
        CharacterGenome first = null;
        for (int i = 0; i < CostumeTries; i++)
        {
            CharacterGenome candidate = CharacterGenome.Generate(catalog, OwnClothesLook.Candidate(seed, i));
            first ??= candidate;
            CharacterGenome worn = player != null ? Dress(player, candidate, catalog) : candidate;
            (Outfit, int) key = CostumeKey(worn);
            if (IsCostume(worn) && !key.Equals(own) && !key.Equals(before))
                return candidate;
        }

        return first;
    }

    /// <summary>How far the eye stays under the top of the capsule (#3698): the head must not stick out.</summary>
    public const float EyeBelowCapsuleTop = 0.03f;

    /// <summary>
    /// The eye height over the floor of the smallest size the editor offers (#3698), in metres:
    /// a person of about 1.50 m. The player's origin is at his feet and the camera sits exactly
    /// this high (measured; the doors are 2.10 m) - tune it here.
    /// </summary>
    public const float SmallestEyeHeight = 1.40f;

    /// <summary>
    /// The eye height of the tallest size (#3698): a person of about 1.95 m - tune it here. The
    /// capsule still caps it (EyeBelowCapsuleTop under its top).
    /// </summary>
    public const float TallestEyeHeight = 1.83f;

    /// <summary>
    /// The height of the eyes of <paramref name="character"/> (#3698): from SmallestEyeHeight to
    /// TallestEyeHeight in a straight line over the height chosen in the editor - the player
    /// camera's home, so a small figure looks from lower down and a tall one from higher up.
    /// Only the size counts, not where a face's eyes sit (a hat pushes them down by up to some
    /// 13 cm): the view should not drop with a cap. The mirror fits its figure to the camera
    /// anyway. Kept inside a capsule of <paramref name="capsuleHeight"/>.
    /// </summary>
    public static float EyeHeight(CharacterPartCatalog catalog, PlayerCharacter character, float capsuleHeight)
    {
        return EyeHeightOf(character.Build(catalog).BodyScale.y, catalog.HeightRange, capsuleHeight);
    }

    /// <summary>
    /// The eye height of a figure of <paramref name="heightScale"/> within the editor's
    /// <paramref name="heightRange"/>, inside the capsule (#3698, pure rule).
    /// </summary>
    public static float EyeHeightOf(float heightScale, Vector2 heightRange, float capsuleHeight)
    {
        float size = Mathf.InverseLerp(heightRange.x, heightRange.y, heightScale);
        float eye = Mathf.Lerp(SmallestEyeHeight, TallestEyeHeight, size);
        return Mathf.Clamp(eye, capsuleHeight * 0.5f, capsuleHeight - EyeBelowCapsuleTop);
    }

    /// <summary>The look the player wears right now (LookOf the current outfit).</summary>
    public static CharacterGenome CurrentLook(CharacterPartCatalog catalog)
    {
        GameManager manager = GameManager.Instance;
        return LookOf(catalog, manager != null ? manager.Disguise.CurrentOutfit : DisguiseState.OwnClothes);
    }

    #endregion
}
