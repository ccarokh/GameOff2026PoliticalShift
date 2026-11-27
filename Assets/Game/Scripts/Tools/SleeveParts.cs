using System.Collections.Generic;
using PoliticalShift.Characters;
using UnityEngine;

namespace PoliticalShift.Tools
{
    /**
     * The parts of the player's arms in the first-person view (#3552, #3579): ball hands,
     * cuffs and sleeves made of Unity's sphere and cylinder in one colour of the capsule
     * palette - the ball fists (PlayerFistBody) and the hand on a weapon (WeaponHand) are
     * made of the same. Also the colours: those of the look the player wears right now.
     */
    public static class SleeveParts
    {
        /// <summary>
        /// The sleeve and hand colours of <paramref name="genome"/>'s look (HumanRig.HandColours):
        /// the shirt or the costume's arms, the skin or the costume's gloves - the hand in the
        /// sleeve's colour where the look shows no hands.
        /// </summary>
        public static (PaletteColor sleeve, PaletteColor hand) ColoursOf(CharacterGenome genome, CharacterPartCatalog catalog)
        {
            CharacterPart hat = PartOf(genome, catalog, CharacterSlot.Headwear);
            CostumeHands hands = hat != null && hat.Costume ? hat.Hands : CostumeHands.Normal;
            (PaletteColor sleeve, PaletteColor forearm, PaletteColor hand, bool showHands) = HumanRig.HandColours(genome.Human, hands, hat != null ? hat.HandColour : default);
            return (sleeve, showHands ? hand : forearm);
        }

        /// <summary>
        /// A sphere or cylinder in <paramref name="colour"/> of the palette under
        /// <paramref name="parent"/>, <paramref name="size"/> m in the world, no shadows. Its
        /// mesh is added to <paramref name="meshes"/> for the owner to destroy.
        /// </summary>
        public static Transform AddPart(Transform parent, string partName, PrimitiveType shape, PaletteColor colour, Vector3 size, Material material, List<Mesh> meshes)
        {
            var part = new GameObject(partName);
            part.transform.SetParent(parent, false);
            float parentScale = Mathf.Max(1e-4f, parent.lossyScale.x);
            part.transform.localScale = size / parentScale;
            part.AddComponent<MeshFilter>().sharedMesh = ColouredMesh(shape, colour, meshes);
            var renderer = part.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return part.transform;
        }

        /// <summary>Unity's sphere or cylinder (smooth enough this close to the eye), all of it in <paramref name="colour"/> of the palette.</summary>
        public static Mesh ColouredMesh(PrimitiveType shape, PaletteColor colour, List<Mesh> meshes)
        {
            var primitive = GameObject.CreatePrimitive(shape);
            Mesh source = primitive.GetComponent<MeshFilter>().sharedMesh;
            var mesh = Object.Instantiate(source);
            Object.DestroyImmediate(primitive);
            meshes?.Add(mesh);
            mesh.name = shape == PrimitiveType.Sphere ? "Ball Fist" : "Sleeve";
            var uvs = new Vector2[mesh.vertexCount];
            Vector2 uv = colour.ToUv();
            for (int i = 0; i < uvs.Length; i++)
                uvs[i] = uv;
            mesh.uv = uvs;
            return mesh;
        }

        /// <summary>A Unity cylinder (2 high, along y) from <paramref name="from"/> to <paramref name="to"/>, <paramref name="diameter"/> thick (world), under a parent of <paramref name="parentScale"/>.</summary>
        public static void Lay(Transform cylinder, Vector3 from, Vector3 to, float diameter, float parentScale)
        {
            Vector3 along = to - from;
            float length = along.magnitude;
            cylinder.position = (from + to) * 0.5f;
            cylinder.rotation = length > 1e-5f ? Quaternion.FromToRotation(Vector3.up, along / length) : Quaternion.identity;
            cylinder.localScale = new Vector3(diameter, length * 0.5f, diameter) / Mathf.Max(1e-4f, parentScale);
        }

        private static CharacterPart PartOf(CharacterGenome genome, CharacterPartCatalog catalog, CharacterSlot slot)
        {
            SlotChoice choice = genome[slot];
            PartSlot partSlot = catalog != null ? catalog.GetSlot(slot) : null;
            return choice.IsEmpty || partSlot == null || choice.Part >= partSlot.Parts.Count ? null : partSlot.Parts[choice.Part];
        }
    }
}
