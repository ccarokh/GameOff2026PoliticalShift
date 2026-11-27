using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace PoliticalShift.Characters.Tests
{
    /// <summary>
    /// EditMode tests for the outfits (tailcoat, bat costume): they never show a party
    /// colour, rolling them leaves everybody else as they were, and their models hang on
    /// the right bones. No assets on the disk - catalog and models are made on the fly.
    /// </summary>
    public class OutfitTests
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
        public void Dressed_NeverShowsAPartyColour([Values(Outfit.Tailcoat, Outfit.Bat, Outfit.LongCoat)] Outfit kind)
        {
            CharacterPartCatalog catalog = Catalog();
            for (int seed = 0; seed < 40; seed++)
            {
                HumanLook look = HumanLook.Dressed(CharacterGenome.Generate(catalog, seed).Human, kind);
                Assert.AreEqual(kind, look.Outfit);
                foreach (PaletteColor colour in new[] { look.Shirt, look.Pants, look.StripeTop, look.StripeBottom, look.Shoes })
                    Assert.IsFalse(ReservedColors.IsReserved(colour), $"seed {seed}");
                Assert.IsTrue(look.LongSleeves);
                Assert.AreEqual(HumanLook.OutfitLength, look.ShirtTop - look.ShirtBottom, 1e-5f, "the models are built for this length");
            }
        }

        [Test]
        public void Generate_WithoutOutfit_LooksAsWithoutTheSettings()
        {
            CharacterPartCatalog plain = Catalog();
            CharacterPartCatalog withOutfits = Catalog();
            withOutfits.Human.Outfits.Add(new OutfitSettings { Kind = Outfit.Tailcoat, Chance = 0.3f });
            withOutfits.Human.Outfits.Add(new OutfitSettings { Kind = Outfit.Bat, Chance = 0.3f });

            var seen = new HashSet<Outfit>();
            for (int seed = 0; seed < 200; seed++)
            {
                HumanLook look = CharacterGenome.Generate(withOutfits, seed).Human;
                seen.Add(look.Outfit);
                if (look.Outfit == Outfit.None)
                    Assert.AreEqual(JsonUtility.ToJson(CharacterGenome.Generate(plain, seed).Human), JsonUtility.ToJson(look), $"seed {seed}");
            }

            Assert.AreEqual(3, seen.Count, "all three are rolled");
        }

        [Test]
        public void Apply_PutsTheOutfitOnChestAndHead_AndLeavesTheHatOut()
        {
            CharacterPartCatalog catalog = Catalog();
            catalog.Human.Outfits.Add(new OutfitSettings { Kind = Outfit.Bat, Chance = 1f, Body = Model("Cape"), Head = Model("Cowl") });
            var go = Track(new GameObject("Voter"));
            var appearance = go.AddComponent<CharacterAppearance>();
            appearance.Initialize(catalog, 5);
            appearance.Generate(5);

            HumanLook look = appearance.Genome.Human;
            Assert.AreEqual(Outfit.Bat, look.Outfit);
            Transform visual = appearance.Bones[HumanRig.Hips].parent;
            Transform body = appearance.Bones[HumanRig.Chest].Find("Outfit Body");
            Transform head = appearance.Bones[HumanRig.Head].Find("Outfit Head");
            Assert.IsNotNull(body);
            Assert.IsNotNull(head);
            Assert.AreEqual(look.ShirtTop + look.LegLift, visual.InverseTransformPoint(body.position).y, 1e-4f);
            Assert.AreEqual(look.LegLift, visual.InverseTransformPoint(head.position).y, 1e-4f);

            Assert.IsFalse(appearance.Genome[CharacterSlot.Headwear].IsEmpty, "the seed rolled a hat");
            Assert.IsNull(appearance.Bones[HumanRig.Head].Find(nameof(CharacterSlot.Headwear)), "but the cowl is worn instead");
            Assert.AreEqual(HumanPart.None, appearance.HumanParts & (HumanPart.Hair | HumanPart.Ears), "nothing pokes through the cowl");
        }

        [Test]
        public void Apply_WithoutHeadPiece_KeepsTheHat()
        {
            CharacterPartCatalog catalog = Catalog();
            catalog.Human.Outfits.Add(new OutfitSettings { Kind = Outfit.Tailcoat, Chance = 1f, Body = Model("Coat") });
            var go = Track(new GameObject("Voter"));
            var appearance = go.AddComponent<CharacterAppearance>();
            appearance.Initialize(catalog, 5);
            appearance.Generate(5);

            Assert.IsNotNull(appearance.Bones[HumanRig.Chest].Find("Outfit Body"));
            Assert.IsNull(appearance.Bones[HumanRig.Head].Find("Outfit Head"));
            Assert.IsNotNull(appearance.Bones[HumanRig.Head].Find(nameof(CharacterSlot.Headwear)), "a top hat goes with it");
        }

        [Test]
        public void Apply_WithGlasses_PutsThemOnTheEyes_AndKeepsHatAndHair()
        {
            CharacterPartCatalog catalog = Catalog();
            catalog.Human.Outfits.Add(new OutfitSettings
                { Kind = Outfit.LongCoat, Chance = 1f, Body = Model("Coat"), Head = Model("Shades"), HeadIsEyewear = true });
            var go = Track(new GameObject("Voter"));
            var appearance = go.AddComponent<CharacterAppearance>();
            appearance.Initialize(catalog, 5);
            appearance.Generate(5);

            HumanLook look = appearance.Genome.Human;
            Transform visual = appearance.Bones[HumanRig.Hips].parent;
            Transform shades = appearance.Bones[HumanRig.Head].Find("Outfit Head");
            Assert.IsNotNull(shades);
            Assert.AreEqual(FaceRig.EyeHeight(look) + look.LegLift, visual.InverseTransformPoint(shades.position).y, 1e-4f);
            Assert.IsNotNull(appearance.Bones[HumanRig.Head].Find(nameof(CharacterSlot.Headwear)), "the hat stays");
            Assert.IsNull(appearance.Bones[HumanRig.Head].Find(nameof(CharacterSlot.Eyewear)), "no second pair of glasses");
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

        GameObject Model(string name) => Track(new GameObject(name));

        T Track<T>(T created) where T : Object
        {
            m_Created.Add(created);
            return created;
        }
    }
}
