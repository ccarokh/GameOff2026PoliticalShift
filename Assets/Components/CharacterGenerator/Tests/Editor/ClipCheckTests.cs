using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace PoliticalShift.Characters.Tests
{
    /// <summary>
    /// The clipping check (#3657): its geometry, the cases the NPC review found (a low cyclops
    /// eye in the nose, the cap over high eyes, the banana's belly), and the limits per pair -
    /// the guard rail the fixes of #3656 bring down to 0 for the pairs they fix.
    /// </summary>
    public class ClipCheckTests
    {
        private const string CatalogPath = "Assets/Components/CharacterGenerator/Data/VoterPartCatalog.asset";

        /// <summary>
        /// How many figures of the test seeds (voters 1-300, helpers 801-860) may clip per pair,
        /// as a share of those it is measured on. The values in the comments are what the check
        /// measured before the fixes (#3657); #3656 lowers what it fixes.
        /// </summary>
        private static readonly Dictionary<string, float> Limits = new()
        {
            ["eye_nose"] = 0.015f,      // 18 of 360: cyclops eyes in the nose - 5 since #3656, 3 since #3675: big noses under round eyes
            ["eye_mouth"] = 0f,         //  0 of 360
            ["nose_mouth"] = 0.02f,     // 33 of 360: a big nose over the mouth - 18 since #3656, 5 since #3675: the googly eyes sit at the usual height
            ["eye_hat"] = 0f,           // 59 of 145 hats: mostly the cap - 0 since #3656: the eyes stay below every hat's edge
            ["brow_hat"] = 0.72f,       // 85 of 145: brows under a hat - mostly fine to look at; 102 since #3675: the googly eyes' brows as high as the others'
            ["eyewear_hat"] = 0.75f,    //  9 of 13
            ["eye_outfithead"] = 0f,    //  0 of 18
            ["face_outside"] = 0f,      //  0 of 360
            ["face_sunk"] = 0f,         //  0 of 360
            ["costume_body"] = 0f,      //  4 of 8: every banana, no T-rex - 0 since #3675: the banana bends with the body
            ["outfit_body"] = 0f,       //  2 of 45: the lederhosen's pocket - 0 since #3675: it turns in less
        };

        /// <summary>The cases the NPC review found, on their own: pair, feature, value, the share allowed.</summary>
        private static readonly (string pair, string feature, string value, float limit)[] Cases =
        {
            ("eye_nose", "Augenstil", "Cyclops", 0f),                            // 16 of 24, 0 since #3656: the eye at the usual height, the nose below it
            ("eye_hat", "Kopfbedeckung", "Head_Prop_Cap_01", 0f),                // 41 of 52, 0 since #3656: the eyes below the brim
            ("costume_body", "Kostüm", "Head_Prop_Costume_Banana", 0f),          //  4 of 4, 0 since #3675: it bends with the body
            ("outfit_body", "Outfit", "Lederhosen", 0f),                         //  2 of 9, 0 since #3675: the pocket turns in less
            ("nose_mouth", "Augenstil", "Googly", 0f),                           // 40 of 132 in 1000 figures, 0 since #3675
            ("eye_nose", "Augenstil", "Googly", 0f),

            // Clean since the outfits bend with the body: they stay so.
            ("outfit_body", "Outfit", "Bat", 0f),                                //  0 of 8
            ("outfit_body", "Outfit", "Hanbok", 0f),                             //  0 of 10
            ("outfit_body", "Outfit", "Tailcoat", 0f),                           //  0 of 18
        };

        private CharacterPartCatalog m_Catalog;

        [SetUp]
        public void SetUp()
        {
            m_Catalog = AssetDatabase.LoadAssetAtPath<CharacterPartCatalog>(CatalogPath);
            Assert.IsNotNull(m_Catalog, CatalogPath);
        }

        private ClipResult Check(int seed, string kind = ClipCheck.Voter) => ClipCheck.Measure(m_Catalog, ClipCheck.Genome(m_Catalog, kind, seed), kind);

        private static ClipCheck.Triangle[] Square(float x, float y, float size) => new[]
        {
            new ClipCheck.Triangle(new Vector3(x, y, 0f), new Vector3(x + size, y, 0f), new Vector3(x + size, y + size, 0f)),
            new ClipCheck.Triangle(new Vector3(x, y, 0f), new Vector3(x + size, y + size, 0f), new Vector3(x, y + size, 0f)),
        };

        [Test]
        public void TheRaster_TellsHowMuchTwoPartsCoverEachOther()
        {
            var raster = new ClipRaster(new Rect(0f, 0f, 1f, 1f), 0.01f);
            ClipRaster.Mask a = raster.Fill(Square(0.2f, 0.2f, 0.2f));
            ClipRaster.Mask b = raster.Fill(Square(0.3f, 0.2f, 0.2f));
            ClipRaster.Mask far = raster.Fill(Square(0.7f, 0.7f, 0.1f));
            Assert.AreEqual(0.5f, a.Overlap(b), 0.08f, "half of the one lies on the other");
            Assert.AreEqual(0f, a.Overlap(far));
            Assert.AreEqual(1f, far.Covered(raster.Fill(Square(0.6f, 0.6f, 0.3f))), 0.01f, "all of it hidden");

            // The band right above a part: a peak just over the eye counts, one higher up doesn't.
            ClipRaster.Mask eye = raster.Fill(Square(0.2f, 0.2f, 0.1f));
            ClipRaster.Mask band = eye.Above(raster, 0.05f);
            Assert.Greater(band.Shared(raster.Fill(Square(0.2f, 0.32f, 0.1f))), 0, "2 cells above");
            Assert.AreEqual(0, band.Shared(raster.Fill(Square(0.2f, 0.4f, 0.1f))), "10 cells above");
        }

        [Test]
        public void WhatOfAHatLiesInsideTheHead_HidesNothing()
        {
            // A band round the head at the height of the eyes, like a cap's inner band (#3657):
            // inside the head (z 0.33-0.39, the skin is at about 0.47 there) it hides nothing,
            // the same band in front of the face does.
            var raster = new ClipRaster(new Rect(-0.8f, 0.6f, 1.6f, 2.0f), 0.005f);
            ClipCheck.Triangle[] Band(float z) => new[]
            {
                new ClipCheck.Triangle(new Vector3(-0.2f, 1.48f, z - 0.03f), new Vector3(0.2f, 1.48f, z - 0.03f), new Vector3(0.2f, 1.52f, z + 0.03f)),
                new ClipCheck.Triangle(new Vector3(-0.2f, 1.48f, z - 0.03f), new Vector3(0.2f, 1.52f, z + 0.03f), new Vector3(-0.2f, 1.52f, z + 0.03f)),
            };

            Assert.AreEqual(0, ClipCheck.InFront(raster, Band(0.36f), 0.3f, 0f).Count, "inside the head");
            Assert.Greater(ClipCheck.InFront(raster, Band(0.6f), 0.3f, 0f).Count, 0, "in front of the face");
            Assert.AreEqual(0, ClipCheck.InFront(raster, Band(0.6f), 0.7f, 0f).Count, "behind the eyes' back");
            Assert.Greater(ClipCheck.InFront(raster, Band(0.36f), 0.3f, -0.4f).Count, 0, "the same band on shorter legs lies above the head");
        }

        [Test]
        public void TheCasesTheReviewFound_AreFound()
        {
            // Seeds rejected in the NPC review: the cyclops eye in the nose and the cap over high
            // eyes were found - and are fixed since #3656.
            foreach (int seed in new[] { 5547744, 755961852 })
                Assert.IsFalse(Check(seed).ClipsIn("eye_nose"), $"{seed}: the cyclops eye clear of the nose (#3656)");
            foreach (int seed in new[] { 473932695, 350544998 })
                Assert.IsFalse(Check(seed).ClipsIn("eye_hat"), $"{seed}: the eyes below the cap's brim (#3656)");
            foreach (int seed in new[] { 45966311, 853388103 })
                Assert.IsFalse(Check(seed).ClipsIn("costume_body"), $"{seed}: the belly inside the banana, idling and walking (#3675)");
            foreach (int seed in new[] { 57, 500, 231, 416, 414 })
                Assert.IsFalse(Check(seed).ClipsIn("outfit_body"), $"{seed}: the lederhosen's pocket out of the belly (#3675)");

            ClipResult clean = Check(3);
            Assert.IsTrue(clean.human);
            Assert.IsFalse(clean.Clips, "seed 3: " + string.Join(", ", clean.metrics.Where(m => m.clips).Select(m => m.id)));
        }

        [Test]
        public void TheBanana_BendsWithTheBody_TheTRexHangsOnTheChest()
        {
            // #3675: the banana is skinned on the body's bones, so the belly can't come out of it;
            // the T-rex stays rigid on the chest - its balloon is tied to it.
            foreach (CharacterPart part in m_Catalog.Headwear.Parts.Where(p => p?.Prefab != null && p.Costume))
            {
                bool banana = part.Prefab.name == "Head_Prop_Costume_Banana";
                Assert.AreEqual(banana, part.BendsWithBody, part.Prefab.name);
                if (banana)
                    Assert.IsTrue(part.Prefab.GetComponentsInChildren<MeshFilter>().All(f => f.sharedMesh.isReadable), "Read/Write on the banana's mesh");
            }

            foreach (int seed in new[] { 45966311, 853388103 })
            {
                CharacterGenome genome = ClipCheck.Genome(m_Catalog, ClipCheck.Voter, seed);
                var figure = new GameObject("banana");
                try
                {
                    var appearance = figure.AddComponent<CharacterAppearance>();
                    appearance.Initialize(m_Catalog, seed);
                    appearance.Apply(genome);
                    Transform visual = figure.transform.Find("Visual");
                    Assert.AreEqual("Body", visual.GetComponentInChildren<SkinnedMeshRenderer>().name, "the body is the figure's first skinned renderer");
                    Transform costume = appearance.Bones[HumanRig.Chest].Find(nameof(CharacterSlot.Headwear));
                    Assert.IsNotNull(costume, "the costume's pivot on the chest");
                    Assert.Greater(costume.GetComponentsInChildren<SkinnedMeshRenderer>().Length, 0, "the costume skinned");
                    Assert.AreEqual(0, costume.GetComponentsInChildren<MeshRenderer>().Length, "no rigid copy of it");
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(figure);
                }
            }
        }

        [Test]
        public void EveryPair_StaysWithinItsLimit()
        {
            var results = new List<ClipResult>();
            for (int seed = 1; seed <= 300; seed++)
                results.Add(Check(seed));
            for (int seed = 801; seed <= 860; seed++)
                results.Add(Check(seed, ClipCheck.Helper));

            var rates = new List<string>();
            var over = new List<string>();
            foreach (var (pair, _) in ClipCheck.Pairs)
            {
                var (clipping, measured) = ClipReport.Rate(results, pair);
                float rate = measured > 0 ? (float)clipping / measured : 0f;
                rates.Add($"{pair} {clipping}/{measured}");
                if (rate > Limits[pair] + 1e-6f)
                    over.Add($"{pair}: {clipping} of {measured} ({rate:P1}), limit {Limits[pair]:P0}");
            }

            foreach (var (pair, feature, value, limit) in Cases)
            {
                var (clipping, measured) = ClipReport.Rate(results.Where(r => r.Feature(feature) == value), pair);
                Assert.Greater(measured, 0, $"{feature} = {value} among the test seeds");
                float rate = (float)clipping / measured;
                rates.Add($"{pair} with {value} {clipping}/{measured}");
                if (rate > limit + 1e-6f)
                    over.Add($"{pair} with {value}: {clipping} of {measured} ({rate:P1}), limit {limit:P0}");
            }

            Assert.IsEmpty(over, "measured: " + string.Join("; ", rates));
        }

        [Test]
        public void TheReport_SetsTheRateInsideAgainstTheRateOutside()
        {
            var results = new List<ClipResult>();
            for (int i = 0; i < 20; i++)
            {
                var result = new ClipResult { seed = i, kind = ClipCheck.Voter, human = true };
                bool cyclops = i < 10;
                result.Set("Augenstil", cyclops ? "Cyclops" : "Round");
                result.Set("Kostüm", "–");
                result.Add("eye_nose", cyclops ? 0.3f : 0f, cyclops && i % 2 == 0, string.Empty);
                results.Add(result);
            }

            List<ClipReport.Combination> singles = ClipReport.Combinations(results, "eye_nose", false, 5);
            ClipReport.Combination top = singles[0];
            Assert.AreEqual("Augenstil = Cyclops", top.Name);
            Assert.AreEqual((10, 5, 0.5f, 0f), (top.Count, top.Clipping, top.Inside, top.Outside));
            Assert.IsFalse(singles.Any(c => c.Name == "Kostüm = –"), "a feature every figure has says nothing");
            StringAssert.Contains("| Augenstil = Cyclops | 10 | 5 | 50.0 % | 0.0 % | +50 Pkt. |",
                ClipReport.Markdown(results, "test", null, null));
        }

        [Test]
        public void ARun_WritesTheReportAndOneLinePerFigure()
        {
            string folder = Path.Combine(Path.GetTempPath(), "ClipCheckTests-" + Guid.NewGuid().ToString("N"));
            try
            {
                ClipCheckMenu.Run(10, 1, false, folder, false, false);
                string[] lines = File.ReadAllLines(Path.Combine(folder, "results.jsonl"));
                Assert.AreEqual(10, lines.Length);
                Assert.AreEqual(1, JsonUtility.FromJson<ClipResult>(lines[0]).seed);
                Assert.AreEqual(ClipCheck.Helper, JsonUtility.FromJson<ClipResult>(lines[9]).kind, "one in five a helper");
                StringAssert.Contains("# Clipping-Prüfung", File.ReadAllText(Path.Combine(folder, "report.md")));
            }
            finally
            {
                if (Directory.Exists(folder))
                    Directory.Delete(folder, true);
            }
        }
    }
}
