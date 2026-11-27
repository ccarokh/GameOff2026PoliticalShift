using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace PoliticalShift.Characters.Tests
{
    /// <summary>
    /// Another walk for a character (#3556, the guards' formal walk): only the walk clip of
    /// the controller is swapped, everything else stays; null goes back to the controller.
    /// </summary>
    public class HumanLocomotionWalkTests
    {
        const string Folder = "Assets/Components/CharacterGenerator/Animations/";

        [Test]
        public void UseWalk_SwapsOnlyTheWalk_AndNullGoesBack()
        {
            var controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(Folder + "HumanLocomotion.controller");
            var formal = AssetDatabase.LoadAssetAtPath<AnimationClip>(Folder + "UAL_WalkFormal.anim");
            Assert.IsNotNull(formal);
            Assert.IsTrue(formal.isLooping && formal.humanMotion);

            var go = new GameObject("Walker");
            try
            {
                var animator = go.AddComponent<Animator>();
                animator.runtimeAnimatorController = controller;
                var locomotion = go.AddComponent<HumanLocomotion>();

                locomotion.UseWalk(formal);
                var over = animator.runtimeAnimatorController as AnimatorOverrideController;
                Assert.IsNotNull(over);
                Assert.AreSame(controller, over.runtimeAnimatorController);
                var overrides = new List<KeyValuePair<AnimationClip, AnimationClip>>();
                over.GetOverrides(overrides);
                foreach (var pair in overrides)
                {
                    if (pair.Key.name == HumanLocomotion.WalkClipName)
                        Assert.AreSame(formal, pair.Value);
                    else
                        Assert.IsNull(pair.Value, pair.Key.name + " stays as it is");
                }

                Assert.IsTrue(overrides.Any(p => p.Key.name == HumanLocomotion.WalkClipName), "the controller has the walk");

                // A second call does not stack overrides.
                locomotion.UseWalk(formal);
                Assert.AreSame(controller, ((AnimatorOverrideController)animator.runtimeAnimatorController).runtimeAnimatorController);

                locomotion.UseWalk(null);
                Assert.AreSame(controller, animator.runtimeAnimatorController);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
