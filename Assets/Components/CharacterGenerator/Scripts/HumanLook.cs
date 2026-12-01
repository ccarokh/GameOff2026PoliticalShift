using System;
using System.Collections.Generic;
using UnityEngine;

namespace PoliticalShift.Characters
{
    /// <summary>Where the limbs attach to the procedural body (CharacterAppearance.GetAnchor).</summary>
    public enum HumanAnchor
    {
        ShoulderLeft,
        ShoulderRight,
        HipLeft,
        HipRight,
    }

    /// <summary>Which procedural parts a character got (CharacterAppearance.HumanParts) - all in one mesh.</summary>
    [Flags]
    public enum HumanPart
    {
        None = 0,
        Body = 1,
        Nose = 2,
        Ears = 4,
        Hair = 8,
        Bun = 16,
        Quiff = 32,

        /// <summary>Arms, legs, mittens and shoes on a humanoid skeleton (#3494).</summary>
        Limbs = 64,
    }

    /// <summary>The shape of the procedural nose.</summary>
    public enum NoseShape
    {
        Sphere,

        /// <summary>Bigger and a little lower: a bulbous nose.</summary>
        Bulb,

        /// <summary>Wide and flat.</summary>
        Oval,

        /// <summary>Small and round.</summary>
        Button,
    }

    /// <summary>The eyes of the procedural face (#3516).</summary>
    public enum EyeStyle
    {
        /// <summary>White eyes with a pupil.</summary>
        Round,
        /// <summary>Small black button eyes.</summary>
        Button,
        /// <summary>Big googly eyes with big pupils.</summary>
        Googly,
        /// <summary>One big eye in the middle.</summary>
        Cyclops,
    }

    /// <summary>The brows of the procedural face (#3516).</summary>
    public enum BrowStyle
    {
        Bar,
        Thin,
        Bushy,
    }

    /// <summary>The mouth details of the procedural face (#3516).</summary>
    public enum MouthStyle
    {
        Normal,
        /// <summary>Two big front teeth that always show.</summary>
        BuckTeeth,
        /// <summary>A gap between the front teeth.</summary>
        Gap,
    }

    /// <summary>The procedural hair.</summary>
    public enum HairStyle
    {
        Bald,

        /// <summary>A short cap over the top of the head with a fringe above the brows.</summary>
        Short,

        /// <summary>Sides and back down to mouth height, the face stays free.</summary>
        Bob,

        /// <summary>A short cap with a bun on top and a hair tie in an accent colour.</summary>
        Bun,

        /// <summary>A short cap with a little quiff at the front.</summary>
        Quiff,
    }

    /// <summary>A whole outfit instead of the rolled shirt and trousers.</summary>
    public enum Outfit
    {
        None,

        /// <summary>A black tailcoat with satin lapels and tails, white shirt and bow tie.</summary>
        Tailcoat,

        /// <summary>A bat costume: black suit, yellow belt, cape and a cowl with pointed ears.</summary>
        Bat,

        /// <summary>All in black: a long coat worn open, a belt, small dark sunglasses.</summary>
        LongCoat,

        /// <summary>Leather trousers with braces and an embroidered chest strap over a white shirt.</summary>
        Lederhosen,

        /// <summary>A hanbok: a long blue robe with a crossed white collar, and the gat, a black hat with a wide brim.</summary>
        Hanbok,
    }

    /// <summary>One outfit the generator may roll: its chance and the models that lie on the body.</summary>
    [Serializable]
    public class OutfitSettings
    {
        public Outfit Kind;

        [Tooltip("Probability that a character wears this outfit.")]
        [Range(0f, 1f)]
        public float Chance = 0.05f;

        [Tooltip("Follows the chest. Modelled around the body (radius 0.5) with y = 0 at the upper edge of the shirt and the waist at -HumanLook.OutfitLength.")]
        public GameObject Body;

        [Tooltip("Optional, follows the head and replaces the headwear, hair and ears. Modelled in kit space (feet at 0, head top at 2).")]
        public GameObject Head;

        [Tooltip("The head piece is a pair of glasses: it sits at the height of the eyes (modelled around y = 0) and replaces the eyewear - hat, hair and ears stay.")]
        public bool HeadIsEyewear;

        [Tooltip("The head piece is a hat (modelled in kit space): it replaces the headwear and the hair lies flat under it, but hair and ears stay.")]
        public bool HeadIsHat;

        /// <summary>The head piece covers the whole head (the bat cowl): no hat, no hair, no ears.</summary>
        public bool HasCowl => Head != null && !HeadIsEyewear && !HeadIsHat;

        /// <summary>The head piece is a hat on top of the hair (the gat).</summary>
        public bool HasHat => Head != null && HeadIsHat && !HeadIsEyewear;

        /// <summary>The head piece is worn on the eyes.</summary>
        public bool HasGlasses => Head != null && HeadIsEyewear;
    }

    /// <summary>A colour of the capsule palette as hue and shade (or gray), so it can be made darker or redder.</summary>
    [Serializable]
    public struct PaletteColor
    {
        public bool Gray;

        /// <summary>0 red, 0.17 yellow, 0.33 green, 0.5 cyan, 0.67 blue, 0.83 magenta, 1 red.</summary>
        public float Hue;

        /// <summary>0 black, 0.5 saturated, 1 white.</summary>
        public float Shade;

        public Vector2 ToUv() => Gray ? CapsulePalette.Gray(Shade) : CapsulePalette.Hue(Hue, Shade);

        /// <summary>The same colour, <paramref name="shade"/> lighter (negative = darker) and shifted in hue.</summary>
        public PaletteColor Shifted(float shade, float hue = 0f) => new()
        {
            Gray = Gray,
            Hue = Mathf.Repeat(Hue + hue, 1f),
            Shade = Mathf.Clamp01(Shade + shade),
        };
    }

    /// <summary>
    /// What the generator may roll for the human look (#3493): the bands of the body,
    /// nose, ears and hair, with their colour ranges. Lives in the CharacterPartCatalog.
    /// Lengths are in kit units (feet at 0, the body 1 wide and 2 high).
    /// </summary>
    [Serializable]
    public class HumanBodySettings
    {
        [Tooltip("Probability that a character gets the procedural human body; otherwise a body of the kit (creatures, robots) without bands, hair, nose, ears and limbs. 1 = everybody is human (the user wants arms and legs on every voter).")]
        [Range(0f, 1f)]
        public float Chance = 1f;

        [Header("Bands")]
        [Tooltip("Upper edge of the shirt (y).")]
        public Vector2 ShirtTopRange = new(0.85f, 0.98f);

        [Tooltip("The shirt ends at least this far below the bottom of the mouth.")]
        [Min(0f)]
        public float MinGapBelowMouth = 0.12f;

        [Tooltip("Lower edge of the shirt (y); below it the trousers.")]
        public Vector2 ShirtBottomRange = new(0.5f, 0.65f);

        [Tooltip("Probability of a coloured stripe at each edge of the shirt.")]
        [Range(0f, 1f)]
        public float StripeChance = 0.5f;

        public Vector2 StripeWidthRange = new(0.03f, 0.06f);

        [Header("Colours")]
        public List<PaletteColorRange> SkinColors = new()
        {
            // The palette has no desaturated tones: around shade 0.5 every hue is fully saturated,
            // so human skin stays light (towards white) or dark (towards brown).
            new PaletteColorRange { Name = "light", Weight = 3f, HueMin = 0.04f, HueMax = 0.08f, ShadeMin = 0.72f, ShadeMax = 0.86f },
            new PaletteColorRange { Name = "medium", Weight = 2f, HueMin = 0.05f, HueMax = 0.08f, ShadeMin = 0.62f, ShadeMax = 0.72f },
            new PaletteColorRange { Name = "dark", Weight = 1.5f, HueMin = 0.04f, HueMax = 0.07f, ShadeMin = 0.26f, ShadeMax = 0.4f },
        };

        [Tooltip("Probability of a fantasy skin (red, green, blue head) instead of a human one.")]
        [Range(0f, 1f)]
        public float FantasySkinChance = 0.08f;

        public List<PaletteColorRange> FantasySkinColors = new()
        {
            new PaletteColorRange { Name = "red", HueMin = 0.98f, HueMax = 0.02f, ShadeMin = 0.45f, ShadeMax = 0.55f },
            new PaletteColorRange { Name = "green", HueMin = 0.28f, HueMax = 0.36f, ShadeMin = 0.45f, ShadeMax = 0.6f },
            new PaletteColorRange { Name = "blue", HueMin = 0.56f, HueMax = 0.64f, ShadeMin = 0.5f, ShadeMax = 0.65f },
        };

        public List<PaletteColorRange> ShirtColors = new()
        {
            new PaletteColorRange { Name = "white", Weight = 3f, Grayscale = true, ShadeMin = 0.9f, ShadeMax = 1f },
            new PaletteColorRange { Name = "pastel", Weight = 2f, ShadeMin = 0.7f, ShadeMax = 0.84f },
            new PaletteColorRange { Name = "coloured", Weight = 1f, ShadeMin = 0.45f, ShadeMax = 0.6f },
        };

        public List<PaletteColorRange> StripeColors = new()
        {
            new PaletteColorRange { Name = "any", ShadeMin = 0.35f, ShadeMax = 0.55f },
        };

        public List<PaletteColorRange> PantsColors = new()
        {
            new PaletteColorRange { Name = "red", HueMin = 0.97f, HueMax = 0.02f, ShadeMin = 0.35f, ShadeMax = 0.5f },
            new PaletteColorRange { Name = "green", HueMin = 0.28f, HueMax = 0.4f, ShadeMin = 0.25f, ShadeMax = 0.4f },
            new PaletteColorRange { Name = "black", Weight = 1.5f, Grayscale = true, ShadeMin = 0.05f, ShadeMax = 0.15f },
            new PaletteColorRange { Name = "brown", HueMin = 0.06f, HueMax = 0.1f, ShadeMin = 0.25f, ShadeMax = 0.38f },
            new PaletteColorRange { Name = "blue", Weight = 1.5f, HueMin = 0.58f, HueMax = 0.66f, ShadeMin = 0.25f, ShadeMax = 0.4f },
        };

        [Header("Outfits")]
        [Tooltip("Whole outfits (tailcoat, bat costume) that replace the rolled clothes.")]
        public List<OutfitSettings> Outfits = new();

        /// <summary>The settings of <paramref name="kind"/>, null if there are none (or for Outfit.None).</summary>
        public OutfitSettings FindOutfit(Outfit kind)
        {
            if (kind == Outfit.None || Outfits == null)
                return null;
            foreach (OutfitSettings outfit in Outfits)
            {
                if (outfit != null && outfit.Kind == kind)
                    return outfit;
            }
            return null;
        }

        [Header("Nose")]
        [Tooltip("Relative chances of the nose shapes: x sphere, y bulb, z oval, w button.")]
        public Vector4 NoseWeights = Vector4.one;

        [Tooltip("Radius of the nose.")]
        public Vector2 NoseSizeRange = new(0.06f, 0.14f);

        [Header("Ears")]
        [Range(0f, 1f)]
        public float EarChance = 0.85f;

        [Tooltip("Radius of an ear.")]
        public Vector2 EarSizeRange = new(0.07f, 0.11f);

        [Header("Hair")]
        [Tooltip("Relative chances: bald, short, bob, bun, quiff.")]
        public float[] HairWeights = { 0.15f, 1f, 0.6f, 0.5f, 0.6f };

        [Header("Face (#3516)")]
        [Tooltip("Weights of the eye styles Round, Button, Googly, Cyclops - a kit eye part may set the style instead (see CharacterGenome).")]
        public float[] EyeStyleWeights = { 3f, 2f, 1f, 0.4f };

        [Tooltip("Weights of the brow styles Bar, Thin, Bushy.")]
        public float[] BrowStyleWeights = { 2f, 2f, 1f };

        [Tooltip("Weights of the mouth styles Normal, BuckTeeth, Gap.")]
        public float[] MouthStyleWeights = { 4f, 1f, 1f };

        public List<PaletteColorRange> HairColors = new()
        {
            new PaletteColorRange { Name = "black", Weight = 2f, Grayscale = true, ShadeMin = 0.03f, ShadeMax = 0.1f },
            new PaletteColorRange { Name = "dark brown", Weight = 2f, HueMin = 0.06f, HueMax = 0.09f, ShadeMin = 0.15f, ShadeMax = 0.25f },
            new PaletteColorRange { Name = "brown", Weight = 1.5f, HueMin = 0.06f, HueMax = 0.09f, ShadeMin = 0.28f, ShadeMax = 0.38f },
            new PaletteColorRange { Name = "blond", Weight = 1f, HueMin = 0.11f, HueMax = 0.14f, ShadeMin = 0.6f, ShadeMax = 0.72f },
            new PaletteColorRange { Name = "red", Weight = 0.6f, HueMin = 0.02f, HueMax = 0.05f, ShadeMin = 0.4f, ShadeMax = 0.5f },
            new PaletteColorRange { Name = "gray", Weight = 0.6f, Grayscale = true, ShadeMin = 0.6f, ShadeMax = 0.8f },
            new PaletteColorRange { Name = "dyed pink", Weight = 0.15f, HueMin = 0.85f, HueMax = 0.93f, ShadeMin = 0.55f, ShadeMax = 0.65f },
            new PaletteColorRange { Name = "dyed blue", Weight = 0.15f, HueMin = 0.55f, HueMax = 0.65f, ShadeMin = 0.5f, ShadeMax = 0.6f },
            new PaletteColorRange { Name = "dyed green", Weight = 0.15f, HueMin = 0.3f, HueMax = 0.4f, ShadeMin = 0.45f, ShadeMax = 0.55f },
        };

        [Tooltip("Colour of the hair tie of a bun.")]
        public List<PaletteColorRange> HairAccentColors = new()
        {
            new PaletteColorRange { Name = "any", ShadeMin = 0.45f, ShadeMax = 0.55f },
        };

        [Header("Limbs (#3494)")]
        [Tooltip("How far the capsule stands on its legs: the legs come out of the lower half sphere, the visible part below it is about this long.")]
        public Vector2 LegLiftRange = new(0.3f, 0.45f);

        [Tooltip("Radius of the arm and leg tubes; they taper to 80 % towards hands and feet.")]
        public float ArmRadius = 0.07f;

        public float LegRadius = 0.09f;

        [Tooltip("Shoulder to wrist.")]
        public float ArmLength = 0.7f;

        [Tooltip("Probability of long sleeves (the whole arm in the shirt colour); otherwise short sleeves ending just above the elbow.")]
        [Range(0f, 1f)]
        public float LongSleeveChance = 0.5f;

        [Header("Animation (#3494)")]
        [Tooltip("Humanoid animator controller with a float \"Speed\" (leg lengths per second) driving idle - walk - run. Empty = no animation, the arms hang down.")]
        public RuntimeAnimatorController Controller;

        [Tooltip("Speed of the fastest clip of the controller's blend tree (leg lengths per second); above it the animation plays faster.")]
        [Min(0.01f)]
        public float TopClipSpeed = 3.2f;

        public List<PaletteColorRange> ShoeColors = new()
        {
            new PaletteColorRange { Name = "black", Weight = 3f, Grayscale = true, ShadeMin = 0.04f, ShadeMax = 0.12f },
            new PaletteColorRange { Name = "brown", Weight = 2f, HueMin = 0.06f, HueMax = 0.09f, ShadeMin = 0.18f, ShadeMax = 0.3f },
            new PaletteColorRange { Name = "white", Weight = 1.5f, Grayscale = true, ShadeMin = 0.88f, ShadeMax = 0.98f },
            new PaletteColorRange { Name = "bright", Weight = 0.5f, ShadeMin = 0.42f, ShadeMax = 0.55f },
        };
    }

    /// <summary>
    /// The procedural part of a character's look (#3493): body bands, nose, ears and hair.
    /// Rolled from the seed with a random stream of its own, so it never reshuffles the
    /// kit slots of the genome.
    /// </summary>
    [Serializable]
    public struct HumanLook
    {
        /// <summary>False = the character keeps a kit body and none of the parts below.</summary>
        public bool Enabled;

        public PaletteColor Skin;
        public PaletteColor Shirt;
        public PaletteColor Pants;
        public PaletteColor StripeTop;
        public PaletteColor StripeBottom;
        public PaletteColor HairColor;
        public PaletteColor HairAccent;

        /// <summary>Upper and lower edge of the shirt (y).</summary>
        public float ShirtTop;
        public float ShirtBottom;

        /// <summary>Width of the stripe above / below the shirt, 0 = none.</summary>
        public float StripeTopWidth;
        public float StripeBottomWidth;

        public NoseShape Nose;
        public float NoseSize;

        /// <summary>Half the height of the nose (capsule space, CharacterAppearance builds it so): an oval one is flatter.</summary>
        public float NoseHalfHeight => Nose == NoseShape.Oval ? 0.8f * NoseSize : NoseSize;

        /// <summary>Height of the nose centre, between eyes and mouth.</summary>
        public float NoseY;

        public bool Ears;
        public float EarSize;

        /// <summary>Height of the ears, about the eyes' height.</summary>
        public float EarY;

        public HairStyle Hair;

        /// <summary>Lower edge of the hair at the front: just above the brows.</summary>
        public float FringeY;

        /// <summary>How far the capsule is lifted onto its legs (kit units, #3494).</summary>
        public float LegLift;

        public bool LongSleeves;
        public PaletteColor Shoes;

        /// <summary>Bottom and top of the eyes and of the mouth (the kit parts' heights, the face's fixed points).</summary>
        public float EyesBottom;
        public float EyesTop;
        public float MouthBottom;
        public float MouthTop;

        /// <summary>The styles of the procedural face (#3516): every style plays every expression.</summary>
        public EyeStyle Eyes;
        public BrowStyle Brows;
        public MouthStyle Mouth;

        /// <summary>
        /// Not rolled: the game puts a cap of its own on the head (the party cap, #3506) - the
        /// hair then lies flat under it like under a kit hat. Set before the look is built.
        /// </summary>
        public bool Capped;

        /// <summary>The outfit worn instead of the rolled clothes (see <see cref="Dressed"/>).</summary>
        public Outfit Outfit;

        /// <summary>From the upper edge of an outfit's coat or suit down to its waist - the outfit models are built for it.</summary>
        public const float OutfitLength = 0.36f;

        /// <summary>The nose a little redder and darker than the skin.</summary>
        public PaletteColor NoseColor => Skin.Shifted(-0.07f, -0.01f);

        /// <summary>
        /// Rolls a look. <paramref name="eyesBottom"/>, <paramref name="eyesTop"/> and
        /// <paramref name="mouthBottom"/>, <paramref name="mouthTop"/> are the heights of the
        /// face parts the kit slots got (the fixed points of the face).
        /// </summary>
        public static HumanLook Generate(HumanBodySettings settings, int seed, float eyesBottom, float eyesTop, float mouthBottom,
            float mouthTop)
        {
            // A stream of its own; a fixed amount of numbers per draw, so changing one setting doesn't reshuffle the rest.
            var random = new System.Random(unchecked(seed * 486187739 + 0x48554D41));
            double enabledRoll = random.NextDouble();
            var look = new HumanLook { Enabled = enabledRoll < settings.Chance };

            bool fantasy = random.NextDouble() < settings.FantasySkinChance;
            look.Skin = PickColor(fantasy ? settings.FantasySkinColors : settings.SkinColors, random, new PaletteColor { Hue = 0.06f, Shade = 0.7f });
            look.Shirt = PickColor(settings.ShirtColors, random, new PaletteColor { Gray = true, Shade = 0.95f });
            look.Pants = PickColor(settings.PantsColors, random, new PaletteColor { Hue = 0.62f, Shade = 0.3f });
            look.StripeTop = PickColor(settings.StripeColors, random, new PaletteColor { Hue = 0f, Shade = 0.45f });
            look.StripeBottom = PickColor(settings.StripeColors, random, look.StripeTop);
            look.HairColor = PickColor(settings.HairColors, random, new PaletteColor { Gray = true, Shade = 0.08f });
            look.HairAccent = PickColor(settings.HairAccentColors, random, new PaletteColor { Hue = 0.95f, Shade = 0.5f });

            float shirtTopMax = Mathf.Min(settings.ShirtTopRange.y, mouthBottom - settings.MinGapBelowMouth);
            float shirtTopMin = Mathf.Min(settings.ShirtTopRange.x, shirtTopMax);
            look.ShirtTop = Mathf.Lerp(shirtTopMin, shirtTopMax, (float)random.NextDouble());
            look.ShirtBottom = Mathf.Min(Mathf.Lerp(settings.ShirtBottomRange.x, settings.ShirtBottomRange.y, (float)random.NextDouble()),
                look.ShirtTop - 0.1f);

            double stripeTopRoll = random.NextDouble();
            float stripeTopWidth = Mathf.Lerp(settings.StripeWidthRange.x, settings.StripeWidthRange.y, (float)random.NextDouble());
            double stripeBottomRoll = random.NextDouble();
            float stripeBottomWidth = Mathf.Lerp(settings.StripeWidthRange.x, settings.StripeWidthRange.y, (float)random.NextDouble());
            look.StripeTopWidth = stripeTopRoll < settings.StripeChance ? stripeTopWidth : 0f;
            look.StripeBottomWidth = stripeBottomRoll < settings.StripeChance ? stripeBottomWidth : 0f;

            Vector4 w = settings.NoseWeights;
            look.Nose = (NoseShape)Mathf.Max(0, CharacterGenome.PickWeighted(new[] { w.x, w.y, w.z, w.w }, x => x, random.NextDouble()));
            look.NoseSize = Mathf.Lerp(settings.NoseSizeRange.x, settings.NoseSizeRange.y, (float)random.NextDouble());
            look.NoseY = Mathf.Lerp(mouthTop, eyesBottom, 0.5f);
            if (look.Nose == NoseShape.Bulb)
            {
                look.NoseSize *= 1.2f;
                look.NoseY -= 0.02f;
            }
            else if (look.Nose == NoseShape.Button)
            {
                look.NoseSize *= 0.7f;
            }

            look.Ears = random.NextDouble() < settings.EarChance;
            look.EarSize = Mathf.Lerp(settings.EarSizeRange.x, settings.EarSizeRange.y, (float)random.NextDouble());
            look.EarY = (eyesBottom + eyesTop) * 0.5f - 0.04f;

            look.Hair = (HairStyle)Mathf.Max(0, CharacterGenome.PickWeighted(settings.HairWeights, x => x, random.NextDouble()));
            look.FringeY = eyesTop + 0.06f;

            // Limbs (#3494): drawn after everything above, so the looks of A stay as they were.
            look.LegLift = Mathf.Lerp(settings.LegLiftRange.x, settings.LegLiftRange.y, (float)random.NextDouble());
            look.LongSleeves = random.NextDouble() < settings.LongSleeveChance;
            look.Shoes = PickColor(settings.ShoeColors, random, new PaletteColor { Gray = true, Shade = 0.08f });

            // Party red and blue are for the party markers only (#3506) - moved after the
            // draws, so no other part of the look changes.
            look.Shirt = ReservedColors.Avoid(look.Shirt);
            look.Pants = ReservedColors.Avoid(look.Pants);
            look.StripeTop = ReservedColors.Avoid(look.StripeTop);
            look.StripeBottom = ReservedColors.Avoid(look.StripeBottom);
            look.Shoes = ReservedColors.Avoid(look.Shoes);

            // The uniform is for the guards only (#3530): no dark shirt over dark trousers.
            look.Shirt = ReservedColors.AvoidUniform(look.Shirt, look.Pants);

            // The procedural face (#3516): drawn last, so the looks above stay as they were.
            look.EyesBottom = eyesBottom;
            look.EyesTop = eyesTop;
            look.MouthBottom = mouthBottom;
            look.MouthTop = mouthTop;
            look.Eyes = (EyeStyle)Mathf.Max(0, CharacterGenome.PickWeighted(settings.EyeStyleWeights, x => x, random.NextDouble()));
            look.Brows = (BrowStyle)Mathf.Max(0, CharacterGenome.PickWeighted(settings.BrowStyleWeights, x => x, random.NextDouble()));
            look.Mouth = (MouthStyle)Mathf.Max(0, CharacterGenome.PickWeighted(settings.MouthStyleWeights, x => x, random.NextDouble()));

            // Outfits: one draw after everything else, so everybody without one looks as before.
            double outfitRoll = random.NextDouble();
            float chance = 0f;
            foreach (OutfitSettings outfit in settings.Outfits ?? new List<OutfitSettings>())
            {
                if (outfit == null)
                    continue;
                chance += outfit.Chance;
                if (outfitRoll < chance)
                    return Dressed(look, outfit.Kind);
            }
            return look;
        }

        /// <summary>
        /// <paramref name="look"/> in the clothes of <paramref name="kind"/>: the colours of the
        /// body bands the outfit's models are made for - grays, yellow, leather brown, a pale blue - never a party
        /// colour (#3506) - and a fixed length of the coat.
        /// </summary>
        public static HumanLook Dressed(HumanLook look, Outfit kind)
        {
            look.Outfit = kind;
            if (kind == Outfit.None)
                return look;

            static PaletteColor Gray(float shade) => new() { Gray = true, Shade = shade };
            look.ShirtBottom = look.ShirtTop - OutfitLength;
            look.LongSleeves = true;
            look.Shoes = Gray(0.04f);
            look.StripeTopWidth = 0f;
            look.StripeBottomWidth = 0f;
            if (kind == Outfit.Tailcoat)
            {
                look.Shirt = Gray(0.05f);
                look.Pants = Gray(0.2f);
                look.StripeTop = Gray(0.95f);       // shirt collar
                look.StripeTopWidth = 0.03f;
            }
            else if (kind == Outfit.Hanbok)
            {
                // Wide pale sleeves and white trousers; the robe over them is a model. Its blue is darker and greener than the party blue.
                look.Shirt = new PaletteColor { Hue = 0.54f, Shade = 0.88f };
                look.Pants = Gray(0.93f);
                look.StripeTop = Gray(0.95f);       // collar
                look.StripeTopWidth = 0.03f;
            }
            else if (kind == Outfit.Lederhosen)
            {
                look.Shirt = Gray(0.96f);
                look.Pants = new PaletteColor { Hue = 0.07f, Shade = 0.24f };
                look.Shoes = new PaletteColor { Hue = 0.07f, Shade = 0.14f };
            }
            else if (kind == Outfit.LongCoat)
            {
                look.Shirt = Gray(0.045f);
                look.Pants = Gray(0.07f);
                look.StripeBottom = Gray(0.02f);    // belt
                look.StripeBottomWidth = 0.06f;
            }
            else if (kind == Outfit.Bat)
            {
                look.Shirt = Gray(0.05f);
                look.Pants = Gray(0.05f);
                look.StripeBottom = new PaletteColor { Hue = 0.135f, Shade = 0.5f };    // belt
                look.StripeBottomWidth = 0.07f;
            }
            return look;
        }

        static PaletteColor PickColor(List<PaletteColorRange> ranges, System.Random random, PaletteColor fallback)
        {
            double roll = random.NextDouble();
            var colorRandom = new System.Random(random.Next());
            int index = CharacterGenome.PickWeighted(ranges, r => r?.Weight ?? 0f, roll);
            return index >= 0 ? ranges[index].PickColor(colorRandom) : fallback;
        }
    }
}
