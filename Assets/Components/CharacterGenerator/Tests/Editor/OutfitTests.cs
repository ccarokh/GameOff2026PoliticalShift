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
        public void Dressed_NeverShowsAPartyColour([Values(Outfit.Tailcoat, Outfit.Bat, Outfit.LongCoat, Outfit.Lederhosen, Outfit.Hanbok)] Outfit kind)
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

        [Test]
        public void Apply_WithAHat_ReplacesTheHeadwear_AndKeepsHairAndEars()
        {
            CharacterPartCatalog catalog = Catalog();
            catalog.Human.EarChance = 1f;
            catalog.Human.HairWeights = new[] { 0f, 1f, 0f, 0f, 0f };
            catalog.Human.Outfits.Add(new OutfitSettings
                { Kind = Outfit.Hanbok, Chance = 1f, Body = Model("Robe"), Head = Model("Gat"), HeadIsHat = true });
            var go = Track(new GameObject("Voter"));
            var appearance = go.AddComponent<CharacterAppearance>();
            appearance.Initialize(catalog, 5);
            appearance.Generate(5);

            HumanLook look = appearance.Genome.Human;
            Transform visual = appearance.Bones[HumanRig.Hips].parent;
            Transform gat = appearance.Bones[HumanRig.Head].Find("Outfit Head");
            Assert.IsNotNull(gat);
            Assert.AreEqual(look.LegLift, visual.InverseTransformPoint(gat.position).y, 1e-4f, "kit space, on the legs");
            Assert.IsNull(appearance.Bones[HumanRig.Head].Find(nameof(CharacterSlot.Headwear)), "worn instead of the rolled hat");
            Assert.AreEqual(HumanPart.Hair | HumanPart.Ears, appearance.HumanParts & (HumanPart.Hair | HumanPart.Ears), "hair and ears stay");
        }

        [Test]
        public void Apply_SkinsABodyPieceWithAMesh_LikeTheBodyUnderIt()
        {
            // One triangle around the waist: y = 0 is the upper edge of the shirt.
            var mesh = Track(new Mesh
            {
                vertices = new[] { new Vector3(0f, 0f, 0.5f), new Vector3(0.1f, -0.2f, 0.5f), new Vector3(-0.1f, -HumanLook.OutfitLength, 0.5f) },
                normals = new[] { Vector3.forward, Vector3.forward, Vector3.forward },
                uv = new Vector2[3],
                triangles = new[] { 0, 1, 2 },
            });
            GameObject coat = Model("Coat");
            coat.AddComponent<MeshFilter>().sharedMesh = mesh;

            CharacterPartCatalog plain = Catalog();
            plain.Human.Outfits.Add(new OutfitSettings { Kind = Outfit.Tailcoat, Chance = 1f });
            CharacterPartCatalog dressed = Catalog();
            dressed.Human.Outfits.Add(new OutfitSettings { Kind = Outfit.Tailcoat, Chance = 1f, Body = coat });
            Mesh bare = Skin(plain, out _);
            Mesh skinned = Skin(dressed, out CharacterAppearance appearance);

            Assert.IsNull(appearance.Bones[HumanRig.Chest].Find("Outfit Body"), "no rigid part on the chest");
            Assert.AreEqual(bare.vertexCount + 3, skinned.vertexCount, "the piece is part of the body's mesh");

            HumanLook look = appearance.Genome.Human;
            Vector3[] vertices = skinned.vertices;
            BoneWeight[] weights = skinned.boneWeights;
            int found = 0;
            for (int i = 0; i < vertices.Length; i++)
            {
                float y = vertices[i].y - look.LegLift;
                if (Mathf.Abs(vertices[i].z - 0.5f) > 1e-4f || Mathf.Abs(vertices[i].x) > 0.11f || y > look.ShirtTop + 1e-4f
                    || y < look.ShirtTop - HumanLook.OutfitLength - 1e-4f)
                    continue;
                BoneWeight expected = HumanRig.CapsuleWeight(y);
                if (weights[i].boneIndex0 != expected.boneIndex0 || Mathf.Abs(weights[i].weight0 - expected.weight0) > 1e-4f)
                    continue;
                found++;
            }

            Assert.GreaterOrEqual(found, 3, "its vertices carry the capsule's weights at their height");
        }

        Mesh Skin(CharacterPartCatalog catalog, out CharacterAppearance appearance)
        {
            var go = Track(new GameObject("Voter"));
            appearance = go.AddComponent<CharacterAppearance>();
            appearance.Initialize(catalog, 5);
            appearance.Generate(5);
            return go.GetComponentInChildren<SkinnedMeshRenderer>().sharedMesh;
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
