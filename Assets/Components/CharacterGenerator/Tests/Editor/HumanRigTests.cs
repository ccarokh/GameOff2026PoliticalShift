using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace PoliticalShift.Characters.Tests
{
    /// <summary>
    /// EditMode tests for the skeleton and the skinned mesh of the human look (#3494):
    /// the humanoid bones, the weights (capsule by height, limbs blended at elbow and
    /// knee), the face on the head bone, standing on the floor, and a valid humanoid
    /// avatar. Catalog and parts are made on the fly.
    /// </summary>
    public class HumanRigTests
    {
        readonly List<Object> m_Created = new();

        [TearDown]
        public void TearDown()
        {
            foreach (Object created in m_Created)
                Object.DestroyImmediate(created);
            m_Created.Clear();
        }

        [Test]
        public void Rig_HasAllHumanBones_AndOneSkinnedRenderer()
        {
            CharacterAppearance appearance = Human(11);
            Assert.AreEqual(HumanRig.BoneCount, appearance.Bones.Count);
            for (int i = 0; i < HumanRig.BoneCount; i++)
                Assert.AreEqual(HumanRig.BoneNames[i], appearance.Bones[i].name);

            var skinned = appearance.GetComponentsInChildren<SkinnedMeshRenderer>();
            Assert.AreEqual(1, skinned.Length);
            // The skeleton's bones first, then the procedural face's (#3516).
            Assert.AreEqual(HumanRig.BoneCount + appearance.Face.Bones.All.Count, skinned[0].bones.Length);
            for (int i = 0; i < HumanRig.BoneCount; i++)
                Assert.AreSame(appearance.Bones[i], skinned[0].bones[i]);
            Assert.AreEqual(skinned[0].sharedMesh.vertexCount, skinned[0].sharedMesh.boneWeights.Length);
        }

        [Test]
        public void Weights_AddUpToOne()
        {
            CharacterAppearance appearance = Human(12);
            Mesh mesh = appearance.GetComponentInChildren<SkinnedMeshRenderer>().sharedMesh;
            foreach (BoneWeight w in mesh.boneWeights)
                Assert.AreEqual(1f, w.weight0 + w.weight1 + w.weight2 + w.weight3, 1e-4f);
        }

        [Test]
        public void CapsuleWeight_BlendsByHeight()
        {
            Assert.AreEqual(HumanRig.Hips, HumanRig.CapsuleWeight(0.1f).boneIndex0);
            Assert.AreEqual(1f, HumanRig.CapsuleWeight(0.1f).weight0, 1e-5f);
            Assert.AreEqual(HumanRig.Head, HumanRig.CapsuleWeight(1.8f).boneIndex0);
            BoneWeight middle = HumanRig.CapsuleWeight(0.625f);
            Assert.AreEqual(HumanRig.Hips, middle.boneIndex0);
            Assert.AreEqual(HumanRig.Spine, middle.boneIndex1);
            Assert.AreEqual(0.5f, middle.weight1, 1e-4f);
        }

        [Test]
        public void CarryingBone_IsTheBoneWithTheMostSkinThere()
        {
            // #3564: what a rigid part on the body hangs on - the lettering low on the shirt on the spine, not the chest.
            Assert.AreEqual(HumanRig.Hips, HumanRig.CarryingBone(0.3f));
            Assert.AreEqual(HumanRig.Hips, HumanRig.CarryingBone(0.6f));
            Assert.AreEqual(HumanRig.Spine, HumanRig.CarryingBone(0.7f));
            Assert.AreEqual(HumanRig.Spine, HumanRig.CarryingBone(0.9f));
            Assert.AreEqual(HumanRig.Chest, HumanRig.CarryingBone(1.0f));
            Assert.AreEqual(HumanRig.Head, HumanRig.CarryingBone(1.25f));
        }

        [Test]
        public void LimbWeight_BlendsAroundTheJoint()
        {
            Assert.AreEqual(1f, HumanRig.LimbWeight(0.2f, HumanRig.LeftUpperArm, HumanRig.LeftLowerArm).weight0, 1e-5f);
            Assert.AreEqual(HumanRig.LeftUpperArm, HumanRig.LimbWeight(0.2f, HumanRig.LeftUpperArm, HumanRig.LeftLowerArm).boneIndex0);
            BoneWeight elbow = HumanRig.LimbWeight(0.5f, HumanRig.LeftUpperArm, HumanRig.LeftLowerArm);
            Assert.AreEqual(0.5f, elbow.weight1, 1e-4f);
            Assert.AreEqual(HumanRig.LeftLowerArm, HumanRig.LimbWeight(0.8f, HumanRig.LeftUpperArm, HumanRig.LeftLowerArm).boneIndex0);
        }

        [Test]
        public void Figure_StandsOnTheFloor_WithTheCapsuleLifted()
        {
            CharacterAppearance appearance = Human(13);
            HumanLook look = appearance.Genome.Human;
            Mesh mesh = appearance.GetComponentInChildren<SkinnedMeshRenderer>().sharedMesh;
            Assert.AreEqual(0f, mesh.bounds.min.y, 0.01f, "shoe soles on the floor");
            Assert.Greater(mesh.bounds.max.y, HumanMeshBuilder.Height + look.LegLift - 0.01f, "the capsule stands on its legs");
            Assert.Greater(look.LegLift, 0.25f);
        }

        [Test]
        public void KitParts_HangOnTheHead()
        {
            CharacterAppearance appearance = Human(14);
            Transform head = appearance.Bones[HumanRig.Head];
            Assert.IsNotNull(head.Find("Eyes"), "eyes on the head bone");
            Assert.IsNotNull(head.Find("Mouth"));
            Assert.AreSame(appearance.Bones[HumanRig.LeftUpperArm], appearance.GetAnchor(HumanAnchor.ShoulderLeft));
        }

        [Test]
        public void Avatar_IsAValidHumanoid_OnAnAnimator()
        {
            CharacterAppearance appearance = Human(15);
            Avatar avatar = appearance.BuildAvatar();
            Assert.IsNotNull(avatar);
            Assert.IsTrue(avatar.isValid);
            Assert.IsTrue(avatar.isHuman);
            Animator animator = appearance.transform.Find("Visual").GetComponent<Animator>();
            Assert.AreSame(avatar, animator.avatar);
        }

        [Test]
        public void KitBody_HasNoSkeleton()
        {
            CharacterAppearance appearance = Human(16, chance: 0f);
            Assert.IsNull(appearance.Bones);
            Assert.IsNull(appearance.BuildAvatar());
        }

        CharacterAppearance Human(int seed, float chance = 1f)
        {
            var prefab = Track(new GameObject("Part"));
            var catalog = Track(ScriptableObject.CreateInstance<CharacterPartCatalog>());
            foreach (CharacterSlot slot in CharacterPartCatalog.Slots)
            {
                PartSlot partSlot = catalog.GetSlot(slot);
                partSlot.Chance = slot == CharacterSlot.Headwear || slot == CharacterSlot.Eyewear ? 0f : 1f;
                partSlot.Parts.Add(new CharacterPart { Prefab = prefab, Weight = 1f, Recolor = false });
            }

            catalog.Human.Chance = chance;
            var go = Track(new GameObject("Character"));
            var appearance = go.AddComponent<CharacterAppearance>();
            appearance.Initialize(catalog, seed);
            appearance.Generate(seed);
            return appearance;
        }

        T Track<T>(T created) where T : Object
        {
            m_Created.Add(created);
            return created;
        }
    }
}
