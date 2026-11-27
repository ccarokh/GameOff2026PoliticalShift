using System;
using System.Collections.Generic;
using UnityEngine;

namespace PoliticalShift.Characters
{
    /// <summary>The slots a capsule character is built from, in build order.</summary>
    public enum CharacterSlot
    {
        Body,
        Eyes,
        Mouth,
        Headwear,
        Eyewear,
    }

    /// <summary>
    /// Everything the generator may pick from: per slot the parts, how likely the slot is
    /// filled at all, which colors are allowed and how much size and position may vary.
    ///
    /// The parts of the capsule kit are all modeled in the same space (feet at 0, the body
    /// is 1 wide and 2 high, the face looks along +Z), so a part only has to be placed at
    /// the origin of the character.
    ///
    /// Add new parts by dragging their prefab into a slot - palette footprint and bounds
    /// are read from the meshes automatically (editor only, see OnValidate).
    /// </summary>
    [CreateAssetMenu(fileName = "CharacterPartCatalog", menuName = "Political Shift/Character Part Catalog")]
    public class CharacterPartCatalog : ScriptableObject
    {
        [Tooltip("URP material with the capsule palette as base map. Each recolored part gets its own instance.")]
        public Material PaletteMaterial;

        public PartSlot Body = new() { Chance = 1f };
        public PartSlot Eyes = new() { Chance = 1f };
        public PartSlot Mouth = new() { Chance = 1f };
        public PartSlot Headwear = new() { Chance = 0.5f };
        public PartSlot Eyewear = new() { Chance = 0.15f };

        [Tooltip("Pairs of parts that are never rolled together (#3535), e.g. a cap and sunglasses. The part of the later slot is rolled again - or left out if nothing else fits.")]
        public List<PartPair> Incompatible = new();

        [Tooltip("The expressions the procedural face plays (#3516), one preset each.")]
        public ExpressionLibrary Expressions;

        [Header("Body shape")]
        [Tooltip("Scale on X and Z.")]
        public Vector2 WidthRange = new(0.9f, 1.1f);

        [Tooltip("Scale on Y. Starts at 0.95: smaller looks like a child - and children don't vote.")]
        public Vector2 HeightRange = new(0.95f, 1.15f);

        [Header("Human look")]
        [Tooltip("The procedural body with bands, nose, ears and hair (#3493). Replaces the Body slot when rolled.")]
        public HumanBodySettings Human = new();

        public PartSlot GetSlot(CharacterSlot slot) => slot switch
        {
            CharacterSlot.Body => Body,
            CharacterSlot.Eyes => Eyes,
            CharacterSlot.Mouth => Mouth,
            CharacterSlot.Headwear => Headwear,
            CharacterSlot.Eyewear => Eyewear,
            _ => throw new ArgumentOutOfRangeException(nameof(slot), slot, null),
        };

        public static readonly CharacterSlot[] Slots = (CharacterSlot[])Enum.GetValues(typeof(CharacterSlot));

        /// <summary>Whether the parts with these prefabs must not be worn together (Incompatible, either order).</summary>
        public bool Clashes(GameObject a, GameObject b)
        {
            if (a == null || b == null || Incompatible == null)
                return false;

            foreach (PartPair pair in Incompatible)
            {
                if (pair != null && pair.Matches(a, b))
                    return true;
            }

            return false;
        }

#if UNITY_EDITOR
        void OnValidate()
        {
            // Only while editing (#3536): entering play mode validates the catalog again, and then
            // the meshes can't be read (Read/Write is off) - the footprints and the width of the
            // costumes read before would be lost for the whole play session.
            if (Application.isPlaying)
                return;

            foreach (CharacterSlot slot in Slots)
            {
                PartSlot partSlot = GetSlot(slot);
                if (partSlot?.Parts == null)
                    continue;
                foreach (CharacterPart part in partSlot.Parts)
                    part?.RefreshFromPrefab();
            }
        }
#endif
    }

    /// <summary>The hands a voter wears in a costume (#3536).</summary>
    public enum CostumeHands
    {
        /// <summary>Its own hands, as without the costume.</summary>
        Normal,

        /// <summary>The arms of the costume: sleeves, forearms and gloves (claws) in its colour, CharacterPart.HandColour.</summary>
        Gloves,

        /// <summary>No arms to see - no sleeves, forearms or hands: the costume has arms of its own (the T-rex).</summary>
        Hidden,
    }

    /// <summary>Two parts that don't go together (#3535): one pokes through the other. The order doesn't matter.</summary>
    [Serializable]
    public class PartPair
    {
        public GameObject A;
        public GameObject B;

        public bool Matches(GameObject a, GameObject b) => A != null && B != null && ((A == a && B == b) || (A == b && B == a));
    }

    [Serializable]
    public class PartSlot
    {
        [Tooltip("Probability that the slot gets a part at all.")]
        [Range(0f, 1f)]
        public float Chance = 1f;

        public List<CharacterPart> Parts = new();

        [Tooltip("Colors for recolorable parts of this slot. Empty = parts keep their original colors.")]
        public List<PaletteColorRange> Colors = new();

        [Tooltip("Random shift up/down in body units (± this value). The part follows the curve of the capsule.")]
        [Min(0f)]
        public float OffsetYJitter;

        [Tooltip("Random uniform scale of the part around its own center.")]
        public Vector2 ScaleRange = Vector2.one;
    }

    [Serializable]
    public class CharacterPart
    {
        public GameObject Prefab;

        [Tooltip("Relative chance among the parts of the slot. 0 = never picked.")]
        [Min(0f)]
        public float Weight = 1f;

        [Tooltip("Recolor with the slot colors. Only possible for single-colored parts (see Footprint).")]
        public bool Recolor = true;

        [Tooltip("Headwear: the procedural ears are left out under it (helmets).")]
        public bool HidesEars;

        [Tooltip("Headwear: the procedural hair is left out under it completely (helmets).")]
        public bool HidesHair;

        [Tooltip("Headwear: bun and quiff are left out and the hair cap sits tighter, so nothing pokes through (caps, hats).")]
        public bool HidesHairTop;

        [Tooltip("Headwear: a costume around the whole body (banana, dinosaur). It follows the chest instead of the head, so it doesn't swing with every nod.")]
        public bool Costume;

        [Tooltip("Costume: the hands the voter wears in it (#3536) - its own (Normal), the arms of the costume - sleeves and gloves in Hand Colour (Gloves), or no arms at all, for a costume with arms of its own (Hidden, the T-rex).")]
        public CostumeHands Hands;

        [Tooltip("Costume with Gloves: the colour of the gloves on the palette, e.g. the green of the T-rex.")]
        public PaletteColor HandColour;

        [Tooltip("Costume: half its width at the height of the shoulders, read from the meshes (#3536). The arms come out of its sides there instead of inside it; 0 = from the body, as without a costume.")]
        [Min(0f)]
        public float ArmsOut;

        [Tooltip("UV area on the palette, read from the meshes.")]
        public PaletteFootprint Footprint;

        [Tooltip("Mesh bounds relative to the prefab root, read from the meshes.")]
        public Bounds Bounds;

        public bool CanRecolor => Recolor && Footprint.IsSingleColor;

#if UNITY_EDITOR
        /// <summary>Reads footprint and bounds from the meshes of the prefab.</summary>
        public void RefreshFromPrefab()
        {
            if (Prefab == null)
                return;

            bool first = true;
            var footprint = new PaletteFootprint();
            var bounds = new Bounds();
            Transform root = Prefab.transform;
            foreach (MeshFilter filter in Prefab.GetComponentsInChildren<MeshFilter>(true))
            {
                Mesh mesh = filter.sharedMesh;
                if (mesh == null)
                    continue;

                // Corners of the mesh bounds in prefab-root space.
                Matrix4x4 toRoot = root.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                Bounds local = mesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = local.center + Vector3.Scale(local.extents,
                        new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    corner = toRoot.MultiplyPoint3x4(corner);
                    if (first && i == 0)
                        bounds = new Bounds(corner, Vector3.zero);
                    else
                        bounds.Encapsulate(corner);
                }

                if (first)
                    footprint = PaletteFootprint.FromUVs(mesh.uv);
                else
                    footprint.Encapsulate(mesh.uv);
                first = false;
            }

            if (first)
                return;
            Footprint = footprint;
            Bounds = bounds;
            ArmsOut = Costume ? HalfWidthAtShoulders(Prefab) : 0f;
        }

        /// <summary>
        /// How far the meshes of <paramref name="prefab"/> reach out to the sides at the height of
        /// the shoulders (HumanRig.ShoulderHeights), near the plane the arms hang in (#3536).
        /// </summary>
        public static float HalfWidthAtShoulders(GameObject prefab)
        {
            const float nearSidePlane = 0.2f;
            float half = 0f;
            Transform root = prefab.transform;
            foreach (MeshFilter filter in prefab.GetComponentsInChildren<MeshFilter>(true))
            {
                Mesh mesh = filter.sharedMesh;
                if (mesh == null)
                    continue;

                Matrix4x4 toRoot = root.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                foreach (Vector3 vertex in mesh.vertices)
                {
                    Vector3 point = toRoot.MultiplyPoint3x4(vertex);
                    if (point.y >= HumanRig.ShoulderHeights.x && point.y <= HumanRig.ShoulderHeights.y && Mathf.Abs(point.z) <= nearSidePlane)
                        half = Mathf.Max(half, Mathf.Abs(point.x));
                }
            }

            return half;
        }
#endif
    }

    /// <summary>A range of palette colors, e.g. "warm pastels" or "dark grays".</summary>
    [Serializable]
    public class PaletteColorRange
    {
        public string Name;

        [Min(0f)]
        public float Weight = 1f;

        [Tooltip("Pick from the grayscale column instead of the hue strip.")]
        public bool Grayscale;

        [Tooltip("0 red, 0.17 yellow, 0.33 green, 0.5 cyan, 0.67 blue, 0.83 magenta, 1 red. Min > Max wraps around red.")]
        [Range(0f, 1f)] public float HueMin;
        [Range(0f, 1f)] public float HueMax = 1f;

        [Tooltip("0 black, 0.5 saturated, 1 white.")]
        [Range(0f, 1f)] public float ShadeMin = 0.4f;
        [Range(0f, 1f)] public float ShadeMax = 0.6f;

        public Vector2 Pick(System.Random random) => PickColor(random).ToUv();

        /// <summary>A colour of this range as hue and shade (see <see cref="PaletteColor"/>).</summary>
        public PaletteColor PickColor(System.Random random)
        {
            float shade = Mathf.Lerp(ShadeMin, ShadeMax, (float)random.NextDouble());
            float t = (float)random.NextDouble();
            if (Grayscale)
                return new PaletteColor { Gray = true, Shade = shade };

            float hueMax = HueMax < HueMin ? HueMax + 1f : HueMax;
            return new PaletteColor { Hue = Mathf.Repeat(Mathf.Lerp(HueMin, hueMax, t), 1f), Shade = shade };
        }
    }
}
