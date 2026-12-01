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
                    part?.RefreshFromPrefab(slot == CharacterSlot.Headwear);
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

        [Tooltip("Costume: it bends with the body inside it (#3675) - skinned on the bones of hips, spine, chest and head by height, so the belly can't come out in the walk. Off: rigid on the chest (a costume with a balloon tie on it, the T-rex). Needs Read/Write on its meshes.")]
        public bool BendsWithBody;

        [Tooltip("Costume: the hands the voter wears in it (#3536) - its own (Normal), the arms of the costume - sleeves and gloves in Hand Colour (Gloves), or no arms at all, for a costume with arms of its own (Hidden, the T-rex).")]
        public CostumeHands Hands;

        [Tooltip("Costume with Gloves: the colour of the gloves on the palette, e.g. the green of the T-rex.")]
        public PaletteColor HandColour;

        [Tooltip("Costume: half its width at the height of the shoulders, read from the meshes (#3536). The arms come out of its sides there instead of inside it; 0 = from the body, as without a costume.")]
        [Min(0f)]
        public float ArmsOut;

        [Tooltip("Costume without hands to show (Hidden, #3643): where a balloon's string is tied, read from the meshes - the frontmost point on its right side at the height of the shoulders (the T-rex's little arm), a little in front of it. Prefab-root space; zero = none.")]
        public Vector3 StringTie;

        [Tooltip("Headwear (#3656): how low it reaches in front of the face - its brim, its rim - read from the meshes (FaceEdgesOf): the middle of FaceEdges. 0 = nothing in front of the face.")]
        public float FaceEdge;

        [Tooltip("Headwear (#3656): how low it reaches in front of the face in strips across it, from left to right (FaceHalfWidth, FaceStrips), read from the meshes; 0 = nothing in a strip. The eyes stay below the strips they are under (EdgeOver).")]
        public float[] FaceEdges = Array.Empty<float>();

        // In the player as well (#3656): the generator keeps the eyes below a hat's edge with these.
        /// <summary>The face for FaceEdgeOf (#3656, kit units): how wide it is, how far down it is looked at.</summary>
        public const float FaceHalfWidth = 0.25f;
        public const float FaceBelow = 1f;
        public const int FaceStrips = 11;

        /// <summary>A strip this far below the middle one is a strap or a straw hanging down, not the brim (kit units).</summary>
        public const float StrapDrop = 0.15f;

        /// <summary>How far the eyes stand out of the face (kit units): the brim must clear them there too.</summary>
        public const float EyesStandOut = 0.04f;

        /// <summary>
        /// How low <paramref name="hat"/> reaches over the eyes at <paramref name="x"/> (their
        /// middle, on both sides) <paramref name="halfWidth"/> wide (#3656): the lowest of its
        /// FaceEdges there - a strip far below the middle one is a strap or a straw, not the brim,
        /// and doesn't count. FaceEdge without strips.
        /// </summary>
        public float EdgeOver(float x, float halfWidth)
        {
            if (FaceEdges == null || FaceEdges.Length < 2)
                return FaceEdge;

            float step = 2f * FaceHalfWidth / (FaceEdges.Length - 1);
            float near = Mathf.Abs(x) - halfWidth - step * 0.5f, far = Mathf.Abs(x) + halfWidth + step * 0.5f;
            float lowest = float.MaxValue;
            for (int i = 0; i < FaceEdges.Length; i++)
            {
                float stripX = Mathf.Abs(-FaceHalfWidth + i * step);
                float edge = FaceEdges[i];
                if (edge <= 0f || edge < FaceEdge - StrapDrop || stripX < near || stripX > far)
                    continue;
                lowest = Mathf.Min(lowest, edge);
            }

            return lowest < float.MaxValue ? lowest : FaceEdge;
        }

        [Tooltip("UV area on the palette, read from the meshes.")]
        public PaletteFootprint Footprint;

        [Tooltip("Mesh bounds relative to the prefab root, read from the meshes.")]
        public Bounds Bounds;

        public bool CanRecolor => Recolor && Footprint.IsSingleColor;

#if UNITY_EDITOR
        /// <summary>Reads footprint and bounds from the meshes of the prefab - and, for <paramref name="headwear"/>, its edges in front of the face.</summary>
        public void RefreshFromPrefab(bool headwear = false)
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
            FaceEdges = headwear && !Costume ? FaceEdgesOf(Prefab) : Array.Empty<float>();
            FaceEdge = MiddleOf(FaceEdges);
            StringTie = Costume && !HumanRig.ShowsArms(Hands) ? FrontmostAtShoulders(Prefab) : Vector3.zero;
        }

        /// <summary>
        /// How far in front of the costume a balloon's string is tied (#3643): straight ahead of
        /// the frontmost point, where nothing of the costume is - out along the point's normal,
        /// which points down at the tip of the little arm, the string rose through the claw.
        /// </summary>
        public const float StringTieOut = 0.04f;

        /// <summary>
        /// The frontmost point of the meshes of <paramref name="prefab"/> on their right side
        /// (x &gt; 0) at the height of the shoulders (HumanRig.ShoulderHeights), moved StringTieOut
        /// forward (#3643): on the T-rex the tip of its little right arm - nothing at that height
        /// reaches further forward. Prefab-root space; zero without such a point.
        /// </summary>
        public static Vector3 FrontmostAtShoulders(GameObject prefab)
        {
            const float rightOfMiddle = 0.05f;
            Vector3 best = Vector3.zero;
            float bestZ = float.NegativeInfinity;
            Transform root = prefab.transform;
            foreach (MeshFilter filter in prefab.GetComponentsInChildren<MeshFilter>(true))
            {
                Mesh mesh = filter.sharedMesh;
                if (mesh == null)
                    continue;

                Matrix4x4 toRoot = root.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                Vector3[] vertices = mesh.vertices;
                for (int i = 0; i < vertices.Length; i++)
                {
                    Vector3 point = toRoot.MultiplyPoint3x4(vertices[i]);
                    if (point.x <= rightOfMiddle || point.y < HumanRig.ShoulderHeights.x || point.y > HumanRig.ShoulderHeights.y || point.z <= bestZ)
                        continue;
                    bestZ = point.z;
                    best = point;
                }
            }

            return float.IsNegativeInfinity(bestZ) ? Vector3.zero : best + Vector3.forward * StringTieOut;
        }

        /// <summary>
        /// How low the meshes of <paramref name="prefab"/> reach in front of the face (#3656),
        /// kit units: the brim of a cap, the rim of a helmet. 0 if nothing of it is there.
        /// </summary>
        public static float FaceEdgeOf(GameObject prefab) => MiddleOf(FaceEdgesOf(prefab));

        /// <summary>The middle of the strips that reach somewhere: the brim or the rim (#3656).</summary>
        static float MiddleOf(float[] edges)
        {
            var reached = new List<float>();
            foreach (float y in edges)
            {
                if (y > 0f)
                    reached.Add(y);
            }

            if (reached.Count == 0)
                return 0f;
            reached.Sort();
            return reached[reached.Count / 2];
        }

        /// <summary>
        /// How low the meshes of <paramref name="prefab"/> reach in front of the face in FaceStrips
        /// strips across it, left to right (#3656, kit units); 0 where nothing of it is.
        /// </summary>
        public static float[] FaceEdgesOf(GameObject prefab)
        {
            // In each strip, the lowest of what hangs in front of the face (a rim standing off it)
            // and of the part's surface right over the face - where a vertical line on the face
            // meets its triangles: the underside of a brim slopes down to the forehead, lower there
            // than at its tip.
            const int strips = FaceStrips;
            var lowest = new float[strips];
            for (int i = 0; i < strips; i++)
                lowest[i] = float.MaxValue;

            Transform root = prefab.transform;
            foreach (MeshFilter filter in prefab.GetComponentsInChildren<MeshFilter>(true))
            {
                Mesh mesh = filter.sharedMesh;
                if (mesh == null)
                    continue;

                Matrix4x4 toRoot = root.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                Vector3[] vertices = mesh.vertices;
                for (int i = 0; i < vertices.Length; i++)
                    vertices[i] = toRoot.MultiplyPoint3x4(vertices[i]);

                int[] triangles = mesh.triangles;
                for (int strip = 0; strip < strips; strip++)
                {
                    float x = Mathf.Lerp(-FaceHalfWidth, FaceHalfWidth, strip / (float)(strips - 1));
                    float face = Mathf.Sqrt(Mathf.Max(0f, 0.25f - x * x));

                    // What hangs in front of the face (a rim standing off it, the edge of a brim):
                    // where its edges cross the strip's middle, in front of the face.
                    for (int t = 0; t + 2 < triangles.Length; t += 3)
                    {
                        for (int e = 0; e < 3; e++)
                        {
                            Vector3 from = vertices[triangles[t + e]], to = vertices[triangles[t + (e + 1) % 3]];
                            if ((from.x - x) * (to.x - x) > 0f || Mathf.Approximately(from.x, to.x))
                                continue;
                            Vector3 cross = Vector3.Lerp(from, to, (x - from.x) / (to.x - from.x));
                            if (cross.z > face && cross.y >= FaceBelow)
                                lowest[strip] = Mathf.Min(lowest[strip], cross.y);
                        }
                    }

                    // Where it lies on the face or just in front of it: a brim sloping down to the forehead.
                    foreach (float z in FaceDepths(x))
                    {
                        for (int t = 0; t + 2 < triangles.Length; t += 3)
                        {
                            if (HeightAt(vertices[triangles[t]], vertices[triangles[t + 1]], vertices[triangles[t + 2]], x, z, out float y) && y >= FaceBelow)
                                lowest[strip] = Mathf.Min(lowest[strip], y);
                        }
                    }
                }
            }

            for (int i = 0; i < strips; i++)
            {
                if (lowest[i] == float.MaxValue)
                    lowest[i] = 0f;
            }

            return lowest;
        }

        /// <summary>The face's surface at <paramref name="x"/> and a little in front of it, where the eyes stand out (kit units).</summary>
        static IEnumerable<float> FaceDepths(float x)
        {
            float surface = Mathf.Sqrt(Mathf.Max(0f, 0.25f - x * x));
            yield return surface;
            yield return surface + EyesStandOut;
        }

        /// <summary>The height where the vertical line through (<paramref name="x"/>, <paramref name="z"/>) meets triangle a b c, if it does.</summary>
        static bool HeightAt(Vector3 a, Vector3 b, Vector3 c, float x, float z, out float y)
        {
            y = 0f;
            float d = (b.z - c.z) * (a.x - c.x) + (c.x - b.x) * (a.z - c.z);
            if (Mathf.Abs(d) < 1e-9f)
                return false;
            float u = ((b.z - c.z) * (x - c.x) + (c.x - b.x) * (z - c.z)) / d;
            float v = ((c.z - a.z) * (x - c.x) + (a.x - c.x) * (z - c.z)) / d;
            float w = 1f - u - v;
            if (u < 0f || v < 0f || w < 0f)
                return false;
            y = u * a.y + v * b.y + w * c.y;
            return true;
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
