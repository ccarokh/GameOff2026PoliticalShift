using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace PoliticalShift.Characters.Tests
{
    /// <summary>
    /// EditMode tests for the ragdoll of a knocked-out humanoid (#3495): what it is built
    /// of, that a fallen body is no obstacle (it ignores the colliders handed in, the other
    /// fallen bodies and itself), and that getting up moves the root under the hips
    /// without moving the body. No physics steps run in edit mode - the states are checked.
    /// </summary>
    public class HumanRagdollTests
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
        public void Ragdoll_IsBuiltFromTheSkeleton_AndRestsUntilNeeded()
        {
            HumanRagdoll ragdoll = Ragdoll(31, Vector3.zero);
            Assert.AreEqual(11, ragdoll.RigidBodies.Count);
            Assert.AreEqual(11, ragdoll.Colliders.Count);
            Assert.AreEqual(10, ragdoll.GetComponentsInChildren<CharacterJoint>().Length);
            foreach (Rigidbody body in ragdoll.RigidBodies)
                Assert.IsTrue(body.isKinematic);
            foreach (Collider part in ragdoll.Colliders)
                Assert.IsFalse(part.enabled);
            Assert.IsFalse(ragdoll.IsDown);
            Assert.AreSame(ragdoll, HumanRagdoll.Ensure(ragdoll.GetComponentInParent<CharacterAppearance>()), "built once");
        }

        [Test]
        public void Fall_TurnsOnPhysics_AndPassesThroughWhatItIsTold()
        {
            HumanRagdoll ragdoll = Ragdoll(32, Vector3.zero);
            var player = Track(new GameObject("Player")).AddComponent<CapsuleCollider>();

            ragdoll.Fall(Vector3.forward * 2f, new[] { player });

            Assert.IsTrue(ragdoll.IsDown);
            Assert.IsFalse(ragdoll.GetComponent<Animator>() != null && ragdoll.GetComponent<Animator>().enabled, "the animator rests");
            foreach (Rigidbody body in ragdoll.RigidBodies)
                Assert.IsFalse(body.isKinematic);
            foreach (Collider part in ragdoll.Colliders)
            {
                Assert.IsTrue(part.enabled);
                Assert.IsTrue(Physics.GetIgnoreCollision(part, player), "no obstacle for the player");
            }

            Assert.IsTrue(Physics.GetIgnoreCollision(ragdoll.Colliders[0], ragdoll.Colliders[4]), "never collides with itself");
            ragdoll.Recover(0.5f);
        }

        [Test]
        public void FallenBodies_IgnoreEachOther_AndNewcomers()
        {
            HumanRagdoll first = Ragdoll(33, Vector3.zero);
            HumanRagdoll second = Ragdoll(34, new Vector3(0.3f, 0f, 0f));
            first.Fall(Vector3.zero, null);
            second.Fall(Vector3.zero, null);
            var newcomer = Track(new GameObject("New Voter")).AddComponent<CapsuleCollider>();

            HumanRagdoll.IgnoreForAllDown(newcomer);

            Assert.IsTrue(Physics.GetIgnoreCollision(first.Colliders[1], second.Colliders[1]), "no fight between bodies on top of each other");
            Assert.IsTrue(Physics.GetIgnoreCollision(first.Colliders[0], newcomer));
            Assert.IsTrue(Physics.GetIgnoreCollision(second.Colliders[0], newcomer));
            first.Recover(0.5f);
            second.Recover(0.5f);
        }

        [Test]
        public void Recover_MovesTheRootUnderTheHips_WithoutMovingTheBody()
        {
            HumanRagdoll ragdoll = Ragdoll(35, Vector3.zero);
            Transform root = ragdoll.transform.parent;
            ragdoll.Fall(Vector3.zero, null);

            // As if the body had fallen 1.5 m to the side.
            Transform hips = ragdoll.RigidBodies[0].transform;
            hips.position += new Vector3(1.5f, -0.3f, 0.4f);
            Vector3 hipsBefore = hips.position;
            Vector3 headBefore = ragdoll.RigidBodies[2].transform.position;

            Vector3 rootNow = ragdoll.Recover(0.5f);

            Assert.AreEqual(hipsBefore.x, rootNow.x, 1e-4f);
            Assert.AreEqual(hipsBefore.z, rootNow.z, 1e-4f);
            Assert.AreEqual(0f, rootNow.y, 1e-4f, "the root stays on the floor");
            Assert.AreEqual(rootNow, root.position);
            Assert.Less(Vector3.Distance(hipsBefore, hips.position), 1e-3f, "the body didn't jump");
            Assert.Less(Vector3.Distance(headBefore, ragdoll.RigidBodies[2].transform.position), 1e-3f);
            Assert.IsTrue(ragdoll.IsRecovering);
            Assert.IsFalse(ragdoll.IsDown);
            foreach (Collider part in ragdoll.Colliders)
                Assert.IsFalse(part.enabled, "standing again: no ragdoll colliders");
        }

        HumanRagdoll Ragdoll(int seed, Vector3 position)
        {
            var prefab = Track(new GameObject("Part"));
            var catalog = Track(ScriptableObject.CreateInstance<CharacterPartCatalog>());
            foreach (CharacterSlot slot in CharacterPartCatalog.Slots)
            {
                PartSlot partSlot = catalog.GetSlot(slot);
                partSlot.Chance = slot == CharacterSlot.Headwear || slot == CharacterSlot.Eyewear ? 0f : 1f;
                partSlot.Parts.Add(new CharacterPart { Prefab = prefab, Weight = 1f, Recolor = false });
            }

            var go = Track(new GameObject("Character"));
            go.transform.position = position;
            var appearance = go.AddComponent<CharacterAppearance>();
            appearance.Initialize(catalog, seed);
            appearance.Generate(seed);
            appearance.BuildAvatar();
            HumanRagdoll ragdoll = HumanRagdoll.Ensure(appearance);
            Assert.IsNotNull(ragdoll);
            return ragdoll;
        }

        T Track<T>(T created) where T : Object
        {
            m_Created.Add(created);
            return created;
        }
    }
}
