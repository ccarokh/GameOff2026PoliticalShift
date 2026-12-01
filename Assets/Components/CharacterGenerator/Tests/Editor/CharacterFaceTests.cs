using System;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace PoliticalShift.Characters.Tests
{
    /// <summary>
    /// The procedural face of the human look (#3516): built into the body's one skinned mesh
    /// on bones of its own, every eye style plays every expression, special eyes swap in,
    /// lids close and open, brows stay in front of the hair.
    /// </summary>
    public class CharacterFaceTests
    {
        private const string CatalogPath = "Assets/Components/CharacterGenerator/Data/VoterPartCatalog.asset";

        [Test]
        public void HumanLook_GetsAFace_InTheBodysOneRenderer()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<CharacterPartCatalog>(CatalogPath);
            GameObject go = Build(catalog, 21, out CharacterAppearance appearance);
            try
            {
                Assert.IsNotNull(appearance.Face);
                SkinnedMeshRenderer[] renderers = go.GetComponentsInChildren<SkinnedMeshRenderer>();
                Assert.AreEqual(1, renderers.Length, "body and face in one skinned mesh");
                Assert.AreEqual(HumanRig.BoneCount + appearance.Face.Bones.All.Count, renderers[0].bones.Length);
                Assert.AreEqual(renderers[0].bones.Length, renderers[0].sharedMesh.bindposes.Length);

                Transform head = appearance.Bones[HumanRig.Head];
                Assert.IsNotNull(head.Find("Eyes"), "the face's eyes on the head (DressingMirror, tests look for them)");
                Assert.IsNotNull(head.Find("Mouth"));
                foreach (Transform child in go.GetComponentsInChildren<Transform>())
                {
                    Assert.IsFalse(child.name.StartsWith("Eyes_") || child.name.StartsWith("Mouth_Laugh"), $"kit face part left: {child.name}");
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void EveryEyeStyle_PlaysEveryExpression()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<CharacterPartCatalog>(CatalogPath);
            ExpressionPreset preset = ScriptableObject.CreateInstance<ExpressionPreset>();
            var seen = new bool[Enum.GetValues(typeof(EyeStyle)).Length];
            try
            {
                for (int seed = 1; seed < 400 && Array.IndexOf(seen, false) >= 0; seed++)
                {
                    CharacterGenome genome = CharacterGenome.Generate(catalog, seed);
                    if (seen[(int)genome.Human.Eyes])
                    {
                        continue;
                    }

                    seen[(int)genome.Human.Eyes] = true;
                    GameObject go = Build(catalog, seed, out CharacterAppearance appearance);
                    try
                    {
                        CharacterFace face = appearance.Face;
                        Assert.AreEqual(genome.Human.Eyes == EyeStyle.Cyclops ? 1 : 2, face.Bones.EyeList.Count, genome.Human.Eyes.ToString());
                        foreach (Expression expression in Enum.GetValues(typeof(Expression)))
                        {
                            ExpressionDefaults.Apply(preset, expression);
                            face.Show(preset.Face, preset.Eyes, true);
                            InvokeUpdate(face);
                            Assert.AreEqual(preset.Eyes, face.Eyes);
                            foreach (FaceRig.Eye eye in face.Bones.EyeList)
                            {
                                bool special = preset.Eyes != EyeShape.Normal;
                                Assert.AreEqual(special, eye.Ball.localScale == Vector3.zero, $"{genome.Human.Eyes} {expression}");
                            }
                        }
                    }
                    finally
                    {
                        UnityEngine.Object.DestroyImmediate(go);
                    }
                }

                Assert.That(seen, Is.All.True, "every eye style turned up");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(preset);
            }
        }

        [Test]
        public void Attack_LowersTheInnerBrows_AndShowsTeeth()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<CharacterPartCatalog>(CatalogPath);
            GameObject go = Build(catalog, 33, out CharacterAppearance appearance);
            ExpressionPreset preset = ScriptableObject.CreateInstance<ExpressionPreset>();
            try
            {
                CharacterFace face = appearance.Face;
                ExpressionDefaults.Apply(preset, Expression.Attack);
                face.Show(preset.Face, preset.Eyes, true);
                InvokeUpdate(face);
                FaceRig.Bones bones = face.Bones;
                for (int i = 0; i < bones.Brows.Count; i++)
                {
                    float side = bones.BrowSides[i];
                    if (side == 0f)
                    {
                        continue;
                    }

                    // The brow's inner end (towards the nose, -side) lies lower than its outer end.
                    Transform brow = bones.Brows[i];
                    Vector3 inner = brow.TransformPoint(Vector3.right * -side * 0.05f);
                    Vector3 outer = brow.TransformPoint(Vector3.right * side * 0.05f);
                    Assert.Less(inner.y, outer.y, $"brow {side}");
                }

                Assert.AreNotEqual(Vector3.zero, bones.Teeth.localScale, "teeth bared");
                Vector3 upper = bones.Upper[FaceRig.LipPoints / 2].localPosition;
                Vector3 lower = bones.Lower[FaceRig.LipPoints / 2].localPosition;
                Assert.Greater(upper.y - lower.y, 0.005f, "mouth open");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(preset);
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void Lids_OpenAboveTheEye_ShutBelowIt()
        {
            const float visible = 56f;
            Assert.Greater(CharacterFace.LidEdge(0f, visible), visible, "open: the edge above what shows");
            Assert.Less(CharacterFace.LidEdge(1f, visible), -visible, "shut: below it");
            Assert.AreEqual(0f, CharacterFace.LidEdge(0.5f, visible), 1e-4f, "half: across the middle");
            Assert.AreEqual(0f, CharacterFace.BlinkClosure(0f));
            Assert.AreEqual(1f, CharacterFace.BlinkClosure(CharacterFace.BlinkSeconds * 0.5f), 1e-4f);
            Assert.AreEqual(0f, CharacterFace.BlinkClosure(CharacterFace.BlinkSeconds));
        }

        [Test]
        public void Brows_StandInFrontOfTheHair()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<CharacterPartCatalog>(CatalogPath);
            GameObject go = Build(catalog, 8, out CharacterAppearance appearance);
            try
            {
                Transform visual = appearance.Bones[HumanRig.Hips].parent;
                float lift = appearance.Genome.Human.LegLift;
                foreach (Transform brow in appearance.Face.Bones.Brows)
                {
                    Vector3 local = visual.InverseTransformPoint(brow.position) - Vector3.up * lift;
                    float fromAxis = new Vector2(local.x, local.z).magnitude;
                    float dy = Mathf.Max(0f, local.y - HumanMeshBuilder.TopY);
                    float distance = Mathf.Sqrt(fromAxis * fromAxis + dy * dy);
                    Assert.Greater(distance, HumanMeshBuilder.Radius + 0.04f, "outside the hair cap (radius + 0.03)");
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void KitEyes_GiveTheirStyle()
        {
            Assert.AreEqual(EyeStyle.Cyclops, CharacterGenome.FaceEyeStyle("Eyes_One_Eyed_01", EyeStyle.Round));
            Assert.AreEqual(EyeStyle.Googly, CharacterGenome.FaceEyeStyle("Eyes_Woble_01", EyeStyle.Button));
            Assert.AreEqual(EyeStyle.Button, CharacterGenome.FaceEyeStyle("Eyes_Basic_Male_01", EyeStyle.Button));
            Assert.AreEqual(EyeStyle.Round, CharacterGenome.FaceEyeStyle("Eyes_Basic_Male_01", EyeStyle.Cyclops));
        }

        [Test]
        public void Effects_HideUntilAnExpressionShowsThem()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<CharacterPartCatalog>(CatalogPath);
            GameObject go = Build(catalog, 17, out CharacterAppearance appearance);
            ExpressionPreset preset = ScriptableObject.CreateInstance<ExpressionPreset>();
            try
            {
                CharacterFace face = appearance.Face;
                FaceRig.Bones b = face.Bones;
                Transform[] effects = { b.Sweat, b.Gloom, b.Vein, b.Steam, b.Halo, b.Sparkle, b.Exclaim, b.Question, b.Dots };
                foreach (Transform effect in effects)
                {
                    Assert.AreEqual(Vector3.zero, effect.localScale, $"{effect.name} hidden on a neutral face");
                }

                foreach (Transform t in b.Tears) Assert.AreEqual(Vector3.zero, t.localScale);
                foreach (Transform t in b.Blush) Assert.AreEqual(Vector3.zero, t.localScale);
                foreach (Transform t in b.Flush) Assert.AreEqual(Vector3.zero, t.localScale);
                Assert.IsFalse(CharacterFace.Moves(FaceEffects.None, FaceParams.Neutral, true), "a still face costs nothing");

                (Expression expression, Func<FaceRig.Bones, Transform> shows)[] cases =
                {
                    (Expression.Attack, x => x.Vein), (Expression.Attack, x => x.Flush[0]), (Expression.Happy, x => x.Blush[0]),
                    (Expression.Scared, x => x.Gloom), (Expression.Dizzy, x => x.Halo), (Expression.KnockedOut, x => x.Halo),
                    (Expression.Surprised, x => x.Exclaim), (Expression.Confused, x => x.Question), (Expression.Suspicious, x => x.Dots),
                    (Expression.Happy, x => x.Sparkle),
                };
                foreach ((Expression expression, Func<FaceRig.Bones, Transform> shows) in cases)
                {
                    ExpressionDefaults.Apply(preset, expression);
                    face.Show(preset.Face, preset.Eyes, preset.Effects, true);
                    InvokeUpdate(face);
                    Assert.AreNotEqual(Vector3.zero, shows(b).localScale, $"{expression}: {shows(b).name}");
                    Assert.IsTrue(CharacterFace.Moves(preset.Effects, preset.Face, false), $"{expression}: its effects keep moving");
                }

                face.Show(FaceParams.Neutral, EyeShape.Normal, FaceEffects.None, true);
                InvokeUpdate(face);
                foreach (Transform effect in effects)
                {
                    Assert.AreEqual(Vector3.zero, effect.localScale, $"{effect.name} gone again");
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(preset);
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void Ears_FoldInFear_RedInAnger_Glasses_Slide_Moustache_Follows()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<CharacterPartCatalog>(CatalogPath);
            ExpressionPreset preset = ScriptableObject.CreateInstance<ExpressionPreset>();
            bool ears = false, glasses = false, moustache = false;
            try
            {
                for (int seed = 1; seed < 300 && !(ears && glasses && moustache); seed++)
                {
                    GameObject go = Build(catalog, seed, out CharacterAppearance appearance);
                    try
                    {
                        CharacterFace face = appearance.Face;
                        FaceRig.Bones b = face.Bones;
                        Transform visual = appearance.Bones[HumanRig.Hips].parent;
                        Vector3 glassesHome = face.Eyewear != null ? face.Eyewear.localPosition : Vector3.zero;
                        Vector3 moustacheHome = face.Moustache != null ? face.Moustache.localPosition : Vector3.zero;

                        ExpressionDefaults.Apply(preset, Expression.Scared);
                        face.Show(preset.Face, preset.Eyes, preset.Effects, true);
                        InvokeUpdate(face);
                        if (!ears && b.Ears.Count == 2)
                        {
                            ears = true;
                            for (int i = 0; i < 2; i++)
                            {
                                // Folded: the ear's top leans out to its side.
                                float outwards = Vector3.Dot(b.Ears[i].up, visual.right * b.EarSides[i]);
                                Assert.Greater(outwards, 0.3f, $"ear {b.EarSides[i]} folded down");
                            }
                        }

                        if (face.Eyewear != null)
                        {
                            glasses = true;
                            Assert.Less(face.Eyewear.localPosition.y, glassesHome.y - 0.05f, "glasses slid down in fear");
                        }

                        ExpressionDefaults.Apply(preset, Expression.Attack);
                        face.Show(preset.Face, preset.Eyes, preset.Effects, true);
                        InvokeUpdate(face);
                        foreach (Transform red in b.RedEars)
                        {
                            Assert.AreEqual(Vector3.one, red.localScale, "red ears in anger");
                        }

                        if (face.Moustache != null)
                        {
                            moustache = true;
                            ExpressionDefaults.Apply(preset, Expression.Surprised);
                            face.Show(preset.Face, preset.Eyes, preset.Effects, true);
                            InvokeUpdate(face);
                            Assert.Greater(face.Moustache.localPosition.y, moustacheHome.y + 0.002f, "the moustache goes up with the open upper lip");
                        }
                    }
                    finally
                    {
                        UnityEngine.Object.DestroyImmediate(go);
                    }
                }

                Assert.IsTrue(ears && glasses && moustache, $"found ears {ears}, glasses {glasses}, moustache {moustache}");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(preset);
            }
        }

        [Test]
        public void EyeEffects_Yawn_AndLookAround()
        {
            FaceParams neutral = FaceParams.Neutral;
            Assert.AreEqual(1f, CharacterFace.Animate(neutral, FaceEffects.Yawn, 0.75f).MouthOpen, 1e-3f, "mid-yawn");
            Assert.AreEqual(neutral.MouthOpen, CharacterFace.Animate(neutral, FaceEffects.Yawn, 3f).MouthOpen, 1e-5f, "between yawns");
            Assert.AreNotEqual(0f, CharacterFace.Animate(neutral, FaceEffects.ShiftyEyes, 0.5f).LookX);
            Assert.Less(CharacterFace.Animate(neutral, FaceEffects.EyeRoll, 0.45f).LookY, -0.5f, "rolling the eyes up");
            Assert.AreEqual(neutral, CharacterFace.Animate(neutral, FaceEffects.Sweat, 1f), "no eye movement for sweat");
        }

        [Test]
        public void Glasses_SitOnTheEyes_ForEveryEyeStyleAndPair()
        {
            // #3517: the glasses used to keep the height they were modelled at, the face's eyes
            // follow the kit eye part (cyclops 1.29 .. basic 1.54, jittered and scaled).
            var catalog = AssetDatabase.LoadAssetAtPath<CharacterPartCatalog>(CatalogPath);
            PartSlot eyewearSlot = catalog.GetSlot(CharacterSlot.Eyewear);
            var seen = new System.Collections.Generic.HashSet<string>();
            int checkedGlasses = 0;
            for (int seed = 1; seed < 4000 && checkedGlasses < 60; seed++)
            {
                CharacterGenome genome = CharacterGenome.Generate(catalog, seed);
                SlotChoice choice = genome[CharacterSlot.Eyewear];
                if (choice.IsEmpty)
                {
                    continue;
                }

                CharacterPart part = eyewearSlot.Parts[choice.Part];
                string pair = $"{part.Prefab.name} {genome.Human.Eyes}";
                if (seen.Contains(pair) && checkedGlasses >= 20)
                {
                    continue;
                }

                seen.Add(pair);
                checkedGlasses++;
                GameObject go = Build(catalog, seed, out CharacterAppearance appearance);
                try
                {
                    Transform visual = appearance.Bones[HumanRig.Hips].parent;
                    CharacterFace face = appearance.Face;
                    Assert.IsNotNull(face.Eyewear, $"seed {seed}: glasses handed to the face");
                    Vector3 glasses = visual.InverseTransformPoint(face.Eyewear.position);
                    Vector3 eyes = visual.InverseTransformPoint(face.Bones.EyesRoot.position);
                    Assert.AreEqual(eyes.y, glasses.y, 0.01f, $"seed {seed} {pair}: lenses at eye height");

                    // The lenses in front of the eyes, not inside the head.
                    float lensFront = glasses.z + (part.Bounds.max.z - part.Bounds.center.z) * choice.Scale;
                    float eyeFront = eyes.z + face.Bones.EyeRadius * (1f - FaceRig.SocketDepth);
                    Assert.Greater(lensFront, eyeFront, $"seed {seed} {pair}: the eyes behind the lenses");
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(go);
                }
            }

            Assert.GreaterOrEqual(seen.Count, 6, "several pairs and eye styles: " + string.Join(", ", seen));
        }

        [Test]
        public void GlassesSlideInAFright_AndComeBack()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<CharacterPartCatalog>(CatalogPath);
            ExpressionPreset preset = ScriptableObject.CreateInstance<ExpressionPreset>();
            int seed = 1;
            while (CharacterGenome.Generate(catalog, seed)[CharacterSlot.Eyewear].IsEmpty)
            {
                seed++;
            }

            GameObject go = Build(catalog, seed, out CharacterAppearance appearance);
            try
            {
                CharacterFace face = appearance.Face;
                Vector3 home = face.Eyewear.localPosition;
                foreach (Expression fright in new[] { Expression.Surprised, Expression.Scared })
                {
                    ExpressionDefaults.Apply(preset, fright);
                    face.Show(preset.Face, preset.Eyes, preset.Effects, true);
                    InvokeUpdate(face);
                    Assert.Less(face.Eyewear.localPosition.y, home.y - 0.05f, $"{fright}: slid down");

                    ExpressionDefaults.Apply(preset, Expression.Neutral);
                    face.Show(preset.Face, preset.Eyes, preset.Effects, true);
                    InvokeUpdate(face);
                    Assert.AreEqual(home, face.Eyewear.localPosition, $"{fright}: back where it was");
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(preset);
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        private static GameObject Build(CharacterPartCatalog catalog, int seed, out CharacterAppearance appearance)
        {
            var go = new GameObject("Face Probe");
            appearance = go.AddComponent<CharacterAppearance>();
            appearance.Initialize(catalog, seed);
            appearance.Generate(seed);
            return go;
        }

        private static void InvokeUpdate(CharacterFace face)
        {
            typeof(CharacterFace).GetMethod("Update", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(face, null);
        }

        [Test]
        public void Talking_TheMouthOpensAndShuts_WithTheVoice()
        {
            // While a voice speaks the mouth moves (#3589): never quite shut, open now and then, an open mouth stays open.
            float least = float.MaxValue, most = 0f;
            for (float t = 0f; t < 1f; t += 0.01f)
            {
                float open = CharacterFace.TalkOpen(t);
                least = Mathf.Min(least, open);
                most = Mathf.Max(most, open);
            }

            Assert.Greater(least, 0.1f);
            Assert.Greater(most, 0.7f);
            Assert.Greater(most - least, 0.5f, "it moves");

            FaceParams shut = FaceParams.Neutral;
            Assert.AreEqual(0.6f, CharacterFace.WithTalk(shut, 0.6f).MouthOpen, 1e-5f);
            Assert.AreEqual(shut.MouthOpen, CharacterFace.WithTalk(shut, 0f).MouthOpen, 1e-5f, "silent: the expression's mouth");
            FaceParams wide = FaceParams.Neutral;
            wide.MouthOpen = 1f;
            Assert.AreEqual(1f, CharacterFace.WithTalk(wide, 0.3f).MouthOpen, 1e-5f, "a wide open mouth stays wide open");
        }

        [TestCase(FaceRig.RoundPupil)]
        [TestCase(FaceRig.GooglyPupil)]
        public void Pupil_StaysInsideTheClosedLid(float pupil)
        {
            // #3670: the pupil showed through every blink - in the middle (front) and, on googly eyes, as a ring (rim).
            float lid = FaceRig.LidInside - 0.015f;
            Assert.Less(FaceRig.PupilFront(pupil), lid, "front");
            float centre = FaceRig.PupilCentre(pupil);
            Assert.Less(Mathf.Sqrt(pupil * pupil + centre * centre), lid, "rim");
        }

        [TestCase(FaceRig.RoundPupil)]
        [TestCase(FaceRig.GooglyPupil)]
        public void Pupil_StillLiesOnTheEye(float pupil)
        {
            // Not sunk into the eye: across the whole pupil, out to its rim, it is in front of the eyeball.
            float centre = FaceRig.PupilCentre(pupil), half = FaceRig.PupilHalfDepth(pupil);
            for (float u = 0f; u <= 1.0001f; u += 0.1f)
            {
                float x = u * pupil;
                float ball = Mathf.Sqrt(1f - x * x);
                float front = centre + half * Mathf.Sqrt(Mathf.Max(0f, 1f - u * u));
                Assert.Greater(front, ball, $"at {u:0.0} of its radius");
            }
        }

        [Test]
        public void RoundPupil_KeepsItsDepth()
        {
            // Only the googly pupil had to sink; the round one keeps the depth it always had.
            Assert.AreEqual(1f - FaceRig.PupilSink * FaceRig.RoundPupil, FaceRig.PupilCentre(FaceRig.RoundPupil), 1e-5f);
        }
    }
}
