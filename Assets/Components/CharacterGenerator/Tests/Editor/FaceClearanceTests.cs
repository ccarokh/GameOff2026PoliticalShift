using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace PoliticalShift.Characters.Tests
{
    /// <summary>
    /// The face keeps clear of the hat and the cyclops' nose of its eye (#3656, the NPC review):
    /// the eyes stay below the edge every hat has in front of the face, the one big eye stays
    /// above the nose, the nose above the mouth - over many seeds - and every other figure
    /// looks as it did when it was rated.
    /// </summary>
    public class FaceClearanceTests
    {
        private const string CatalogPath = "Assets/Components/CharacterGenerator/Data/VoterPartCatalog.asset";
        private const int Seeds = 20000;

        private CharacterPartCatalog m_Catalog;

        [SetUp]
        public void SetUp()
        {
            m_Catalog = AssetDatabase.LoadAssetAtPath<CharacterPartCatalog>(CatalogPath);
            Assert.IsNotNull(m_Catalog, CatalogPath);
        }

        private CharacterPart HatOf(CharacterGenome genome)
        {
            SlotChoice hat = genome[CharacterSlot.Headwear];
            return hat.IsEmpty ? null : m_Catalog.Headwear.Parts[hat.Part];
        }

        [Test]
        public void EveryHat_KnowsItsEdgeInFrontOfTheFace_FromItsMeshes()
        {
            foreach (CharacterPart hat in m_Catalog.Headwear.Parts)
            {
                if (hat?.Prefab == null)
                    continue;

                string name = hat.Prefab.name;
                Assert.AreEqual(hat.Costume ? 0f : CharacterPart.FaceEdgeOf(hat.Prefab), hat.FaceEdge, 1e-4f, $"{name}: the catalog has read its meshes again");
                float[] strips = hat.Costume ? new float[0] : CharacterPart.FaceEdgesOf(hat.Prefab);
                Assert.AreEqual(strips.Length, hat.FaceEdges.Length, name);
                for (int i = 0; i < strips.Length; i++)
                    Assert.AreEqual(strips[i], hat.FaceEdges[i], 1e-4f, $"{name}, strip {i}");
                if (!hat.Costume)
                    Assert.That(hat.FaceEdge, Is.InRange(1.45f, 1.85f), $"{name}: somewhere above the eyes");
            }

            // The cap's brim slopes down to the forehead: there, not at its tip, the eyes must stay below it.
            CharacterPart cap = m_Catalog.Headwear.Parts.Find(p => p?.Prefab != null && p.Prefab.name == "Head_Prop_Cap_01");
            Assert.Less(cap.FaceEdge, cap.Bounds.min.y + 0.05f, "the cap's brim meets the face low");
        }

        [Test]
        public void WhatTheGeneratorUses_IsInThePlayerToo()
        {
            // The player has no UNITY_EDITOR: what CharacterGenome calls must not be in such a block
            // (#3656 broke the WebGL build that way). Only reading the meshes stays editor-only.
            string text = System.IO.File.ReadAllText("Assets/Components/CharacterGenerator/Scripts/CharacterPartCatalog.cs");
            var editorOnly = new System.Text.StringBuilder();
            bool inside = false;
            foreach (string line in text.Split('\n'))
            {
                string trimmed = line.Trim();
                if (trimmed.StartsWith("#if UNITY_EDITOR"))
                    inside = true;
                else if (trimmed.StartsWith("#endif"))
                    inside = false;
                else if (inside)
                    editorOnly.AppendLine(line);
            }

            foreach (string runtime in new[] { "public float EdgeOver(", "FaceHalfWidth =", "StrapDrop =", "public float[] FaceEdges", "public float FaceEdge;" })
            {
                StringAssert.Contains(runtime, text, runtime);
                StringAssert.DoesNotContain(runtime, editorOnly.ToString(), $"{runtime} is needed in the player");
            }
        }

        [Test]
        public void UnderAHat_TheEyesStayBelowItsEdge()
        {
            int checkedHats = 0, moved = 0;
            for (int seed = 1; seed <= Seeds; seed++)
            {
                CharacterGenome genome = CharacterGenome.Generate(m_Catalog, seed);
                CharacterPart hat = HatOf(genome);
                if (hat == null || hat.Costume || hat.FaceEdge <= 0f || !genome.Human.Enabled)
                    continue;

                // An outfit with a hat or a cowl of its own leaves this hat off (#3679).
                OutfitSettings outfit = m_Catalog.Human.FindOutfit(genome.Human.Outfit);
                if (outfit != null && (outfit.HasHat || outfit.HasCowl))
                    continue;

                HumanLook look = genome.Human;
                float radius = FaceRig.EyeRadius(look.Eyes);
                float eyeTop = FaceRig.EyeHeight(look) + radius;
                Assert.LessOrEqual(eyeTop, hat.EdgeOver(FaceRig.EyeSpacing(look.Eyes), radius) - CharacterGenome.HatClearance + 1e-4f,
                    $"seed {seed}: {look.Eyes} eyes under {hat.Prefab.name}");
                checkedHats++;
                moved += genome[CharacterSlot.Eyes].OffsetY < -m_Catalog.Eyes.OffsetYJitter - 1e-4f ? 1 : 0;
            }

            Assert.Greater(checkedHats, 2000, "many hats among the seeds");
            Assert.Greater(moved, 100, "the rule moves eyes - it is not idle");
        }

        [Test]
        public void TheCyclops_KeepsItsNoseBelowTheEye_AndAboveTheMouth_NeverTheGap()
        {
            int cyclopes = 0;
            for (int seed = 1; seed <= Seeds; seed++)
            {
                CharacterGenome genome = CharacterGenome.Generate(m_Catalog, seed);
                HumanLook look = genome.Human;
                if (!look.Enabled || look.Eyes != EyeStyle.Cyclops)
                    continue;

                cyclopes++;
                float eyeBottom = FaceRig.EyeHeight(look) - FaceRig.EyeRadius(EyeStyle.Cyclops);

                // The nose as CharacterAppearance builds it: a sphere scaled to 2 x NoseSize, an oval one flatter.
                float half = (look.Nose == NoseShape.Oval ? 1.6f : 2f) * look.NoseSize * 0.5f;
                float noseTop = look.NoseY + half;
                float noseBottom = look.NoseY - half;
                Assert.GreaterOrEqual(eyeBottom - noseTop, CharacterGenome.CyclopsNoseGap - 1e-4f, $"seed {seed}: the nose stays out of the eye");
                Assert.GreaterOrEqual(noseBottom - FaceRig.MouthHeight(look), CharacterGenome.NoseAboveMouth - 1e-4f, $"seed {seed}: the nose stays above the mouth");
                Assert.Greater(look.NoseSize, 0.03f, $"seed {seed}: a nose to see");
                Assert.AreNotEqual(MouthStyle.Gap, look.Mouth, $"seed {seed}: never the gap-toothed mouth");

                // The one eye at the usual height of the eyes, not low in the face like the kit's one-eyed part.
                Assert.Greater(FaceRig.EyeHeight(look), CharacterGenome.UsualEyeHeight - m_Catalog.Eyes.OffsetYJitter - 0.15f, $"seed {seed}");
            }

            Assert.Greater(cyclopes, 300, "enough cyclopes among the seeds");
        }

        [Test]
        public void TheGooglyEyes_SitAtTheUsualHeight_TheNoseBetweenThemAndTheMouth()
        {
            // #3675: the kit's googly part sits low in the face like the one-eyed part did; the
            // nose between eyes and mouth landed on the mouth (nose_mouth: 40 of 132 googly faces).
            int googly = 0;
            for (int seed = 1; seed <= Seeds; seed++)
            {
                CharacterGenome genome = CharacterGenome.Generate(m_Catalog, seed);
                HumanLook look = genome.Human;
                if (!look.Enabled || look.Eyes != EyeStyle.Googly)
                    continue;

                googly++;
                float half = look.NoseHalfHeight;
                float eyeBottom = FaceRig.EyeHeight(look) - FaceRig.EyeRadius(EyeStyle.Googly);
                Assert.GreaterOrEqual(eyeBottom - (look.NoseY + half), CharacterGenome.CyclopsNoseGap - 1e-4f, $"seed {seed}: the nose stays out of the eyes");
                Assert.GreaterOrEqual(look.NoseY - half - FaceRig.MouthHeight(look), CharacterGenome.NoseAboveMouth - 1e-4f, $"seed {seed}: the nose stays above the mouth");
                Assert.Greater(FaceRig.EyeHeight(look), CharacterGenome.UsualEyeHeight - m_Catalog.Eyes.OffsetYJitter - 0.15f, $"seed {seed}: not low in the face");
            }

            Assert.Greater(googly, 1000, "enough googly faces among the seeds");
        }

        [Test]
        public void TheCyclops_WearsNoGlasses()
        {
            // #3675: two lenses over the one eye looked odd in the NPC review.
            int cyclopes = 0;
            for (int seed = 1; seed <= Seeds; seed++)
            {
                CharacterGenome genome = CharacterGenome.Generate(m_Catalog, seed);
                if (CharacterGenome.FaceEyeStyle(CharacterGenome.PartName(m_Catalog, genome, CharacterSlot.Eyes), EyeStyle.Round) != EyeStyle.Cyclops)
                    continue;
                cyclopes++;
                Assert.IsTrue(genome[CharacterSlot.Eyewear].IsEmpty, $"seed {seed}: a cyclops without glasses");
            }

            Assert.Greater(cyclopes, 300);
        }

        [Test]
        public void UnderAnOutfitsOwnHat_TheEyesStayWhereTheyWere_AndGoDownAgainWhenTheSlotsHatIsWorn()
        {
            // #3679: the gat or the bat's cowl leaves the slot's hat off - the eyes had gone down for it all the same.
            CharacterGenome gat = CharacterGenome.Generate(m_Catalog, 87);
            Assert.AreEqual(Outfit.Hanbok, gat.Human.Outfit, "seed 87 wears the gat");
            Assert.AreEqual(0f, gat.EyesDropped, "no shift for the cap it doesn't wear");
            Assert.Greater(FaceRig.EyeHeight(gat.Human), CharacterGenome.UsualEyeHeight - m_Catalog.Eyes.OffsetYJitter - 1e-3f, "seed 87: the usual height");

            int ownHeadwear = 0, dressedAgain = 0;
            for (int seed = 1; seed <= Seeds; seed++)
            {
                CharacterGenome genome = CharacterGenome.Generate(m_Catalog, seed);
                OutfitSettings outfit = m_Catalog.Human.FindOutfit(genome.Human.Outfit);
                if (outfit == null || !(outfit.HasHat || outfit.HasCowl) || HatOf(genome) == null || HatOf(genome).FaceEdge <= 0f)
                    continue;

                ownHeadwear++;
                Assert.AreEqual(0f, genome.EyesDropped, $"seed {seed}: under its {genome.Human.Outfit}'s own headwear");

                // Dressed as a helper the outfit is gone, the slot's hat is worn: the eyes below its edge again.
                HelperShirt.Dress(genome, m_Catalog, new PaletteColor { Hue = 0.3f, Shade = 0.5f }, false);
                CharacterPart hat = HatOf(genome);
                if (hat == null || hat.Costume || !genome.Human.Enabled)
                    continue;
                dressedAgain++;
                float radius = FaceRig.EyeRadius(genome.Human.Eyes);
                Assert.LessOrEqual(FaceRig.EyeHeight(genome.Human) + radius,
                    hat.EdgeOver(FaceRig.EyeSpacing(genome.Human.Eyes), radius) - CharacterGenome.HatClearance + 1e-3f, $"seed {seed}: as a helper under {hat.Prefab.name}");
            }

            Assert.Greater(ownHeadwear, 20, "figures with the gat or the cowl over a hat of the slot");
            Assert.Greater(dressedAgain, 10);
        }

        /// <summary>Figures as they were rated in the NPC review (#3654), before #3656: what they are made of.</summary>
        private static readonly (int seed, string eyes, float offset, float scale, string mouth, string hat, NoseShape nose, MouthStyle mouthStyle, HairStyle hair, EyeStyle eyeStyle)[] Rated =
        {
            (842767505, "Eyes_Basic_Male_01", -0.018805f, 1.061891f, "Mouth_Laugh_01", "", NoseShape.Button, MouthStyle.Normal, HairStyle.Bald, EyeStyle.Round),
            (2112190555, "Eyes_Woble_01", -0.033294f, 0.966417f, "Mouth_Laugh_01", "", NoseShape.Sphere, MouthStyle.Normal, HairStyle.Quiff, EyeStyle.Googly),
            (2129848359, "Eyes_Basic_Male_01", -0.027612f, 1.138782f, "Mouth_Laugh_01", "", NoseShape.Bulb, MouthStyle.Normal, HairStyle.Bun, EyeStyle.Round),
            (622850866, "Eyes_Basic_Male_01", 0.047197f, 0.990625f, "Mouth_Laugh_01", "", NoseShape.Button, MouthStyle.Gap, HairStyle.Short, EyeStyle.Button),
            (1638698443, "Eyes_Woble_01", -0.008596f, 0.900198f, "Mouth_Laugh_01", "", NoseShape.Button, MouthStyle.Normal, HairStyle.Quiff, EyeStyle.Googly),
            (792657066, "Eyes_Basic_Male_01", 0.04618f, 1.081496f, "Mouth_Laugh_01", "", NoseShape.Button, MouthStyle.Normal, HairStyle.Short, EyeStyle.Round),
            (685949525, "Eyes_Basic_Male_01", 0.041373f, 0.93901f, "Mouth_Laugh_01", "Head_Prop_MelonHelmet", NoseShape.Sphere, MouthStyle.BuckTeeth, HairStyle.Bun, EyeStyle.Button),
            (877579139, "Eyes_Basic_Male_01", 0.046566f, 1.067899f, "Mouth_Laugh_01", "Head_Prop_TopHat", NoseShape.Button, MouthStyle.Normal, HairStyle.Short, EyeStyle.Button),
            (823590178, "Eyes_Basic_Male_01", 0.005982f, 0.935273f, "Mouth_Laugh_01", "Head_Prop_Cap_01", NoseShape.Oval, MouthStyle.Normal, HairStyle.Short, EyeStyle.Round),
            (328154668, "Eyes_Basic_Male_01", 0.011687f, 1.038568f, "Mouth_Laugh_01", "Head_Prop_Hat_Cowboy_01", NoseShape.Button, MouthStyle.Gap, HairStyle.Bun, EyeStyle.Round),
            (1102926549, "Eyes_Woble_01", 0.007997f, 0.907832f, "Mouth_Mustache_02", "Head_Prop_Cap_01", NoseShape.Button, MouthStyle.Normal, HairStyle.Quiff, EyeStyle.Googly),
            (1147391601, "Eyes_Basic_Male_01", 0.015933f, 1.088099f, "Mouth_Laugh_01", "Head_Prop_Cap_01", NoseShape.Oval, MouthStyle.Normal, HairStyle.Bob, EyeStyle.Round),
        };

        [Test]
        public void EveryOtherFigure_StaysAsItWasRated_OnlyEyesUnderABrimGoDown()
        {
            foreach (var rated in Rated)
            {
                CharacterGenome genome = CharacterGenome.Generate(m_Catalog, rated.seed);
                string at = $"seed {rated.seed}";
                Assert.AreEqual(rated.eyes, CharacterGenome.PartName(m_Catalog, genome, CharacterSlot.Eyes), at);
                Assert.AreEqual(rated.mouth, CharacterGenome.PartName(m_Catalog, genome, CharacterSlot.Mouth) ?? "", at);
                Assert.AreEqual(rated.hat, CharacterGenome.PartName(m_Catalog, genome, CharacterSlot.Headwear) ?? "", at);
                Assert.AreEqual(rated.scale, genome[CharacterSlot.Eyes].Scale, 1e-5f, at);
                Assert.AreEqual(rated.nose, genome.Human.Nose, at);
                Assert.AreEqual(rated.mouthStyle, genome.Human.Mouth, at);
                Assert.AreEqual(rated.hair, genome.Human.Hair, at);
                Assert.AreEqual(rated.eyeStyle, genome.Human.Eyes, at);

                float offset = genome[CharacterSlot.Eyes].OffsetY;
                CharacterPart hat = HatOf(genome);
                if (hat == null)
                {
                    Assert.AreEqual(rated.offset, offset, 1e-5f, $"{at}: no hat, the eyes where they were");
                    continue;
                }

                Assert.LessOrEqual(offset, rated.offset + 1e-5f, $"{at}: under a hat the eyes only go down");
                float rule = CharacterGenome.MaxEyeCenterBelow(hat, CharacterGenome.FaceEyeStyle(rated.eyes, EyeStyle.Round));
                bool wasTooHigh = CharacterGenome.FaceEyeCenter(m_Catalog, genome) - offset + rated.offset > rule + 1e-5f;
                if (!wasTooHigh)
                    Assert.AreEqual(rated.offset, offset, 1e-5f, $"{at}: low enough under its {hat.Prefab.name} already");
            }
        }
    }
}
