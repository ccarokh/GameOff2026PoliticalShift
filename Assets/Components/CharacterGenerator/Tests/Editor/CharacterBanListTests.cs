using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace PoliticalShift.Characters.Tests
{
    /// <summary>
    /// The ban list of the character generator (#3535): pairs of parts in the catalog that are
    /// never rolled together - for now the cap and every pair of glasses (the peak pokes
    /// through all of them). The later part is rolled again, the same way for the same seed;
    /// with nothing left that fits, the slot stays empty - so a cap wearer never wears glasses.
    /// Every look without a banned pair stays exactly as it was.
    /// </summary>
    public class CharacterBanListTests
    {
        const string CatalogPath = "Assets/Components/CharacterGenerator/Data/VoterPartCatalog.asset";
        const int Seeds = 20000;
        const string Cap = "Head_Prop_Cap_01";
        const string Sunglasses = "Head_Prop_Sunglass_01";

        CharacterPartCatalog m_Catalog;
        CharacterPartCatalog m_Unbanned;

        [SetUp]
        public void SetUp()
        {
            m_Catalog = AssetDatabase.LoadAssetAtPath<CharacterPartCatalog>(CatalogPath);
            Assert.IsNotNull(m_Catalog, CatalogPath);
            m_Unbanned = Object.Instantiate(m_Catalog);
            m_Unbanned.Incompatible.Clear();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(m_Unbanned);
        }

        [Test]
        public void Catalog_BansTheCapWithEveryPairOfGlasses()
        {
            string[] glasses = m_Catalog.Eyewear.Parts.Select(p => p.Prefab.name).ToArray();
            CollectionAssert.AreEquivalent(new[] { Sunglasses, "Head_Prop_StarGlasses_Gold", "Head_Prop_StarGlasses_Silver" }, glasses,
                "the eyewear of the catalog - a new pair needs its own ban against the cap");

            Assert.AreEqual(glasses.Length, m_Catalog.Incompatible.Count, "only the cap against the glasses for now (#3535)");
            GameObject cap = m_Catalog.Headwear.Parts.Select(p => p.Prefab).Single(p => p != null && p.name == Cap);
            foreach (CharacterPart pair in m_Catalog.Eyewear.Parts)
            {
                Assert.IsTrue(m_Catalog.Clashes(cap, pair.Prefab), pair.Prefab.name);
                Assert.IsTrue(m_Catalog.Clashes(pair.Prefab, cap), $"{pair.Prefab.name}: either order");
            }

            Assert.IsFalse(m_Catalog.Clashes(cap, cap));
            foreach (CharacterPart hat in m_Catalog.Headwear.Parts.Where(p => p.Prefab != null && p.Prefab.name != Cap))
                Assert.IsFalse(m_Catalog.Clashes(hat.Prefab, m_Catalog.Eyewear.Parts[0].Prefab), $"{hat.Prefab.name} goes with glasses");
        }

        [Test]
        public void BannedPair_NeverRolled_OverManySeeds()
        {
            int clashesWithout = 0;
            for (int seed = 0; seed < Seeds; seed++)
            {
                Assert.IsFalse(HasBannedPair(CharacterGenome.Generate(m_Catalog, seed)), $"seed {seed}");
                if (HasBannedPair(CharacterGenome.Generate(m_Unbanned, seed)))
                    clashesWithout++;
            }

            Assert.Greater(clashesWithout, 50, "the test seeds do hit the pair without the ban list");
        }

        [Test]
        public void SameSeed_SameLook_AndLooksWithoutTheBannedPair_StayAsTheyWere()
        {
            int changed = 0;
            for (int seed = 0; seed < 3000; seed++)
            {
                string banned = JsonUtility.ToJson(CharacterGenome.Generate(m_Catalog, seed));
                Assert.AreEqual(banned, JsonUtility.ToJson(CharacterGenome.Generate(m_Catalog, seed)), $"seed {seed}: deterministic");

                CharacterGenome free = CharacterGenome.Generate(m_Unbanned, seed);
                if (HasBannedPair(free))
                {
                    changed++;
                    continue;
                }

                Assert.AreEqual(JsonUtility.ToJson(free), banned, $"seed {seed} had no banned pair and must not change");
            }

            Assert.Greater(changed, 0);
        }

        [Test]
        public void ACapWearer_NeverWearsGlasses_EveryoneElseKeepsTheirs()
        {
            int eyewear = 0, eyewearWithout = 0, capWithGlassesWithout = 0, headwear = 0, headwearWithout = 0;
            int sunglasses = 0, starGlasses = 0, capWithGlasses = 0;
            for (int seed = 0; seed < Seeds; seed++)
            {
                CharacterGenome a = CharacterGenome.Generate(m_Catalog, seed);
                CharacterGenome b = CharacterGenome.Generate(m_Unbanned, seed);
                if (!a[CharacterSlot.Eyewear].IsEmpty) eyewear++;
                if (!b[CharacterSlot.Eyewear].IsEmpty) eyewearWithout++;
                if (!a[CharacterSlot.Headwear].IsEmpty) headwear++;
                if (!b[CharacterSlot.Headwear].IsEmpty) headwearWithout++;
                if (!b[CharacterSlot.Eyewear].IsEmpty && CharacterGenome.PartName(m_Unbanned, b, CharacterSlot.Headwear) == Cap) capWithGlassesWithout++;

                string glasses = CharacterGenome.PartName(m_Catalog, a, CharacterSlot.Eyewear);
                if (glasses == Sunglasses) sunglasses++;
                else if (glasses != null) starGlasses++;
                if (glasses != null && CharacterGenome.PartName(m_Catalog, a, CharacterSlot.Headwear) == Cap) capWithGlasses++;
            }

            Assert.AreEqual(headwearWithout, headwear, "the headwear is not touched");
            Assert.AreEqual(0, capWithGlasses, "a cap and any glasses never come together");
            Assert.Greater(capWithGlassesWithout, 0, "the test seeds do roll cap wearers with glasses without the ban list");
            Assert.AreEqual(eyewearWithout - capWithGlassesWithout, eyewear, "only the cap wearers lose their glasses - the slot stays empty");
            Assert.Greater(sunglasses, Seeds / 100, "the sunglasses stay, without the cap");
            Assert.Greater(starGlasses, 0, "the star glasses stay, without the cap");
        }

        [Test]
        public void ACostumeWearer_NeverWearsGlasses_OverManySeeds()
        {
            Assert.Greater(m_Catalog.Headwear.Parts.Count(p => p.Costume), 0, "the catalog has costumes (banana, T-rex)");

            int costumes = 0;
            int glassesWithoutCostume = 0;
            for (int seed = 0; seed < Seeds; seed++)
            {
                CharacterGenome genome = CharacterGenome.Generate(m_Catalog, seed);
                SlotChoice hat = genome[CharacterSlot.Headwear];
                bool costume = !hat.IsEmpty && m_Catalog.Headwear.Parts[hat.Part].Costume;
                bool glasses = !genome[CharacterSlot.Eyewear].IsEmpty;
                if (costume)
                {
                    costumes++;
                    Assert.IsFalse(glasses, $"seed {seed}: glasses would poke out of the costume's face hole");
                }
                else if (glasses)
                {
                    glassesWithoutCostume++;
                }
            }

            Assert.Greater(costumes, 50, "the test seeds do roll costumes");
            Assert.Greater(glassesWithoutCostume, Seeds / 100, "everyone else keeps their glasses");
        }

        [Test]
        public void ACostume_KeepsTheGlassesOff_EvenWithoutABanList()
        {
            var costume = new GameObject("Costume");
            var glasses = new GameObject("Glasses");
            var catalog = ScriptableObject.CreateInstance<CharacterPartCatalog>();
            try
            {
                foreach (CharacterSlot slot in CharacterPartCatalog.Slots)
                    catalog.GetSlot(slot).Chance = 0f;
                catalog.Headwear.Chance = 1f;
                catalog.Headwear.Parts.Add(new CharacterPart { Prefab = costume });
                catalog.Eyewear.Chance = 1f;
                catalog.Eyewear.Parts.Add(new CharacterPart { Prefab = glasses });

                Assert.IsFalse(CharacterGenome.Generate(catalog, 7)[CharacterSlot.Eyewear].IsEmpty, "a plain hat: both");

                catalog.Headwear.Parts[0].Costume = true;
                for (int seed = 0; seed < 50; seed++)
                {
                    CharacterGenome genome = CharacterGenome.Generate(catalog, seed);
                    Assert.IsFalse(genome[CharacterSlot.Headwear].IsEmpty, "the costume stays");
                    Assert.IsTrue(genome[CharacterSlot.Eyewear].IsEmpty, "the glasses are left out");
                }
            }
            finally
            {
                Object.DestroyImmediate(catalog);
                Object.DestroyImmediate(costume);
                Object.DestroyImmediate(glasses);
            }
        }

        [Test]
        public void NothingElseFits_TheSlotStaysEmpty()
        {
            var cap = new GameObject("Cap");
            var glasses = new GameObject("Glasses");
            var catalog = ScriptableObject.CreateInstance<CharacterPartCatalog>();
            try
            {
                foreach (CharacterSlot slot in CharacterPartCatalog.Slots)
                    catalog.GetSlot(slot).Chance = 0f;
                catalog.Headwear.Chance = 1f;
                catalog.Headwear.Parts.Add(new CharacterPart { Prefab = cap });
                catalog.Eyewear.Chance = 1f;
                catalog.Eyewear.Parts.Add(new CharacterPart { Prefab = glasses });

                Assert.IsFalse(CharacterGenome.Generate(catalog, 7)[CharacterSlot.Eyewear].IsEmpty, "no ban list: both");

                catalog.Incompatible.Add(new PartPair { A = glasses, B = cap });
                for (int seed = 0; seed < 50; seed++)
                {
                    CharacterGenome genome = CharacterGenome.Generate(catalog, seed);
                    Assert.IsFalse(genome[CharacterSlot.Headwear].IsEmpty, "the earlier slot keeps its part");
                    Assert.IsTrue(genome[CharacterSlot.Eyewear].IsEmpty, "the later one is left out");
                }
            }
            finally
            {
                Object.DestroyImmediate(catalog);
                Object.DestroyImmediate(cap);
                Object.DestroyImmediate(glasses);
            }
        }

        bool HasBannedPair(CharacterGenome genome)
        {
            GameObject Prefab(CharacterSlot slot)
            {
                SlotChoice choice = genome[slot];
                PartSlot partSlot = m_Catalog.GetSlot(slot);
                return choice.IsEmpty ? null : partSlot.Parts[choice.Part].Prefab;
            }

            CharacterSlot[] slots = CharacterPartCatalog.Slots;
            return slots.Any(a => slots.Any(b => a < b && m_Catalog.Clashes(Prefab(a), Prefab(b))));
        }
    }
}
