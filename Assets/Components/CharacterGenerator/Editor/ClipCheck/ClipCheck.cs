using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace PoliticalShift.Characters
{
    /// <summary>
    /// The clipping check (#3657): builds a figure as the game does (a voter, or an election
    /// helper in his shirt) and measures on its real geometry - the skinned body baked in the
    /// rest pose and the kit parts - whether its parts run into each other. Everything is
    /// measured in the space of the figure's "Visual" (kit units, before the body scale): the
    /// head is the top of a capsule of radius 0.5, the face looks along +Z.
    ///
    /// Face parts are compared as they are seen from the front: their triangles rasterised
    /// into a fine grid (<see cref="ClipRaster"/>), so a hanging strap, a hollow helmet or the
    /// eye holes of a mask count as what they are. Costumes and outfits are compared with the
    /// torso along rays from the body's axis: the body must not reach out of their outer
    /// surface. The thresholds are here, in one place.
    /// </summary>
    public static class ClipCheck
    {
        public const string Voter = "voter";
        public const string Helper = "helper";

        /// <summary>Overlap of two face parts seen from the front, as a part of the smaller one, from which on they clip.</summary>
        public const float OverlapLimit = 0.02f;

        /// <summary>A brim or peak must stay this far above the eyes (seen from the front): closer, it covers them from above.</summary>
        public const float HatClearance = 0.015f;

        /// <summary>A brow counts as under the hat when more than this part of it is hidden.</summary>
        public const float BrowLimit = 0.5f;

        /// <summary>A face part counts as sticking out of the head when this share of it lies outside the head's outline.</summary>
        public const float OutsideLimit = 0.05f;

        /// <summary>A face part counts as sunk when no point of it comes this far out of the head's surface.</summary>
        public const float SunkLimit = 0.002f;

        /// <summary>How far the body may come out of a costume or outfit before it shows through.</summary>
        public const float PenetrationLimit = 0.005f;

        /// <summary>The pairs measured, with their name in the report.</summary>
        public static readonly (string id, string label)[] Pairs =
        {
            ("eye_nose", "Auge ↔ Nase"),
            ("eye_mouth", "Auge ↔ Mund"),
            ("nose_mouth", "Nase ↔ Mund"),
            ("eye_hat", "Auge ↔ Kopfbedeckung (Schirm, Krempe)"),
            ("brow_hat", "Braue ↔ Kopfbedeckung"),
            ("eyewear_hat", "Brille ↔ Kopfbedeckung"),
            ("eye_outfithead", "Auge ↔ Kopfteil des Outfits"),
            ("face_outside", "Gesichtsteil ragt aus dem Kopf"),
            ("face_sunk", "Gesichtsteil versinkt im Kopf"),
            ("costume_body", "Kostüm ↔ Körper"),
            ("outfit_body", "Outfit ↔ Körper"),
        };

        private const float CapsuleTopY = 1.5f; // CharacterAppearance: the straight part of the capsule from here ...
        private const float CapsuleBottomY = 0.5f; // ... down to here

        private static readonly string[] EyeBones = { "Ball", "Pupil" };
        private static readonly int[] TorsoBones = { HumanRig.Hips, HumanRig.Spine, HumanRig.Chest };

        /// <summary>The look of a figure of <paramref name="kind"/> from <paramref name="seed"/>, dressed as the game dresses it.</summary>
        public static CharacterGenome Genome(CharacterPartCatalog catalog, string kind, int seed)
        {
            CharacterGenome genome = CharacterGenome.Generate(catalog, seed);
            if (kind == Helper)
            {
                // The shirt's colour doesn't matter here; it is long or short like the game's helpers.
                HelperShirt.Dress(genome, catalog, new PaletteColor { Hue = 0.47f, Shade = 0.42f }, seed % 2 == 0);
            }

            return genome;
        }

        /// <summary>Builds <paramref name="genome"/> and measures it; the figure is destroyed again.</summary>
        public static ClipResult Measure(CharacterPartCatalog catalog, CharacterGenome genome, string kind)
        {
            var go = new GameObject($"Clip check {genome.Seed}");
            try
            {
                var appearance = go.AddComponent<CharacterAppearance>();
                appearance.Initialize(catalog, genome.Seed);
                appearance.Apply(genome);
                return Measure(catalog, genome, kind, appearance);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        /// <summary>Measures a figure that was built from <paramref name="genome"/>.</summary>
        public static ClipResult Measure(CharacterPartCatalog catalog, CharacterGenome genome, string kind, CharacterAppearance appearance)
        {
            var result = new ClipResult { seed = genome.Seed, kind = kind };
            Describe(catalog, genome, result);
            Parts parts = Parts.Gather(catalog, genome, appearance);
            if (parts == null)
            {
                result.human = false;
                return result;
            }

            result.human = true;
            var raster = new ClipRaster(new Rect(-0.8f, genome.Human.LegLift + 0.6f, 1.6f, 2.0f), 0.005f);
            List<ClipRaster.Mask> eyes = parts.Eyes.Select(raster.Fill).ToList();
            ClipRaster.Mask nose = raster.Fill(parts.Nose);
            ClipRaster.Mask mouth = raster.Fill(parts.Mouth);

            // Face parts with each other.
            Add(result, "eye_nose", eyes.Max(e => e.Overlap(nose)), OverlapLimit);
            Add(result, "eye_mouth", eyes.Max(e => e.Overlap(mouth)), OverlapLimit);
            Add(result, "nose_mouth", nose.Overlap(mouth), OverlapLimit);

            // Under a hat: what of it hangs in front of the eyes, brows and glasses.
            // What of a hat or a head piece hides a face part: the points in front of that part's back
            // and outside the head - a band or the root of a peak inside the head hides nothing.
            var head = new HeadShape(CapsuleTopY + genome.Human.LegLift);
            float eyesBack = parts.Eyes.SelectMany(eye => eye).SelectMany(t => t.Points()).DefaultIfEmpty(new Vector3(0f, 0f, 0.4f)).Min(p => p.z);
            if (parts.Hat.Count > 0)
            {
                ClipRaster.Mask hat = InFront(raster, parts.Hat, eyesBack, head);
                float covered = eyes.Max(e => e.Overlap(hat));
                // The band right above an eye, as a part of the eye: a peak that low is in front of it from above.
                float near = eyes.Max(e => e.Count == 0 ? 0f : (float)e.Above(raster, HatClearance).Shared(hat) / e.Count);
                result.Add("eye_hat", Mathf.Max(covered, near), covered > OverlapLimit || near > OverlapLimit,
                    $"covered {F(covered)}, within {F(HatClearance)} above {F(near)}");
                Add(result, "brow_hat", parts.Brows.Select(raster.Fill).DefaultIfEmpty(raster.Empty).Max(b => b.Covered(hat)), BrowLimit);
                if (parts.Eyewear.Count > 0)
                {
                    float glassesBack = parts.Eyewear.SelectMany(t => t.Points()).Min(p => p.z);
                    Add(result, "eyewear_hat", raster.Fill(parts.Eyewear).Overlap(InFront(raster, parts.Hat, glassesBack, head)), OverlapLimit);
                }
            }

            if (parts.OutfitHead.Count > 0)
                Add(result, "eye_outfithead", eyes.Max(e => e.Overlap(InFront(raster, parts.OutfitHead, eyesBack, head))), OverlapLimit);

            // Face parts and the head: out of its outline, or under its skin.
            float outside = 0f, sunk = -1f;
            string outsideWhat = "", sunkWhat = "";
            foreach (var (name, triangles) in parts.FaceParts())
            {
                List<Vector3> points = triangles.SelectMany(t => t.Points()).ToList();
                if (points.Count == 0)
                    continue;
                float share = points.Count(head.Outside) / (float)points.Count;
                if (share > outside)
                {
                    outside = share;
                    outsideWhat = name;
                }

                float under = -points.Max(p => p.z - head.SurfaceZ(p.x, p.y));
                if (under > sunk)
                {
                    sunk = under;
                    sunkWhat = name;
                }
            }

            result.Add("face_outside", outside, outside > OutsideLimit, outsideWhat);
            result.Add("face_sunk", sunk, sunk > -SunkLimit, sunkWhat);

            // Costume or outfit around the body: standing still, and moving as in the game.
            if (parts.CostumeRenderers.Count > 0 || parts.HasOutfit)
            {
                var (costume, costumeWhere, outfit, outfitWhere) = CoverDepths(appearance, parts);
                if (parts.CostumeRenderers.Count > 0)
                    result.Add("costume_body", costume, costume > PenetrationLimit, costumeWhere);
                if (parts.HasOutfit)
                    result.Add("outfit_body", outfit, outfit > PenetrationLimit, outfitWhere);
            }

            return result;
        }

        /// <summary>
        /// The cells of <paramref name="cover"/> that hide something seen from the front: its points
        /// in front of <paramref name="behind"/> (the back of the eyes or the glasses) and outside
        /// the head (#3657: a cap's inner band and the root of its peak sit inside the head).
        /// </summary>
        public static ClipRaster.Mask InFront(ClipRaster raster, IEnumerable<Triangle> cover, float behind, float legLift) =>
            InFront(raster, cover, behind, new HeadShape(CapsuleTopY + legLift));

        private static ClipRaster.Mask InFront(ClipRaster raster, IEnumerable<Triangle> cover, float behind, HeadShape head) =>
            raster.Fill(cover.Where(t => t.Front > behind), p => p.z > behind && !head.Inside(p));

        private static void Add(ClipResult result, string id, float overlap, float limit) =>
            result.Add(id, overlap, overlap > limit, string.Empty);

        /// <summary>How many moments of every clip are measured.</summary>
        private const int PoseSamples = 8;

        /// <summary>The clips of the locomotion measured: standing and walking (the names of the controller's clips).</summary>
        private static readonly (string clip, string name)[] Poses = { ("Idle", "Stehen"), ("Walk", "Gehen") };

        /// <summary>
        /// The deepest the body reaches out of the costume and out of the outfit, in the rest
        /// pose and through the idle and the walk of the locomotion - the costume hangs on the
        /// chest, the belly and the hips move under it. Measured in the space of the chest bone.
        /// The clips are sampled (AnimationClip.SampleAnimation): in edit mode an Animator does
        /// not move the bones.
        /// </summary>
        private static (float, string, float, string) CoverDepths(CharacterAppearance appearance, Parts parts)
        {
            float costume = -1f, outfit = -1f;
            string costumeWhere = string.Empty, outfitWhere = string.Empty;
            void Measure(string pose)
            {
                Transform chest = appearance.Bones[HumanRig.Chest];
                List<Vector3> torso = parts.TorsoNow(chest.worldToLocalMatrix);
                if (parts.CostumeRenderers.Count > 0)
                {
                    float depth = Penetration(torso, Triangles(parts.CostumeRenderers, chest.worldToLocalMatrix), out string where);
                    if (depth > costume)
                    {
                        costume = depth;
                        costumeWhere = $"{pose}, {where}";
                    }
                }

                if (parts.HasOutfit)
                {
                    List<Triangle> cover = Triangles(parts.OutfitRenderers, chest.worldToLocalMatrix);
                    cover.AddRange(parts.OutfitInSkinNow(chest.worldToLocalMatrix));
                    float depth = Penetration(torso, cover, out string where);
                    if (depth > outfit)
                    {
                        outfit = depth;
                        outfitWhere = $"{pose}, {where}";
                    }
                }
            }

            Measure("Ruhepose");
            Transform visual = appearance.transform.Find("Visual");
            if (appearance.BuildAvatar() != null && visual.TryGetComponent(out Animator animator) && animator.runtimeAnimatorController != null)
            {
                foreach (var (clipName, name) in Poses)
                {
                    AnimationClip clip = animator.runtimeAnimatorController.animationClips
                        .FirstOrDefault(c => c != null && c.name.EndsWith("_" + clipName, StringComparison.Ordinal));
                    if (clip == null)
                        continue;
                    for (int i = 0; i < PoseSamples; i++)
                    {
                        float time = clip.length * i / PoseSamples;
                        clip.SampleAnimation(visual.gameObject, time);
                        Measure($"{name} {time.ToString("0.00", CultureInfo.InvariantCulture)} s");
                    }
                }
            }

            return (costume, costumeWhere, outfit, outfitWhere);
        }

        /// <summary>
        /// Puts a figure into the pose a measurement names ("Stehen 2.19 s", "Gehen 0.33 s"), for
        /// the pictures of the report; the rest pose if it names none.
        /// </summary>
        public static void Pose(CharacterAppearance appearance, string detail)
        {
            foreach (var (clipName, name) in Poses)
            {
                if (detail == null || !detail.StartsWith(name + " ", StringComparison.Ordinal))
                    continue;
                string[] words = detail.Substring(name.Length + 1).Split(' ');
                if (!float.TryParse(words[0], NumberStyles.Float, CultureInfo.InvariantCulture, out float time))
                    return;
                Transform visual = appearance.transform.Find("Visual");
                if (appearance.BuildAvatar() == null || !visual.TryGetComponent(out Animator animator) || animator.runtimeAnimatorController == null)
                    return;
                AnimationClip clip = animator.runtimeAnimatorController.animationClips
                    .FirstOrDefault(c => c != null && c.name.EndsWith("_" + clipName, StringComparison.Ordinal));
                clip?.SampleAnimation(visual.gameObject, time);
                return;
            }
        }

        private static List<Triangle> Triangles(List<Renderer> renderers, Matrix4x4 toSpace)
        {
            var triangles = new List<Triangle>();
            foreach (Renderer renderer in renderers)
                Parts.AddRenderer(renderer, toSpace, triangles);
            return triangles;
        }

        /// <summary>
        /// The deepest the body reaches out of a cover: for every point of the torso the ray from
        /// the body's axis (x = z = 0) out through it, against the outermost of the cover's
        /// triangles it meets. Where no triangle meets it (an opening, the legs below) it doesn't count.
        /// </summary>
        private static float Penetration(List<Vector3> body, List<Triangle> cover, out string where)
        {
            float worst = float.NegativeInfinity;
            where = string.Empty;
            var index = new CoverIndex(cover);
            foreach (Vector3 p in body)
            {
                var flat = new Vector3(p.x, 0f, p.z);
                float radius = flat.magnitude;
                if (radius < 1e-4f)
                    continue;
                Vector3 origin = new(0f, p.y, 0f), direction = flat / radius;
                float outer = float.NegativeInfinity;
                foreach (Triangle t in index.Near(p))
                {
                    if (t.Hit(origin, direction, out float distance) && distance > outer)
                        outer = distance;
                }

                if (float.IsNegativeInfinity(outer))
                    continue;
                float depth = radius - outer;
                if (depth > worst)
                {
                    worst = depth;
                    where = $"y {F(p.y)}, {Mathf.Repeat(Mathf.Atan2(p.x, p.z) * Mathf.Rad2Deg, 360f):0}°";
                }
            }

            return float.IsNegativeInfinity(worst) ? -1f : worst;
        }

        /// <summary>The triangles of a cover by height band and sector around the axis, so a ray only meets its neighbours.</summary>
        private sealed class CoverIndex
        {
            private const float Band = 0.05f;
            private const int Sectors = 32;
            private readonly Dictionary<(int, int), List<Triangle>> m_Cells = new();

            public CoverIndex(List<Triangle> triangles)
            {
                foreach (Triangle t in triangles)
                {
                    int y0 = Mathf.FloorToInt(Mathf.Min(t.A.y, Mathf.Min(t.B.y, t.C.y)) / Band);
                    int y1 = Mathf.FloorToInt(Mathf.Max(t.A.y, Mathf.Max(t.B.y, t.C.y)) / Band);
                    float a = Angle(t.A), b = Angle(t.B), c = Angle(t.C);
                    float lo = Mathf.Min(a, Mathf.Min(b, c)), hi = Mathf.Max(a, Mathf.Max(b, c));
                    bool all = hi - lo > Mathf.PI; // across the seam or around the axis
                    int s0 = all ? 0 : Sector(lo), s1 = all ? Sectors - 1 : Sector(hi);
                    for (int y = y0; y <= y1; y++)
                    {
                        for (int s = s0; s <= s1; s++)
                        {
                            if (!m_Cells.TryGetValue((y, s), out List<Triangle> list))
                                m_Cells[(y, s)] = list = new List<Triangle>();
                            list.Add(t);
                        }
                    }
                }
            }

            public IEnumerable<Triangle> Near(Vector3 p) =>
                m_Cells.TryGetValue((Mathf.FloorToInt(p.y / Band), Sector(Angle(p))), out List<Triangle> list) ? list : Enumerable.Empty<Triangle>();

            private static float Angle(Vector3 p) => Mathf.Atan2(p.x, p.z) + Mathf.PI;

            private static int Sector(float angle) => Mathf.Clamp(Mathf.FloorToInt(angle / (2f * Mathf.PI) * Sectors), 0, Sectors - 1);
        }

        private static string F(float value) => value.ToString("0.000", CultureInfo.InvariantCulture);

        /// <summary>What the figure wears and how its face is set, for the combinations in the report.</summary>
        private static void Describe(CharacterPartCatalog catalog, CharacterGenome genome, ClipResult result)
        {
            HumanLook look = genome.Human;
            SlotChoice eyes = genome[CharacterSlot.Eyes];
            SlotChoice hatChoice = genome[CharacterSlot.Headwear];
            string hat = CharacterGenome.PartName(catalog, genome, CharacterSlot.Headwear);
            CharacterPart hatPart = !hatChoice.IsEmpty && hatChoice.Part < catalog.Headwear.Parts.Count ? catalog.Headwear.Parts[hatChoice.Part] : null;
            bool costume = hatPart != null && hatPart.Costume;
            result.Set("Augenstil", look.Eyes.ToString());
            result.Set("Nasenform", look.Nose.ToString());
            result.Set("Mundstil", look.Mouth.ToString());
            result.Set("Mundteil", CharacterGenome.PartName(catalog, genome, CharacterSlot.Mouth) ?? "–");
            result.Set("Brauen", look.Brows.ToString());
            result.Set("Kopfbedeckung", costume ? "–" : hat ?? "–");
            result.Set("Kostüm", costume ? hat : "–");
            result.Set("Brille", CharacterGenome.PartName(catalog, genome, CharacterSlot.Eyewear) ?? "–");
            result.Set("Outfit", look.Outfit.ToString());
            result.Set("Haare", look.Hair.ToString());
            result.Set("Augenversatz", eyes.OffsetY <= -0.015f ? "tief" : eyes.OffsetY >= 0.01f ? "hoch" : "mittel");
            result.Number("eyeOffsetY", eyes.OffsetY);
            result.Number("eyeScale", eyes.Scale);
            result.Number("noseSize", look.NoseSize);
            result.Number("noseY", look.NoseY);
            result.Number("eyesBottom", look.EyesBottom);
            result.Number("eyesTop", look.EyesTop);
            result.Number("width", genome.BodyScale.x);
            result.Number("height", genome.BodyScale.y);
            result.Number("hatScale", hatChoice.IsEmpty ? -1f : hatChoice.Scale);
        }

        /// <summary>A triangle in Visual space.</summary>
        public readonly struct Triangle
        {
            public readonly Vector3 A, B, C;

            public Triangle(Vector3 a, Vector3 b, Vector3 c)
            {
                A = a;
                B = b;
                C = c;
            }

            /// <summary>Its front-most point (+Z): what hangs in front of the face.</summary>
            public float Front => Mathf.Max(A.z, Mathf.Max(B.z, C.z));

            public IEnumerable<Vector3> Points()
            {
                yield return A;
                yield return B;
                yield return C;
            }

            /// <summary>Möller-Trumbore, both sides.</summary>
            public bool Hit(Vector3 origin, Vector3 direction, out float distance)
            {
                distance = 0f;
                Vector3 e1 = B - A, e2 = C - A, p = Vector3.Cross(direction, e2);
                float det = Vector3.Dot(e1, p);
                if (Mathf.Abs(det) < 1e-9f)
                    return false;
                float inv = 1f / det;
                Vector3 s = origin - A;
                float u = Vector3.Dot(s, p) * inv;
                if (u < 0f || u > 1f)
                    return false;
                Vector3 q = Vector3.Cross(s, e1);
                float v = Vector3.Dot(direction, q) * inv;
                if (v < 0f || u + v > 1f)
                    return false;
                distance = Vector3.Dot(e2, q) * inv;
                return distance > 0f;
            }
        }

        /// <summary>The parts of a built figure, as triangles in the space of its Visual.</summary>
        private sealed class Parts
        {
            public readonly List<List<Triangle>> Eyes = new();
            public readonly List<List<Triangle>> Brows = new();
            public readonly List<Triangle> Nose = new();
            public readonly List<Triangle> Mouth = new();
            public readonly List<Triangle> Hat = new();
            public readonly List<Triangle> Eyewear = new();
            public readonly List<Triangle> OutfitHead = new();
            public readonly List<Renderer> CostumeRenderers = new();
            public readonly List<Renderer> OutfitRenderers = new();
            private readonly List<int> m_TorsoVertices = new();

            // An outfit's body piece in the skinned body (it bends with the body): its triangles, as vertex indices.
            private readonly List<int> m_OutfitTriangles = new();

            public bool HasOutfit => OutfitRenderers.Count > 0 || m_OutfitTriangles.Count > 0;
            private SkinnedMeshRenderer m_Body;

            public IEnumerable<(string, List<Triangle>)> FaceParts()
            {
                yield return ("eyes", Eyes.SelectMany(e => e).ToList());
                yield return ("nose", Nose);
                yield return ("mouth", Mouth);
                yield return ("brows", Brows.SelectMany(b => b).ToList());
            }

            public static Parts Gather(CharacterPartCatalog catalog, CharacterGenome genome, CharacterAppearance appearance)
            {
                Transform visual = appearance.transform.Find("Visual");
                SkinnedMeshRenderer body = visual != null ? visual.GetComponentInChildren<SkinnedMeshRenderer>() : null;
                if (body == null || !genome.Human.Enabled || appearance.Bones == null)
                    return null;

                var parts = new Parts { m_Body = body };
                var baked = new Mesh();
                body.BakeMesh(baked, true);
                Vector3[] vertices = baked.vertices;
                UnityEngine.Object.DestroyImmediate(baked);
                Mesh shared = body.sharedMesh;
                Vector2[] uvs = shared.uv;
                BoneWeight[] weights = shared.boneWeights;
                Transform[] bones = body.bones;
                Matrix4x4 toVisual = visual.worldToLocalMatrix * body.transform.localToWorldMatrix;
                Vector2 noseUv = genome.Human.NoseColor.ToUv();
                Transform head = appearance.Bones[HumanRig.Head];
                var torso = new HashSet<Transform>(TorsoBones.Select(i => appearance.Bones[i]));

                // Every vertex: which part it belongs to (by the bone that carries it most).
                var points = new Vector3[vertices.Length];
                var owner = new string[vertices.Length];
                for (int i = 0; i < vertices.Length; i++)
                {
                    points[i] = toVisual.MultiplyPoint3x4(vertices[i]);
                    Transform bone = bones[weights[i].boneIndex0];
                    string name = bone.name;
                    if (Array.IndexOf(EyeBones, name) >= 0)
                        owner[i] = Side(bone);
                    else if (name.StartsWith("Brow", StringComparison.Ordinal))
                        owner[i] = name;
                    else if (name.StartsWith("Upper Lip", StringComparison.Ordinal) || name.StartsWith("Lower Lip", StringComparison.Ordinal))
                        owner[i] = "mouth";
                    else if (bone == head && (uvs[i] - noseUv).sqrMagnitude < 1e-8f)
                        owner[i] = "nose";
                    else if (torso.Contains(bone))
                        owner[i] = "torso";
                }

                var eyes = new Dictionary<string, List<Triangle>>();
                var brows = new Dictionary<string, List<Triangle>>();
                int[] triangles = shared.triangles;
                for (int i = 0; i + 2 < triangles.Length; i += 3)
                {
                    string part = owner[triangles[i]];
                    if (part == null || owner[triangles[i + 1]] != part || owner[triangles[i + 2]] != part)
                        continue;
                    var t = new Triangle(points[triangles[i]], points[triangles[i + 1]], points[triangles[i + 2]]);
                    if (part == "torso")
                        continue;
                    if (part == "nose")
                        parts.Nose.Add(t);
                    else if (part == "mouth")
                        parts.Mouth.Add(t);
                    else if (part.StartsWith("Brow", StringComparison.Ordinal))
                        Into(brows, part).Add(t);
                    else
                        Into(eyes, part).Add(t);
                }

                // An outfit's body piece may be part of the skinned body, weighted like the body under
                // it: find its vertices by where the prefab puts them, and take them out of the torso.
                HashSet<int> outfitVertices = OutfitInSkin(catalog, genome, shared);
                if (outfitVertices.Count > 0)
                {
                    for (int i = 0; i + 2 < triangles.Length; i += 3)
                    {
                        if (outfitVertices.Contains(triangles[i]) && outfitVertices.Contains(triangles[i + 1]) && outfitVertices.Contains(triangles[i + 2]))
                            parts.m_OutfitTriangles.AddRange(new[] { triangles[i], triangles[i + 1], triangles[i + 2] });
                    }
                }

                for (int i = 0; i < points.Length; i++)
                {
                    if (owner[i] == "torso" && !outfitVertices.Contains(i))
                        parts.m_TorsoVertices.Add(i);
                }

                parts.Eyes.AddRange(eyes.Values);
                parts.Brows.AddRange(brows.Values);

                // The kit parts and the outfit: separate renderers.
                SlotChoice hatChoice = genome[CharacterSlot.Headwear];
                CharacterPart hat = !hatChoice.IsEmpty && hatChoice.Part < catalog.Headwear.Parts.Count ? catalog.Headwear.Parts[hatChoice.Part] : null;
                OutfitSettings outfit = catalog.Human?.FindOutfit(genome.Human.Outfit);
                foreach (Renderer renderer in visual.GetComponentsInChildren<Renderer>())
                {
                    if (renderer == body)
                        continue;
                    string owner2 = Owner(renderer.transform);
                    if (owner2 == "Headwear" && hat != null && hat.Costume)
                    {
                        parts.CostumeRenderers.Add(renderer);
                        continue;
                    }

                    if (owner2 == "Outfit Body")
                    {
                        parts.OutfitRenderers.Add(renderer);
                        continue;
                    }

                    List<Triangle> target = owner2 switch
                    {
                        "Headwear" => parts.Hat,
                        "Eyewear" => parts.Eyewear,
                        "Outfit Head" => outfit != null && outfit.HeadIsEyewear ? parts.Eyewear : parts.OutfitHead,
                        _ => null,
                    };
                    if (target != null)
                        AddRenderer(renderer, visual.worldToLocalMatrix, target);
                }

                return parts;
            }

            private static List<Triangle> Into(Dictionary<string, List<Triangle>> map, string key)
            {
                if (!map.TryGetValue(key, out List<Triangle> list))
                    map[key] = list = new List<Triangle>();
                return list;
            }

            /// <summary>Which eye a bone belongs to: the name of the socket above it ("Eye L", "Eye R", the cyclops' "Eye").</summary>
            private static string Side(Transform bone)
            {
                for (Transform t = bone; t != null; t = t.parent)
                {
                    if (t.name == "Eye" || t.name.StartsWith("Eye ", StringComparison.Ordinal))
                        return t.name;
                }

                return "Eye";
            }

            /// <summary>The kit slot or outfit part a renderer hangs under.</summary>
            private static string Owner(Transform t)
            {
                for (; t != null; t = t.parent)
                {
                    switch (t.name)
                    {
                        case "Headwear":
                        case "Eyewear":
                        case "Outfit Head":
                        case "Outfit Body":
                        case "Mouth":
                        case "Eyes":
                            return t.name;
                    }
                }

                return null;
            }

            /// <summary>
            /// The vertices of the skinned body that are the outfit's body piece: where the outfit's
            /// meshes lie in Visual space once put at the top of the shirt (as CharacterAppearance
            /// puts them), matched with the body's vertices in the bind pose. Empty if the outfit
            /// is no part of the skin (a renderer of its own) or there is none.
            /// </summary>
            private static HashSet<int> OutfitInSkin(CharacterPartCatalog catalog, CharacterGenome genome, Mesh body)
            {
                var found = new HashSet<int>();
                OutfitSettings outfit = catalog.Human?.FindOutfit(genome.Human.Outfit);
                SlotChoice hat = genome[CharacterSlot.Headwear];
                bool costume = !hat.IsEmpty && hat.Part < catalog.Headwear.Parts.Count && catalog.Headwear.Parts[hat.Part].Costume;
                if (outfit?.Body == null || costume)
                    return found;

                Vector3 position = Vector3.up * (genome.Human.LegLift + genome.Human.ShirtTop);
                Matrix4x4 toVisual = Matrix4x4.Translate(position) * outfit.Body.transform.worldToLocalMatrix;
                var wanted = new HashSet<Vector3Int>();
                foreach (MeshFilter filter in outfit.Body.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (filter.sharedMesh == null || !filter.sharedMesh.isReadable)
                        continue;
                    Matrix4x4 matrix = toVisual * filter.transform.localToWorldMatrix;
                    foreach (Vector3 v in filter.sharedMesh.vertices)
                        wanted.Add(Key(matrix.MultiplyPoint3x4(v)));
                }

                Vector3[] vertices = body.vertices;
                for (int i = 0; i < vertices.Length; i++)
                {
                    if (wanted.Contains(Key(vertices[i])))
                        found.Add(i);
                }

                return found;

                static Vector3Int Key(Vector3 p) => new(Mathf.RoundToInt(p.x * 2000f), Mathf.RoundToInt(p.y * 2000f), Mathf.RoundToInt(p.z * 2000f));
            }

            /// <summary>The outfit's body piece in the skin as it stands now, in the space <paramref name="toSpace"/> leads into.</summary>
            public List<Triangle> OutfitInSkinNow(Matrix4x4 toSpace)
            {
                var triangles = new List<Triangle>();
                if (m_OutfitTriangles.Count == 0)
                    return triangles;
                var baked = new Mesh();
                m_Body.BakeMesh(baked, true);
                Vector3[] vertices = baked.vertices;
                UnityEngine.Object.DestroyImmediate(baked);
                Matrix4x4 matrix = toSpace * m_Body.transform.localToWorldMatrix;
                for (int i = 0; i + 2 < m_OutfitTriangles.Count; i += 3)
                {
                    triangles.Add(new Triangle(matrix.MultiplyPoint3x4(vertices[m_OutfitTriangles[i]]), matrix.MultiplyPoint3x4(vertices[m_OutfitTriangles[i + 1]]),
                        matrix.MultiplyPoint3x4(vertices[m_OutfitTriangles[i + 2]])));
                }

                return triangles;
            }

            /// <summary>The torso as it stands now (rest pose or animated), in the space <paramref name="toSpace"/> leads into.</summary>
            public List<Vector3> TorsoNow(Matrix4x4 toSpace)
            {
                var baked = new Mesh();
                m_Body.BakeMesh(baked, true);
                Vector3[] vertices = baked.vertices;
                UnityEngine.Object.DestroyImmediate(baked);
                Matrix4x4 matrix = toSpace * m_Body.transform.localToWorldMatrix;
                return m_TorsoVertices.Select(i => matrix.MultiplyPoint3x4(vertices[i])).ToList();
            }

            /// <summary>The triangles of a renderer in the space <paramref name="toSpace"/> leads into from world space.</summary>
            public static void AddRenderer(Renderer renderer, Matrix4x4 toSpace, List<Triangle> target)
            {
                Mesh mesh = null;
                bool temporary = false;
                if (renderer is SkinnedMeshRenderer skinned)
                {
                    mesh = new Mesh();
                    skinned.BakeMesh(mesh, true);
                    temporary = true;
                }
                else if (renderer.TryGetComponent(out MeshFilter filter))
                {
                    mesh = filter.sharedMesh;
                }

                if (mesh == null)
                    return;

                Matrix4x4 toVisual = toSpace * renderer.transform.localToWorldMatrix;
                Vector3[] vertices = mesh.vertices;
                int[] triangles = mesh.triangles;
                for (int i = 0; i + 2 < triangles.Length; i += 3)
                {
                    target.Add(new Triangle(toVisual.MultiplyPoint3x4(vertices[triangles[i]]), toVisual.MultiplyPoint3x4(vertices[triangles[i + 1]]),
                        toVisual.MultiplyPoint3x4(vertices[triangles[i + 2]])));
                }

                if (temporary)
                    UnityEngine.Object.DestroyImmediate(mesh);
            }
        }

        /// <summary>The head: the top of the body capsule (radius 0.5) around its centre.</summary>
        private readonly struct HeadShape
        {
            private const float Radius = HumanMeshBuilder.Radius;
            private readonly float m_CentreY;

            public HeadShape(float centreY) => m_CentreY = centreY;

            private float SliceRadius(float y) => y > m_CentreY ? Mathf.Sqrt(Mathf.Max(0f, Radius * Radius - (y - m_CentreY) * (y - m_CentreY))) : Radius;

            /// <summary>Inside the head: within the capsule (its straight part and the dome above), a hair's breadth under the skin.</summary>
            public bool Inside(Vector3 p)
            {
                float y = Mathf.Clamp(p.y, m_CentreY - (CapsuleTopY - CapsuleBottomY), m_CentreY);
                return new Vector3(p.x, p.y - y, p.z).magnitude < Radius - 0.002f;
            }

            /// <summary>Outside the head's outline seen from the front.</summary>
            public bool Outside(Vector3 p) => Mathf.Abs(p.x) > SliceRadius(p.y) + 0.005f || p.y > m_CentreY + Radius + 0.005f;

            /// <summary>The front of the skin at <paramref name="x"/>, <paramref name="y"/>.</summary>
            public float SurfaceZ(float x, float y)
            {
                float r = SliceRadius(y);
                return Mathf.Sqrt(Mathf.Max(0f, r * r - x * x));
            }
        }
    }

    /// <summary>The measurements of one figure: one line of the clip check's JSON Lines.</summary>
    [Serializable]
    public class ClipResult
    {
        public int seed;
        public string kind;
        public bool human;
        public List<ClipMetric> metrics = new();
        public List<string> featureKeys = new();
        public List<string> featureValues = new();
        public List<string> numberKeys = new();
        public List<float> numberValues = new();

        public bool Clips => metrics.Any(m => m.clips);

        public ClipMetric Metric(string id) => metrics.FirstOrDefault(m => m.id == id);

        public bool ClipsIn(string id) => Metric(id)?.clips ?? false;

        public string Feature(string key)
        {
            int i = featureKeys.IndexOf(key);
            return i >= 0 ? featureValues[i] : null;
        }

        public float Number(string key)
        {
            int i = numberKeys.IndexOf(key);
            return i >= 0 ? numberValues[i] : float.NaN;
        }

        public void Set(string key, string value)
        {
            featureKeys.Add(key);
            featureValues.Add(value);
        }

        public void Number(string key, float value)
        {
            numberKeys.Add(key);
            numberValues.Add(value);
        }

        public void Add(string id, float value, bool clips, string detail) =>
            metrics.Add(new ClipMetric { id = id, value = value, clips = clips, detail = detail });

        public string ToJson() => JsonUtility.ToJson(this);
    }

    /// <summary>One pair measured: how bad (overlap, depth), whether it clips, and where or what.</summary>
    [Serializable]
    public class ClipMetric
    {
        public string id;
        public float value;
        public bool clips;
        public string detail;
    }
}
