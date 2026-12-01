using System;
using System.Globalization;
using UnityEngine;

namespace PoliticalShift.Characters
{
    /// <summary>
    /// One verdict of the NPC review (#3654): one line of the review file (JSON Lines). Holds
    /// the seed - enough to build the figure again with <see cref="CharacterGenome.Generate"/>
    /// - and, readable without the catalog, what the figure wore: the part and colour of every
    /// slot and the human look, so the file can be evaluated even after the catalog changed.
    /// </summary>
    [Serializable]
    public class NpcReviewRecord
    {
        public const string Ok = "ok";
        public const string Rejected = "rejected";

        /// <summary>Format of the line; raised when fields change their meaning.</summary>
        public int version = 1;

        /// <summary>When the verdict was given, UTC, ISO 8601.</summary>
        public string time;

        /// <summary>The review session (one Play) the line comes from.</summary>
        public string session;

        /// <summary>Number of the figure in its session, from 0 - a correction names the figure it corrects by it.</summary>
        public int index;

        /// <summary>True: this line replaces the earlier verdict of the same session and index (going back, #3654).</summary>
        public bool correction;

        public int seed;

        /// <summary>voter, helper or guard (NpcReviewKinds.Id); empty in lines written before kinds came - they are voters.</summary>
        public string kind;

        /// <summary>A helper: which shirt (index into the stage's styles) and its slogan; -1 and empty otherwise.</summary>
        public int style = -1;
        public string styleName;

        /// <summary><see cref="Ok"/> or <see cref="Rejected"/>.</summary>
        public string verdict;

        /// <summary>CharacterGenome.BodyScale: width and height.</summary>
        public float width;
        public float height;

        /// <summary>One entry per CharacterSlot, in enum order.</summary>
        public NpcReviewPart[] parts;

        public NpcReviewLook look;

        public bool IsOk => verdict == Ok;

        /// <summary>The kind of figure; a line without one is a voter.</summary>
        public NpcReviewKind Kind => NpcReviewKinds.Parse(kind);

        public bool IsValid => (verdict == Ok || verdict == Rejected) && !string.IsNullOrEmpty(session) && parts != null && look != null;

        /// <summary>The line for the verdict on <paramref name="genome"/>; the parts are named from <paramref name="catalog"/>.</summary>
        public static NpcReviewRecord Create(CharacterPartCatalog catalog, CharacterGenome genome, bool ok, string session,
            int index, bool correction, DateTime timeUtc, NpcReviewKind kind = NpcReviewKind.Voter, int style = -1,
            string styleName = null)
        {
            var record = Describe(catalog, genome);
            record.kind = NpcReviewKinds.Id(kind);
            record.style = kind == NpcReviewKind.Helper ? style : -1;
            record.styleName = kind == NpcReviewKind.Helper ? styleName ?? string.Empty : string.Empty;
            record.verdict = ok ? Ok : Rejected;
            record.session = session;
            record.index = index;
            record.correction = correction;
            record.time = timeUtc.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);
            return record;
        }

        /// <summary>What <paramref name="genome"/> wears, without a verdict.</summary>
        public static NpcReviewRecord Describe(CharacterPartCatalog catalog, CharacterGenome genome)
        {
            CharacterSlot[] slots = CharacterPartCatalog.Slots;
            var record = new NpcReviewRecord
            {
                seed = genome.Seed,
                width = genome.BodyScale.x,
                height = genome.BodyScale.y,
                parts = new NpcReviewPart[slots.Length],
                look = NpcReviewLook.From(genome.Human),
            };

            for (int i = 0; i < slots.Length; i++)
            {
                SlotChoice choice = genome[slots[i]];
                record.parts[i] = new NpcReviewPart
                {
                    slot = slots[i].ToString(),
                    part = CharacterGenome.PartName(catalog, genome, slots[i]) ?? string.Empty,
                    recolored = !choice.IsEmpty && choice.Recolored,
                    color = !choice.IsEmpty && choice.Recolored ? NpcReviewColor.FromUv(choice.Color) : new NpcReviewColor(),
                    scale = choice.Scale,
                    offsetY = choice.OffsetY,
                };
            }

            return record;
        }

        /// <summary>The part of <paramref name="slot"/>, null if the line has none for it.</summary>
        public NpcReviewPart Part(CharacterSlot slot)
        {
            string name = slot.ToString();
            if (parts != null)
            {
                foreach (NpcReviewPart part in parts)
                {
                    if (part != null && part.slot == name)
                        return part;
                }
            }

            return null;
        }

        /// <summary>The line as JSON, without a line break.</summary>
        public string ToJson() => JsonUtility.ToJson(this);

        /// <summary>The line read back; null if it is no valid review line (cut short, edited by hand).</summary>
        public static NpcReviewRecord FromJson(string line)
        {
            if (string.IsNullOrWhiteSpace(line))
                return null;

            try
            {
                var record = JsonUtility.FromJson<NpcReviewRecord>(line);
                return record != null && record.IsValid ? record : null;
            }
            catch (ArgumentException)
            {
                return null;
            }
        }
    }

    /// <summary>The part of one slot in a review line.</summary>
    [Serializable]
    public class NpcReviewPart
    {
        public string slot;

        /// <summary>Prefab name of the part, empty = the slot stayed empty.</summary>
        public string part;

        /// <summary>False: the part keeps the colours it was modelled in, <see cref="color"/> means nothing.</summary>
        public bool recolored;

        public NpcReviewColor color;
        public float scale;
        public float offsetY;

        public bool IsEmpty => string.IsNullOrEmpty(part);
    }

    /// <summary>The procedural human look of a review line (HumanLook), its styles by name.</summary>
    [Serializable]
    public class NpcReviewLook
    {
        /// <summary>False = a kit body, the rest means nothing.</summary>
        public bool human;

        public string outfit;
        public string hair;
        public string nose;
        public string eyes;
        public string brows;
        public string mouth;
        public bool ears;
        public bool longSleeves;
        public bool capped;

        public NpcReviewColor skin;
        public NpcReviewColor shirt;
        public NpcReviewColor pants;
        public NpcReviewColor shoes;
        public NpcReviewColor hairColor;
        public NpcReviewColor hairAccent;
        public NpcReviewColor stripeTop;
        public NpcReviewColor stripeBottom;

        public float shirtTop;
        public float shirtBottom;
        public float stripeTopWidth;
        public float stripeBottomWidth;
        public float noseSize;
        public float noseY;
        public float earSize;
        public float earY;
        public float fringeY;
        public float legLift;

        public static NpcReviewLook From(HumanLook look) => new()
        {
            human = look.Enabled,
            outfit = look.Outfit.ToString(),
            hair = look.Hair.ToString(),
            nose = look.Nose.ToString(),
            eyes = look.Eyes.ToString(),
            brows = look.Brows.ToString(),
            mouth = look.Mouth.ToString(),
            ears = look.Ears,
            longSleeves = look.LongSleeves,
            capped = look.Capped,
            skin = NpcReviewColor.From(look.Skin),
            shirt = NpcReviewColor.From(look.Shirt),
            pants = NpcReviewColor.From(look.Pants),
            shoes = NpcReviewColor.From(look.Shoes),
            hairColor = NpcReviewColor.From(look.HairColor),
            hairAccent = NpcReviewColor.From(look.HairAccent),
            stripeTop = NpcReviewColor.From(look.StripeTop),
            stripeBottom = NpcReviewColor.From(look.StripeBottom),
            shirtTop = look.ShirtTop,
            shirtBottom = look.ShirtBottom,
            stripeTopWidth = look.StripeTopWidth,
            stripeBottomWidth = look.StripeBottomWidth,
            noseSize = look.NoseSize,
            noseY = look.NoseY,
            earSize = look.EarSize,
            earY = look.EarY,
            fringeY = look.FringeY,
            legLift = look.LegLift,
        };
    }

    /// <summary>A palette colour of a review line: hue and shade as rolled, and a rough name to group by.</summary>
    [Serializable]
    public class NpcReviewColor
    {
        /// <summary>A rough name, e.g. "dark blue", "light gray" (see <see cref="NameOf"/>).</summary>
        public string name;

        public bool gray;
        public float hue;
        public float shade;

        public static NpcReviewColor From(PaletteColor color) => new()
        {
            name = NameOf(color),
            gray = color.Gray,
            hue = color.Hue,
            shade = color.Shade,
        };

        /// <summary>The colour of a recoloured part, read back from its palette coordinate (CapsulePalette).</summary>
        public static NpcReviewColor FromUv(Vector2 uv)
        {
            float shade = Mathf.InverseLerp(CapsulePalette.Margin, CapsulePalette.ShadeTopV - CapsulePalette.Margin, uv.y);
            PaletteColor color = CapsulePalette.IsGray(uv.x)
                ? new PaletteColor { Gray = true, Shade = shade }
                : new PaletteColor
                {
                    Hue = Mathf.InverseLerp(CapsulePalette.Margin, CapsulePalette.HueStripEndU - CapsulePalette.Margin, uv.x),
                    Shade = shade,
                };
            return From(color);
        }

        /// <summary>
        /// A rough name, coarse enough that the same impression gets the same name: grays
        /// from black to white, hues in eight families with "dark" below and "light" above
        /// the saturated middle of the shade (0 black, 0.5 saturated, 1 white).
        /// </summary>
        public static string NameOf(PaletteColor color)
        {
            float shade = Mathf.Clamp01(color.Shade);
            if (color.Gray)
            {
                if (shade < 0.2f)
                    return "black";
                if (shade < 0.45f)
                    return "dark gray";
                if (shade < 0.7f)
                    return "gray";
                return shade < 0.9f ? "light gray" : "white";
            }

            if (shade < 0.08f)
                return "black";
            if (shade > 0.94f)
                return "white";

            float degrees = Mathf.Repeat(color.Hue, 1f) * 360f;
            string family =
                degrees < 15f || degrees >= 345f ? "red" :
                degrees < 40f ? "orange" :
                degrees < 70f ? "yellow" :
                degrees < 160f ? "green" :
                degrees < 200f ? "cyan" :
                degrees < 240f ? "blue" :
                degrees < 290f ? "purple" : "pink";
            if (shade < 0.3f)
                return "dark " + family;
            return shade > 0.7f ? "light " + family : family;
        }
    }
}
