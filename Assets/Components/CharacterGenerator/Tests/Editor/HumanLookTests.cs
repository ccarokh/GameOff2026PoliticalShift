using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace PoliticalShift.Characters.Tests
{
    /// <summary>
    /// EditMode tests for the procedural human look (#3493): same seed same look, the
    /// rules of the bands, the body mesh with sharp band edges, and headwear hiding ears
    /// and hair. No assets on the disk - catalog and parts are made on the fly.
    /// </summary>
    public class HumanLookTests
    {
        const float EyesBottom = 1.46f;
        const float EyesTop = 1.62f;
        const float MouthBottom = 1.12f;
        const float MouthTop = 1.24f;

        readonly List<Object> m_Created = new();

        [TearDown]
        public void TearDown()
        {
            foreach (Object created in m_Created)
                Object.DestroyImmediate(created);
            m_Created.Clear();
        }

        [Test]
        public void SameSeed_GivesTheSameLook()
        {
            var settings = new HumanBodySettings();
            for (int seed = -50; seed < 50; seed++)
            {
                HumanLook a = HumanLook.Generate(settings, seed, EyesBottom, EyesTop, MouthBottom, MouthTop);
                HumanLook b = HumanLook.Generate(settings, seed, EyesBottom, EyesTop, MouthBottom, MouthTop);
                Assert.AreEqual(JsonUtility.ToJson(a), JsonUtility.ToJson(b), $"seed {seed}");
            }
        }

        [Test]
        public void DifferentSeeds_LookDifferent()
        {
            var settings = new HumanBodySettings { Chance = 1f };
            var looks = new HashSet<string>();
            for (int seed = 0; seed < 40; seed++)
                looks.Add(JsonUtility.ToJson(HumanLook.Generate(settings, seed, EyesBottom, EyesTop, MouthBottom, MouthTop)));
            Assert.AreEqual(40, looks.Count);
        }

        [Test]
        public void Shirt_EndsBelowTheMouth_AndAboveItsLowerEdge()
        {
            var settings = new HumanBodySettings { Chance = 1f };
            for (int seed = 0; seed < 200; seed++)
            {
                HumanLook look = HumanLook.Generate(settings, seed, EyesBottom, EyesTop, MouthBottom, MouthTop);
                Assert.LessOrEqual(look.ShirtTop, MouthBottom - settings.MinGapBelowMouth + 1e-5f, $"seed {seed}");
                Assert.Less(look.ShirtBottom, look.ShirtTop, $"seed {seed}");
                Assert.Greater(look.NoseY, MouthTop, "nose above the mouth");
                Assert.Less(look.NoseY, EyesBottom, "nose below the eyes");
            }
        }

        [Test]
        public void ChanceZero_KeepsTheKitBody()
        {
            var settings = new HumanBodySettings { Chance = 0f };
            Assert.IsFalse(HumanLook.Generate(settings, 7, EyesBottom, EyesTop, MouthBottom, MouthTop).Enabled);
        }

        [Test]
        public void Genome_KitSlotsDoNotChange_WhenTheHumanSettingsChange()
        {
            CharacterPartCatalog catalog = Catalog();
            CharacterGenome before = CharacterGenome.Generate(catalog, 42);
            catalog.Human.Chance = 0.1f;
            catalog.Human.HairWeights = new[] { 1f, 0f, 0f, 0f, 0f };
            CharacterGenome after = CharacterGenome.Generate(catalog, 42);
            Assert.AreEqual(JsonUtility.ToJson(before.Slots[0]), JsonUtility.ToJson(after.Slots[0]));
            for (int i = 0; i < before.Slots.Length; i++)
                Assert.AreEqual(JsonUtility.ToJson(before.Slots[i]), JsonUtility.ToJson(after.Slots[i]), $"slot {i}");
        }

        [Test]
        public void BodyMesh_HasASharpEdgeAtEveryBand()
        {
            var look = new HumanLook
            {
                Enabled = true,
                Skin = new PaletteColor { Hue = 0.06f, Shade = 0.7f },
                Shirt = new PaletteColor { Gray = true, Shade = 1f },
                Pants = new PaletteColor { Hue = 0.62f, Shade = 0.3f },
                StripeTop = new PaletteColor { Hue = 0f, Shade = 0.45f },
                StripeBottom = new PaletteColor { Hue = 0.33f, Shade = 0.45f },
                ShirtTop = 0.9f,
                ShirtBottom = 0.6f,
                StripeTopWidth = 0.05f,
                StripeBottomWidth = 0.04f,
            };
            Mesh mesh = Track(HumanMeshBuilder.BuildBody(look));
            Vector3[] vertices = mesh.vertices;
            Vector2[] uvs = mesh.uv;

            foreach (float edge in new[] { 0.56f, 0.6f, 0.9f, 0.95f })
            {
                // At an edge there are two vertices at the same place with different colours.
                var colours = new HashSet<Vector2>();
                for (int i = 0; i < vertices.Length; i++)
                {
                    if (Mathf.Abs(vertices[i].y - edge) < 1e-4f && Mathf.Abs(vertices[i].x) < 1e-4f && vertices[i].z > 0f)
                        colours.Add(uvs[i]);
                }

                Assert.AreEqual(2, colours.Count, $"edge at {edge}");
            }

            Assert.AreEqual(0f, mesh.bounds.min.y, 1e-4f, "feet at 0");
            Assert.AreEqual(2f, mesh.bounds.max.y, 1e-4f, "top at 2");
        }

        [Test]
        public void Bands_WithoutStripes_AreTrousersShirtSkin()
        {
            var look = new HumanLook { ShirtTop = 0.9f, ShirtBottom = 0.6f, Skin = new PaletteColor { Shade = 0.7f } };
            List<(float From, PaletteColor Color)> bands = HumanMeshBuilder.Bands(look);
            Assert.AreEqual(3, bands.Count);
            Assert.AreEqual(0.6f, bands[1].From, 1e-5f);
            Assert.AreEqual(0.9f, bands[2].From, 1e-5f);
        }

        [Test]
        public void Appearance_BuildsHumanParts_AndHelmetsHideEarsAndHair()
        {
            CharacterPartCatalog catalog = Catalog();
            catalog.Human.Chance = 1f;
            catalog.Human.EarChance = 1f;
            catalog.Human.HairWeights = new[] { 0f, 1f, 0f, 0f, 0f };
            catalog.Headwear.Chance = 0f;

            var go = Track(new GameObject("Character"));
            var appearance = go.AddComponent<CharacterAppearance>();
            appearance.Initialize(catalog, 3);
            appearance.Generate(3);

            Transform visual = go.transform.Find("Visual");
            Transform body = visual.Find("Body");
            Assert.IsNotNull(body);
            Assert.AreEqual(HumanPart.Body | HumanPart.Limbs | HumanPart.Nose | HumanPart.Ears | HumanPart.Hair, appearance.HumanParts);
            Assert.AreEqual(1, body.GetComponentsInChildren<Renderer>().Length, "all human parts in one renderer");
            int withHair = body.GetComponent<SkinnedMeshRenderer>().sharedMesh.vertexCount;
            Assert.IsNotNull(appearance.GetAnchor(HumanAnchor.ShoulderLeft));
            Assert.IsNotNull(appearance.GetAnchor(HumanAnchor.HipRight));

            // A helmet: no ears, no hair.
            catalog.Headwear.Chance = 1f;
            foreach (CharacterPart part in catalog.Headwear.Parts)
            {
                part.HidesEars = true;
                part.HidesHair = true;
            }

            appearance.Generate(3);
            visual = LastVisual(go.transform);
            Assert.AreEqual(HumanPart.Body | HumanPart.Limbs | HumanPart.Nose, appearance.HumanParts);
            Assert.Less(visual.Find("Body").GetComponent<SkinnedMeshRenderer>().sharedMesh.vertexCount, withHair);
        }

        [Test]
        public void Appearance_KitBody_HasNoHumanParts()
        {
            CharacterPartCatalog catalog = Catalog();
            catalog.Human.Chance = 0f;
            var go = Track(new GameObject("Character"));
            var appearance = go.AddComponent<CharacterAppearance>();
            appearance.Initialize(catalog, 5);
            appearance.Generate(5);

            Assert.AreEqual(HumanPart.None, appearance.HumanParts);
            Assert.IsNull(appearance.GetAnchor(HumanAnchor.ShoulderLeft));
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

            return catalog;
        }

        static Transform LastVisual(Transform root)
        {
            Transform visual = null;
            foreach (Transform child in root)
            {
                if (child.name == "Visual")
                    visual = child;
            }

            return visual;
        }

        T Track<T>(T created) where T : Object
        {
            m_Created.Add(created);
            return created;
        }
    }
}
