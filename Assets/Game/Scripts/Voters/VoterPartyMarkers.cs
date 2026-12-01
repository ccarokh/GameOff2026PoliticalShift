using System.Collections.Generic;
using PoliticalShift.Characters;
using UnityEngine;

namespace PoliticalShift.Voters
{
    /**
     * The party markers of a voter (#3506, concept Docs/Concepts/CapsuleGenerator.html,
     * section 5): a far marker - party cap, fan scarf, sash or balloon - plus a near marker -
     * pin or rosette, in the party's colour and with its symbol (star for red, wave for blue,
     * so it also works for the colour-blind). Undecided voters wear none.
     *
     * Which markers a voter wears is rolled from its seed (Roll). The cap replaces the hat
     * of the look - and leaves out the glasses, which its brim would cut through (#3535) - so
     * it has to go into the genome before the look is built (PrepareGenome);
     * the rest is put on afterwards (Dress). All parts follow the bones of the humanoid look
     * (ragdoll included) and are built in kit units in the space of "Visual", like the body.
     * Every marker is one renderer: every renderer is drawn again for shadows, mirror and CCTV.
     */
    public static class VoterPartyMarkers
    {
        /// <summary>Markers that read from afar (the queue outside, the CCTV monitor).</summary>
        public enum FarMarker
        {
            Cap,
            Scarf,
            Sash,
            Balloon,
        }

        /// <summary>Markers for close up (next to the player, in the booth).</summary>
        public enum NearMarker
        {
            Pin,
            Rosette,
        }

        /// <summary>The two markers of one voter.</summary>
        public struct Choice
        {
            public FarMarker Far;
            public NearMarker Near;
        }

        // How often each marker is rolled (concept: cap and scarf twice as often).
        private static readonly float[] FarWeights = { 2f, 2f, 1f, 1f };
        private static readonly float[] NearWeights = { 2f, 1f };

        // The body of the look (kit units, capsule space): radius and the straight part.
        private const float BodyRadius = HumanMeshBuilder.Radius;
        private const float BodyBottom = HumanMeshBuilder.BottomY;
        private const float BodyTop = HumanMeshBuilder.TopY;

        // How far out to the right the balloon floats (kit units), and beyond a costume's side (#3605).
        private const float BalloonSide = 0.55f;
        private const float BalloonBeyondTie = 0.15f;

        // Tied to a costume's little arm (#3643): how far out to the right of the tie and how far
        // in front of it the balloon floats (kit units) - so the string runs up and away from the
        // costume, never along it.
        private const float BalloonOutFromTie = 0.45f;
        private const float BalloonForwardOfTie = 0.35f;

        /// <summary>The markers of the voter with <paramref name="seed"/> - always the same for the same seed.</summary>
        public static Choice Roll(int seed)
        {
            var random = new System.Random(unchecked(seed * 362437 + 0x50415254));
            return new Choice
            {
                Far = (FarMarker)Mathf.Max(0, CharacterGenome.PickWeighted(FarWeights, w => w, random.NextDouble())),
                Near = (NearMarker)Mathf.Max(0, CharacterGenome.PickWeighted(NearWeights, w => w, random.NextDouble())),
            };
        }

        /// <summary>
        /// The bone the balloon's string is tied to (#3605): the right hand - or, for a figure
        /// whose hands don't show (#3536: a costume with arms of its own, the T-rex), the right
        /// shoulder, which sits on the side of the costume, so the string ends there instead of at
        /// a hand nobody sees.
        /// </summary>
        public static int BalloonTie(bool handsShow)
        {
            return handsShow ? HumanRig.RightHand : HumanRig.RightUpperArm;
        }

        /// <summary>
        /// Where the balloon's string of a figure in a costume without hands is tied (#3643): a
        /// new transform on the costume, at the point measured from its meshes
        /// (CharacterPart.StringTie, on the T-rex the tip of its little right arm) - outside it
        /// and moving with it. Null for any other figure, or a costume without such a point:
        /// the shoulder (BalloonTie) stays.
        /// </summary>
        public static Transform TieOnCostume(CharacterAppearance appearance)
        {
            SlotChoice hat = appearance.Genome[CharacterSlot.Headwear];
            List<CharacterPart> parts = appearance.Catalog != null ? appearance.Catalog.Headwear.Parts : null;
            if (hat.IsEmpty || parts == null || hat.Part < 0 || hat.Part >= parts.Count)
            {
                return null;
            }

            CharacterPart part = parts[hat.Part];
            if (part == null || !part.Costume || part.Prefab == null || part.StringTie == Vector3.zero)
            {
                return null;
            }

            // The costume follows the chest: its pivot, the prefab's instance in it (CharacterAppearance.BuildPart).
            Transform pivot = appearance.Bones[HumanRig.Chest].Find(nameof(CharacterSlot.Headwear));
            Transform instance = pivot != null ? pivot.Find(part.Prefab.name) : null;
            if (instance == null)
            {
                return null;
            }

            var tie = new GameObject("Balloon Tie") { layer = appearance.gameObject.layer }.transform;
            tie.SetParent(instance, false);
            tie.localPosition = part.StringTie;
            return tie;
        }

        /// <summary>
        /// Before the look is built: a party cap takes the place of the hat and flattens the hair.
        /// Its brim cuts through any glasses, so a voter with the party cap wears none (#3535) -
        /// as a cap of the catalog keeps the glasses off (CharacterPartCatalog.Incompatible).
        /// </summary>
        public static void PrepareGenome(CharacterGenome genome, Choice choice)
        {
            if (choice.Far != FarMarker.Cap)
            {
                return;
            }

            genome.Slots[(int)CharacterSlot.Headwear] = new SlotChoice { Part = -1, Scale = 1f };
            genome.Slots[(int)CharacterSlot.Eyewear] = new SlotChoice { Part = -1, Scale = 1f };
            genome.Human.Capped = true;
        }

        /// <summary>
        /// Puts the markers of <paramref name="choice"/> in the colour of <paramref name="party"/>
        /// on the built humanoid <paramref name="appearance"/>. Returns the component that owns
        /// them (and lets the balloon float), null without a humanoid skeleton.
        /// </summary>
        public static VoterPartyLook Dress(CharacterAppearance appearance, Party party, Choice choice)
        {
            if (appearance == null || appearance.Bones == null || appearance.Bones.Count < HumanRig.BoneCount ||
                appearance.Catalog == null || !appearance.Genome.Human.Enabled)
            {
                return null;
            }

            HumanLook look = appearance.Genome.Human;
            var owner = appearance.gameObject.AddComponent<VoterPartyLook>();
            owner.Party = party;
            owner.Choice = choice;
            PartyMaterials materials = PartyMaterials.For(party, appearance.Catalog.PaletteMaterial);
            float lift = look.LegLift;

            switch (choice.Far)
            {
                case FarMarker.Cap:
                    Attach(owner, appearance, HumanRig.Head, "Party Cap", BuildCap(look.FringeY, lift), materials.Solid, materials.Dark, materials.Emblem);
                    break;
                case FarMarker.Scarf:
                    Attach(owner, appearance, HumanRig.Chest, "Party Scarf", BuildScarf(look.ShirtTop, lift), materials.Stripes, materials.Stripes);
                    break;
                case FarMarker.Sash:
                    Attach(owner, appearance, HumanRig.Spine, "Party Sash", BuildSash(lift), materials.Solid, materials.Emblem);
                    break;
                case FarMarker.Balloon:
                    BuildBalloon(owner, appearance, lift, materials);
                    break;
            }

            // Near marker on the left of the chest (the scarf's end hangs on the right).
            float chestY = look.ShirtTop - 0.16f;
            if (choice.Near == NearMarker.Pin)
            {
                Attach(owner, appearance, HumanRig.Chest, "Party Pin", BuildPin(chestY, lift), materials.Solid, materials.Emblem);
            }
            else
            {
                Attach(owner, appearance, HumanRig.Chest, "Party Rosette", BuildRosette(chestY - 0.03f, lift), materials.Solid, materials.Dark, materials.Emblem);
            }

            return owner;
        }

        /// <summary>The radius of the body at height <paramref name="y"/> (capsule space, kit units).</summary>
        public static float SurfaceRadius(float y)
        {
            float d = y > BodyTop ? y - BodyTop : y < BodyBottom ? BodyBottom - y : 0f;
            return Mathf.Sqrt(Mathf.Max(0f, BodyRadius * BodyRadius - d * d));
        }

        #region Parts

        // Every builder works in the space of "Visual" (kit units, lifted onto the legs).

        private static MarkerMesh BuildCap(float fringeY, float lift)
        {
            var mesh = new MarkerMesh(3);
            var center = new Vector3(0f, BodyTop + lift, 0f);
            const float radius = 0.535f;
            float bottom = Mathf.Clamp(fringeY - 0.02f - BodyTop, 0.05f, 0.4f);
            float bottomAngle = Mathf.Asin(bottom / radius);

            // Crown: the top of a sphere down to just above the brows.
            mesh.AddDome(0, center, radius, bottomAngle, 20, 7);
            mesh.AddSphere(0, center + Vector3.up * (radius + 0.005f), new Vector3(0.05f, 0.03f, 0.05f), 8, 4);

            // Brim: forward, a little down.
            float brimY = center.y + bottom + 0.005f;
            float inner = radius * Mathf.Cos(bottomAngle);
            mesh.AddBrim(1, new Vector3(0f, brimY, 0f), inner, 0.3f, -0.1f, 14);

            // The symbol on the front of the crown.
            const float emblemAngle = 0.6f;
            Vector3 normal = new Vector3(0f, Mathf.Sin(emblemAngle), Mathf.Cos(emblemAngle));
            mesh.AddDisc(2, center + normal * (radius + 0.004f), normal, Vector3.up, 0.11f, 20);
            return mesh;
        }

        private static MarkerMesh BuildScarf(float shirtTop, float lift)
        {
            var mesh = new MarkerMesh(2);
            float y = shirtTop + 0.05f + lift;
            float radius = SurfaceRadius(shirtTop + 0.05f) + 0.025f;
            mesh.AddTorus(0, new Vector3(0f, y, 0f), radius, 0.065f, 28, 8, 12f);

            // The end hangs down in front on the right, a little away from the body.
            float x = 0.2f;
            float z = Mathf.Sqrt(Mathf.Max(0f, radius * radius - x * x)) + 0.06f;
            mesh.AddStrip(1, new Vector3(x, y - 0.03f, z), new Vector3(x + 0.04f, y - 0.36f, z + 0.03f), 0.13f, 0.035f, 4f);
            return mesh;
        }

        private static MarkerMesh BuildSash(float lift)
        {
            var mesh = new MarkerMesh(2);
            const float tilt = 30f * Mathf.Deg2Rad;
            var center = new Vector3(0f, 0.8f + lift, 0f);

            // From the right shoulder across the chest to the left hip, round the body.
            mesh.AddTiltedBand(0, center, BodyRadius + 0.02f, tilt, 0.13f, 32);

            Vector3 front = center + Vector3.forward * (BodyRadius + 0.035f);
            mesh.AddDisc(1, front, Vector3.forward, new Vector3(Mathf.Cos(tilt), Mathf.Sin(tilt), 0f), 0.085f, 20);
            return mesh;
        }

        private static MarkerMesh BuildPin(float y, float lift)
        {
            var mesh = new MarkerMesh(2);
            const float x = -0.22f;
            Vector3 normal = new Vector3(x, 0f, Mathf.Sqrt(Mathf.Max(0f, SurfaceRadius(y) * SurfaceRadius(y) - x * x))).normalized;
            Vector3 onBody = new Vector3(x, y + lift, 0f) + new Vector3(0f, 0f, Mathf.Sqrt(Mathf.Max(0f, SurfaceRadius(y) * SurfaceRadius(y) - x * x)));
            mesh.AddCylinder(0, onBody, normal, 0.085f, 0.03f, 20);
            mesh.AddDisc(1, onBody + normal * 0.031f, normal, Vector3.up, 0.072f, 20);
            return mesh;
        }

        private static MarkerMesh BuildRosette(float y, float lift)
        {
            var mesh = new MarkerMesh(3);
            const float x = -0.23f;
            float surface = Mathf.Sqrt(Mathf.Max(0f, SurfaceRadius(y) * SurfaceRadius(y) - x * x));
            Vector3 normal = new Vector3(x, 0f, surface).normalized;
            Vector3 onBody = new Vector3(x, y + lift, surface);
            Vector3 right = Vector3.Cross(Vector3.up, normal).normalized;
            Vector3 up = Vector3.Cross(normal, right);

            // Ribbons first (behind), then the ring of folds, then the white middle with the symbol.
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 top = onBody + normal * 0.012f + right * (side * 0.04f);
                mesh.AddStrip(1, top, top - up * 0.24f + right * (side * 0.04f), 0.065f, 0.012f, 1f);
            }

            for (int i = 0; i < 12; i++)
            {
                float angle = i / 12f * Mathf.PI * 2f;
                Vector3 offset = (right * Mathf.Cos(angle) + up * Mathf.Sin(angle)) * 0.105f;
                mesh.AddSphere(0, onBody + normal * 0.03f + offset, Vector3.one * 0.05f, 8, 5);
            }

            mesh.AddCylinder(0, onBody, normal, 0.085f, 0.05f, 20);
            mesh.AddDisc(2, onBody + normal * 0.051f, normal, up, 0.075f, 20);
            return mesh;
        }

        private static void BuildBalloon(VoterPartyLook owner, CharacterAppearance appearance, float lift, PartyMaterials materials)
        {
            var mesh = new MarkerMesh(2);
            mesh.AddSphere(0, Vector3.zero, new Vector3(0.3f, 0.36f, 0.3f), 20, 14);
            mesh.AddCone(1, new Vector3(0f, -0.36f, 0f), Vector3.down, 0.06f, 0.07f, 10);

            // Without hands to hold it (#3605) the string is tied to the costume's little arm and
            // the balloon floats out and in front of that (#3643), so the string hangs free from
            // it, outside the costume; on a costume without one point measured to the shoulder,
            // the balloon beyond the costume's side.
            Transform visual = appearance.Bones[HumanRig.Hips].parent;
            bool handsShow = VoterNpc.HandsShow(appearance.Catalog, appearance.Genome);
            Transform tie = handsShow ? null : TieOnCostume(appearance);
            Transform hold = tie != null ? tie : appearance.Bones[BalloonTie(handsShow)];
            float height = BodyTop + BodyRadius + 0.75f + lift;
            Vector3 home;
            if (tie != null)
            {
                Vector3 at = visual.InverseTransformPoint(tie.position);
                home = new Vector3(at.x + BalloonOutFromTie, height, at.z + BalloonForwardOfTie);
            }
            else
            {
                float side = handsShow ? BalloonSide : Mathf.Max(BalloonSide, appearance.TPose[BalloonTie(false)].x + BalloonBeyondTie);
                home = new Vector3(side, height, -0.15f);
            }

            var balloon = new GameObject("Party Balloon") { layer = appearance.gameObject.layer };
            balloon.transform.SetParent(visual, false);
            balloon.transform.localPosition = home;
            AddRenderer(owner, balloon, mesh, materials.Balloon, materials.Dark);

            var line = balloon.AddComponent<LineRenderer>();
            line.sharedMaterial = materials.String;
            line.positionCount = VoterPartyLook.StringPoints;
            line.useWorldSpace = true;
            line.widthMultiplier = 0.012f;
            line.numCapVertices = 0;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            owner.SetBalloon(balloon.transform, line, hold);
        }

        #endregion

        private static void Attach(VoterPartyLook owner, CharacterAppearance appearance, int bone, string name, MarkerMesh mesh,
            params Material[] materials)
        {
            // The bones carry no rotation in the T-pose the parts are built in: Visual space = bone space minus its position.
            Transform parent = appearance.Bones[bone];
            var part = new GameObject(name) { layer = appearance.gameObject.layer };
            part.transform.SetParent(parent, false);
            part.transform.localPosition = -appearance.TPose[bone];
            AddRenderer(owner, part, mesh, materials);
        }

        private static void AddRenderer(VoterPartyLook owner, GameObject part, MarkerMesh mesh, params Material[] materials)
        {
            Mesh built = mesh.Build(part.name);
            owner.Own(built);
            part.AddComponent<MeshFilter>().sharedMesh = built;
            var renderer = part.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = materials;
        }

        /// <summary>
        /// The materials of one party, shared by all voters (one each): copies of the look's
        /// palette material with a plain colour or a texture of the party symbol.
        /// </summary>
        private sealed class PartyMaterials
        {
            public Material Solid;
            public Material Dark;
            public Material Emblem;
            public Material Stripes;
            public Material Balloon;
            public Material String;

            // By place AND colour (#3512): the duel decides the colour, and the next election's
            // duel must not get the last one's balloons. The cache outlives the scene, but holds
            // at most one set per party colour of the game.
            private static readonly Dictionary<(Party, Color), PartyMaterials> s_Cache = new();

            public static PartyMaterials For(Party party, Material palette)
            {
                Color color = GameManager.PartyColorOf(party);
                if (s_Cache.TryGetValue((party, color), out PartyMaterials cached) && cached.Solid != null)
                {
                    return cached;
                }

                Color dark = Color.Lerp(color, Color.black, 0.35f);
                var materials = new PartyMaterials
                {
                    Solid = Make(palette, $"Party {party}", Texture2D.whiteTexture, color),
                    Dark = Make(palette, $"Party {party} Dark", Texture2D.whiteTexture, dark),
                    Emblem = Make(palette, $"Party {party} Emblem", PartySymbols.Emblem(party, color), Color.white),
                    Stripes = Make(palette, $"Party {party} Stripes", PartySymbols.Stripes(color), Color.white),
                    Balloon = Make(palette, $"Party {party} Balloon", PartySymbols.Balloon(party, color), Color.white),
                    String = Make(palette, "Balloon String", Texture2D.whiteTexture, new Color(0.15f, 0.14f, 0.18f)),
                };
                s_Cache[(party, color)] = materials;
                return materials;
            }

            private static Material Make(Material palette, string name, Texture texture, Color color)
            {
                Material material = palette != null ? new Material(palette) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
                material.name = name;
                material.mainTexture = texture;
                material.mainTextureScale = Vector2.one;
                material.mainTextureOffset = Vector2.zero;
                material.color = color;
                return material;
            }
        }
    }
}
