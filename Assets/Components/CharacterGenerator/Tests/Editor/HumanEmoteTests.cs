using System;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace PoliticalShift.Characters.Tests
{
    /// <summary>
    /// The body and the hands of an expression (#3516 step 3, HumanEmote): every hand pose has
    /// goals the arm reaches, actions come first, the ragdoll stops it at once, the pose doesn't
    /// pile up where the animator writes nothing, and the arms really go where the pose says.
    /// </summary>
    public class HumanEmoteTests
    {
        [Test]
        public void HandFor_Fists_UpByTheChin_InFront()
        {
            var body = new HumanEmote.Landmarks
            {
                RightShoulder = new Vector3(0.4f, 1.2f, 0f),
                LeftShoulder = new Vector3(-0.4f, 1.2f, 0f),
                Chest = new Vector3(0f, 1.1f, 0.3f),
                Hips = new Vector3(0f, 0.6f, 0f),
                Eyes = new Vector3(0f, 1.7f, 0.45f),
                Reach = 0.7f,
            };
            for (float t = 0f; t < 1f; t += 0.1f)
            {
                Assert.IsTrue(HumanEmote.HandFor(HandPose.Fists, 1f, body, t, out Vector3 right, out _));
                Assert.IsTrue(HumanEmote.HandFor(HandPose.Fists, -1f, body, t, out Vector3 left, out _));
                Assert.Greater(right.y, body.RightShoulder.y + 0.1f, "above the shoulder, not in front of the chest");
                Assert.Greater(right.z, 0.3f, "in front of the body");
                Assert.Less(right.x, body.RightShoulder.x, "in towards the middle");
                Assert.Greater(right.x, left.x);
                Assert.LessOrEqual(Vector3.Distance(body.RightShoulder, right), body.Reach, "within reach");
            }
        }

        [Test]
        public void FadeSpeedFor_TheFistsGuard_SnapsUp()
        {
            Assert.AreEqual(HumanEmote.GuardFadeSpeed, HumanEmote.FadeSpeedFor(HandPose.Fists));
            Assert.Greater(HumanEmote.GuardFadeSpeed, HumanEmote.FadeSpeed);
            Assert.AreEqual(HumanEmote.FadeSpeed, HumanEmote.FadeSpeedFor(HandPose.Wave), "the other poses ease in as before");
            Assert.LessOrEqual(1f / HumanEmote.GuardFadeSpeed, 0.1f, "up within a tenth of a second");
        }

        private const string CatalogPath = "Assets/Components/CharacterGenerator/Data/VoterPartCatalog.asset";

        /// <summary>The radius of a mitten (HumanRig: a sphere scaled to 0.17).</summary>
        private const float MittenRadius = 0.085f;

        [Test]
        public void BeforeFace_InFrontOfTheBody_HighUp_WithinReach()
        {
            // Shoulders on the body and out at a costume's sides with its arms grown (HumanRig.CostumeArmGrowth), leaning back or not.
            foreach (var (x, reach) in new[] { (0.45f, 0.7f), (0.48f, 0.7f), (0.64f, 0.82f) })
            foreach (float z in new[] { -0.12f, 0f, 0.06f })
            foreach (float side in new[] { -1f, 1f })
            {
                var shoulder = new Vector3(side * x, 1.1f, z);
                Vector3 goal = HumanEmote.BeforeFace(side, shoulder, reach);
                string at = $"shoulder {shoulder}, reach {reach}";
                Assert.AreEqual(side * HumanEmote.FaceHandsApart, goal.x, 1e-5f, at);
                // Leaning back, the front of the body goes back with the shoulders.
                float back = Mathf.Min(0f, z);
                Assert.GreaterOrEqual(goal.z - back, HumanEmote.FaceHandsFront - 1e-5f, at);
                Assert.Greater(new Vector2(goal.x, goal.z - back).magnitude - HumanMeshBuilder.Radius, MittenRadius, $"{at}: the mitten all in front of the body");
                Assert.Greater(goal.y, shoulder.y + 0.35f, $"{at}: up by the face");
                Assert.LessOrEqual(Vector3.Distance(goal, shoulder), reach + HumanRig.MittenOffset + 1e-4f, $"{at}: within reach");
            }
        }

        /// <summary>
        /// How far the middle of <paramref name="mitten"/> (Visual space) stands out of the
        /// capsule of the body, measured in the bone its skin there follows - the head above the
        /// head bone, the chest above the chest bone, the spine below - in the T-pose.
        /// </summary>
        private static float Clearance(CharacterAppearance appearance, Transform visual, Vector3 mitten)
        {
            float lift = appearance.Genome.Human.LegLift;
            foreach (int rig in new[] { HumanRig.Head, HumanRig.Chest, HumanRig.Spine })
            {
                Transform bone = appearance.Bones[rig];
                Quaternion turned = Quaternion.Inverse(visual.rotation) * bone.rotation;
                Vector3 rest = appearance.TPose[rig] + Quaternion.Inverse(turned) * (mitten - visual.InverseTransformPoint(bone.position));
                if (rig != HumanRig.Spine && rest.y < appearance.TPose[rig].y)
                {
                    continue;
                }

                float y = Mathf.Clamp(rest.y, HumanMeshBuilder.BottomY + lift, HumanMeshBuilder.TopY + lift);
                return Vector3.Distance(rest, new Vector3(0f, y, 0f)) - HumanMeshBuilder.Radius;
            }

            return float.NaN;
        }

        private static Vector3 Mitten(Transform visual, Animator animator, HumanBodyBones hand, HumanBodyBones lower)
        {
            Vector3 wrist = visual.InverseTransformPoint(animator.GetBoneTransform(hand).position);
            Vector3 elbow = visual.InverseTransformPoint(animator.GetBoneTransform(lower).position);
            return wrist + (wrist - elbow).normalized * HumanRig.MittenOffset;
        }

        [Test]
        public void TheSplashPoses_KeepTheHandsInSight_ForEveryBuild()
        {
            // The squirted voter (#3609): with the jolt its hands before its face, then shaking
            // the water off them beside its body - on low and high shoulders and long legs, never
            // inside the head or the body.
            var catalog = AssetDatabase.LoadAssetAtPath<CharacterPartCatalog>(CatalogPath);
            int built = 0;
            for (int seed = 0; seed < 400 && built < 24; seed += 13)
            {
                GameObject go = Build(seed, out HumanEmote emote, out Animator animator);
                try
                {
                    var appearance = go.GetComponent<CharacterAppearance>();
                    if (!appearance.Genome.Human.Enabled || !HumanRig.ShowsArms(CostumeHandsOf(catalog, appearance.Genome)))
                    {
                        continue;
                    }

                    built++;
                    Transform visual = animator.transform;
                    emote.Show(HandPose.CoverFace, BodyMotion.Recoil);
                    float peak = HumanEmote.RecoilJoltSeconds * 0.5f;
                    emote.Tick(peak * 0.5f, 0f);
                    emote.Tick(peak * 0.5f, 0f);
                    Assert.AreEqual(1f, emote.Weight, "the flinch is full at the height of the jolt");
                    foreach (float held in new[] { 0f, 0.6f })
                    {
                        if (held > 0f)
                        {
                            emote.Tick(held, 0f);
                        }

                        foreach (var (hand, lower) in new[] { (HumanBodyBones.RightHand, HumanBodyBones.RightLowerArm), (HumanBodyBones.LeftHand, HumanBodyBones.LeftLowerArm) })
                        {
                            Vector3 mitten = Mitten(visual, animator, hand, lower);
                            Assert.Greater(Clearance(appearance, visual, mitten), 0f, $"seed {seed} {hand} flinching (+{held}s): out of the face");
                            Assert.Greater(mitten.z, 0.4f, $"seed {seed} {hand}: in front");
                        }
                    }

                    emote.Show(HandPose.Flick, BodyMotion.ShakeOff);
                    for (float time = 0f; time < 0.25f; time += 0.05f)
                    {
                        emote.Tick(1f, time);
                        foreach (var (hand, lower) in new[] { (HumanBodyBones.RightHand, HumanBodyBones.RightLowerArm), (HumanBodyBones.LeftHand, HumanBodyBones.LeftLowerArm) })
                        {
                            Vector3 mitten = Mitten(visual, animator, hand, lower);
                            Assert.Greater(Clearance(appearance, visual, mitten), MittenRadius * 0.5f, $"seed {seed} {hand} shaking at {time}: beside the body");
                        }
                    }
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(go);
                }
            }

            Assert.Greater(built, 10);
        }

        private static CostumeHands CostumeHandsOf(CharacterPartCatalog catalog, CharacterGenome genome)
        {
            SlotChoice hat = genome[CharacterSlot.Headwear];
            if (hat.IsEmpty || hat.Part < 0 || hat.Part >= catalog.Headwear.Parts.Count || !catalog.Headwear.Parts[hat.Part].Costume)
            {
                return CostumeHands.Normal;
            }

            return catalog.Headwear.Parts[hat.Part].Hands;
        }

        [Test]
        public void EveryHandPose_IsWithinReach()
        {
            // A typical capsule (Visual space, kit units): shoulders, chest, hips, the eyes on the face.
            var body = new HumanEmote.Landmarks
            {
                RightShoulder = new Vector3(0.47f, 1.2f, 0f),
                LeftShoulder = new Vector3(-0.47f, 1.2f, 0f),
                Chest = new Vector3(0f, 1f, 0f),
                Hips = new Vector3(0f, 0.42f, 0f),
                Eyes = new Vector3(0f, 1.54f, 0.5f),
                Reach = 0.7f,
            };
            int goals = 0;
            foreach (HandPose pose in Enum.GetValues(typeof(HandPose)))
            {
                foreach (float side in new[] { -1f, 1f })
                {
                    for (float time = 0f; time < 2f; time += 0.37f)
                    {
                        if (!HumanEmote.HandFor(pose, side, body, time, out Vector3 goal, out _))
                        {
                            continue;
                        }

                        goals++;
                        Vector3 shoulder = side > 0f ? body.RightShoulder : body.LeftShoulder;
                        Assert.LessOrEqual(Vector3.Distance(goal, shoulder), body.Reach + HumanRig.MittenOffset + 0.01f, $"{pose} {side} at {time}");
                    }
                }
            }

            Assert.Greater(goals, 50);
            Assert.IsFalse(HumanEmote.HandFor(HandPose.Relaxed, 1f, body, 0f, out _, out _), "relaxed: the animation's arms");
            Assert.IsFalse(HumanEmote.HandFor(HandPose.Write, 1f, body, 0f, out _, out _), "writing is the voting action's");
            Assert.IsFalse(HumanEmote.HandFor(HandPose.Limp, 1f, body, 0f, out _, out _), "limp is the ragdoll's");
        }

        [Test]
        public void Neutral_HasNoPose_TheOthersDo()
        {
            Assert.IsFalse(HumanEmote.HasPose(HandPose.Relaxed, BodyMotion.Breathe), "a neutral voter costs nothing");
            Assert.IsFalse(HumanEmote.HasPose(HandPose.Limp, BodyMotion.KnockedOut));
            Assert.IsTrue(HumanEmote.HasPose(HandPose.Relaxed, BodyMotion.Slump));
            Assert.IsTrue(HumanEmote.HasPose(HandPose.Wave, BodyMotion.Breathe));
            Assert.Greater(HumanEmote.BodyFor(BodyMotion.Hop, 0.25f).Lift, 0.05f, "hopping lifts the body");
            Assert.Greater(HumanEmote.BodyFor(BodyMotion.Slump, 0f).HeadPitch, 0f, "slumping hangs the head");
            Assert.AreEqual(0f, HumanEmote.BodyFor(BodyMotion.Hop, 0f).Lift, 1e-5f, "back on the ground between hops");
        }

        [Test]
        public void Wave_RaisesTheRightHand_CoverFace_BothBeforeTheFace()
        {
            GameObject go = Build(12, out HumanEmote emote, out Animator animator);
            try
            {
                Transform visual = animator.transform;
                Transform shoulder = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
                Transform rightHand = animator.GetBoneTransform(HumanBodyBones.RightHand);
                Transform leftHand = animator.GetBoneTransform(HumanBodyBones.LeftHand);

                // Without the clip wave (#3556: a controller without the Wave state) the hand is posed.
                animator.runtimeAnimatorController = null;
                Assert.IsFalse(emote.WavesByClip);
                emote.Show(HandPose.Wave, BodyMotion.Breathe);
                emote.Tick(1f, 0.5f);
                Assert.AreEqual(1f, emote.Weight);
                float up = visual.InverseTransformPoint(rightHand.position).y - visual.InverseTransformPoint(shoulder.position).y;
                Assert.Greater(up, 0.3f, "the waving hand above the shoulder");

                // As the Scared preset plays it: cowering brings the face down to the hands.
                emote.Show(HandPose.CoverFace, BodyMotion.Tremble);
                emote.Tick(1f, 0.5f);
                emote.Tick(1f, 0.5f);
                float shoulderY = visual.InverseTransformPoint(shoulder.position).y;
                foreach (Transform hand in new[] { rightHand, leftHand })
                {
                    Vector3 local = visual.InverseTransformPoint(hand.position);
                    Assert.Greater(local.z, 0.3f, $"{hand.name} in front of the face");
                    Assert.Greater(local.y, shoulderY + 0.2f, $"{hand.name} up at the face");
                    Assert.Less(Mathf.Abs(local.x), 0.35f, $"{hand.name} before the face, not beside it");
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void ActionsComeFirst_ThePoseFadesOut_AndBack()
        {
            GameObject go = Build(5, out HumanEmote emote, out Animator animator);
            var handle = new GameObject("Handle");
            try
            {
                emote.Show(HandPose.Wave, BodyMotion.Hop);
                emote.Tick(1f, 0f);
                Assert.AreEqual(1f, emote.Weight);

                animator.GetComponent<HumanActions>().HoldWithBothHands(handle.transform);
                Assert.IsTrue(emote.IsHeldBack, "the bat has the hands");
                emote.Tick(0.05f, 0f);
                Assert.Less(emote.Weight, 1f, "fading out");
                emote.Tick(1f, 0f);
                Assert.AreEqual(0f, emote.Weight);

                animator.GetComponent<HumanActions>().HoldWithBothHands(null);
                emote.Tick(1f, 0f);
                Assert.AreEqual(1f, emote.Weight, "back after the action");

                animator.enabled = false;
                emote.Tick(0.01f, 0f);
                Assert.AreEqual(0f, emote.Weight, "ragdoll / no animator: off at once, no fading over physics");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(handle);
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void CarryingABox_HoldsThePoseBack()
        {
            // #3564: hands on a box (two grips) have the arms like the bat does.
            GameObject go = Build(6, out HumanEmote emote, out Animator animator);
            var right = new GameObject("R");
            var left = new GameObject("L");
            try
            {
                emote.Show(HandPose.OnHips, BodyMotion.Breathe);
                animator.GetComponent<HumanActions>().HoldBetweenHands(right.transform, left.transform);
                Assert.IsTrue(emote.IsHeldBack);
                animator.GetComponent<HumanActions>().HoldBetweenHands(null, null);
                Assert.IsFalse(emote.IsHeldBack);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(right);
                UnityEngine.Object.DestroyImmediate(left);
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void ThePose_DoesNotPileUp_WhereTheAnimatorWritesNothing()
        {
            GameObject go = Build(9, out HumanEmote emote, out Animator animator);
            try
            {
                Transform spine = animator.GetBoneTransform(HumanBodyBones.Spine);
                Transform hips = animator.GetBoneTransform(HumanBodyBones.Hips);
                Quaternion rest = spine.localRotation;
                Vector3 hipsRest = hips.localPosition;

                // In edit mode the animator writes nothing - like a culled one in the game.
                emote.Show(HandPose.Relaxed, BodyMotion.Slump);
                emote.Tick(1f, 0f);
                Quaternion once = spine.localRotation;
                Assert.Greater(Quaternion.Angle(rest, once), 3f, "slumped");
                for (int i = 0; i < 5; i++)
                {
                    emote.Tick(0.02f, 0f);
                }

                Assert.Less(Quaternion.Angle(once, spine.localRotation), 0.01f, "the same slump, not five on top of each other");

                emote.Show(HandPose.Relaxed, BodyMotion.Hop);
                for (int i = 0; i < 40; i++)
                {
                    emote.Tick(0.05f, 0.25f);
                }

                Assert.Less(Quaternion.Angle(rest, spine.localRotation), 3.5f, "the slump faded out (hop leans a little)");
                Assert.Less(hips.localPosition.y - hipsRest.y, 0.11f, "one hop high, not forty");

                emote.Show(HandPose.Relaxed, BodyMotion.Breathe);
                for (int i = 0; i < 40; i++)
                {
                    emote.Tick(0.05f, 0.25f);
                }

                Assert.Less(Quaternion.Angle(rest, spine.localRotation), 0.01f, "back to the animation's pose");
                Assert.AreEqual(hipsRest.y, hips.localPosition.y, 1e-4f);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void Wave_PlaysTheClip_AndLeavesTheArmsToIt()
        {
            // #3556: the voters' controller has the mocap wave; the pose only adds the body motion.
            GameObject go = Build(7, out HumanEmote emote, out Animator animator);
            try
            {
                var actions = animator.GetComponent<HumanActions>();
                Assert.IsTrue(emote.WavesByClip);
                Transform upper = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
                Quaternion rest = upper.localRotation;

                emote.Show(HandPose.Wave, BodyMotion.Breathe);
                Assert.AreEqual(HumanActions.WaveState, actions.Gesture);
                emote.Tick(1f, 0.3f);
                Assert.AreEqual(1f, emote.Weight);
                Assert.Less(Quaternion.Angle(rest, upper.localRotation), 0.01f, "no hand-posed arm on top of the clip");

                emote.Show(HandPose.OnHips, BodyMotion.Breathe);
                Assert.IsNull(actions.Gesture, "the wave ends with the pose");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        private static GameObject Build(int seed, out HumanEmote emote, out Animator animator)
        {
            var catalog = AssetDatabase.LoadAssetAtPath<CharacterPartCatalog>(CatalogPath);
            var go = new GameObject("Emote Probe");
            var appearance = go.AddComponent<CharacterAppearance>();
            appearance.Initialize(catalog, seed);
            appearance.Generate(seed);
            appearance.BuildAvatar();
            animator = go.GetComponentInChildren<Animator>();
            emote = go.GetComponentInChildren<HumanEmote>();
            Assert.IsNotNull(emote, "BuildAvatar adds HumanEmote next to HumanActions");
            return go;
        }
    }
}
