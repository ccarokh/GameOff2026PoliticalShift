using NUnit.Framework;
using UnityEngine;

namespace PoliticalShift.Characters.Tests
{
    /// <summary>
    /// EditMode tests for the character generator: determinism of the genome, slot
    /// chances and weights, and that recoloring keeps parts inside their palette region.
    /// </summary>
    public class CharacterGenomeTests
    {
        CharacterPartCatalog m_Catalog;
        GameObject m_Prefab;

        [SetUp]
        public void SetUp()
        {
            m_Prefab = new GameObject("Part");
            m_Catalog = ScriptableObject.CreateInstance<CharacterPartCatalog>();
            foreach (CharacterSlot slot in CharacterPartCatalog.Slots)
            {
                PartSlot partSlot = m_Catalog.GetSlot(slot);
                partSlot.Chance = 1f;
                partSlot.Parts.Add(Part(1f, singleColor: true));
                partSlot.Parts.Add(Part(1f, singleColor: false));
                partSlot.Colors.Add(new PaletteColorRange { HueMin = 0.2f, HueMax = 0.4f });
            }
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(m_Catalog);
            Object.DestroyImmediate(m_Prefab);
        }

        CharacterPart Part(float weight, bool singleColor) => new()
        {
            Prefab = m_Prefab,
            Weight = weight,
            Footprint = singleColor
                ? new PaletteFootprint { Min = new Vector2(0.5f, 0.05f), Max = new Vector2(0.51f, 0.1f) }
                : new PaletteFootprint { Min = new Vector2(0.1f, 0.05f), Max = new Vector2(0.9f, 0.1f) },
        };

        [Test]
        public void Generate_SameSeed_GivesSameGenome()
        {
            for (int seed = 0; seed < 50; seed++)
            {
                string a = JsonUtility.ToJson(CharacterGenome.Generate(m_Catalog, seed));
                string b = JsonUtility.ToJson(CharacterGenome.Generate(m_Catalog, seed));
                Assert.AreEqual(a, b, $"seed {seed}");
            }
        }

        [Test]
        public void Generate_ChanceZero_LeavesSlotEmpty()
        {
            m_Catalog.Headwear.Chance = 0f;
            for (int seed = 0; seed < 50; seed++)
                Assert.IsTrue(CharacterGenome.Generate(m_Catalog, seed)[CharacterSlot.Headwear].IsEmpty);
        }

        [Test]
        public void Generate_ChangingOneSlot_KeepsTheOthers()
        {
            CharacterGenome before = CharacterGenome.Generate(m_Catalog, 1234);
            m_Catalog.Eyes.Chance = 0f;
            CharacterGenome after = CharacterGenome.Generate(m_Catalog, 1234);

            Assert.AreEqual(JsonUtility.ToJson(before[CharacterSlot.Body]), JsonUtility.ToJson(after[CharacterSlot.Body]));
            Assert.AreEqual(JsonUtility.ToJson(before[CharacterSlot.Mouth]), JsonUtility.ToJson(after[CharacterSlot.Mouth]));
            Assert.AreEqual(JsonUtility.ToJson(before[CharacterSlot.Eyewear]), JsonUtility.ToJson(after[CharacterSlot.Eyewear]));
        }

        [Test]
        public void Generate_OnlyRecolorsSingleColoredParts()
        {
            for (int seed = 0; seed < 100; seed++)
            {
                CharacterGenome genome = CharacterGenome.Generate(m_Catalog, seed);
                foreach (CharacterSlot slot in CharacterPartCatalog.Slots)
                {
                    SlotChoice choice = genome[slot];
                    bool single = m_Catalog.GetSlot(slot).Parts[choice.Part].Footprint.IsSingleColor;
                    Assert.AreEqual(single, choice.Recolored, $"seed {seed}, {slot}");
                }
            }
        }

        [Test]
        public void PickWeighted_SkipsZeroWeights()
        {
            float[] weights = { 0f, 2f, 0f, 1f };
            Assert.AreEqual(1, CharacterGenome.PickWeighted(weights, w => w, 0.0));
            Assert.AreEqual(1, CharacterGenome.PickWeighted(weights, w => w, 0.66));
            Assert.AreEqual(3, CharacterGenome.PickWeighted(weights, w => w, 0.67));
            Assert.AreEqual(3, CharacterGenome.PickWeighted(weights, w => w, 0.9999));
            Assert.AreEqual(-1, CharacterGenome.PickWeighted(new float[] { 0f }, w => w, 0.5));
        }

        [TestCase(0.0f, 0.0f)]
        [TestCase(0.96f, 0.3f)]
        [TestCase(0.5f, 0.11f)]
        [TestCase(0.99f, 0.0f)]
        [TestCase(0.99f, 0.3f)]
        public void TextureTransformFor_KeepsFootprintInsideItsRegion(float targetU, float targetV)
        {
            // Spread like the baked shading of a body.
            var footprint = new PaletteFootprint { Min = new Vector2(0.54f, 0.078f), Max = new Vector2(0.571f, 0.128f) };
            Vector4 st = CapsulePalette.TextureTransformFor(footprint, new Vector2(targetU, targetV));
            Vector2 min = CapsulePalette.Transform(footprint.Min, st);
            Vector2 max = CapsulePalette.Transform(footprint.Max, st);

            Assert.AreEqual(footprint.Size.y, max.y - min.y, 1e-5f, "shading spread is kept");
            Assert.GreaterOrEqual(min.y, 0f);
            Assert.LessOrEqual(max.y, CapsulePalette.ShadeTopV);
            if (CapsulePalette.IsGray(targetU))
            {
                Assert.IsTrue(CapsulePalette.IsGray(min.x) && max.x <= 1f, $"{min.x} .. {max.x}");
            }
            else
            {
                Assert.GreaterOrEqual(min.x, 0f);
                Assert.Less(max.x, CapsulePalette.HueStripEndU);
            }
        }
    }
}
