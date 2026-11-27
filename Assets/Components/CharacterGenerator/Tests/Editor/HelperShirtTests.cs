using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace PoliticalShift.Characters.Tests
{
    /// <summary>
    /// EditMode tests for the election helpers' shirts: one plain colour that is never a
    /// party colour, the face of the seed, and the lettering on the chest. No assets on
    /// the disk - catalog and lettering are made on the fly.
    /// </summary>
    public class HelperShirtTests
    {
        static readonly PaletteColor Green = new() { Hue = 0.36f, Shade = 0.45f };

        readonly List<Object> m_Created = new();

        [TearDown]
        public void TearDown()
        {
            foreach (Object created in m_Created)
                Object.DestroyImmediate(created);
            m_Created.Clear();
        }

        [Test]
        public void Dress_GivesAPlainShirtWithRoomForTheLettering()
        {
            CharacterPartCatalog catalog = Catalog();
            catalog.Human.Outfits.Add(new OutfitSettings { Kind = Outfit.Bat, Chance = 0.5f });
            for (int seed = 0; seed < 40; seed++)
            {
                CharacterGenome plain = CharacterGenome.Generate(catalog, seed);
                CharacterGenome helper = CharacterGenome.Generate(catalog, seed);
                HelperShirt.Dress(helper, catalog, Green, seed % 2 == 0);
                HumanLook look = helper.Human;
                Assert.AreEqual(JsonUtility.ToJson(Green), JsonUtility.ToJson(look.Shirt), $"seed {seed}");
                Assert.AreEqual(0f, look.StripeTopWidth);
                Assert.AreEqual(0f, look.StripeBottomWidth);
                Assert.AreEqual(Outfit.None, look.Outfit);
                Assert.AreEqual(seed % 2 == 0, look.LongSleeves);
                Assert.GreaterOrEqual(look.ShirtTop - look.ShirtBottom, HelperShirt.MinLength - 1e-5f);
                Assert.AreEqual(JsonUtility.ToJson(plain.Human.Skin), JsonUtility.ToJson(look.Skin), "the face of the seed");
                Assert.AreEqual(plain.Human.Hair, look.Hair);
                Assert.AreEqual(plain.Human.ShirtTop, look.ShirtTop);
            }
        }

        [Test]
        public void Dress_MovesAPartyColourAway()
        {
            CharacterPartCatalog catalog = Catalog();
            CharacterGenome genome = CharacterGenome.Generate(catalog, 3);
            HelperShirt.Dress(genome, catalog, new PaletteColor { Hue = 0f, Shade = 0.5f }, false);
            Assert.IsFalse(ReservedColors.IsReserved(genome.Human.Shirt));
        }

        [Test]
        public void Dress_TakesACostumeOff_ButKeepsAHat()
        {
            CharacterPartCatalog catalog = Catalog();
            CharacterGenome hat = CharacterGenome.Generate(catalog, 3);
            HelperShirt.Dress(hat, catalog, Green, false);
            Assert.IsFalse(hat[CharacterSlot.Headwear].IsEmpty);

            catalog.Headwear.Parts[0].Costume = true;
            CharacterGenome costume = CharacterGenome.Generate(catalog, 3);
            HelperShirt.Dress(costume, catalog, Green, false);
            Assert.IsTrue(costume[CharacterSlot.Headwear].IsEmpty);
        }

        [Test]
        public void Build_PutsTheLetteringOnTheChest_Once()
        {
            CharacterPartCatalog catalog = Catalog();
            var go = Track(new GameObject("Helper"));
            var appearance = go.AddComponent<CharacterAppearance>();
            appearance.Initialize(catalog, 5);
            var shirt = go.AddComponent<HelperShirt>();
            shirt.Initialize(Green, true, Track(new GameObject("Lettering")));
            shirt.Build();
            shirt.Build();

            HumanLook look = appearance.Genome.Human;
            Assert.AreEqual(JsonUtility.ToJson(Green), JsonUtility.ToJson(look.Shirt));
            Transform visual = appearance.Bones[HumanRig.Hips].parent;
            // #3564: on the bone that carries the shirt there, not on the chest bone far above it.
            int bone = HumanRig.CarryingBone(look.ShirtTop - HelperShirt.LetteringDrop);
            Transform lettering = appearance.Bones[bone].Find("Shirt Lettering");
            Assert.IsNotNull(lettering);
            Vector3 inVisual = visual.InverseTransformPoint(lettering.position);
            Assert.AreEqual(0f, inVisual.x, 1e-4f);
            Assert.AreEqual(look.ShirtTop - HelperShirt.LetteringDrop + look.LegLift, inVisual.y, 1e-4f);
            Assert.Less(inVisual.y - look.LegLift + 0.1f, look.ShirtTop, "two lines fit below the collar");
            Assert.Greater(inVisual.y - look.LegLift - 0.1f, look.ShirtBottom, "and above the trousers");

            int count = 0;
            foreach (Transform child in go.GetComponentsInChildren<Transform>(true))
            {
                if (child.name == "Shirt Lettering")
                    count++;
            }
            Assert.AreEqual(1, count);
        }

        [Test]
        public void Lettering_StaysOnTheShirt_WhenTheBodyLeans()
        {
            // #3564: once animated, the chest leans forward in the idle; the lettering must move
            // with the skin around it, not swing back into the body. Lean spine and chest like
            // the idle does (a few degrees) and compare with the shirt's surface there.
            CharacterPartCatalog catalog = Catalog();
            var go = Track(new GameObject("Helper"));
            var appearance = go.AddComponent<CharacterAppearance>();
            appearance.Initialize(catalog, 5);
            var shirt = go.AddComponent<HelperShirt>();
            shirt.Initialize(Green, true, Track(new GameObject("Lettering")));
            shirt.Build();

            HumanLook look = appearance.Genome.Human;
            Transform visual = appearance.Bones[HumanRig.Hips].parent;
            Transform lettering = null;
            foreach (Transform child in go.GetComponentsInChildren<Transform>(true))
                if (child.name == "Shirt Lettering")
                    lettering = child;
            Vector3 before = visual.InverseTransformPoint(lettering.position);

            appearance.Bones[HumanRig.Spine].localRotation = Quaternion.Euler(2f, 0f, 0f);
            appearance.Bones[HumanRig.Chest].localRotation = Quaternion.Euler(8f, 0f, 0f);

            // Where the skin at the lettering's height goes: its bones' moves blended by its weight.
            float height = look.ShirtTop - HelperShirt.LetteringDrop;
            BoneWeight weight = HumanRig.CapsuleWeight(height);
            Vector3 skin = Skinned(appearance, visual, weight, before);
            Vector3 after = visual.InverseTransformPoint(lettering.position);
            Assert.Less(Vector3.Distance(skin, after), 0.01f, "the lettering stays within a centimetre of the shirt it is printed on");
        }

        /// <summary>Where a point of the skin at <paramref name="tPose"/> (Visual space) goes with the bones as they are now.</summary>
        static Vector3 Skinned(CharacterAppearance appearance, Transform visual, BoneWeight weight, Vector3 tPose)
        {
            // The bind pose of a bone is its T-pose position without rotation.
            Vector3 Moved(int bone) => visual.InverseTransformPoint(appearance.Bones[bone].TransformPoint(tPose - appearance.TPose[bone]));

            Vector3 p = Moved(weight.boneIndex0) * weight.weight0;
            if (weight.weight1 > 0f)
                p += Moved(weight.boneIndex1) * weight.weight1;
            return p;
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

        T Track<T>(T created) where T : Object
        {
            m_Created.Add(created);
            return created;
        }
    }
}
