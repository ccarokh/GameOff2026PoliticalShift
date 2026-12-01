using System.Collections.Generic;
using UnityEngine;

namespace PoliticalShift.Characters
{
    /**
     * Builds the procedural face of a human look (#3516): eyes with pupils and lids, the
     * special eyes (^^, X, spiral, stars), brows and a mouth with lips, teeth and tongue -
     * as extra bones under the head and as geometry for the body's skinned mesh (one
     * renderer, the palette material). CharacterFace moves the bones to play an expression.
     *
     * Everything is built in the space of "Visual" (kit units, lifted onto the legs) with
     * the bones in their bind pose; each part's geometry is made in its bone's own frame
     * (z out of the face, y up, x to the character's right) and moved there. The face's
     * root transforms are called "Eyes" and "Mouth" like the kit parts they replace.
     */
    public static class FaceRig
    {
        /// <summary>Points along each lip; the mouth's shape is made by moving them.</summary>
        public const int LipPoints = 9;

        /// <summary>Concept pixels (capsule 200 px wide) to kit units (capsule 1 wide).</summary>
        public const float PixelToKit = 0.005f;

        /// <summary>The mouth a little wider than in the concept: our capsule's face is rounder and the noses bigger.</summary>
        public const float MouthScale = 1.25f;

        /// <summary>How deep a socket sits behind the surface, as a share of the eye's radius.</summary>
        public const float SocketDepth = 0.55f;

        /// <summary>Brows stand this far out of the surface: in front of hair (0.03), party cap (0.035) and the like.</summary>
        public const float BrowLift = 0.048f;

        const float CapsuleRadius = HumanMeshBuilder.Radius;
        const float CapsuleBottom = HumanMeshBuilder.BottomY;
        const float CapsuleTop = HumanMeshBuilder.TopY;
        const float LipRadius = 0.014f;

        /// <summary>
        /// The lids are a little bigger than the eye they close over (share of its radius). 1.10 since
        /// #3670 (was 1.08): with the lid's flat facets that left too little room over a googly pupil.
        /// </summary>
        public const float LidGrow = 1.10f;

        /// <summary>Segments around a lid and rings from its rim to its pole: its flat facets lie closer to the eye than LidGrow.</summary>
        public const int LidSegments = 14;
        public const int LidRings = 6;

        /// <summary>The pupil's size as a share of the eye's radius: round eyes, googly eyes.</summary>
        public const float RoundPupil = 0.42f;
        public const float GooglyPupil = 0.55f;

        /// <summary>How far the pupil's middle sits behind the eye's front (share of the pupil's radius), unless it has to sit deeper.</summary>
        public const float PupilSink = 0.15f;

        /// <summary>How far the pupil stands out of the eye's front (share of the pupil's radius).</summary>
        public const float PupilLift = 0.05f;

        /// <summary>Room (eye radii) between the pupil and the closed lid's flattest point.</summary>
        public const float LidClearance = 0.02f;

        /// <summary>
        /// Where the front of a pupil of <paramref name="pupil"/> (share of the eye's radius) ends, in
        /// eye radii from the eye's middle. #3670: the pupil used to stand out by 0.2 of its radius -
        /// 1.08 (round) and 1.11 (googly) eye radii against a closed lid of 1.08 that its flat facets
        /// brought down to about 1.04 - and showed through every blink.
        /// </summary>
        public static float PupilFront(float pupil)
        {
            return 1f + PupilLift * pupil;
        }

        /// <summary>
        /// Where the middle of the pupil sits (eye radii). A big pupil sits deeper: its flat rim lies at
        /// this depth, and for a googly pupil (0.55) the usual depth put the rim 1.07 eye radii out,
        /// through the closed lid as a ring (#3670).
        /// </summary>
        public static float PupilCentre(float pupil)
        {
            float limit = LidInside - LidClearance;
            return Mathf.Min(1f - PupilSink * pupil, Mathf.Sqrt(Mathf.Max(0f, limit * limit - pupil * pupil)));
        }

        /// <summary>Half the pupil's depth (eye radii): from its middle to its front.</summary>
        public static float PupilHalfDepth(float pupil)
        {
            return PupilFront(pupil) - PupilCentre(pupil);
        }

        /// <summary>
        /// The nearest a closed lid comes to the eye's middle, in eye radii: the middle of a facet, half
        /// a segment and half a ring away from its corners.
        /// </summary>
        public static float LidInside => LidGrow * Mathf.Cos(Mathf.PI / LidSegments) * Mathf.Cos(Mathf.PI / (4f * LidRings));

        /// <summary>The bones of one eye.</summary>
        public sealed class Eye
        {
            public Transform Socket;
            public Transform Ball;
            public Transform PupilPivot;
            public Transform Pupil;
            public Transform LidTop;
            public Transform LidBottom;

            /// <summary>Arc, Cross, Spiral, Stars - EyeShape 1..4.</summary>
            public readonly Transform[] Specials = new Transform[4];

            /// <summary>+1 the character's right eye, -1 the left one, 0 the cyclops' eye.</summary>
            public float Side;
        }

        /// <summary>The bones of the whole face and what CharacterFace needs to move them.</summary>
        public sealed class Bones
        {
            /// <summary>Every bone, in the order the mesh's bone weights count them.</summary>
            public readonly List<Transform> All = new();
            public readonly List<Eye> EyeList = new();
            public readonly List<Transform> Brows = new();
            public readonly List<float> BrowSides = new();
            public readonly List<Vector3> BrowHome = new();
            public readonly List<Quaternion> BrowRest = new();
            public Transform EyesRoot;
            public Transform Mouth;
            public readonly Transform[] Upper = new Transform[LipPoints];
            public readonly Transform[] Lower = new Transform[LipPoints];
            public Transform Teeth;
            public Transform Tongue;
            public float EyeRadius;

            /// <summary>Half the angle of the eye that shows out of the face (deg).</summary>
            public float VisibleAngle;

            /// <summary>The capsule's radius at the mouth: the lips follow its curve.</summary>
            public float MouthSurfaceRadius;
            public EyeStyle EyeStyle;
            public MouthStyle MouthStyle;

            // The effects (#3516 step 3): CharacterFace shows them by scale, so a face without them costs nothing.

            /// <summary>A drop of sweat at the temple; slides down while it shows.</summary>
            public Transform Sweat;

            /// <summary>A tear under each eye; they run down the cheeks.</summary>
            public readonly List<Transform> Tears = new();

            /// <summary>Pink cheeks (Blush) and red ones (Flush, anger), one per side.</summary>
            public readonly List<Transform> Blush = new();
            public readonly List<Transform> Flush = new();

            /// <summary>The ears (none under a hat that covers them): they fold down in fear, a red copy shows in anger.</summary>
            public readonly List<Transform> Ears = new();
            public readonly List<Transform> RedEars = new();
            public readonly List<float> EarSides = new();
            public readonly List<Quaternion> EarRest = new();

            /// <summary>Gloom lines on the forehead and the anger vein at the temple.</summary>
            public Transform Gloom;
            public Transform Vein;

            /// <summary>Steam puffing up from the head (anger).</summary>
            public Transform Steam;

            /// <summary>Stars circling over the head (knocked out, dizzy) and sparkles beside it (happy).</summary>
            public Transform Halo;
            public Transform Sparkle;

            /// <summary>Big signs over the head, readable on the CCTV monitor: !, ? and ...</summary>
            public Transform Symbol;
            public Transform Exclaim;
            public Transform Question;
            public Transform Dots;
        }

        /// <summary>
        /// The height of the face's eyes (capsule space, before the leg lift): the middle of
        /// the kit eye part the look took them from. Glasses sit here too (#3517).
        /// </summary>
        public static float EyeHeight(HumanLook look)
        {
            float eyeY = (look.EyesBottom + look.EyesTop) * 0.5f;
            return eyeY > 0f ? eyeY : 1.54f;
        }

        /// <summary>The radius of an eye of <paramref name="style"/> (capsule space) - the generator keeps them clear of hats and noses with it (#3656).</summary>
        public static float EyeRadius(EyeStyle style)
        {
            return style switch
            {
                EyeStyle.Button => 0.05f,
                EyeStyle.Googly => 0.085f,
                EyeStyle.Cyclops => 0.1f,
                _ => 0.068f,
            };
        }

        /// <summary>How far the eyes of <paramref name="style"/> sit to either side of the middle of the face (#3656).</summary>
        public static float EyeSpacing(EyeStyle style)
        {
            return style switch
            {
                EyeStyle.Button => 0.15f,
                EyeStyle.Googly => 0.17f,
                EyeStyle.Cyclops => 0f,
                _ => 0.155f,
            };
        }

        /// <summary>The height of the mouth (capsule space, before the leg lift): in the lower part of where the kit's mouth was.</summary>
        public static float MouthHeight(HumanLook look)
        {
            return look.MouthBottom > 0f ? look.MouthBottom + 0.035f : 1.1f;
        }

        /// <summary>The capsule's distance from its axis at height <paramref name="y"/> (capsule space).</summary>
        public static float SurfaceRadius(float y)
        {
            float d = y > CapsuleTop ? y - CapsuleTop : y < CapsuleBottom ? CapsuleBottom - y : 0f;
            return Mathf.Sqrt(Mathf.Max(0f, CapsuleRadius * CapsuleRadius - d * d));
        }

        /// <summary>The point on the capsule in front at (<paramref name="x"/>, <paramref name="y"/>) (capsule space) and its normal.</summary>
        public static Vector3 OnSurface(float x, float y, out Vector3 normal)
        {
            float r = SurfaceRadius(y);
            float z = Mathf.Sqrt(Mathf.Max(0f, r * r - x * x));
            float dy = y > CapsuleTop ? y - CapsuleTop : y < CapsuleBottom ? y - CapsuleBottom : 0f;
            normal = new Vector3(x, dy, z).normalized;
            return new Vector3(x, y, z);
        }

        /// <summary>
        /// Builds the face of <paramref name="look"/> on <paramref name="head"/> (in the bind
        /// pose, below <paramref name="visual"/>) and returns its bones; the geometry goes into
        /// <paramref name="mesh"/> with bone indices from 0 (into Bones.All).
        /// </summary>
        public static Bones Build(HumanLook look, Transform head, Transform visual, FaceMesh mesh)
        {
            return Build(look, head, visual, mesh, false);
        }

        /// <summary>As above, with ears on bones of their own if <paramref name="ears"/>.</summary>
        public static Bones Build(HumanLook look, Transform head, Transform visual, FaceMesh mesh, bool ears)
        {
            var bones = new Bones { EyeStyle = look.Eyes, MouthStyle = look.Mouth };
            float lift = look.LegLift;
            float eyeY = EyeHeight(look);

            Vector2 ink = CapsulePalette.Gray(0.06f);
            Vector2 white = CapsulePalette.Gray(0.98f);
            Vector2 skin = look.Skin.ToUv();
            Vector2 hair = look.Hair == HairStyle.Bald ? look.Skin.Shifted(-0.35f).ToUv() : look.HairColor.ToUv();

            // Eyes.
            float[] sides;
            float radius = EyeRadius(look.Eyes);
            switch (look.Eyes)
            {
                case EyeStyle.Cyclops: sides = new[] { 0f }; break;
                default: sides = new[] { -1f, 1f }; break;
            }

            float spacing = EyeSpacing(look.Eyes);

            bones.EyeRadius = radius;
            bones.VisibleAngle = Mathf.Acos(SocketDepth) * Mathf.Rad2Deg;
            bones.EyesRoot = NewBone(null, "Eyes", head, OnSurface(0f, eyeY, out Vector3 eyesNormal) + Vector3.up * lift,
                Quaternion.LookRotation(eyesNormal, Vector3.up), visual);
            float pupil = look.Eyes == EyeStyle.Googly ? GooglyPupil : RoundPupil;
            foreach (float side in sides)
            {
                Vector3 surface = OnSurface(side * spacing, eyeY, out Vector3 normal) + Vector3.up * lift;
                var eye = new Eye { Side = side };
                Quaternion facing = Quaternion.LookRotation(normal, Vector3.up);
                eye.Socket = NewBone(bones, side < 0f ? "Eye L" : side > 0f ? "Eye R" : "Eye", bones.EyesRoot, surface - normal * (radius * SocketDepth), facing, visual);
                eye.Ball = NewBone(bones, "Ball", eye.Socket, Vector3.zero, Quaternion.identity);
                eye.PupilPivot = NewBone(bones, "Pupil Pivot", eye.Ball, Vector3.zero, Quaternion.identity);
                eye.Pupil = NewBone(bones, "Pupil", eye.PupilPivot, new Vector3(0f, 0f, radius), Quaternion.identity);
                eye.LidTop = NewBone(bones, "Lid Top", eye.Ball, Vector3.zero, Quaternion.identity);
                eye.LidBottom = NewBone(bones, "Lid Bottom", eye.Ball, Vector3.zero, Quaternion.identity);

                bool button = look.Eyes == EyeStyle.Button;
                mesh.AddEllipsoid(Index(bones, eye.Ball), eye.Ball, Vector3.zero, Vector3.one * radius, button ? ink : white, 14, 10);
                if (!button)
                {
                    float rp = radius * pupil;
                    // The pupil bone sits on the eye's front (z = radius); the shape stays inside the closed lid (#3670).
                    mesh.AddEllipsoid(Index(bones, eye.Pupil), eye.Pupil, new Vector3(0f, 0f, (PupilCentre(pupil) - 1f) * radius),
                        new Vector3(rp, rp, PupilHalfDepth(pupil) * radius), ink, 12, 6);
                }

                mesh.AddHemisphere(Index(bones, eye.LidTop), eye.LidTop, radius * LidGrow, true, skin, LidSegments, LidRings);
                mesh.AddHemisphere(Index(bones, eye.LidBottom), eye.LidBottom, radius * LidGrow, false, skin, LidSegments, LidRings);

                // The special eyes lie on the face where the eye would show.
                Vector3 front = new Vector3(0f, 0f, radius * SocketDepth + 0.004f);
                for (int s = 0; s < eye.Specials.Length; s++)
                {
                    EyeShape shape = (EyeShape)(s + 1);
                    eye.Specials[s] = NewBone(bones, shape.ToString(), eye.Socket, front, Quaternion.identity);
                    int bone = Index(bones, eye.Specials[s]);
                    switch (shape)
                    {
                        case EyeShape.Arc:
                            mesh.AddArc(bone, eye.Specials[s], new Vector3(0f, -radius * 0.3f, 0f), radius * 0.7f, 25f, 155f, 0.014f, ink);
                            break;
                        case EyeShape.Cross:
                            mesh.AddBar(bone, eye.Specials[s], 45f, radius * 1.5f, 0.022f, ink);
                            mesh.AddBar(bone, eye.Specials[s], -45f, radius * 1.5f, 0.022f, ink);
                            break;
                        case EyeShape.Spiral:
                            mesh.AddSpiral(bone, eye.Specials[s], radius * 0.85f, 2.2f, 0.01f, ink);
                            break;
                        case EyeShape.Stars:
                            mesh.AddStar(bone, eye.Specials[s], radius * 0.95f, 0.012f, CapsulePalette.Hue(0.14f, 0.55f));
                            break;
                    }
                }

                bones.EyeList.Add(eye);
            }

            // Brows: above the eyes, in front of hair and hat.
            float browY = eyeY + radius + 0.04f;
            float browLength = look.Brows == BrowStyle.Bushy ? 0.15f : look.Brows == BrowStyle.Thin ? 0.13f : 0.14f;
            float browThickness = look.Brows == BrowStyle.Bushy ? 0.048f : look.Brows == BrowStyle.Thin ? 0.02f : 0.034f;
            foreach (float side in sides)
            {
                float length = side == 0f ? browLength * 1.5f : browLength;
                Vector3 surface = OnSurface(side * spacing, browY, out Vector3 normal) + Vector3.up * lift;
                Quaternion facing = Quaternion.LookRotation(normal, Vector3.up);
                Transform brow = NewBone(bones, side < 0f ? "Brow L" : side > 0f ? "Brow R" : "Brow", head, surface + normal * BrowLift, facing, visual);
                int bone = Index(bones, brow);
                if (look.Brows == BrowStyle.Bushy)
                {
                    for (int i = -1; i <= 1; i++)
                    {
                        mesh.AddEllipsoid(bone, brow, new Vector3(i * length * 0.3f, i == 0 ? 0.006f : 0f, 0f),
                            new Vector3(length * 0.26f, browThickness * 0.5f, 0.014f), hair, 10, 6);
                    }
                }
                else
                {
                    mesh.AddEllipsoid(bone, brow, Vector3.zero, new Vector3(length * 0.5f, browThickness * 0.5f, 0.012f), hair, 12, 6);
                }

                bones.Brows.Add(brow);
                bones.BrowSides.Add(side);
                bones.BrowHome.Add(brow.localPosition);
                bones.BrowRest.Add(brow.localRotation);
            }

            // Mouth: two lips of LipPoints each, the dark inside between them, teeth and tongue.
            // In the lower part of where the kit's mouth was: below the nose, which can be big.
            float mouthY = MouthHeight(look);

            Vector3 mouthSurface = OnSurface(0f, mouthY, out Vector3 mouthNormal) + Vector3.up * lift;
            bones.MouthSurfaceRadius = SurfaceRadius(mouthY);
            bones.Mouth = NewBone(null, "Mouth", head, mouthSurface, Quaternion.LookRotation(mouthNormal, Vector3.up), visual);
            // Dark lips, like the ink lines of the concept: the mouth has to read from afar.
            Vector2 lip = CapsulePalette.Gray(0.1f);
            Vector2 inside = CapsulePalette.Hue(0.98f, 0.18f);
            float halfWidth = 15f * PixelToKit * MouthScale;
            for (int i = 0; i < LipPoints; i++)
            {
                float x = Mathf.Lerp(-halfWidth, halfWidth, i / (float)(LipPoints - 1));
                bones.Upper[i] = NewBone(bones, $"Upper Lip {i}", bones.Mouth, new Vector3(x, 0f, 0f), Quaternion.identity);
                // Built open, so the inside between the lips has an area (CharacterFace closes it).
                float open = 0.03f * Mathf.Sin(i / (float)(LipPoints - 1) * Mathf.PI) + 0.002f;
                bones.Lower[i] = NewBone(bones, $"Lower Lip {i}", bones.Mouth, new Vector3(x, -open, 0f), Quaternion.identity);
            }

            mesh.AddLip(bones, bones.Upper, LipRadius, lip);
            mesh.AddLip(bones, bones.Lower, LipRadius, lip);
            mesh.AddMouthInside(bones, bones.Upper, bones.Lower, 0f, inside);

            bones.Teeth = NewBone(bones, "Teeth", bones.Mouth, Vector3.zero, Quaternion.identity);
            int teeth = Index(bones, bones.Teeth);
            if (look.Mouth == MouthStyle.Gap)
            {
                mesh.AddBox(teeth, bones.Teeth, new Vector3(-0.29f, -0.5f, 0.003f), new Vector3(0.42f, 1f, 0.002f), white);
                mesh.AddBox(teeth, bones.Teeth, new Vector3(0.29f, -0.5f, 0.003f), new Vector3(0.42f, 1f, 0.002f), white);
            }
            else
            {
                mesh.AddBox(teeth, bones.Teeth, new Vector3(0f, -0.5f, 0.003f), new Vector3(1f, 1f, 0.002f), white);
            }

            if (look.Mouth == MouthStyle.BuckTeeth)
            {
                // Always out, over the lower lip.
                Transform buck = NewBone(bones, "Buck Teeth", bones.Upper[LipPoints / 2], Vector3.zero, Quaternion.identity);
                int b = Index(bones, buck);
                mesh.AddBox(b, buck, new Vector3(-0.017f, -0.018f, 0.006f), new Vector3(0.03f, 0.034f, 0.006f), white);
                mesh.AddBox(b, buck, new Vector3(0.017f, -0.018f, 0.006f), new Vector3(0.03f, 0.034f, 0.006f), white);
            }

            bones.Tongue = NewBone(bones, "Tongue", bones.Mouth, Vector3.zero, Quaternion.identity);
            mesh.AddEllipsoid(Index(bones, bones.Tongue), bones.Tongue, Vector3.zero, new Vector3(0.5f, 0.5f, 0.2f), CapsulePalette.Hue(0.97f, 0.66f), 12, 8);

            if (ears && look.Ears)
            {
                BuildEars(bones, look, head, visual, mesh);
            }

            BuildEffects(bones, look, head, visual, mesh, eyeY, spacing, radius, browY, sides);
            return bones;
        }

        /// <summary>
        /// The ears: flat half discs at the sides at about eye height, each on its own bone, with
        /// a slightly bigger red copy (hidden) that shows in anger.
        /// </summary>
        static void BuildEars(Bones bones, HumanLook look, Transform head, Transform visual, FaceMesh mesh)
        {
            // As the kit-sized sphere (radius 0.5) the ears used to be, scaled.
            var radii = new Vector3(look.EarSize * 0.5f, look.EarSize * 0.9f, look.EarSize * 0.7f);
            float x = SurfaceRadius(look.EarY);
            foreach (float side in new[] { -1f, 1f })
            {
                Vector3 position = new Vector3(side * x, look.EarY + look.LegLift, 0.02f);
                Transform ear = NewBone(bones, side < 0f ? "Ear L" : "Ear R", head, position, Quaternion.identity, visual);
                mesh.AddEllipsoid(Index(bones, ear), ear, Vector3.zero, radii, look.Skin.ToUv(), 10, 7);
                Transform red = NewBone(bones, "Red", ear, Vector3.zero, Quaternion.identity);
                mesh.AddEllipsoid(Index(bones, red), red, Vector3.zero, radii * 1.12f, AngerRed, 8, 5);
                bones.Ears.Add(ear);
                bones.RedEars.Add(red);
                bones.EarSides.Add(side);
                bones.EarRest.Add(ear.localRotation);
            }
        }

        /// <summary>Red of anger: flushed cheeks, red ears, the vein.</summary>
        static readonly Vector2 AngerRed = CapsulePalette.Hue(0f, 0.5f);

        /// <summary>
        /// The effects round the face (concept: fx), built at full size (the bind pose) and
        /// hidden by CharacterFace (scale 0) until it shows them: sweat, tears, blush and flush, gloom lines, the anger vein, steam,
        /// circling stars, sparkles and the big signs over the head.
        /// </summary>
        static void BuildEffects(Bones bones, HumanLook look, Transform head, Transform visual, FaceMesh mesh,
            float eyeY, float spacing, float eyeRadius, float browY, float[] sides)
        {
            float lift = look.LegLift;
            Vector2 water = CapsulePalette.Hue(0.55f, 0.72f);
            Vector2 pink = CapsulePalette.Hue(0.95f, 0.72f);
            Vector2 yellow = CapsulePalette.Hue(0.14f, 0.55f);
            Vector2 white = CapsulePalette.Gray(0.98f);
            Vector2 gloom = CapsulePalette.Hue(0.66f, 0.3f);

            // Sweat at the right temple, out in front of the hair.
            Vector3 temple = OnSurface(0.33f, eyeY + 0.1f, out Vector3 templeNormal) + Vector3.up * lift;
            bones.Sweat = NewBone(bones, "Sweat", head, temple + templeNormal * 0.04f, Quaternion.LookRotation(templeNormal, Vector3.up), visual);
            mesh.AddEllipsoid(Index(bones, bones.Sweat), bones.Sweat, Vector3.zero, new Vector3(0.032f, 0.048f, 0.022f), water, 8, 5);

            // Tears under the eyes, blush and flush on the cheeks.
            float cheekY = eyeY - eyeRadius - 0.07f;
            foreach (float side in sides)
            {
                float x = side * spacing;
                Vector3 under = OnSurface(x, eyeY - eyeRadius - 0.015f, out Vector3 underNormal) + Vector3.up * lift;
                Transform tear = NewBone(bones, "Tear", head, under + underNormal * 0.02f, Quaternion.LookRotation(underNormal, Vector3.up), visual);
                mesh.AddEllipsoid(Index(bones, tear), tear, Vector3.zero, new Vector3(0.024f, 0.036f, 0.016f), water, 8, 5);
                bones.Tears.Add(tear);
            }

            foreach (float side in new[] { -1f, 1f })
            {
                float x = side * (sides.Length == 1 ? 0.2f : spacing + 0.06f);
                Vector3 cheek = OnSurface(x, cheekY, out Vector3 cheekNormal) + Vector3.up * lift;
                Quaternion facing = Quaternion.LookRotation(cheekNormal, Vector3.up);
                Transform blush = NewBone(bones, "Blush", head, cheek + cheekNormal * 0.012f, facing, visual);
                mesh.AddEllipsoid(Index(bones, blush), blush, Vector3.zero, new Vector3(0.06f, 0.035f, 0.01f), pink, 8, 3);
                bones.Blush.Add(blush);
                Transform flush = NewBone(bones, "Flush", head, cheek + cheekNormal * 0.014f, facing, visual);
                mesh.AddEllipsoid(Index(bones, flush), flush, Vector3.zero, new Vector3(0.09f, 0.05f, 0.01f), AngerRed, 8, 3);
                bones.Flush.Add(flush);
            }

            // Gloom lines on the forehead, in front of hair and hat like the brows.
            Vector3 forehead = OnSurface(0f, browY + 0.15f, out Vector3 foreheadNormal) + Vector3.up * lift;
            bones.Gloom = NewBone(bones, "Gloom", head, forehead + foreheadNormal * BrowLift, Quaternion.LookRotation(foreheadNormal, Vector3.up), visual);
            for (int i = -1; i <= 1; i++)
            {
                mesh.AddTube(Index(bones, bones.Gloom), bones.Gloom,
                    new List<Vector3> { new(i * 0.09f, 0.07f, 0f), new(i * 0.09f, -0.07f, 0f) }, 0.011f, gloom);
            }

            // The anger vein: four red hooks at the left temple.
            Vector3 vein = OnSurface(-0.3f, eyeY + 0.14f, out Vector3 veinNormal) + Vector3.up * lift;
            bones.Vein = NewBone(bones, "Vein", head, vein + veinNormal * BrowLift, Quaternion.LookRotation(veinNormal, Vector3.up), visual);
            for (int corner = 0; corner < 4; corner++)
            {
                // Each corner a short bent stroke (three points), bulging away from the middle.
                float angle = (45f + corner * 90f) * Mathf.Deg2Rad;
                var out1 = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
                var across = new Vector3(-out1.y, out1.x, 0f);
                mesh.AddTube(Index(bones, bones.Vein), bones.Vein,
                    new List<Vector3> { out1 * 0.035f + across * 0.03f, out1 * 0.05f, out1 * 0.035f - across * 0.03f }, 0.011f, AngerRed);
            }

            // Over the head (the capsule's top at TopY + Radius): steam, circling stars, sparkles, signs.
            float top = CapsuleTop + CapsuleRadius + lift;
            bones.Steam = NewBone(bones, "Steam", head, new Vector3(0f, top - 0.05f, 0f), Quaternion.identity, visual);
            mesh.AddEllipsoid(Index(bones, bones.Steam), bones.Steam, new Vector3(-0.32f, 0f, 0f), Vector3.one * 0.07f, white, 8, 4);
            mesh.AddEllipsoid(Index(bones, bones.Steam), bones.Steam, new Vector3(0.32f, 0.06f, 0f), Vector3.one * 0.06f, white, 8, 4);

            bones.Halo = NewBone(bones, "Halo", head, new Vector3(0f, top + 0.08f, 0f), Quaternion.identity, visual);
            for (int i = 0; i < 3; i++)
            {
                float a = i * 120f;
                Transform star = NewBone(bones, "Star", bones.Halo, Quaternion.Euler(0f, a, 0f) * new Vector3(0f, 0f, 0.42f), Quaternion.Euler(0f, a, 0f));
                mesh.AddStarBothSides(Index(bones, star), star, Vector3.zero, 0.085f, 0.012f, yellow);
            }

            bones.Sparkle = NewBone(bones, "Sparkle", head, new Vector3(0f, top - 0.15f, 0.1f), Quaternion.identity, visual);
            mesh.AddStarBothSides(Index(bones, bones.Sparkle), bones.Sparkle, new Vector3(-0.5f, 0.05f, 0f), 0.07f, 0.01f, yellow);
            mesh.AddStarBothSides(Index(bones, bones.Sparkle), bones.Sparkle, new Vector3(0.52f, -0.12f, 0f), 0.05f, 0.01f, yellow);

            // The signs: big and thick, beside the hat, readable from afar.
            bones.Symbol = NewBone(bones, "Symbol", head, new Vector3(0.42f, top + 0.2f, 0.12f), Quaternion.identity, visual);
            const float Stroke = 0.034f;
            bones.Exclaim = NewBone(bones, "Exclaim", bones.Symbol, Vector3.zero, Quaternion.identity);
            int exclaim = Index(bones, bones.Exclaim);
            mesh.AddTube(exclaim, bones.Exclaim, new List<Vector3> { new(0f, 0.2f, 0f), new(0f, -0.03f, 0f) }, Stroke * 1.2f, AngerRed);
            mesh.AddEllipsoid(exclaim, bones.Exclaim, new Vector3(0f, -0.12f, 0f), Vector3.one * Stroke * 1.3f, AngerRed, 8, 5);

            bones.Question = NewBone(bones, "Question", bones.Symbol, Vector3.zero, Quaternion.identity);
            int question = Index(bones, bones.Question);
            mesh.AddArc(question, bones.Question, new Vector3(0f, 0.12f, 0f), 0.08f, 160f, -80f, Stroke, yellow);
            mesh.AddTube(question, bones.Question, new List<Vector3> { new(0.014f, 0.04f, 0f), new(0f, -0.03f, 0f) }, Stroke, yellow);
            mesh.AddEllipsoid(question, bones.Question, new Vector3(0f, -0.12f, 0f), Vector3.one * Stroke * 1.2f, yellow, 8, 5);

            bones.Dots = NewBone(bones, "Dots", bones.Symbol, Vector3.zero, Quaternion.identity);
            for (int i = -1; i <= 1; i++)
            {
                mesh.AddEllipsoid(Index(bones, bones.Dots), bones.Dots, new Vector3(i * 0.1f, -0.1f, 0f), Vector3.one * Stroke * 1.1f, white, 6, 4);
            }
        }


        static int Index(Bones bones, Transform bone) => bones.All.IndexOf(bone);

        /// <summary>A bone under <paramref name="parent"/> at a position and rotation in the space of <paramref name="visual"/>.</summary>
        static Transform NewBone(Bones bones, string name, Transform parent, Vector3 visualPosition, Quaternion visualRotation, Transform visual)
        {
            var bone = new GameObject(name) { layer = parent.gameObject.layer }.transform;
            bone.SetParent(parent, false);
            bone.position = visual.TransformPoint(visualPosition);
            bone.rotation = visual.rotation * visualRotation;
            bones?.All.Add(bone);
            return bone;
        }

        /// <summary>A bone under <paramref name="parent"/> in its local space.</summary>
        static Transform NewBone(Bones bones, string name, Transform parent, Vector3 localPosition, Quaternion localRotation)
        {
            var bone = new GameObject(name) { layer = parent.gameObject.layer }.transform;
            bone.SetParent(parent, false);
            bone.localPosition = localPosition;
            bone.localRotation = localRotation;
            bones.All.Add(bone);
            return bone;
        }
    }
}
