using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace PoliticalShift.Characters.Tests
{
    /// <summary>
    /// EditMode tests for the guard: the uniform never shows a party colour, the kit's hat
    /// and glasses give way to the cap, and the gear hangs on the right bones. No assets on
    /// the disk - catalog and gear are made on the fly.
    /// </summary>
    public class GuardOutfitTests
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
        public void Uniform_IsGrayAndNeverAPartyColour()
        {
            CharacterPartCatalog catalog = Catalog();
            for (int seed = 0; seed < 40; seed++)
            {
                CharacterGenome genome = CharacterGenome.Generate(catalog, seed);
                GuardOutfit.Uniform(genome);
                HumanLook look = genome.Human;
                foreach (PaletteColor colour in new[] { look.Shirt, look.Pants, look.StripeTop, look.StripeBottom, look.Shoes })
                {
                    Assert.IsTrue(colour.Gray, $"seed {seed}");
                    Assert.IsFalse(ReservedColors.IsReserved(colour), $"seed {seed}");
                }

                Assert.IsTrue(ReservedColors.IsUniform(look.Shirt, look.Pants), $"seed {seed}: the colours only guards wear");
                Assert.IsTrue(look.LongSleeves);
                Assert.IsTrue(look.Capped, "the hair lies flat under the cap");
                Assert.AreEqual(GuardOutfit.BeltWidth, look.StripeBottomWidth);
                Assert.IsTrue(genome[CharacterSlot.Headwear].IsEmpty);
                Assert.IsTrue(genome[CharacterSlot.Eyewear].IsEmpty);
            }
        }

        [Test]
        public void Uniform_KeepsTheFaceOfTheSeed()
        {
            CharacterPartCatalog catalog = Catalog();
            CharacterGenome plain = CharacterGenome.Generate(catalog, 11);
            CharacterGenome guard = CharacterGenome.Generate(catalog, 11);
            GuardOutfit.Uniform(guard);
            Assert.AreEqual(JsonUtility.ToJson(plain.Human.Skin), JsonUtility.ToJson(guard.Human.Skin));
            Assert.AreEqual(plain.Human.Nose, guard.Human.Nose);
            Assert.AreEqual(plain.Human.Hair, guard.Human.Hair);
            Assert.AreEqual(plain.Human.ShirtTop, guard.Human.ShirtTop);
        }

        [Test]
        public void Build_PutsTheGearOnTheBones()
        {
            CharacterPartCatalog catalog = Catalog();
            var go = Track(new GameObject("Guard"));
            var outfit = go.AddComponent<GuardOutfit>();
            outfit.Initialize(catalog, 5, Gear("Cap"), Gear("Badge"), Gear("Radio"), Gear("Belt"));
            outfit.Build();

            CharacterAppearance appearance = outfit.Appearance;
            Assert.IsTrue(appearance.Genome.Human.Enabled);
            HumanLook look = appearance.Genome.Human;
            Transform visual = appearance.Bones[HumanRig.Hips].parent;

            Transform cap = appearance.Bones[HumanRig.Head].Find("Guard Cap");
            Transform belt = appearance.Bones[HumanRig.Hips].Find("Guard Belt");
            // #3564: badge and radio on the bone that carries the body at their height.
            Transform badge = appearance.Bones[HumanRig.CarryingBone(look.ShirtTop - 0.17f)].Find("Guard Badge");
            Transform radio = appearance.Bones[HumanRig.CarryingBone(look.ShirtTop - 0.19f)].Find("Guard Radio");
            Assert.IsNotNull(cap);
            Assert.IsNotNull(belt);
            Assert.IsNotNull(badge);
            Assert.IsNotNull(radio);

            // The cap keeps kit space, lifted onto the legs like the body.
            Vector3 capInVisual = visual.InverseTransformPoint(cap.position);
            Assert.AreEqual(0f, capInVisual.x, 1e-4f);
            Assert.AreEqual(look.LegLift, capInVisual.y, 1e-4f);

            // The belt sits in the middle of its band, the badge and the radio on the body's surface, one on each side.
            Assert.AreEqual(look.ShirtBottom - GuardOutfit.BeltWidth * 0.5f + look.LegLift, visual.InverseTransformPoint(belt.position).y, 1e-4f);
            Vector3 badgeInVisual = visual.InverseTransformPoint(badge.position);
            Vector3 radioInVisual = visual.InverseTransformPoint(radio.position);
            Assert.Less(badgeInVisual.x, 0f);
            Assert.Greater(radioInVisual.x, 0f);
            Assert.AreEqual(0.5f, new Vector2(badgeInVisual.x, badgeInVisual.z).magnitude, 1e-4f);
            Assert.Less(badgeInVisual.y - look.LegLift, look.ShirtTop);
            Assert.Greater(badgeInVisual.y - look.LegLift, look.ShirtBottom);
            Assert.Greater(Vector3.Dot(badge.forward, visual.forward), 0.8f, "the badge looks to the front");
        }

        [Test]
        public void Build_Twice_LeavesOneSetOfGear()
        {
            CharacterPartCatalog catalog = Catalog();
            var go = Track(new GameObject("Guard"));
            var outfit = go.AddComponent<GuardOutfit>();
            outfit.Initialize(catalog, 5, Gear("Cap"), null, null, null);
            outfit.Build();
            outfit.Build();

            int caps = 0;
            foreach (Transform child in go.GetComponentsInChildren<Transform>(true))
            {
                if (child.name == "Guard Cap")
                    caps++;
            }

            // The first figure is destroyed with its gear - in EditMode at once.
            Assert.AreEqual(1, caps);
        }

        CharacterPartCatalog Catalog()
        {
            var prefab = Track(new GameObject("Part"));
            var catalog = Track(ScriptableObject.CreateInstance<CharacterPartCatalog>());
            foreach (CharacterSlot slot in CharacterPartCatalog.Slots)
            {
                PartSlot partSlot = catalog.GetSlot(slot);
                partSlot.Chance = 1f;
                partSlot.Parts.Add(new CharacterPart { Prefab = prefab, Weight = 1f, Recolor = false });
            }

            catalog.Human.Chance = 1f;
            return catalog;
        }

        GameObject Gear(string name) => Track(new GameObject(name));

        T Track<T>(T created) where T : Object
        {
            m_Created.Add(created);
            return created;
        }
    }
}
