using System.Collections.Generic;
using UnityEngine;

namespace PoliticalShift.Characters
{
    /// <summary>
    /// Builds the look of a capsule character from a <see cref="CharacterGenome"/>: puts
    /// the parts of the catalog under a "Visual" child, recolors them and lets the eyes
    /// blink. The character faces +Z.
    ///
    /// Without a genome from outside it rolls one from its seed on Start. Call
    /// <see cref="Generate"/> or <see cref="Apply"/> to change it at runtime (e.g. with a
    /// genome from a savegame).
    /// </summary>
    public class CharacterAppearance : MonoBehaviour
    {
        // Shape of the kit's capsule in body space: radius 0.5, straight part from y 0.5 to 1.5.
        const float CapsuleRadius = 0.5f;
        const float CapsuleTopY = 1.5f;
        const float CapsuleBottomY = 0.5f;

        [SerializeField]
        CharacterPartCatalog m_Catalog;

        [Tooltip("Seed used on Start when no genome was applied from code.")]
        [SerializeField]
        int m_Seed;

        [Tooltip("Ignore the seed above and roll a new one on Start.")]
        [SerializeField]
        bool m_RandomSeed = true;

        [Header("Blinking")]
        [SerializeField]
        bool m_Blink = true;

        [Tooltip("Seconds between two blinks (random in this range).")]
        [SerializeField]
        Vector2 m_BlinkInterval = new(2f, 6f);

        [SerializeField]
        [Min(0.01f)]
        float m_BlinkDuration = 0.14f;

        [Tooltip("Last built genome (read only, for debugging and saving).")]
        [SerializeField]
        CharacterGenome m_Genome;

        readonly List<Material> m_Materials = new();
        readonly List<Mesh> m_Meshes = new();
        readonly Transform[] m_Anchors = new Transform[4];
        HumanPart m_HumanParts;
        Transform[] m_Bones;
        Vector3[] m_TPose;
        float m_BodyTop;
        Avatar m_Avatar;
        Transform m_Visual;
        Transform m_EyesPivot;
        CharacterFace m_Face;
        float m_EyesScale = 1f;
        float m_NextBlink;
        float m_BlinkStart = -1f;

        public CharacterGenome Genome => m_Genome;

        /// <summary>The procedural face of a human look (#3516), null for a kit body.</summary>
        public CharacterFace Face => m_Face;

        /// <summary>A kit mouth part that is facial hair (a moustache): it stays next to the procedural face.</summary>
        public static bool IsFacialHair(CharacterPart part) => part?.Prefab != null && part.Prefab.name.Contains("Mustache");
        public CharacterPartCatalog Catalog => m_Catalog;

        /// <summary>The seed the look is rolled from (HelperShirt dresses the same person).</summary>
        public int Seed => m_Seed;

        /// <summary>
        /// Where arms and legs attach to the procedural body (#3493, used by the limbs of
        /// #3494): a transform under "Visual". Null for a kit body.
        /// </summary>
        public Transform GetAnchor(HumanAnchor anchor) => m_Anchors[(int)anchor];

        /// <summary>The procedural parts in the "Body" mesh of this look (#3493); None for a kit body.</summary>
        public HumanPart HumanParts => m_HumanParts;

        /// <summary>The humanoid bones (HumanRig order), null for a kit body (#3494).</summary>
        public IReadOnlyList<Transform> Bones => m_Bones;

        /// <summary>The bone positions of the T-pose the skeleton was built in (Visual space, HumanRig order); null for a kit body.</summary>
        public IReadOnlyList<Vector3> TPose => m_TPose;

        /// <summary>
        /// The top of the skinned body standing (Visual space, kit units, #3630): head and hair -
        /// not the face's effects, which wait folded away above the head (the "!", the stars), and
        /// which are why neither the renderer's bounds nor a baked mesh give the height. Hats and
        /// costumes are renderers of their own. 0 for a kit body.
        /// </summary>
        public float BodyTop => m_BodyTop;

        /// <summary>The humanoid avatar from the last BuildAvatar, null before that or for a kit body.</summary>
        public Avatar Avatar => m_Avatar;

        /// <summary>
        /// Builds the humanoid avatar of the skeleton and puts it on an Animator on "Visual"
        /// (#3494). Call it after the look got its final size (VoterBodySize scales
        /// "Visual"): the avatar remembers the proportions. Null for a kit body or if Unity
        /// rejects the skeleton (then a warning is logged).
        /// </summary>
        public Avatar BuildAvatar()
        {
            if (m_Bones == null || m_Visual == null)
                return null;

            DestroyAvatar();
            HumanDescription description = HumanRig.Description(m_Visual, m_Bones, m_TPose);
            Avatar avatar = AvatarBuilder.BuildHumanAvatar(m_Visual.gameObject, description);
            if (avatar == null || !avatar.isValid || !avatar.isHuman)
            {
                Debug.LogWarning($"{nameof(CharacterAppearance)} on {name}: the humanoid avatar could not be built.", this);
                if (avatar != null)
                    DestroyUnityObject(avatar);
                return null;
            }

            avatar.name = $"{name} Avatar";
            m_Avatar = avatar;
            if (!m_Visual.TryGetComponent(out Animator animator))
                animator = m_Visual.gameObject.AddComponent<Animator>();
            animator.avatar = avatar;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;

            // Idle, walk and run (#3494) - the speed comes from how the character moves.
            HumanBodySettings settings = m_Catalog.Human;
            if (settings != null && settings.Controller != null)
            {
                animator.runtimeAnimatorController = settings.Controller;
                if (!m_Visual.TryGetComponent(out HumanLocomotion locomotion))
                    locomotion = m_Visual.gameObject.AddComponent<HumanLocomotion>();
                locomotion.TopClipSpeed = settings.TopClipSpeed;

                // Hit, voting and holding things on top of the walk (#3496).
                if (!m_Visual.TryGetComponent(out HumanActions _))
                    m_Visual.gameObject.AddComponent<HumanActions>();

                // The body and the hands of an expression, below the actions (#3516).
                if (!m_Visual.TryGetComponent(out HumanEmote _))
                    m_Visual.gameObject.AddComponent<HumanEmote>();
            }

            return avatar;
        }

        /// <summary>For spawners: set catalog and seed before Start runs.</summary>
        public void Initialize(CharacterPartCatalog catalog, int seed)
        {
            m_Catalog = catalog;
            m_Seed = seed;
            m_RandomSeed = false;
        }

        void Start()
        {
            if (m_Visual != null)
                return; // already built from code
            if (m_RandomSeed)
                m_Seed = Random.Range(int.MinValue, int.MaxValue);
            Generate(m_Seed);
        }

        void OnDestroy()
        {
            DestroyMaterials();
            DestroyMeshes();
            DestroyAvatar();
        }

        /// <summary>Rolls a genome from <paramref name="seed"/> and builds it.</summary>
        public void Generate(int seed)
        {
            if (m_Catalog == null)
            {
                Debug.LogError($"{nameof(CharacterAppearance)} on {name} has no catalog.", this);
                return;
            }
            m_Seed = seed;
            Apply(CharacterGenome.Generate(m_Catalog, seed));
        }

        [ContextMenu("Generate New Seed")]
        void GenerateNewSeed() => Generate(Random.Range(int.MinValue, int.MaxValue));

        /// <summary>Replaces the current look with <paramref name="genome"/>.</summary>
        public void Apply(CharacterGenome genome)
        {
            m_Genome = genome;
            Clear();

            m_Visual = new GameObject("Visual").transform;
            m_Visual.SetParent(transform, false);
            m_Visual.localScale = new Vector3(genome.BodyScale.x, genome.BodyScale.y, genome.BodyScale.x);

            foreach (CharacterSlot slot in CharacterPartCatalog.Slots)
            {
                // The procedural body replaces the kit body (both at once would z-fight).
                if (slot == CharacterSlot.Body && genome.Human.Enabled)
                    continue;

                SlotChoice choice = genome[slot];
                PartSlot partSlot = m_Catalog.GetSlot(slot);
                if (choice.IsEmpty || choice.Part >= partSlot.Parts.Count)
                    continue;
                CharacterPart part = partSlot.Parts[choice.Part];
                if (part.Prefab == null)
                    continue;

                // The head piece of an outfit is worn instead of a hat (the bat cowl) or instead of the glasses.
                OutfitSettings worn = genome.Human.Enabled ? m_Catalog.Human?.FindOutfit(genome.Human.Outfit) : null;
                if (worn != null && (slot == CharacterSlot.Headwear && (worn.HasCowl || worn.HasHat) || slot == CharacterSlot.Eyewear && worn.HasGlasses))
                    continue;

                // The procedural face (#3516) replaces the kit's eyes and mouth - all but a moustache, which stays as a beard.
                if (genome.Human.Enabled && (slot == CharacterSlot.Eyes || (slot == CharacterSlot.Mouth && !IsFacialHair(part))))
                    continue;

                // Glasses on the procedural face's eyes (#3517): those sit where the kit eye part
                // the look took them from would be - higher or lower than the glasses were modelled.
                if (genome.Human.Enabled && slot == CharacterSlot.Eyewear)
                    choice.OffsetY = EyewearOffset(genome.Human, part, choice);

                Transform pivot = BuildPart(slot, part, choice);
                if (slot == CharacterSlot.Eyes)
                {
                    m_EyesPivot = pivot;
                    m_EyesScale = choice.Scale;
                }
            }

            if (genome.Human.Enabled)
                BuildHuman(genome);

            ScheduleBlink();
        }

        /// <summary>
        /// The procedural human parts (#3493): the banded body, nose, ears, hair and the
        /// anchors for the limbs. Ears and hair give way to the headwear the kit slot got
        /// (CharacterPart.HidesEars / HidesHair / HidesHairTop).
        /// </summary>
        void BuildHuman(CharacterGenome genome)
        {
            HumanLook look = genome.Human;
            CharacterPart hat = PartOf(genome, CharacterSlot.Headwear);
            OutfitSettings outfit = m_Catalog.Human?.FindOutfit(look.Outfit);
            bool cowl = outfit != null && outfit.HasCowl;
            bool outfitHat = outfit != null && outfit.HasHat;
            if (cowl || outfitHat)
                hat = null;
            bool hidesEars = cowl || hat != null && hat.HidesEars;
            bool hidesHair = cowl || hat != null && hat.HidesHair;
            bool hidesHairTop = hat != null && (hat.HidesHairTop || hat.HidesHair) || look.Capped || outfitHat;

            // All human parts share the palette material and become ONE skinned mesh with one
            // renderer (#3494): every renderer is drawn again for the shadows, the mirror and
            // the CCTV cameras - many small parts per voter would cost several times as much.
            HumanBodySettings settings = m_Catalog.Human ?? new HumanBodySettings();
            float lift = look.LegLift;
            var up = Vector3.up * lift;
            var rigid = new List<HumanRig.RigidPart>();
            var temporary = new List<Mesh>();
            m_HumanParts = HumanPart.Body | HumanPart.Limbs;

            // Nose: between eyes and mouth, mostly in front of the face.
            float r = look.NoseSize;
            Vector3 noseScale = look.Nose switch
            {
                NoseShape.Bulb => new Vector3(2.2f * r, 2f * r, 2f * r),
                NoseShape.Oval => new Vector3(2.8f * r, 1.6f * r, 1.8f * r),
                _ => Vector3.one * (2f * r),
            };
            AddRigid(rigid, temporary, HumanMeshBuilder.BuildSphere(look.NoseColor, "Nose"),
                up + new Vector3(0f, look.NoseY, SurfaceZ(look.NoseY) + noseScale.z * 0.12f), noseScale);
            m_HumanParts |= HumanPart.Nose;

            // Ears: flat half discs at the sides, at about eye height. A bob covers them. They
            // are part of the face (#3516) - on bones of their own, so they can fold and redden.
            bool ears = look.Ears && !hidesEars && (look.Hair != HairStyle.Bob || hidesHair);
            if (ears)
                m_HumanParts |= HumanPart.Ears;

            if (look.Hair != HairStyle.Bald && !hidesHair)
                AddHair(rigid, temporary, look, hidesHairTop, up);

            // Under the gat the hair is tied into a topknot: it shows through the mesh of the crown.
            if (look.Outfit == Outfit.Hanbok && outfitHat && look.Hair != HairStyle.Bald)
            {
                float top = CapsuleTopY + CapsuleRadius;
                AddRigid(rigid, temporary, HumanMeshBuilder.BuildSphere(look.HairColor, "Topknot"), up + new Vector3(0f, top + 0.07f, 0f),
                    new Vector3(0.2f, 0.26f, 0.2f));
                AddRigid(rigid, temporary, HumanMeshBuilder.BuildSphere(look.HairColor, "Topknot Base"), up + new Vector3(0f, top - 0.02f, 0f),
                    new Vector3(0.26f, 0.1f, 0.26f));
            }

            // The kit parts (eyes, mouth, headwear, eyewear) stand on the legs as well.
            var kitParts = new List<Transform>();
            foreach (Transform child in m_Visual)
                kitParts.Add(child);
            foreach (Transform kitPart in kitParts)
                kitPart.localPosition += up;

            // Skeleton in the T-pose.
            // In a costume around the whole body the arms come out of its sides (#3536).
            m_TPose = HumanRig.BonePositions(look, settings, hat != null && hat.Costume ? hat.ArmsOut : 0f);
            m_Bones = new Transform[HumanRig.BoneCount];
            for (int i = 0; i < HumanRig.BoneCount; i++)
            {
                int parent = HumanRig.Parents[i];
                var bone = new GameObject(HumanRig.BoneNames[i]) { layer = gameObject.layer }.transform;
                bone.SetParent(parent < 0 ? m_Visual : m_Bones[parent], false);
                bone.localPosition = m_TPose[i] - (parent < 0 ? Vector3.zero : m_TPose[parent]);
                m_Bones[i] = bone;
            }

            // The face (#3516): bones under the head, its geometry in the same skinned mesh - no extra renderer.
            var faceMesh = new FaceMesh(m_Visual);
            FaceRig.Bones faceBones = FaceRig.Build(look, m_Bones[HumanRig.Head], m_Visual, faceMesh, ears);

            // A costume may bring hands of its own (#3536): gloves in its colour, or none.
            // The outfit lies on the body bands - but not under a costume around the whole body.
            // Its body piece becomes part of the skinned mesh and bends with the body.
            bool wearsOutfit = outfit != null && !(hat != null && hat.Costume);
            bool outfitInSkin = wearsOutfit && AddOutfitToSkin(rigid, outfit.Body, up + Vector3.up * look.ShirtTop);

            CostumeHands hands = hat != null && hat.Costume ? hat.Hands : CostumeHands.Normal;
            Mesh mesh = HumanRig.BuildMesh(look, settings, m_TPose, rigid, faceMesh, hands, hat != null ? hat.HandColour : default);
            foreach (Mesh part in temporary)
                DestroyMesh(part);
            AddSkinnedBody(mesh, faceBones.All);

            m_Face = m_Visual.gameObject.AddComponent<CharacterFace>();
            m_Face.Initialize(faceBones);

            // A costume that bends with the body (#3675): skinned on the capsule's bones while they
            // still stand in the T-pose, so the belly can't come out of it in the walk.
            if (hat != null && hat.Costume && hat.BendsWithBody)
            {
                Transform costume = kitParts.Find(part => part.name == nameof(CharacterSlot.Headwear));
                if (costume != null)
                    SkinCostume(costume, look.LegLift);
            }

            // The face and the headwear follow the head - a costume around the whole body follows the chest.
            foreach (Transform kitPart in kitParts)
            {
                bool costume = hat != null && hat.Costume && kitPart.name == nameof(CharacterSlot.Headwear);
                kitPart.SetParent(m_Bones[costume ? HumanRig.Chest : HumanRig.Head], true);
            }

            if (wearsOutfit)
            {
                // A body piece whose meshes can't be read stays a rigid part on the chest.
                if (!outfitInSkin)
                    AttachOutfit(outfit.Body, "Outfit Body", HumanRig.Chest, up + Vector3.up * look.ShirtTop);
                AttachOutfit(outfit.Head, "Outfit Head", HumanRig.Head, outfit.HeadIsEyewear ? up + Vector3.up * FaceRig.EyeHeight(look) : up);
            }

            // Glasses slide down in a fright, the moustache moves with the upper lip (#3516).
            Transform eyewear = kitParts.Find(part => part.name == nameof(CharacterSlot.Eyewear));
            Transform moustache = kitParts.Find(part => part.name == nameof(CharacterSlot.Mouth));
            m_Face.SetKitParts(eyewear, moustache);

            m_Anchors[(int)HumanAnchor.ShoulderLeft] = m_Bones[HumanRig.LeftUpperArm];
            m_Anchors[(int)HumanAnchor.ShoulderRight] = m_Bones[HumanRig.RightUpperArm];
            m_Anchors[(int)HumanAnchor.HipLeft] = m_Bones[HumanRig.LeftUpperLeg];
            m_Anchors[(int)HumanAnchor.HipRight] = m_Bones[HumanRig.RightUpperLeg];

            ApplyRestPose();
        }

        /// <summary>
        /// Turns the meshes of a costume into skinned meshes on the skeleton (#3675): every vertex
        /// weighted like the capsule at its height (HumanRig.SkinOnCapsule), so the costume bends
        /// with hips, spine and chest instead of the belly coming out of it. Called in the T-pose.
        /// The renderer stays one per mesh, the materials stay the costume's. A mesh that can't be
        /// read stays rigid (Read/Write off in its import settings).
        /// </summary>
        void SkinCostume(Transform costume, float legLift)
        {
            foreach (MeshFilter filter in costume.GetComponentsInChildren<MeshFilter>(true))
            {
                Mesh source = filter.sharedMesh;
                if (source == null || !source.isReadable || !filter.TryGetComponent(out MeshRenderer rigid))
                    continue;

                Matrix4x4 meshToWorld = filter.transform.localToWorldMatrix;
                Mesh mesh = HumanRig.SkinOnCapsule(source, m_Visual.worldToLocalMatrix * meshToWorld, legLift);
                var bindposes = new Matrix4x4[m_Bones.Length];
                for (int i = 0; i < m_Bones.Length; i++)
                    bindposes[i] = m_Bones[i].worldToLocalMatrix * meshToWorld;
                mesh.bindposes = bindposes;
                m_Meshes.Add(mesh);

                // Its own object under the mesh's: a renderer of either kind per object.
                var part = new GameObject(filter.name + " (skinned)") { layer = filter.gameObject.layer };
                part.transform.SetParent(filter.transform, false);
                var skinned = part.AddComponent<SkinnedMeshRenderer>();
                skinned.sharedMesh = mesh;
                skinned.bones = m_Bones;
                skinned.rootBone = m_Bones[HumanRig.Hips];
                skinned.quality = SkinQuality.Bone2;
                skinned.skinnedMotionVectors = false;
                skinned.sharedMaterials = rigid.sharedMaterials;
                skinned.shadowCastingMode = rigid.shadowCastingMode;

                // Bounds around the hips (root bone space), with room for the bending.
                Matrix4x4 toRoot = m_Bones[HumanRig.Hips].worldToLocalMatrix * meshToWorld;
                Bounds own = source.bounds;
                var bounds = new Bounds(toRoot.MultiplyPoint3x4(own.center), Vector3.zero);
                for (int corner = 0; corner < 8; corner++)
                {
                    Vector3 offset = new((corner & 1) == 0 ? -1f : 1f, (corner & 2) == 0 ? -1f : 1f, (corner & 4) == 0 ? -1f : 1f);
                    bounds.Encapsulate(toRoot.MultiplyPoint3x4(own.center + Vector3.Scale(own.extents, offset)));
                }

                bounds.Expand(0.3f);
                skinned.localBounds = bounds;

                rigid.enabled = false;
                DestroyUnityObject(rigid);
                DestroyUnityObject(filter);
            }
        }

        /// <summary>
        /// Adds the meshes of <paramref name="prefab"/> at <paramref name="position"/> (visual
        /// space) to the parts of the skinned body, weighted like the body under them. False if
        /// it has no meshes or one can't be read (Read/Write off in its import settings).
        /// </summary>
        static bool AddOutfitToSkin(List<HumanRig.RigidPart> rigid, GameObject prefab, Vector3 position)
        {
            if (prefab == null)
                return false;

            MeshFilter[] filters = prefab.GetComponentsInChildren<MeshFilter>(true);
            if (filters.Length == 0)
                return false;
            foreach (MeshFilter filter in filters)
            {
                if (filter.sharedMesh == null || !filter.sharedMesh.isReadable)
                    return false;
            }

            Matrix4x4 toVisual = Matrix4x4.Translate(position) * prefab.transform.worldToLocalMatrix;
            foreach (MeshFilter filter in filters)
            {
                // Not a temporary mesh: it belongs to the prefab.
                rigid.Add(new HumanRig.RigidPart { Mesh = filter.sharedMesh, Transform = toVisual * filter.transform.localToWorldMatrix, OnCapsule = true });
            }

            return true;
        }

        /// <summary><paramref name="position"/> in the space of the visual; the bones carry no rotation in the T-pose.</summary>
        void AttachOutfit(GameObject prefab, string partName, int bone, Vector3 position)
        {
            if (prefab == null)
                return;

            GameObject part = Instantiate(prefab, m_Bones[bone], false);
            part.name = partName;
            part.transform.localPosition = position - m_TPose[bone];
            foreach (Transform child in part.GetComponentsInChildren<Transform>(true))
                child.gameObject.layer = gameObject.layer;
            if (m_Catalog.PaletteMaterial == null)
                return;
            foreach (Renderer renderer in part.GetComponentsInChildren<Renderer>(true))
            {
                var shared = new Material[renderer.sharedMaterials.Length];
                for (int i = 0; i < shared.Length; i++)
                    shared[i] = m_Catalog.PaletteMaterial;
                renderer.sharedMaterials = shared;
            }
        }

        /// <summary>
        /// The pose while no animation drives the skeleton: arms hanging down a little away
        /// from the body instead of the T-pose the skeleton is built in.
        /// </summary>
        public void ApplyRestPose()
        {
            if (m_Bones == null)
                return;
            m_Bones[HumanRig.LeftUpperArm].localRotation = Quaternion.Euler(0f, 0f, 78f);
            m_Bones[HumanRig.RightUpperArm].localRotation = Quaternion.Euler(0f, 0f, -78f);
        }

        void AddSkinnedBody(Mesh mesh, List<Transform> faceBones)
        {
            m_Meshes.Add(mesh);
            var part = new GameObject("Body") { layer = gameObject.layer };
            part.transform.SetParent(m_Visual, false);

            // The first child of Visual: whoever looks for the figure's skinned renderer finds the
            // body first - a costume that bends with it is skinned too (#3675).
            part.transform.SetAsFirstSibling();

            // The skeleton's bones first (the mesh counts them from 0), the face's after them.
            var bones = new Transform[m_Bones.Length + faceBones.Count];
            m_Bones.CopyTo(bones, 0);
            faceBones.CopyTo(bones, m_Bones.Length);
            var bindposes = new Matrix4x4[bones.Length];
            for (int i = 0; i < bones.Length; i++)
                bindposes[i] = bones[i].worldToLocalMatrix * part.transform.localToWorldMatrix;
            mesh.bindposes = bindposes;

            var skinned = part.AddComponent<SkinnedMeshRenderer>();
            skinned.sharedMesh = mesh;
            skinned.bones = bones;
            skinned.rootBone = m_Bones[HumanRig.Hips];
            // Cheaper skinning: two bones per vertex are all the weights use, and no motion
            // vectors pass - every skinned voter is drawn again for shadows, mirror and CCTV.
            skinned.quality = SkinQuality.Bone2;
            skinned.skinnedMotionVectors = false;
            m_BodyTop = SkeletonTop(mesh, m_Bones.Length);

            // The T-pose bounds around the hips (root bone space), deeper so swinging arms and
            // legs stay inside. They hold the face's effects over the head too: the height of the
            // figure is BodyTop (#3630).
            Bounds tPose = mesh.bounds;
            tPose.center -= m_TPose[HumanRig.Hips];
            tPose.Expand(new Vector3(0.1f, 0f, 0.8f));
            skinned.localBounds = tPose;
            if (m_Catalog.PaletteMaterial != null)
                skinned.sharedMaterial = m_Catalog.PaletteMaterial;
        }

        /// <summary>
        /// The highest vertex of <paramref name="mesh"/> in its own space that follows a bone of
        /// the skeleton (the first <paramref name="skeletonBones"/> bones, #3630) - the face's
        /// bones after them (eyes, brows, effects) don't count: they lie on the head or are folded
        /// away above it.
        /// </summary>
        public static float SkeletonTop(Mesh mesh, int skeletonBones)
        {
            var vertices = new List<Vector3>(mesh.vertexCount);
            var weights = new List<BoneWeight>(mesh.vertexCount);
            mesh.GetVertices(vertices);
            mesh.GetBoneWeights(weights);
            float top = float.NegativeInfinity;
            for (int i = 0; i < vertices.Count && i < weights.Count; i++)
            {
                if (weights[i].boneIndex0 < skeletonBones)
                    top = Mathf.Max(top, vertices[i].y);
            }

            return float.IsNegativeInfinity(top) ? 0f : top;
        }

        void AddHair(List<HumanRig.RigidPart> rigid, List<Mesh> temporary, HumanLook look, bool underHat, Vector3 up)
        {
            // Under a hat the cap sits tighter, so it doesn't poke through.
            float radius = underHat ? CapsuleRadius + 0.006f : CapsuleRadius + 0.03f;
            float backY = look.Hair == HairStyle.Bob && !underHat ? 1.15f : 1.42f;
            AddRigid(rigid, temporary, HumanMeshBuilder.BuildHairCap(look.HairColor, radius, look.FringeY, backY), up, Vector3.one);
            m_HumanParts |= HumanPart.Hair;
            if (underHat)
                return;

            float top = CapsuleTopY + radius;
            if (look.Hair == HairStyle.Bun)
            {
                AddRigid(rigid, temporary, HumanMeshBuilder.BuildSphere(look.HairColor, "Bun"), up + new Vector3(0f, top + 0.06f, -0.14f),
                    Vector3.one * 0.34f);
                AddRigid(rigid, temporary, HumanMeshBuilder.BuildSphere(look.HairAccent, "Hair Tie"), up + new Vector3(0f, top - 0.04f, -0.12f),
                    new Vector3(0.24f, 0.08f, 0.24f));
                m_HumanParts |= HumanPart.Bun;
            }
            else if (look.Hair == HairStyle.Quiff)
            {
                AddRigid(rigid, temporary, HumanMeshBuilder.BuildSphere(look.HairColor, "Quiff"), up + new Vector3(0f, top - 0.05f, 0.2f),
                    new Vector3(0.3f, 0.18f, 0.32f));
                m_HumanParts |= HumanPart.Quiff;
            }
        }

        CharacterPart PartOf(CharacterGenome genome, CharacterSlot slot)
        {
            SlotChoice choice = genome[slot];
            PartSlot partSlot = m_Catalog.GetSlot(slot);
            return choice.IsEmpty || partSlot == null || choice.Part >= partSlot.Parts.Count ? null : partSlot.Parts[choice.Part];
        }

        static void AddRigid(List<HumanRig.RigidPart> rigid, List<Mesh> temporary, Mesh mesh, Vector3 position, Vector3 scale)
        {
            rigid.Add(new HumanRig.RigidPart { Mesh = mesh, Transform = Matrix4x4.TRS(position, Quaternion.identity, scale), Bone = HumanRig.Head });
            temporary?.Add(mesh);
        }

        /// <summary>
        /// The height shift that puts the lenses of <paramref name="glasses"/> (the middle of
        /// its bounds) onto the eyes of <paramref name="look"/>'s face, plus the slot's own
        /// jitter (#3517).
        /// </summary>
        public static float EyewearOffset(HumanLook look, CharacterPart glasses, SlotChoice choice)
        {
            return FaceRig.EyeHeight(look) - glasses.Bounds.center.y + choice.OffsetY;
        }

        Transform BuildPart(CharacterSlot slot, CharacterPart part, SlotChoice choice)
        {
            // A pivot at the center of the part, so scaling and blinking happen around it.
            Vector3 center = part.Bounds.center;
            var pivot = new GameObject(slot.ToString()).transform;
            pivot.SetParent(m_Visual, false);
            pivot.localPosition = center + FollowSurface(center, choice.OffsetY);
            pivot.localScale = Vector3.one * choice.Scale;

            GameObject instance = Instantiate(part.Prefab, pivot, false);
            instance.name = part.Prefab.name;
            instance.transform.localPosition = -center;

            Material material = m_Catalog.PaletteMaterial;
            if (choice.Recolored && material != null)
            {
                material = new Material(material) { name = $"{material.name} ({slot})" };
                Vector4 st = CapsulePalette.TextureTransformFor(part.Footprint, choice.Color);
                material.SetTextureScale("_BaseMap", new Vector2(st.x, st.y));
                material.SetTextureOffset("_BaseMap", new Vector2(st.z, st.w));
                m_Materials.Add(material);
            }

            if (material != null)
            {
                foreach (Renderer renderer in instance.GetComponentsInChildren<Renderer>(true))
                {
                    var shared = new Material[renderer.sharedMaterials.Length];
                    for (int i = 0; i < shared.Length; i++)
                        shared[i] = material;
                    renderer.sharedMaterials = shared;
                }
            }

            // Eyes, mouth and glasses lie flat on the face: their shadows can't be seen, but every
            // caster is drawn once per shadow cascade - 40+ voters make that add up.
            if (slot == CharacterSlot.Eyes || slot == CharacterSlot.Mouth || slot == CharacterSlot.Eyewear)
            {
                foreach (Renderer renderer in instance.GetComponentsInChildren<Renderer>(true))
                    renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            return pivot;
        }

        /// <summary>
        /// Moves a face part by <paramref name="offsetY"/> and pushes it in or out along Z so
        /// it stays on the capsule when it moves into the rounded top or bottom.
        /// </summary>
        static Vector3 FollowSurface(Vector3 center, float offsetY)
        {
            if (offsetY == 0f || center.z <= 0f)
                return new Vector3(0f, offsetY, 0f);
            float dz = SurfaceZ(center.y + offsetY) - SurfaceZ(center.y);
            return new Vector3(0f, offsetY, dz);
        }

        static float SurfaceZ(float y)
        {
            float d = y > CapsuleTopY ? y - CapsuleTopY : y < CapsuleBottomY ? CapsuleBottomY - y : 0f;
            return Mathf.Sqrt(Mathf.Max(0f, CapsuleRadius * CapsuleRadius - d * d));
        }

        void Update()
        {
            if (!m_Blink || m_EyesPivot == null)
                return;

            float now = Time.time;
            if (m_BlinkStart < 0f)
            {
                if (now >= m_NextBlink)
                    m_BlinkStart = now;
                return;
            }

            float t = (now - m_BlinkStart) / m_BlinkDuration;
            if (t >= 1f)
            {
                m_BlinkStart = -1f;
                SetEyesOpen(1f);
                ScheduleBlink();
                return;
            }
            // Close and open again: 1 -> 0.1 -> 1.
            SetEyesOpen(Mathf.Lerp(0.1f, 1f, Mathf.Abs(t * 2f - 1f)));
        }

        void SetEyesOpen(float open)
        {
            m_EyesPivot.localScale = new Vector3(m_EyesScale, m_EyesScale * open, m_EyesScale);
        }

        void ScheduleBlink() => m_NextBlink = Time.time + Random.Range(m_BlinkInterval.x, m_BlinkInterval.y);

        void Clear()
        {
            if (m_Visual != null)
            {
                if (Application.isPlaying)
                    Destroy(m_Visual.gameObject);
                else
                    DestroyImmediate(m_Visual.gameObject);
            }
            m_Visual = null;
            m_EyesPivot = null;
            m_Face = null;
            m_BlinkStart = -1f;
            System.Array.Clear(m_Anchors, 0, m_Anchors.Length);
            m_HumanParts = HumanPart.None;
            m_Bones = null;
            m_TPose = null;
            m_BodyTop = 0f;
            DestroyAvatar();
            DestroyMaterials();
            DestroyMeshes();
        }

        void DestroyMeshes()
        {
            foreach (Mesh mesh in m_Meshes)
                DestroyMesh(mesh);
            m_Meshes.Clear();
        }

        void DestroyAvatar()
        {
            if (m_Avatar != null)
                DestroyUnityObject(m_Avatar);
            m_Avatar = null;
        }

        static void DestroyUnityObject(Object target)
        {
            if (Application.isPlaying)
                Destroy(target);
            else
                DestroyImmediate(target);
        }

        static void DestroyMesh(Mesh mesh)
        {
            if (mesh == null)
                return;
            if (Application.isPlaying)
                Destroy(mesh);
            else
                DestroyImmediate(mesh);
        }

        void DestroyMaterials()
        {
            foreach (Material material in m_Materials)
            {
                if (material == null)
                    continue;
                if (Application.isPlaying)
                    Destroy(material);
                else
                    DestroyImmediate(material);
            }
            m_Materials.Clear();
        }
    }
}
