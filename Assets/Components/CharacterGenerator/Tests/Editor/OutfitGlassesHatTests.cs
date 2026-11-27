using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace PoliticalShift.Characters.Tests
{
    /// <summary>
    /// An outfit with its own glasses wears no hat that the ban list keeps off glasses: that hat
    /// is left out, every other hat and every other look stays as it is
    /// (CharacterGenome.DropHatOffOutfitGlasses).
    /// </summary>
    public class OutfitGlassesHatTests
    {
        const string CatalogPath = "Assets/Components/CharacterGenerator/Data/VoterPartCatalog.asset";
        const string Cap = "Head_Prop_Cap_01";

        [Test]
        public void TheLongCoat_BringsItsOwnGlasses()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<CharacterPartCatalog>(CatalogPath);
            Assert.IsNotNull(catalog, CatalogPath);
            OutfitSettings coat = catalog.Human.FindOutfit(Outfit.LongCoat);
            Assert.IsNotNull(coat);
            Assert.IsTrue(coat.HasGlasses, "the long coat comes with dark glasses");
        }

        [Test]
        public void DressedInTheLongCoat_NoCap_OtherHatsStay()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<CharacterPartCatalog>(CatalogPath);
            int capsDropped = 0, hatsKept = 0;
            for (int seed = 0; seed < 4000; seed++)
            {
                CharacterGenome plain = CharacterGenome.Generate(catalog, seed);
                string hat = CharacterGenome.PartName(catalog, plain, CharacterSlot.Headwear);

                CharacterGenome dressed = CharacterGenome.Generate(catalog, seed);
                dressed.Human = HumanLook.Dressed(dressed.Human, Outfit.LongCoat);
                CharacterGenome.DropHatOffOutfitGlasses(catalog, dressed);
                string worn = CharacterGenome.PartName(catalog, dressed, CharacterSlot.Headwear);

                if (hat == Cap)
                {
                    Assert.IsNull(worn, $"seed {seed}: no cap with the coat's glasses");
                    capsDropped++;
                }
                else
                {
                    Assert.AreEqual(hat, worn, $"seed {seed}: any other hat stays");
                    if (hat != null)
                        hatsKept++;
                }

                for (int i = 0; i < plain.Slots.Length; i++)
                {
                    if (i != (int)CharacterSlot.Headwear)
                        Assert.AreEqual(plain.Slots[i].Part, dressed.Slots[i].Part, $"seed {seed}: slot {i} untouched");
                }
            }

            Assert.Greater(capsDropped, 0, "the seeds do roll caps");
            Assert.Greater(hatsKept, 0, "and other hats");
        }

        [Test]
        public void OnlyGlasses_AndOnlyBannedHats()
        {
            var hat = new GameObject("Hat");
            var shades = new GameObject("Shades");
            var cowl = new GameObject("Cowl");
            var catalog = ScriptableObject.CreateInstance<CharacterPartCatalog>();
            try
            {
                catalog.Headwear.Parts.Add(new CharacterPart { Prefab = hat });
                catalog.Human.Outfits.Add(new OutfitSettings { Kind = Outfit.LongCoat, Head = shades, HeadIsEyewear = true });
                catalog.Human.Outfits.Add(new OutfitSettings { Kind = Outfit.Bat, Head = cowl, HeadIsEyewear = false });

                CharacterGenome Wearing(Outfit outfit)
                {
                    var genome = new CharacterGenome();
                    genome.Slots[(int)CharacterSlot.Headwear] = new SlotChoice { Part = 0, Scale = 1f };
                    genome.Human.Enabled = true;
                    genome.Human.Outfit = outfit;
                    CharacterGenome.DropHatOffOutfitGlasses(catalog, genome);
                    return genome;
                }

                Assert.IsFalse(Wearing(Outfit.LongCoat)[CharacterSlot.Headwear].IsEmpty, "no ban: the hat stays");

                catalog.Incompatible.Add(new PartPair { A = hat, B = shades });
                Assert.IsTrue(Wearing(Outfit.LongCoat)[CharacterSlot.Headwear].IsEmpty, "banned with the outfit's glasses: left out");
                Assert.IsFalse(Wearing(Outfit.Bat)[CharacterSlot.Headwear].IsEmpty, "an outfit without glasses: untouched");
                Assert.IsFalse(Wearing(Outfit.None)[CharacterSlot.Headwear].IsEmpty, "no outfit: untouched");

                var disabled = new CharacterGenome();
                disabled.Slots[(int)CharacterSlot.Headwear] = new SlotChoice { Part = 0, Scale = 1f };
                disabled.Human.Outfit = Outfit.LongCoat;
                CharacterGenome.DropHatOffOutfitGlasses(catalog, disabled);
                Assert.IsFalse(disabled[CharacterSlot.Headwear].IsEmpty, "a look without the human body wears no outfit");
            }
            finally
            {
                Object.DestroyImmediate(catalog);
                Object.DestroyImmediate(hat);
                Object.DestroyImmediate(shades);
                Object.DestroyImmediate(cowl);
            }
        }
    }
}
