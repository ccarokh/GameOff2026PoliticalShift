using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace PoliticalShift.Characters.Tests
{
    /// <summary>
    /// The action animations of the humanoid voters (#3496): the controller has the upper-body
    /// layer with hit, push and voting, the stumbling steps on the base layer and the IK pass
    /// for both hands on the bat; the upper-body layer fades in and out; both hands hold a
    /// handle one above the other.
    /// </summary>
    public class HumanActionsTests
    {
        const string Folder = "Assets/Components/CharacterGenerator/Animations/";

        [Test]
        public void ElbowHintFor_LeftArm_IsTheRightOneMirrored()
        {
            var hint = new Vector3(1f, -0.35f, -0.2f);
            Assert.AreEqual(hint, HumanActions.ElbowHintFor(hint, 1f));
            Assert.AreEqual(new Vector3(-1f, -0.35f, -0.2f), HumanActions.ElbowHintFor(hint, -1f));
            Assert.Less(HumanActions.DefaultElbowHint.y, 0f, "by default the elbows bend down");
        }

        [Test]
        public void Controller_HasTheActions_OnTheUpperBody()
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(Folder + "HumanLocomotion.controller");
            Assert.IsNotNull(controller);
            Assert.AreEqual(2, controller.layers.Length);

            AnimatorControllerLayer baseLayer = controller.layers[0];
            Assert.IsTrue(baseLayer.iKPass, "the hands reach for the bat in the IK pass");
            AnimatorState stumble = Find(baseLayer, HumanActions.StumbleState);
            Assert.AreEqual("UAL_Walk", stumble.motion.name);
            Assert.Less(stumble.speed, 0f, "the stumbling steps go backwards");
            Assert.IsNotNull(Find(baseLayer, HumanActions.LocomotionState));

            AnimatorControllerLayer actions = controller.layers[1];
            Assert.AreEqual(HumanActions.ActionsLayer, actions.name);
            Assert.AreEqual(HumanActions.EmptyState, actions.stateMachine.defaultState.name);
            Assert.AreEqual("UAL_HitChest", Find(actions, HumanActions.HitState).motion.name);
            Assert.AreEqual("UAL_HitHead", Find(actions, HumanActions.HitHeadState).motion.name);
            Assert.AreEqual("UAL_Interact", Find(actions, HumanActions.VoteState).motion.name);
            Assert.AreEqual("UAL_Push", Find(actions, HumanActions.PushState).motion.name);

            AvatarMask mask = actions.avatarMask;
            Assert.IsNotNull(mask, "the legs keep walking");
            Assert.IsTrue(mask.GetHumanoidBodyPartActive(AvatarMaskBodyPart.RightArm));
            Assert.IsTrue(mask.GetHumanoidBodyPartActive(AvatarMaskBodyPart.Body));
            Assert.IsFalse(mask.GetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftLeg));
            Assert.IsFalse(mask.GetHumanoidBodyPartActive(AvatarMaskBodyPart.RightLeg));
            Assert.IsFalse(mask.GetHumanoidBodyPartActive(AvatarMaskBodyPart.Root));
        }

        [Test]
        public void Controller_HasTheTalkingLoop_OnTheUpperBody()
        {
            // #3556: added next to the actions, nothing of theirs changed.
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(Folder + "HumanLocomotion.controller");
            AnimatorControllerLayer actions = controller.layers[1];
            AnimatorState talk = Find(actions, HumanActions.TalkState);
            Assert.IsNotNull(talk);
            Assert.AreEqual("UAL_IdleTalking", talk.motion.name);
            Assert.IsTrue(((AnimationClip)talk.motion).isLooping);
            Assert.IsTrue(((AnimationClip)talk.motion).humanMotion);
        }

        [TestCase(HumanActions.PistolIdleState, "UAL_PistolIdle", true)]
        [TestCase(HumanActions.PistolAimState, "UAL_PistolAim", true)]
        [TestCase(HumanActions.PistolShootState, "UAL_PistolShoot", false)]
        [TestCase(HumanActions.PistolReloadState, "UAL_PistolReload", false)]
        [TestCase(HumanActions.PunchJabState, "UAL_PunchJab", false)]
        [TestCase(HumanActions.PunchCrossState, "UAL_PunchCross", false)]
        [TestCase(HumanActions.PickUpState, "UAL_PickUpTable", false)]
        [TestCase(HumanActions.LookAtWatchState, "CMU_137_28_LookAtWatch", false)]
        [TestCase(HumanActions.WaveState, "CMU_143_25_Wave", true)]
        public void Controller_HasTheNewActions_OnTheUpperBody(string state, string clip, bool loops)
        {
            // #3556: the voters with a dart blaster and the fist fight; loops for SetLoop, one-offs for PlayAction.
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(Folder + "HumanLocomotion.controller");
            AnimatorState found = Find(controller.layers[1], state);
            Assert.IsNotNull(found, state);
            Assert.AreEqual(clip, found.motion.name);
            Assert.AreEqual(loops, ((AnimationClip)found.motion).isLooping);
            Assert.IsTrue(((AnimationClip)found.motion).humanMotion);
        }

        [Test]
        public void LookAtWatch_LastsAsLongAsItsClip()
        {
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(Folder + "CMU_137_28_LookAtWatch.anim");
            Assert.AreEqual(clip.length, HumanActions.LookAtWatchSeconds, 0.05f);
        }

        [Test]
        public void Wave_IsMirroredOntoTheRightHand()
        {
            // The take waves with the left hand; the procedural wave (and the blaster) is right-handed.
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(Folder + "CMU_143_25_Wave.anim");
            Assert.IsTrue(AnimationUtility.GetAnimationClipSettings(clip).mirror);
        }

        [Test]
        public void HoldBetweenHands_IsHolding_UntilEitherGripGoes()
        {
            // #3564: a box carried with a hand on each side.
            var go = new GameObject("Grip Probe");
            try
            {
                var actions = go.AddComponent<HumanActions>();
                var right = new GameObject("R").transform;
                var left = new GameObject("L").transform;
                right.SetParent(go.transform);
                left.SetParent(go.transform);
                Assert.IsFalse(actions.IsHolding);

                actions.HoldBetweenHands(right, left);
                Assert.IsTrue(actions.IsHolding);
                Assert.IsNull(actions.Handle, "no handle: the bat's grip is not involved");

                actions.HoldBetweenHands(null, left);
                Assert.IsFalse(actions.IsHolding, "one hand alone does not carry");
                actions.HoldWithBothHands(right);
                Assert.IsTrue(actions.IsHolding, "a handle counts as holding too");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void HoldInRightHand_HoldsWithOneHand_UntilLetGo()
        {
            // #3579: the player's weapon in the mirror figure's right hand; the left arm stays free.
            var go = new GameObject("Grip Probe");
            try
            {
                var actions = go.AddComponent<HumanActions>();
                var grip = new GameObject("Grip").transform;
                var left = new GameObject("L").transform;
                grip.SetParent(go.transform);
                left.SetParent(go.transform);

                actions.HoldInRightHand(grip);
                Assert.IsTrue(actions.IsHolding);
                Assert.IsTrue(actions.HoldsInRightHandOnly);

                actions.HoldInRightHand(null);
                Assert.IsFalse(actions.IsHolding, "let go");
                Assert.IsFalse(actions.HoldsInRightHandOnly);

                actions.HoldInRightHand(grip);
                actions.HoldBetweenHands(grip, left);
                Assert.IsFalse(actions.HoldsInRightHandOnly, "two grips: both hands");
                actions.HoldBetweenHands(grip, null);
                Assert.IsFalse(actions.IsHolding, "and one grip of two still does not carry");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void Gesture_GoesOverTheLoop_AndGivesItBack()
        {
            var go = new GameObject("Gesture Probe");
            try
            {
                var actions = go.AddComponent<HumanActions>();
                actions.SetLoop(HumanActions.TalkState);
                Assert.AreEqual(HumanActions.TalkState, actions.Held);

                actions.SetGesture(HumanActions.WaveState);
                Assert.AreEqual(HumanActions.WaveState, actions.Held, "the wave over the talking");
                Assert.AreEqual(HumanActions.TalkState, actions.Loop, "the loop is kept");
                Assert.IsFalse(actions.IsActing, "a gesture is no action");

                actions.SetLoop(HumanActions.PistolIdleState);
                Assert.AreEqual(HumanActions.WaveState, actions.Held, "a new loop waits for the gesture");

                actions.SetGesture(null);
                Assert.AreEqual(HumanActions.PistolIdleState, actions.Held, "back to the loop");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [TestCase(HumanActions.SitIdleState, "UAL_SittingIdle")]
        [TestCase(HumanActions.SitTalkState, "UAL_SittingTalking")]
        public void Controller_HasTheSittingLoops_OnTheBaseLayer(string state, string clip)
        {
            // #3556: the whole body sits (SetSitting), the upper body layer stays free for gestures.
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(Folder + "HumanLocomotion.controller");
            AnimatorState found = Find(controller.layers[0], state);
            Assert.IsNotNull(found, state);
            Assert.AreEqual(clip, found.motion.name);
            Assert.IsTrue(((AnimationClip)found.motion).isLooping);
            Assert.IsTrue(((AnimationClip)found.motion).humanMotion);
            Assert.IsFalse(controller.layers[1].stateMachine.states.Any(c => c.state.name == state), "not on the upper body");
        }

        [Test]
        public void UpperBodyLayer_FadesInWhileActing_AndOutAfterwards()
        {
            float weight = 0f;
            for (int i = 0; i < 10; i++)
                weight = HumanActions.NextWeight(weight, true, 0.02f);
            Assert.That(weight, Is.InRange(0.5f, 1f), "in within a few frames");
            for (int i = 0; i < 100; i++)
                weight = HumanActions.NextWeight(weight, true, 0.02f);
            Assert.AreEqual(1f, weight);
            for (int i = 0; i < 100; i++)
                weight = HumanActions.NextWeight(weight, false, 0.02f);
            Assert.AreEqual(0f, weight);
        }

        [Test]
        public void BothHands_HoldTheHandle_OneAboveTheOther()
        {
            Vector3 handle = new Vector3(1f, 1.2f, 0.3f);
            Vector3 up = new Vector3(0f, 2f, 0f);
            HumanActions.HandsOn(handle, up, out Vector3 right, out Vector3 left);
            Assert.AreEqual(handle, right);
            Assert.AreEqual(handle.y - HumanActions.SecondHandOffset, left.y, 1e-5f);
            Assert.AreEqual(handle.x, left.x, 1e-5f);
        }

        [Test]
        public void Grab_PutsTheMittenOnTheHandle_NotTheWrist()
        {
            // A hand hanging down, its mitten 6 cm beyond the wrist along the bone's x axis.
            Quaternion hanging = Quaternion.Euler(0f, 0f, -80f);
            Vector3 mitten = hanging * (Vector3.right * 0.06f);
            Vector3 shoulder = new Vector3(0.3f, 1.4f, 0f);
            Vector3 handle = new Vector3(0.1f, 1.1f, 0.4f);

            HumanActions.WristFor(handle, shoulder, hanging, mitten, out Vector3 wrist, out Quaternion rotation);

            Vector3 turnedMitten = rotation * Quaternion.Inverse(hanging) * mitten;
            Assert.That(Vector3.Distance(wrist + turnedMitten, handle), Is.LessThan(1e-4f), "the mitten closes round the handle");
            Assert.AreEqual(0.06f, Vector3.Distance(wrist, handle), 1e-4f, "the wrist stays short of it");
            Assert.That(Vector3.Dot(turnedMitten.normalized, (handle - shoulder).normalized), Is.GreaterThan(0.999f), "the hand points from the shoulder to the handle");
        }

        [Test]
        public void Arm_ReachesAGoalInReach_KeepsItsLength_AndBendsTheElbowTowardsTheHint()
        {
            Vector3 shoulder = new Vector3(0.3f, 1.4f, 0f);
            Vector3 elbow = shoulder + Vector3.down * 0.25f;
            Vector3 wrist = elbow + Vector3.down * 0.25f;
            Vector3 goal = shoulder + new Vector3(-0.1f, -0.15f, 0.3f);
            Vector3 hint = new Vector3(0.6f, -1f, -0.3f);

            HumanActions.SolveArm(shoulder, elbow, wrist, goal, hint, out Vector3 newElbow, out Vector3 newWrist);

            Assert.That(Vector3.Distance(newWrist, goal), Is.LessThan(1e-3f), "the wrist on the goal");
            Assert.AreEqual(0.25f, Vector3.Distance(shoulder, newElbow), 1e-4f, "upper arm keeps its length");
            Assert.AreEqual(0.25f, Vector3.Distance(newElbow, newWrist), 1e-3f, "forearm keeps its length");
            Vector3 middle = (shoulder + goal) * 0.5f;
            Assert.That(Vector3.Dot(newElbow - middle, Vector3.ProjectOnPlane(hint, goal - shoulder)), Is.GreaterThan(0f), "the elbow bends down and out");
        }

        [Test]
        public void Arm_OutOfReach_PointsStraightAtTheGoal()
        {
            Vector3 shoulder = Vector3.zero;
            HumanActions.SolveArm(shoulder, Vector3.down * 0.25f, Vector3.down * 0.5f, new Vector3(0f, 0f, 2f), Vector3.down,
                out Vector3 newElbow, out Vector3 newWrist);
            Assert.AreEqual(0.5f, newWrist.z, 1e-3f);
            Assert.AreEqual(0.25f, newElbow.z, 1e-2f);
            Assert.That(Mathf.Abs(newWrist.x) + Mathf.Abs(newWrist.y), Is.LessThan(1e-3f));
        }

        [Test]
        public void Push_ArmsGoOutFast_StayAMoment_AndComeBack()
        {
            const float seconds = 0.45f;
            Assert.AreEqual(0f, HumanActions.PushWeight(-0.1f, seconds));
            Assert.AreEqual(0f, HumanActions.PushWeight(0f, seconds));
            Assert.Greater(HumanActions.PushWeight(0.05f, seconds), 0f);
            Assert.AreEqual(1f, HumanActions.PushWeight(seconds * 0.5f, seconds), "fully out in the middle");
            Assert.Less(HumanActions.PushWeight(seconds * 0.9f, seconds), 0.5f);
            Assert.AreEqual(0f, HumanActions.PushWeight(seconds, seconds));
            Assert.AreEqual(0f, HumanActions.PushWeight(1f, seconds));
        }

        [Test]
        public void BuiltHuman_GetsItsActions()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<CharacterPartCatalog>("Assets/Components/CharacterGenerator/Data/VoterPartCatalog.asset");
            var go = new GameObject("Actions Probe");
            try
            {
                var appearance = go.AddComponent<CharacterAppearance>();
                appearance.Initialize(catalog, 41);
                appearance.Generate(41);
                appearance.BuildAvatar();
                HumanActions actions = go.GetComponentInChildren<HumanActions>();
                Assert.IsNotNull(actions);
                Assert.IsFalse(actions.IsActing);
                Assert.IsFalse(actions.IsStumbling);
                Assert.IsNull(actions.Handle);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        static AnimatorState Find(AnimatorControllerLayer layer, string name)
        {
            foreach (ChildAnimatorState child in layer.stateMachine.states)
                if (child.state.name == name)
                    return child.state;
            Assert.Fail($"no state {name} in {layer.name}");
            return null;
        }
    }
}
