using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace PoliticalShift.Characters.Tests
{
    /// <summary>
    /// The hands in a costume (#3536): a costume part says which hands the voter wears in it -
    /// its own, the arms of the costume (sleeves and gloves in its colour) or none at all. The
    /// banana wears its own colour: no human skin shows on the arms or the hands. The T-rex has
    /// only its own modelled little arms: no arms, hands or sleeves of the figure at all. A
    /// helper whose costume HelperShirt takes off gets its own hands back.
    /// </summary>
    public class CostumeHandsTests
    {
        const string CatalogPath = "Assets/Components/CharacterGenerator/Data/VoterPartCatalog.asset";

        CharacterPartCatalog m_Catalog;
        GameObject m_Figure;

        [SetUp]
        public void SetUp()
        {
            m_Catalog = AssetDatabase.LoadAssetAtPath<CharacterPartCatalog>(CatalogPath);
            Assert.IsNotNull(m_Catalog, CatalogPath);
        }

        [TearDown]
        public void TearDown()
        {
            if (m_Figure != null)
                Object.DestroyImmediate(m_Figure);
        }

        [Test]
        public void HandColours_OwnHands_CostumeArms_OrNone()
        {
            var look = new HumanLook
            {
                Skin = new PaletteColor { Hue = 0.05f, Shade = 0.7f },
                Shirt = new PaletteColor { Hue = 0.6f, Shade = 0.5f },
            };
            var gloves = new PaletteColor { Hue = 0.15f, Shade = 0.5f };

            var own = HumanRig.HandColours(look, CostumeHands.Normal, gloves);
            Assert.AreEqual(look.Shirt, own.sleeve);
            Assert.AreEqual(look.Skin, own.forearm);
            Assert.AreEqual(look.Skin, own.hand);
            Assert.IsTrue(own.showHands);

            var costume = HumanRig.HandColours(look, CostumeHands.Gloves, gloves);
            Assert.AreEqual(gloves, costume.sleeve);
            Assert.AreEqual(gloves, costume.forearm);
            Assert.AreEqual(gloves, costume.hand);
            Assert.IsTrue(costume.showHands);

            var none = HumanRig.HandColours(look, CostumeHands.Hidden, gloves);
            Assert.IsFalse(none.showHands);
            Assert.AreNotEqual(look.Skin, none.forearm, "no skin below a short sleeve either");
        }

        [Test]
        public void Catalog_TheBananaWearsItsColour_TheTRexOnlyItsOwnArms_TheRestTheirOwnHands()
        {
            foreach (CharacterPart part in m_Catalog.Headwear.Parts.Concat(m_Catalog.Eyewear.Parts))
            {
                string name = part.Prefab != null ? part.Prefab.name : "?";
                if (name == "Head_Prop_Costume_TRex")
                {
                    Assert.AreEqual(CostumeHands.Hidden, part.Hands, $"{name}: only its own little arms");
                }
                else if (part.Costume)
                {
                    Assert.AreEqual(CostumeHands.Gloves, part.Hands, name);
                    Assert.Greater(part.HandColour.Shade, 0.2f, $"{name}: a colour is set");
                }
                else
                {
                    Assert.AreEqual(CostumeHands.Normal, part.Hands, name);
                }
            }

            Assert.AreEqual(2, m_Catalog.Headwear.Parts.Count(p => p.Costume), "T-rex and banana");
        }

        [TestCase("Head_Prop_Costume_Banana")]
        public void InACostume_NoHumanSkinOnArmsAndHands(string costume)
        {
            int seed = SeedWith(costume);
            CharacterAppearance appearance = Build(CharacterGenome.Generate(m_Catalog, seed));
            HumanLook look = appearance.Genome.Human;

            int skin = SkinVertices(appearance, look, out int armVertices);
            Assert.Greater(armVertices, 50, "the arms and hands are built");
            Assert.AreEqual(0, skin, $"seed {seed}: {skin} vertices of the arms and hands in skin colour");
        }

        [Test]
        public void ShowsArms_NotInACostumeWithArmsOfItsOwn()
        {
            Assert.IsTrue(HumanRig.ShowsArms(CostumeHands.Normal));
            Assert.IsTrue(HumanRig.ShowsArms(CostumeHands.Gloves));
            Assert.IsFalse(HumanRig.ShowsArms(CostumeHands.Hidden));
        }

        [Test]
        public void TheTRex_ShowsNoArmsHandsOrSleeves_OnlyItsOwn()
        {
            int seed = SeedWith("Head_Prop_Costume_TRex");
            CharacterAppearance appearance = Build(CharacterGenome.Generate(m_Catalog, seed));

            Assert.AreEqual(0, ArmVertices(appearance), $"seed {seed}: nothing of the figure moves with its arms - no sleeve, no forearm, no hand");
            Assert.IsNotNull(appearance.Bones[HumanRig.RightHand], "the bones are still there: the animation, the blows and the ragdoll go on unseen");

            int banana = SeedWith("Head_Prop_Costume_Banana");
            Object.DestroyImmediate(m_Figure);
            Assert.Greater(ArmVertices(Build(CharacterGenome.Generate(m_Catalog, banana))), 50, "the banana keeps its arms out of its sides");
        }

        [Test]
        public void WithoutACostume_TheOwnHandsStay()
        {
            int seed = Enumerable.Range(0, 5000).First(s =>
            {
                CharacterGenome g = CharacterGenome.Generate(m_Catalog, s);
                return g.Human.Enabled && g.Human.Outfit == Outfit.None && !IsCostume(g);
            });
            CharacterAppearance appearance = Build(CharacterGenome.Generate(m_Catalog, seed));
            Assert.Greater(SkinVertices(appearance, appearance.Genome.Human, out _), 0, "the mittens are skin");
        }

        [Test]
        public void HelperShirt_TakesTheCostumeOff_AndGivesTheOwnHandsBack()
        {
            int seed = SeedWith("Head_Prop_Costume_Banana");
            CharacterGenome genome = CharacterGenome.Generate(m_Catalog, seed);
            HelperShirt.Dress(genome, m_Catalog, new PaletteColor { Hue = 0.33f, Shade = 0.5f }, false);
            Assert.IsFalse(IsCostume(genome), "the costume is off");

            CharacterAppearance appearance = Build(genome);
            Assert.Greater(SkinVertices(appearance, appearance.Genome.Human, out _), 0, "its own hands again");
        }

        /// <summary>
        /// The arms of a costume come out of its sides (#3536): the shoulders sat on the body,
        /// deep inside the banana - a hanging or raised arm stayed hidden in it and only a stump
        /// of forearm poked out low at its side. The width is read from the costume's meshes.
        /// </summary>
        [Test]
        public void Catalog_Costumes_KnowHowWideTheyAreAtTheShoulders()
        {
            foreach (CharacterPart part in m_Catalog.Headwear.Parts.Where(p => p.Prefab != null))
            {
                string name = part.Prefab.name;
                if (!part.Costume)
                {
                    Assert.AreEqual(0f, part.ArmsOut, name);
                    continue;
                }

                Assert.AreEqual(CharacterPart.HalfWidthAtShoulders(part.Prefab), part.ArmsOut, 1e-4f, $"{name}: as read from its meshes");
                Assert.Greater(part.ArmsOut, HumanMeshBuilder.Radius + m_Catalog.Human.ArmRadius, $"{name}: wider than the body with its arms");
            }
        }

        [Test]
        public void BonePositions_ShouldersAtTheSidesOfACostume_NeverCloserThanOnTheBody()
        {
            HumanBodySettings settings = m_Catalog.Human;
            HumanLook look = CharacterGenome.Generate(m_Catalog, SeedWith("Head_Prop_Costume_Banana")).Human;
            Vector3[] body = HumanRig.BonePositions(look, settings);

            CollectionAssert.AreEqual(body, HumanRig.BonePositions(look, settings, 0f), "no costume: as before");
            CollectionAssert.AreEqual(body, HumanRig.BonePositions(look, settings, 0.2f), "a narrow one: the shoulders stay on the body");

            const float armsOut = 0.8f;
            Vector3[] costume = HumanRig.BonePositions(look, settings, armsOut);
            float reach = armsOut / body[HumanRig.RightUpperArm].x;
            float arm = settings.ArmLength * (1f + (reach - 1f) * HumanRig.CostumeArmGrowth);
            Assert.AreEqual(-armsOut, costume[HumanRig.LeftUpperArm].x, 1e-5f, "at the side of the costume");
            Assert.AreEqual(armsOut, costume[HumanRig.RightUpperArm].x, 1e-5f, "at the side of the costume");
            Assert.AreEqual(armsOut + arm, costume[HumanRig.RightHand].x, 1e-5f, "the arm grows by half the widening");
            Assert.Greater(arm, settings.ArmLength);
            Assert.Less(arm, settings.ArmLength * reach);
            Assert.AreEqual(body[HumanRig.RightUpperArm].y, costume[HumanRig.RightUpperArm].y, 1e-5f, "at the same height");
            foreach (int bone in new[] { HumanRig.Hips, HumanRig.Chest, HumanRig.Head, HumanRig.LeftFoot, HumanRig.RightFoot })
                Assert.AreEqual(body[bone], costume[bone], $"bone {bone} stays");
        }

        [TestCase("Head_Prop_Costume_TRex")]
        [TestCase("Head_Prop_Costume_Banana")]
        public void InACostume_TheShouldersSitAtItsSides(string costume)
        {
            CharacterPart part = m_Catalog.Headwear.Parts.First(p => p.Prefab != null && p.Prefab.name == costume);
            CharacterAppearance appearance = Build(CharacterGenome.Generate(m_Catalog, SeedWith(costume)));
            Transform visual = m_Figure.transform.Find("Visual");
            float left = visual.InverseTransformPoint(appearance.Bones[HumanRig.LeftUpperArm].position).x;
            float right = visual.InverseTransformPoint(appearance.Bones[HumanRig.RightUpperArm].position).x;
            float expected = part.ArmsOut;

            Assert.AreEqual(-expected, left, 0.03f, "left shoulder at the side of the costume");
            Assert.AreEqual(expected, right, 0.03f, "right shoulder at the side of the costume");
        }

        int SeedWith(string costume) => Enumerable.Range(0, 20000).First(s =>
        {
            CharacterGenome g = CharacterGenome.Generate(m_Catalog, s);
            return g.Human.Enabled && g.Human.Outfit == Outfit.None && CharacterGenome.PartName(m_Catalog, g, CharacterSlot.Headwear) == costume;
        });

        bool IsCostume(CharacterGenome genome)
        {
            SlotChoice hat = genome[CharacterSlot.Headwear];
            return !hat.IsEmpty && m_Catalog.Headwear.Parts[hat.Part].Costume;
        }

        CharacterAppearance Build(CharacterGenome genome)
        {
            m_Figure = new GameObject("CostumeHandsTests Figure");
            var appearance = m_Figure.AddComponent<CharacterAppearance>();
            appearance.Initialize(m_Catalog, genome.Seed);
            appearance.Apply(genome);
            return appearance;
        }

        /// <summary>Vertices of the figure's body mesh that move with an arm at all (any weight on an upper arm, a forearm or a hand).</summary>
        static int ArmVertices(CharacterAppearance appearance)
        {
            SkinnedMeshRenderer renderer = appearance.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                .First(r => r.sharedMesh != null && r.sharedMesh.name.Contains("Human Body"));
            int[] arm = { HumanRig.LeftUpperArm, HumanRig.LeftLowerArm, HumanRig.LeftHand, HumanRig.RightUpperArm, HumanRig.RightLowerArm, HumanRig.RightHand };
            int count = 0;
            foreach (BoneWeight w in renderer.sharedMesh.boneWeights)
            {
                if ((w.weight0 > 0f && arm.Contains(w.boneIndex0)) || (w.weight1 > 0f && arm.Contains(w.boneIndex1))
                    || (w.weight2 > 0f && arm.Contains(w.boneIndex2)) || (w.weight3 > 0f && arm.Contains(w.boneIndex3)))
                {
                    count++;
                }
            }

            return count;
        }

        /// <summary>Vertices of the forearms and hands (their main bone) in the skin colour; <paramref name="armVertices"/> all of them.</summary>
        static int SkinVertices(CharacterAppearance appearance, HumanLook look, out int armVertices)
        {
            SkinnedMeshRenderer renderer = appearance.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                .First(r => r.sharedMesh != null && r.sharedMesh.name.Contains("Human Body"));
            Mesh mesh = renderer.sharedMesh;
            Vector2[] uvs = mesh.uv;
            BoneWeight[] weights = mesh.boneWeights;
            Vector2 skin = look.Skin.ToUv();
            int[] arm = { HumanRig.LeftLowerArm, HumanRig.LeftHand, HumanRig.RightLowerArm, HumanRig.RightHand };
            int count = 0;
            armVertices = 0;
            for (int i = 0; i < uvs.Length; i++)
            {
                if (!arm.Contains(weights[i].boneIndex0) || weights[i].weight0 < 0.5f)
                    continue;
                armVertices++;
                if ((uvs[i] - skin).sqrMagnitude < 1e-8f)
                    count++;
            }

            return count;
        }
    }
}
