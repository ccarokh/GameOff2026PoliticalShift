using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PoliticalShift.Characters;
using PoliticalShift.Voters;
using UnityEditor;
using UnityEngine;

/**
 * Voters are as tall as their genome says (#3630): built as the game builds them, from the game's
 * catalog, their heights spread over the whole range of VoterBodySize. Only a look that with its
 * hat or hair stands taller than MaxHeight shrinks, and never below MinHeight. VoterBodySizeTests
 * checks the sums; this checks real figures - the skinned body's bounds hold the face's effects
 * folded away above the head, and measured by them every voter shrank to about 1.67 m.
 */
public class VoterHeightTests
{
    private const string CatalogPath = "Assets/Components/CharacterGenerator/Data/VoterPartCatalog.asset";

    private CharacterPartCatalog m_Catalog;
    private readonly List<GameObject> m_Made = new();

    [SetUp]
    public void SetUp()
    {
        m_Catalog = AssetDatabase.LoadAssetAtPath<CharacterPartCatalog>(CatalogPath);
        Assert.IsNotNull(m_Catalog);
    }

    [TearDown]
    public void TearDown()
    {
        foreach (GameObject made in m_Made)
        {
            Object.DestroyImmediate(made);
        }

        m_Made.Clear();
    }

    private struct Fitted
    {
        public int Seed;
        public float Genome;
        public float Final;
        public float Top;
        public bool Hat;
    }

    /// <summary>The voter with <paramref name="seed"/> as VoterNpc.Create builds it: its genome's height, the fitted one and how tall it stands, all in all.</summary>
    private Fitted Fit(int seed, VoterBodySize size)
    {
        var go = new GameObject($"Voter {seed}");
        m_Made.Add(go);
        var appearance = go.AddComponent<CharacterAppearance>();
        appearance.Initialize(m_Catalog, seed);
        CharacterGenome genome = CharacterGenome.Generate(m_Catalog, seed);
        appearance.Apply(genome);
        Vector2 want = size.SizeFor(genome.BodyScale, m_Catalog.WidthRange, m_Catalog.HeightRange);
        Vector2 final = VoterNpc.FitBody(go.transform, appearance, m_Catalog, size);

        // How tall it stands: the head and hair of the body, every other part by its bounds.
        Transform visual = go.transform.Find("Visual");
        float top = visual.TransformPoint(new Vector3(0f, appearance.BodyTop, 0f)).y;
        foreach (Renderer part in visual.GetComponentsInChildren<Renderer>())
        {
            if (!(part is SkinnedMeshRenderer))
            {
                top = Mathf.Max(top, part.bounds.max.y);
            }
        }

        return new Fitted { Seed = seed, Genome = want.y, Final = final.y, Top = top, Hat = !genome[CharacterSlot.Headwear].IsEmpty };
    }

    private List<Fitted> Voters(int count)
    {
        // As the ticket measured them: seeds from new System.Random(7), human looks only.
        var random = new System.Random(7);
        var voters = new List<Fitted>();
        while (voters.Count < count)
        {
            int seed = random.Next(1, int.MaxValue);
            if (CharacterGenome.Generate(m_Catalog, seed).Human.Enabled)
            {
                voters.Add(Fit(seed, VoterBodySize.Default));
            }

            TearDown();
        }

        return voters;
    }

    [Test]
    public void TheHeights_SpreadOverTheWholeRange()
    {
        List<Fitted> voters = Voters(120);
        float low = voters.Min(v => v.Final);
        float high = voters.Max(v => v.Final);
        Assert.GreaterOrEqual(high - low, 0.15f, $"from {low:0.000} to {high:0.000} m");

        VoterBodySize size = VoterBodySize.Default;
        float third = (size.Height.y - size.MinBodyHeight) / 3f;
        Assert.Greater(voters.Count(v => v.Final < size.MinBodyHeight + third), 10, "short ones");
        Assert.Greater(voters.Count(v => v.Final >= size.MinBodyHeight + third && v.Final < size.Height.y - third), 10, "middling ones");
        Assert.Greater(voters.Count(v => v.Final >= size.Height.y - third), 10, "tall ones");
    }

    [Test]
    public void AVoterThatFits_IsAsTallAsItsGenome_OnlyTallerOnesShrink()
    {
        VoterBodySize size = VoterBodySize.Default;
        int asGenome = 0;
        foreach (Fitted voter in Voters(120))
        {
            string at = $"seed {voter.Seed}: genome {voter.Genome:0.000}, final {voter.Final:0.000}, top {voter.Top:0.000}";
            Assert.LessOrEqual(voter.Final, voter.Genome + 1e-4f, at);
            Assert.GreaterOrEqual(voter.Final, size.MinBodyHeight - 1e-4f, $"{at}: children don't vote");
            if (voter.Final > size.MinBodyHeight + 1e-3f)
            {
                Assert.LessOrEqual(voter.Top, size.MaxHeight + 1e-3f, $"{at}: no taller than MaxHeight, hat and all");
            }

            if (voter.Final < voter.Genome - 1e-3f)
            {
                // Shrunk: only to bring it down to MaxHeight - or to MinHeight, a tall hat sticking out.
                Assert.IsTrue(Mathf.Abs(voter.Top - size.MaxHeight) < 2e-3f || Mathf.Abs(voter.Final - size.MinBodyHeight) < 1e-3f, $"{at}: shrunk only to fit");
            }
            else
            {
                asGenome++;
            }
        }

        Assert.Greater(asGenome, 60, "most voters are as tall as their genome says");
    }

    [Test]
    public void BareHeaded_TheVotersOfTheTicket_KeepTheirHeight()
    {
        // Measured in the ticket: 1.83, 1.81 and 1.79 m tall by the genome, all came out at 1.67 m.
        foreach (int seed in new[] { 1214205864, 91104737, 822959691 })
        {
            Fitted voter = Fit(seed, VoterBodySize.Default);
            Assert.Greater(voter.Genome, 1.78f, $"seed {seed}");
            if (voter.Top < VoterBodySize.Default.MaxHeight)
            {
                Assert.AreEqual(voter.Genome, voter.Final, 1e-4f, $"seed {seed}: top {voter.Top:0.000}");
            }
            else
            {
                Assert.AreEqual(VoterBodySize.Default.MaxHeight, voter.Top, 2e-3f, $"seed {seed}: shrunk just to fit");
            }

            Assert.Greater(voter.Final, 1.72f, $"seed {seed}: tall, not 1.67 m");
        }
    }

    [Test]
    public void TheBodyTop_IsTheHead_NotTheFacesEffects()
    {
        foreach (int seed in Enumerable.Range(1, 40))
        {
            var go = new GameObject("Look");
            m_Made.Add(go);
            var appearance = go.AddComponent<CharacterAppearance>();
            appearance.Initialize(m_Catalog, seed);
            appearance.Generate(seed);
            if (!appearance.Genome.Human.Enabled)
            {
                continue;
            }

            float head = appearance.TPose[HumanRig.Head].y;
            float capsuleTop = HumanMeshBuilder.Height + appearance.Genome.Human.LegLift;
            Mesh mesh = go.GetComponentInChildren<SkinnedMeshRenderer>().sharedMesh;
            Assert.Greater(appearance.BodyTop, head, $"seed {seed}: above the head bone");
            Assert.GreaterOrEqual(appearance.BodyTop, capsuleTop - 1e-3f, $"seed {seed}: the whole capsule");
            Assert.Less(appearance.BodyTop, capsuleTop + 0.35f, $"seed {seed}: hair at most");
            Assert.Less(appearance.BodyTop, mesh.bounds.max.y - 0.1f, $"seed {seed}: the effects over the head don't count");
        }
    }
}
