using System;
using System.Collections.Generic;
using UnityEngine;

namespace PoliticalShift.Characters
{
    /**
     * The skeleton and the skinned mesh of a human capsule character (#3494).
     *
     * - The capsule (with everything of the kit) stands on its legs: lifted by
     *   HumanLook.LegLift, the legs come out of the lower half sphere.
     * - 17 humanoid bones (Unity's HumanBodyBones names): Hips, Spine, Chest, Neck,
     *   Head, upper/lower arm and hand, upper/lower leg and foot on both sides. Built in
     *   a T-pose (arms out to the sides) - the reference pose of the humanoid avatar.
     * - ONE skinned mesh: the banded capsule, nose, ears and hair, the arm and leg tubes,
     *   mittens and shoes. The weights come from the geometry: the capsule blends Hips -
     *   Spine - Chest - Head by height (it bends a little), the tubes blend upper and lower
     *   limb around elbow and knee, head parts, mittens and shoes are rigid.
     * Everything in the space of the "Visual" child, in kit units.
     */
    public static class HumanRig
    {
        public const int BoneCount = 17;

        // Bone indices.
        public const int Hips = 0, Spine = 1, Chest = 2, Neck = 3, Head = 4;
        public const int LeftUpperArm = 5, LeftLowerArm = 6, LeftHand = 7;
        public const int RightUpperArm = 8, RightLowerArm = 9, RightHand = 10;
        public const int LeftUpperLeg = 11, LeftLowerLeg = 12, LeftFoot = 13;
        public const int RightUpperLeg = 14, RightLowerLeg = 15, RightFoot = 16;

        /// <summary>
        /// How far the middle of a mitten sits beyond its wrist (Visual space): along the hand
        /// bone's x axis, + for the right hand, - for the left one (the bones are built without rotation).
        /// </summary>
        public const float MittenOffset = 0.06f;

        /// <summary>The names of the bones - Unity's human bone names, also used as transform names.</summary>
        public static readonly string[] BoneNames =
        {
            "Hips", "Spine", "Chest", "Neck", "Head",
            "LeftUpperArm", "LeftLowerArm", "LeftHand",
            "RightUpperArm", "RightLowerArm", "RightHand",
            "LeftUpperLeg", "LeftLowerLeg", "LeftFoot",
            "RightUpperLeg", "RightLowerLeg", "RightFoot",
        };

        /// <summary>The parent of each bone, -1 = the root ("Visual").</summary>
        public static readonly int[] Parents = { -1, Hips, Spine, Chest, Neck, Chest, LeftUpperArm, LeftLowerArm, Chest, RightUpperArm, RightLowerArm, Hips, LeftUpperLeg, LeftLowerLeg, Hips, RightUpperLeg, RightLowerLeg };

        const float AnkleY = 0.08f;
        const int TubeSegments = 8;

        /// <summary>
        /// How far the hips sit above the bottom of the capsule (kit units, #3611): what a figure
        /// rests on when it sits - the round bottom of the capsule right under its hips.
        /// </summary>
        public const float HipsAboveBottom = 0.42f;

        // The capsule's bones by height (capsule space, before the lift).
        static readonly (float y, int bone)[] CapsuleBones = { (0.45f, Hips), (0.8f, Spine), (1.05f, Chest), (1.3f, Head) };

        /// <summary>The bone positions in the T-pose, in Visual space (kit units).</summary>
        public static Vector3[] BonePositions(HumanLook look, HumanBodySettings settings)
        {
            return BonePositions(look, settings, 0f);
        }

        /// <summary>
        /// The heights (kit space, feet at 0) the shoulders can have - HumanLook.ShirtTop less
        /// 0.1, with a margin: where a costume is measured for CharacterPart.ArmsOut (#3536).
        /// </summary>
        public static readonly Vector2 ShoulderHeights = new(0.7f, 0.95f);

        /// <summary>
        /// How much of a costume's extra width the arms grow by (#3536): with all of it they
        /// hung to the floor, with none a hand at the watch or talking stayed behind the belly
        /// of the banana.
        /// </summary>
        public const float CostumeArmGrowth = 0.5f;

        /// <summary>
        /// As above, in a costume around the whole body that is <paramref name="armsOut"/> wide
        /// at the shoulders (half its width, CharacterPart.ArmsOut, #3536): the shoulders move
        /// out to its sides and the arms grow by half as much (CostumeArmGrowth), so they hang
        /// outside the costume and reach in front of it - a wave, a look at the watch, a push.
        /// Never narrower than on the body.
        /// </summary>
        public static Vector3[] BonePositions(HumanLook look, HumanBodySettings settings, float armsOut)
        {
            float lift = look.LegLift;
            var p = new Vector3[BoneCount];
            p[Hips] = new Vector3(0f, lift + HipsAboveBottom, 0f);
            p[Spine] = new Vector3(0f, lift + 0.75f, 0f);
            p[Chest] = new Vector3(0f, lift + 1f, 0f);
            p[Neck] = new Vector3(0f, lift + 1.18f, 0f);
            p[Head] = new Vector3(0f, lift + 1.3f, 0f);

            Vector2 shoulder = Shoulder(look);
            float reach = CostumeReach(shoulder.x, armsOut);
            shoulder.x *= reach;
            float half = settings.ArmLength * 0.5f * (1f + (reach - 1f) * CostumeArmGrowth);
            p[LeftUpperArm] = new Vector3(-shoulder.x, lift + shoulder.y, 0f);
            p[LeftLowerArm] = p[LeftUpperArm] + Vector3.left * half;
            p[LeftHand] = p[LeftLowerArm] + Vector3.left * half;
            p[RightUpperArm] = new Vector3(shoulder.x, lift + shoulder.y, 0f);
            p[RightLowerArm] = p[RightUpperArm] + Vector3.right * half;
            p[RightHand] = p[RightLowerArm] + Vector3.right * half;

            float hipY = lift + 0.3f;
            float kneeY = (hipY + AnkleY) * 0.5f;
            p[LeftUpperLeg] = new Vector3(-0.22f, hipY, 0f);
            p[LeftLowerLeg] = new Vector3(-0.22f, kneeY, 0f);
            p[LeftFoot] = new Vector3(-0.22f, AnkleY, 0f);
            p[RightUpperLeg] = new Vector3(0.22f, hipY, 0f);
            p[RightLowerLeg] = new Vector3(0.22f, kneeY, 0f);
            p[RightFoot] = new Vector3(0.22f, AnkleY, 0f);
            return p;
        }

        /// <summary>
        /// How much wider a costume <paramref name="armsOut"/> wide at the shoulders is than the
        /// body with its shoulders at <paramref name="shoulderX"/> (#3536): the shoulders and the
        /// arms grow by this. 1 without a costume, or for one no wider than the body.
        /// </summary>
        public static float CostumeReach(float shoulderX, float armsOut)
        {
            return shoulderX > 0f ? Mathf.Max(1f, armsOut / shoulderX) : 1f;
        }

        /// <summary>Shoulder joint (x out from the axis, y in capsule space): just below the shirt's upper edge, on the surface.</summary>
        public static Vector2 Shoulder(HumanLook look)
        {
            float y = look.ShirtTop - 0.1f;
            float dy = y < HumanMeshBuilder.BottomY ? y - HumanMeshBuilder.BottomY : y > HumanMeshBuilder.TopY ? y - HumanMeshBuilder.TopY : 0f;
            float r = Mathf.Sqrt(Mathf.Max(0f, HumanMeshBuilder.Radius * HumanMeshBuilder.Radius - dy * dy));
            return new Vector2(r * 0.95f, y);
        }

        /// <summary>A rigid part for the skinned mesh: a mesh, where it sits (Visual space) and the bone it follows.</summary>
        public struct RigidPart
        {
            public Mesh Mesh;
            public Matrix4x4 Transform;
            public int Bone;

            /// <summary>
            /// Clothes on the body (an outfit's coat, braces): every vertex gets the weight the
            /// capsule has at its height instead of <see cref="Bone"/>, so the part bends with
            /// the body under it and the body never comes through.
            /// </summary>
            public bool OnCapsule;
        }

        /// <summary>
        /// Builds the skinned mesh: the capsule body (lifted), the rigid parts (head parts
        /// with Head already in their transform), and arms, mittens, legs and shoes.
        /// <paramref name="bones"/> are the T-pose positions (BonePositions).
        /// </summary>
        public static Mesh BuildMesh(HumanLook look, HumanBodySettings settings, Vector3[] bones, IEnumerable<RigidPart> rigidParts)
        {
            return BuildMesh(look, settings, bones, rigidParts, null);
        }

        /// <summary>As above, with the procedural face (#3516) on its own bones, counted from BoneCount on.</summary>
        public static Mesh BuildMesh(HumanLook look, HumanBodySettings settings, Vector3[] bones, IEnumerable<RigidPart> rigidParts, FaceMesh face)
        {
            return BuildMesh(look, settings, bones, rigidParts, face, CostumeHands.Normal, default);
        }

        /// <summary>
        /// The colours of the sleeves, the forearms (below a short sleeve) and the hands, and
        /// whether there are hands to see (#3536): the figure's own (shirt and skin); the arms of
        /// the costume - sleeves, forearms and gloves in <paramref name="gloves"/>; or no hands -
        /// then the forearms are in the sleeve colour, so no skin shows at all.
        /// </summary>
        public static (PaletteColor sleeve, PaletteColor forearm, PaletteColor hand, bool showHands) HandColours(HumanLook look, CostumeHands hands, PaletteColor gloves)
        {
            switch (hands)
            {
                case CostumeHands.Gloves:
                    return (gloves, gloves, gloves, true);
                case CostumeHands.Hidden:
                    return (look.Shirt, look.Shirt, look.Skin, false);
                default:
                    return (look.Shirt, look.Skin, look.Skin, true);
            }
        }

        /// <summary>
        /// Whether the figure's own arms are built at all (#3536): not in a costume with arms and
        /// hands of its own (Hidden, the T-rex) - no sleeves, no forearms, no mittens. The bones
        /// stay, so its animation, its blows and its ragdoll go on as before, only unseen.
        /// </summary>
        public static bool ShowsArms(CostumeHands hands) => hands != CostumeHands.Hidden;

        /// <summary>As above, with the hands a costume asks for (#3536, HandColours).</summary>
        public static Mesh BuildMesh(HumanLook look, HumanBodySettings settings, Vector3[] bones, IEnumerable<RigidPart> rigidParts, FaceMesh face,
            CostumeHands hands, PaletteColor gloves)
        {
            (PaletteColor sleeve, PaletteColor forearm, PaletteColor hand, bool showHands) = HandColours(look, hands, gloves);
            var skin = new SkinBuilder();

            Mesh body = HumanMeshBuilder.BuildBody(look);
            skin.AddMesh(body, Matrix4x4.Translate(Vector3.up * look.LegLift), v => CapsuleWeight(v.y - look.LegLift));
            DestroyTemporary(body);

            foreach (RigidPart part in rigidParts)
            {
                if (part.OnCapsule)
                    skin.AddMesh(part.Mesh, part.Transform, v => CapsuleWeight(v.y - look.LegLift));
                else
                    skin.AddMesh(part.Mesh, part.Transform, _ => One(part.Bone));
            }

            // Arms: sleeve colour, then skin below the sleeve edge (short sleeves). None at all in
            // a costume with arms of its own (#3536): its bones still move, nothing shows.
            if (ShowsArms(hands))
            {
                float armTop = settings.ArmRadius;
                float sleeveEnd = look.LongSleeves ? 1.01f : 0.45f;
                AddLimb(skin, bones[LeftUpperArm], bones[LeftLowerArm], bones[LeftHand], armTop, sleeve, forearm, sleeveEnd, LeftUpperArm, LeftLowerArm);
                AddLimb(skin, bones[RightUpperArm], bones[RightLowerArm], bones[RightHand], armTop, sleeve, forearm, sleeveEnd, RightUpperArm, RightLowerArm);
            }

            // Legs: all in the trousers colour.
            AddLimb(skin, bones[LeftUpperLeg], bones[LeftLowerLeg], bones[LeftFoot], settings.LegRadius, look.Pants, look.Pants, 1.01f, LeftUpperLeg, LeftLowerLeg);
            AddLimb(skin, bones[RightUpperLeg], bones[RightLowerLeg], bones[RightFoot], settings.LegRadius, look.Pants, look.Pants, 1.01f, RightUpperLeg, RightLowerLeg);

            // Mittens (skin, or the gloves of a costume) a little beyond the wrists, shoes (flat, a little forward) at the ankles.
            if (showHands)
            {
                Mesh mitten = HumanMeshBuilder.BuildSphere(hand, "Mitten");
                var mittenScale = new Vector3(0.17f, 0.15f, 0.17f);
                skin.AddMesh(mitten, Matrix4x4.TRS(bones[LeftHand] + Vector3.left * MittenOffset, Quaternion.identity, mittenScale), _ => One(LeftHand));
                skin.AddMesh(mitten, Matrix4x4.TRS(bones[RightHand] + Vector3.right * MittenOffset, Quaternion.identity, mittenScale), _ => One(RightHand));
                DestroyTemporary(mitten);
            }

            Mesh shoe = HumanMeshBuilder.BuildSphere(look.Shoes, "Shoe");
            var shoeScale = new Vector3(0.13f, 0.09f, 0.26f);
            skin.AddMesh(shoe, Matrix4x4.TRS(new Vector3(bones[LeftFoot].x, 0.045f, 0.04f), Quaternion.identity, shoeScale), _ => One(LeftFoot));
            skin.AddMesh(shoe, Matrix4x4.TRS(new Vector3(bones[RightFoot].x, 0.045f, 0.04f), Quaternion.identity, shoeScale), _ => One(RightFoot));
            DestroyTemporary(shoe);

            if (face != null)
                skin.AddFace(face, BoneCount);

            return skin.Finish("Human Body (skinned)");
        }

        /// <summary>
        /// A copy of <paramref name="mesh"/> whose every vertex carries the weight the capsule has
        /// at its height (#3675): a costume around the whole body bends with the body inside it
        /// instead of hanging rigid on the chest while hips and belly move under it.
        /// <paramref name="toVisual"/> leads from the mesh's space into Visual space (T-pose); the
        /// bone indices are the skeleton's (<see cref="BoneCount"/>), the bind poses are the caller's.
        /// </summary>
        public static Mesh SkinOnCapsule(Mesh mesh, Matrix4x4 toVisual, float legLift)
        {
            Mesh skinned = UnityEngine.Object.Instantiate(mesh);
            skinned.name = mesh.name + " (skinned)";
            Vector3[] vertices = mesh.vertices;
            var weights = new BoneWeight[vertices.Length];
            for (int i = 0; i < vertices.Length; i++)
                weights[i] = CapsuleWeight(toVisual.MultiplyPoint3x4(vertices[i]).y - legLift);
            skinned.boneWeights = weights;
            return skinned;
        }

        /// <summary>
        /// The bone that carries the capsule most at height <paramref name="y"/> (capsule space):
        /// a rigid part on the body there (lettering, a badge) belongs to it, so it moves with
        /// the skin around it. On the chest bone a part well below its pivot would swing back
        /// into the body as soon as the chest leans forward in the idle (#3564).
        /// </summary>
        public static int CarryingBone(float y)
        {
            BoneWeight weight = CapsuleWeight(y);
            return weight.weight1 > weight.weight0 ? weight.boneIndex1 : weight.boneIndex0;
        }

        /// <summary>The capsule's weight at height y (capsule space): blended between the two bones around it.</summary>
        public static BoneWeight CapsuleWeight(float y)
        {
            if (y <= CapsuleBones[0].y)
                return One(CapsuleBones[0].bone);
            for (int i = 1; i < CapsuleBones.Length; i++)
            {
                if (y <= CapsuleBones[i].y)
                {
                    float t = Mathf.InverseLerp(CapsuleBones[i - 1].y, CapsuleBones[i].y, y);
                    return Two(CapsuleBones[i - 1].bone, CapsuleBones[i].bone, t);
                }
            }

            return One(CapsuleBones[CapsuleBones.Length - 1].bone);
        }

        /// <summary>The weight along a limb (t 0 at the shoulder/hip, 1 at the wrist/ankle): upper and lower part, blended around the joint.</summary>
        public static BoneWeight LimbWeight(float t, int upper, int lower)
        {
            const float Blend = 0.1f;
            float w = Mathf.InverseLerp(0.5f - Blend, 0.5f + Blend, t);
            return Two(upper, lower, w);
        }

        /// <summary>
        /// A tube from <paramref name="start"/> over <paramref name="joint"/> to
        /// <paramref name="end"/>, tapering to 80 %. Up to <paramref name="colorEdge"/> (0..1
        /// along it) in <paramref name="upperColor"/>, then in <paramref name="lowerColor"/>,
        /// with a doubled ring at the edge so it stays sharp.
        /// </summary>
        static void AddLimb(SkinBuilder skin, Vector3 start, Vector3 joint, Vector3 end, float radius, PaletteColor upperColor, PaletteColor lowerColor,
            float colorEdge, int upperBone, int lowerBone)
        {
            const int Steps = 6;
            var ts = new List<float>();
            for (int i = 0; i <= Steps; i++)
                ts.Add(i / (float)Steps);

            var rings = new List<(float t, PaletteColor color, bool edgeTop)>();
            foreach (float t in ts)
            {
                if (colorEdge > 0f && colorEdge < 1f && rings.Count > 0 && rings[rings.Count - 1].t < colorEdge && t > colorEdge)
                {
                    rings.Add((colorEdge, upperColor, false));
                    rings.Add((colorEdge, lowerColor, true));
                }

                rings.Add((t, t <= colorEdge ? upperColor : lowerColor, false));
            }

            Vector3 axis = (end - start).normalized;
            Vector3 side = Vector3.Cross(axis, Vector3.forward).sqrMagnitude > 1e-4f ? Vector3.Cross(axis, Vector3.forward).normalized : Vector3.Cross(axis, Vector3.right).normalized;
            Vector3 other = Vector3.Cross(axis, side);
            float length = (end - start).magnitude;
            float jointT = (joint - start).magnitude / Mathf.Max(1e-4f, length);

            int first = skin.VertexCount;
            foreach ((float t, PaletteColor color, _) in rings)
            {
                float r = radius * Mathf.Lerp(1f, 0.8f, t);
                Vector3 center = Vector3.Lerp(start, end, t);
                Vector2 uv = color.ToUv();
                // Joint at 0.5 of the bone pair, wherever it sits along the tube.
                float boneT = t <= jointT ? t / Mathf.Max(1e-4f, jointT) * 0.5f : 0.5f + (t - jointT) / Mathf.Max(1e-4f, 1f - jointT) * 0.5f;
                BoneWeight weight = LimbWeight(boneT, upperBone, lowerBone);
                for (int s = 0; s < TubeSegments; s++)
                {
                    float angle = s / (float)TubeSegments * Mathf.PI * 2f;
                    Vector3 normal = side * Mathf.Cos(angle) + other * Mathf.Sin(angle);
                    skin.AddVertex(center + normal * r, normal, uv, weight);
                }
            }

            for (int r = 0; r < rings.Count - 1; r++)
            {
                if (rings[r + 1].edgeTop)
                    continue;
                int a = first + r * TubeSegments;
                int b = first + (r + 1) * TubeSegments;
                for (int s = 0; s < TubeSegments; s++)
                {
                    int next = (s + 1) % TubeSegments;
                    skin.AddTriangle(a + s, b + s, b + next);
                    skin.AddTriangle(a + s, b + next, a + next);
                }
            }
        }

        /// <summary>
        /// The human description for AvatarBuilder.BuildHumanAvatar: the bones by their
        /// names, the skeleton in the T-pose (<paramref name="tPose"/>, local positions
        /// under their parents) below <paramref name="root"/> as it is now (its scale from
        /// VoterBodySize). Spine, chest, neck and head only move a little, so the capsule
        /// wobbles instead of folding.
        /// </summary>
        public static HumanDescription Description(Transform root, Transform[] bones, Vector3[] tPose)
        {
            var human = new HumanBone[BoneCount];
            for (int i = 0; i < BoneCount; i++)
            {
                human[i] = new HumanBone { boneName = bones[i].name, humanName = HumanName(i), limit = new HumanLimit { useDefaultValues = true } };
                if (i == Spine || i == Chest || i == Neck || i == Head)
                {
                    human[i].limit = new HumanLimit
                    {
                        useDefaultValues = false,
                        min = new Vector3(-12f, -12f, -12f),
                        max = new Vector3(12f, 12f, 12f),
                        center = Vector3.zero,
                        axisLength = 0.1f,
                    };
                }
            }

            var skeleton = new SkeletonBone[BoneCount + 1];
            skeleton[0] = new SkeletonBone { name = root.name, position = root.localPosition, rotation = root.localRotation, scale = root.localScale };
            for (int i = 0; i < BoneCount; i++)
            {
                Vector3 parent = Parents[i] < 0 ? Vector3.zero : tPose[Parents[i]];
                skeleton[i + 1] = new SkeletonBone { name = bones[i].name, position = tPose[i] - parent, rotation = Quaternion.identity, scale = Vector3.one };
            }

            return new HumanDescription
            {
                human = human,
                skeleton = skeleton,
                upperArmTwist = 0.5f,
                lowerArmTwist = 0.5f,
                upperLegTwist = 0.5f,
                lowerLegTwist = 0.5f,
                armStretch = 0.05f,
                legStretch = 0.05f,
                feetSpacing = 0f,
                hasTranslationDoF = false,
            };
        }

        /// <summary>Unity's human name of a bone ("Left UpperArm" style, as HumanTrait lists them).</summary>
        public static string HumanName(int bone)
        {
            HumanBodyBones id = bone switch
            {
                Hips => HumanBodyBones.Hips,
                Spine => HumanBodyBones.Spine,
                Chest => HumanBodyBones.Chest,
                Neck => HumanBodyBones.Neck,
                Head => HumanBodyBones.Head,
                LeftUpperArm => HumanBodyBones.LeftUpperArm,
                LeftLowerArm => HumanBodyBones.LeftLowerArm,
                LeftHand => HumanBodyBones.LeftHand,
                RightUpperArm => HumanBodyBones.RightUpperArm,
                RightLowerArm => HumanBodyBones.RightLowerArm,
                RightHand => HumanBodyBones.RightHand,
                LeftUpperLeg => HumanBodyBones.LeftUpperLeg,
                LeftLowerLeg => HumanBodyBones.LeftLowerLeg,
                LeftFoot => HumanBodyBones.LeftFoot,
                RightUpperLeg => HumanBodyBones.RightUpperLeg,
                RightLowerLeg => HumanBodyBones.RightLowerLeg,
                RightFoot => HumanBodyBones.RightFoot,
                _ => throw new ArgumentOutOfRangeException(nameof(bone)),
            };
            return HumanTrait.BoneName[(int)id];
        }

        static BoneWeight One(int bone) => new() { boneIndex0 = bone, weight0 = 1f };

        static BoneWeight Two(int a, int b, float tB)
        {
            tB = Mathf.Clamp01(tB);
            if (tB <= 0f)
                return One(a);
            if (tB >= 1f)
                return One(b);
            return new BoneWeight { boneIndex0 = a, weight0 = 1f - tB, boneIndex1 = b, weight1 = tB };
        }

        static void DestroyTemporary(Mesh mesh)
        {
            if (Application.isPlaying)
                UnityEngine.Object.Destroy(mesh);
            else
                UnityEngine.Object.DestroyImmediate(mesh);
        }

        /// <summary>Collects vertices with bone weights, then makes one mesh of them.</summary>
        sealed class SkinBuilder
        {
            readonly List<Vector3> m_Vertices = new();
            readonly List<Vector3> m_Normals = new();
            readonly List<Vector2> m_Uvs = new();
            readonly List<BoneWeight> m_Weights = new();
            readonly List<int> m_Triangles = new();

            public int VertexCount => m_Vertices.Count;

            public void AddVertex(Vector3 position, Vector3 normal, Vector2 uv, BoneWeight weight)
            {
                m_Vertices.Add(position);
                m_Normals.Add(normal);
                m_Uvs.Add(uv);
                m_Weights.Add(weight);
            }

            public void AddTriangle(int a, int b, int c)
            {
                // Clockwise as seen from outside (Unity's front face): the order above goes a, b+, b - flip it.
                m_Triangles.Add(a);
                m_Triangles.Add(c);
                m_Triangles.Add(b);
            }

            /// <summary>Adds <paramref name="mesh"/> moved by <paramref name="transform"/>; <paramref name="weight"/> per (moved) vertex.</summary>
            public void AddMesh(Mesh mesh, Matrix4x4 transform, Func<Vector3, BoneWeight> weight)
            {
                int first = m_Vertices.Count;
                Vector3[] vertices = mesh.vertices;
                Vector3[] normals = mesh.normals;
                Vector2[] uvs = mesh.uv;
                Matrix4x4 normalMatrix = transform.inverse.transpose;
                for (int i = 0; i < vertices.Length; i++)
                {
                    Vector3 v = transform.MultiplyPoint3x4(vertices[i]);
                    m_Vertices.Add(v);
                    m_Normals.Add(normalMatrix.MultiplyVector(normals[i]).normalized);
                    m_Uvs.Add(uvs[i]);
                    m_Weights.Add(weight(v));
                }

                int[] triangles = mesh.triangles;
                for (int i = 0; i < triangles.Length; i++)
                    m_Triangles.Add(first + triangles[i]);
            }

            /// <summary>Adds the face's geometry, each vertex on face bone <paramref name="boneOffset"/> + its index.</summary>
            public void AddFace(FaceMesh face, int boneOffset)
            {
                int first = m_Vertices.Count;
                for (int i = 0; i < face.Vertices.Count; i++)
                {
                    m_Vertices.Add(face.Vertices[i]);
                    m_Normals.Add(face.Normals[i]);
                    m_Uvs.Add(face.Uvs[i]);
                    m_Weights.Add(One(boneOffset + face.Bones[i]));
                }

                // Already turned the right way (FaceMesh), so not through AddTriangle.
                foreach (int index in face.Triangles)
                    m_Triangles.Add(first + index);
            }

            public Mesh Finish(string name)
            {
                var mesh = new Mesh { name = name };
                if (m_Vertices.Count > 65000)
                    mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.SetVertices(m_Vertices);
                mesh.SetNormals(m_Normals);
                mesh.SetUVs(0, m_Uvs);
                mesh.boneWeights = m_Weights.ToArray();
                mesh.SetTriangles(m_Triangles, 0);
                mesh.RecalculateBounds();
                return mesh;
            }
        }
    }
}
