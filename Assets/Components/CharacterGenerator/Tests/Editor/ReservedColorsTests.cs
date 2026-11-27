using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace PoliticalShift.Characters.Tests
{
    /// <summary>
    /// Clothes never roll the strong party red or party blue (#3506): those belong to the
    /// party markers. Pale, dark and gray tones and all other hues stay as rolled.
    /// </summary>
    public class ReservedColorsTests
    {
        [TestCase(0f, 0.5f)]
        [TestCase(0.97f, 0.45f)]
        [TestCase(0.62f, 0.5f)]
        [TestCase(0.67f, 0.6f)]
        public void StrongRedAndBlue_MoveToANeighbouringHue(float hue, float shade)
        {
            var color = new PaletteColor { Hue = hue, Shade = shade };
            Assert.IsTrue(ReservedColors.IsReserved(color));
            PaletteColor moved = ReservedColors.Avoid(color);
            Assert.IsFalse(ReservedColors.IsReserved(moved));
            Assert.AreEqual(shade, moved.Shade, "only the hue moves");
            float distance = Mathf.Abs(Mathf.DeltaAngle(hue * 360f, moved.Hue * 360f)) / 360f;
            Assert.Less(distance, 0.12f, "to the nearer neighbour, not across the wheel");
        }

        [TestCase(0f, 0.85f, false)] // pink
        [TestCase(0.62f, 0.2f, false)] // navy
        [TestCase(0.33f, 0.5f, false)] // green
        [TestCase(0.1f, 0.5f, false)] // orange
        [TestCase(0f, 0.5f, true)] // gray column: never reserved
        public void OtherColours_StayAsTheyAre(float hue, float shade, bool gray)
        {
            var color = new PaletteColor { Hue = hue, Shade = shade, Gray = gray };
            Assert.IsFalse(ReservedColors.IsReserved(color));
            PaletteColor kept = ReservedColors.Avoid(color);
            Assert.AreEqual(color.Hue, kept.Hue);
            Assert.AreEqual(color.Shade, kept.Shade);
        }

        [Test]
        public void GeneratedVoters_WearNoPartyColours()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<CharacterPartCatalog>("Assets/Components/CharacterGenerator/Data/VoterPartCatalog.asset");
            for (int seed = 1; seed <= 2000; seed++)
            {
                HumanLook look = CharacterGenome.Generate(catalog, seed).Human;
                Assert.IsFalse(ReservedColors.IsReserved(look.Shirt), $"shirt, seed {seed}");
                Assert.IsFalse(ReservedColors.IsReserved(look.Pants), $"pants, seed {seed}");
                Assert.IsFalse(ReservedColors.IsReserved(look.StripeTop), $"stripe, seed {seed}");
                Assert.IsFalse(ReservedColors.IsReserved(look.StripeBottom), $"stripe, seed {seed}");
            }
        }

        const string VoterCatalogPath = "Assets/Components/CharacterGenerator/Data/VoterPartCatalog.asset";

        [TestCase(true, 0.2f, true, 0.09f)]      // the uniform itself
        [TestCase(true, 0.45f, true, 0.15f)]     // mid-dark gray over black
        [TestCase(false, 0.15f, true, 0.1f)]     // near-black navy over black
        public void DarkShirtOverDarkTrousers_IsAUniform_AndTheShirtTurnsLight(bool shirtGray, float shirtShade, bool pantsGray, float pantsShade)
        {
            var shirt = new PaletteColor { Gray = shirtGray, Hue = 0.62f, Shade = shirtShade };
            var pants = new PaletteColor { Gray = pantsGray, Hue = 0.62f, Shade = pantsShade };
            Assert.IsTrue(ReservedColors.IsUniform(shirt, pants));
            PaletteColor moved = ReservedColors.AvoidUniform(shirt, pants);
            Assert.IsFalse(ReservedColors.IsUniform(moved, pants));
            Assert.AreEqual(1f - shirtShade, moved.Shade, 1e-6f, "mirrored to the light side");
            Assert.AreEqual(shirt.Gray, moved.Gray);
            Assert.AreEqual(shirt.Hue, moved.Hue);
            Assert.IsFalse(ReservedColors.IsReserved(moved), "never into a party colour");
        }

        [TestCase(true, 0.95f, true, 0.1f)]      // white shirt, black trousers
        [TestCase(true, 0.2f, false, 0.35f)]     // dark gray shirt, blue trousers
        [TestCase(false, 0.5f, true, 0.05f)]     // coloured shirt, black trousers
        [TestCase(false, 0.3f, false, 0.3f)]     // dark green over dark brown: coloured, not black
        public void OtherCombinations_StayAsRolled(bool shirtGray, float shirtShade, bool pantsGray, float pantsShade)
        {
            var shirt = new PaletteColor { Gray = shirtGray, Hue = 0.33f, Shade = shirtShade };
            var pants = new PaletteColor { Gray = pantsGray, Hue = 0.62f, Shade = pantsShade };
            Assert.IsFalse(ReservedColors.IsUniform(shirt, pants));
            Assert.AreEqual(shirtShade, ReservedColors.AvoidUniform(shirt, pants).Shade);
        }

        [Test]
        public void VoterCatalog_HasNoGuardGear()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<CharacterPartCatalog>(VoterCatalogPath);
            Assert.IsNotNull(catalog);
            var prefabs = new List<GameObject>();
            foreach (CharacterSlot slot in CharacterPartCatalog.Slots)
            {
                foreach (CharacterPart part in catalog.GetSlot(slot).Parts)
                    prefabs.Add(part.Prefab);
            }

            foreach (OutfitSettings outfit in catalog.Human.Outfits)
            {
                prefabs.Add(outfit.Body);
                prefabs.Add(outfit.Head);
            }

            foreach (GameObject prefab in prefabs)
            {
                if (prefab == null)
                    continue;
                StringAssert.DoesNotStartWith("Guard_", prefab.name);
                StringAssert.DoesNotContain("/Guard_", AssetDatabase.GetAssetPath(prefab));
            }
        }

        [Test]
        public void GeneratedVoters_NeverWearTheUniform()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<CharacterPartCatalog>(VoterCatalogPath);
            for (int seed = 1; seed <= 5000; seed++)
            {
                HumanLook look = CharacterGenome.Generate(catalog, seed).Human;

                // Tailcoat and bat costume are whole outfits of their own, not the guard's clothes.
                if (look.Outfit != Outfit.None)
                    continue;
                Assert.IsFalse(ReservedColors.IsUniform(look.Shirt, look.Pants), $"seed {seed}");
            }
        }

        [Test]
        public void DarkRolls_AreTurnedAwayFromTheUniform()
        {
            // Settings that would roll nothing but the uniform: the rule has to catch every one.
            var settings = new HumanBodySettings
            {
                ShirtColors = new List<PaletteColorRange> { new() { Name = "dark gray", Weight = 1f, Grayscale = true, ShadeMin = 0.1f, ShadeMax = 0.3f } },
                PantsColors = new List<PaletteColorRange> { new() { Name = "black", Weight = 1f, Grayscale = true, ShadeMin = 0.05f, ShadeMax = 0.15f } },
                Outfits = new List<OutfitSettings>(),
            };

            for (int seed = 1; seed <= 500; seed++)
            {
                HumanLook look = HumanLook.Generate(settings, seed, 1.3f, 1.5f, 1.05f, 1.15f);
                Assert.IsFalse(ReservedColors.IsUniform(look.Shirt, look.Pants), $"seed {seed}");
                Assert.IsTrue(look.Pants.Shade <= 0.15f, "the trousers stay as rolled");
                Assert.GreaterOrEqual(look.Shirt.Shade, 0.69f, $"seed {seed}: a light shirt instead");
            }
        }
    }
}
