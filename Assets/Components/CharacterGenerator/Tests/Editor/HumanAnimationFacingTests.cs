using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace PoliticalShift.Characters.Tests
{
    /// <summary>
    /// The voters walked backwards (#3494 follow-up): the Quaternius clips kept the root
    /// orientation of their source, which faces the other way, and turned the body round.
    /// With the root orientation based on the body, the face and the belly point where the
    /// character faces - in every clip of the locomotion controller. (An Animator.Update in
    /// edit mode does not show the baked root rotation, so the clip settings are what is
    /// checked; checked in play mode: walking voters and the mirror figure face forward.)
    /// </summary>
    public class HumanAnimationFacingTests
    {
        const string AnimationFolder = "Assets/Components/CharacterGenerator/Animations/";
        static readonly string[] Clips = { "UAL_Idle", "UAL_Walk", "UAL_Jog", "UAL_Sprint",
            "UAL_HitChest", "UAL_HitHead", "UAL_Push", "UAL_Interact" };

        [Test]
        public void Clips_TakeTheRootOrientationFromTheBody()
        {
            foreach (string clipName in Clips)
            {
                var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(AnimationFolder + clipName + ".anim");
                Assert.IsNotNull(clip, clipName);
                Assert.IsFalse(AnimationUtility.GetAnimationClipSettings(clip).keepOriginalOrientation, clipName);
            }
        }
    }
}
