using System.Linq;
using NUnit.Framework;
using PoliticalShift.Characters;
using PoliticalShift.DebugTools;
using PoliticalShift.Voters;
using UnityEditor;
using UnityEngine;

/**
 * The costume debug key (#3536, F9 on the VoterSpawner): it finds a seed whose voter really
 * wears the banana or the T-rex - not one whose party cap or bat cowl takes it off again.
 */
public class CostumeDebugRulesTests
{
    private const string CatalogPath = "Assets/Components/CharacterGenerator/Data/VoterPartCatalog.asset";

    private CharacterPartCatalog m_Catalog;
    private GameObject m_Figure;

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
        {
            Object.DestroyImmediate(m_Figure);
        }
    }

    [Test]
    public void Costumes_TheBananaAndTheTRex()
    {
        var names = CostumeDebugRules.Costumes(m_Catalog).Select(i => m_Catalog.Headwear.Parts[i].Prefab.name).ToList();
        CollectionAssert.AreEquivalent(new[] { "Head_Prop_Costume_Banana", "Head_Prop_Costume_TRex" }, names);
    }

    [TestCase("Head_Prop_Costume_Banana", 1)]
    [TestCase("Head_Prop_Costume_TRex", 1)]
    [TestCase("Head_Prop_Costume_Banana", 123456789)]
    [TestCase("Head_Prop_Costume_TRex", 987654321)]
    public void SeedWearing_TheVoterReallyWearsIt(string costume, int from)
    {
        int part = m_Catalog.Headwear.Parts.FindIndex(p => p.Prefab != null && p.Prefab.name == costume);
        int seed = CostumeDebugRules.SeedWearing(m_Catalog, part, from);
        Assert.GreaterOrEqual(seed, from);

        // As VoterNpc.Create dresses a voter with a leaning: a party cap would replace the hat.
        CharacterGenome genome = CharacterGenome.Generate(m_Catalog, seed);
        VoterPartyMarkers.PrepareGenome(genome, VoterPartyMarkers.Roll(seed));
        Assert.AreEqual(part, genome[CharacterSlot.Headwear].Part, "no party cap in its place");

        m_Figure = new GameObject("CostumeDebugRulesTests Figure");
        var appearance = m_Figure.AddComponent<CharacterAppearance>();
        appearance.Initialize(m_Catalog, seed);
        appearance.Apply(genome);
        Assert.IsTrue(m_Figure.GetComponentsInChildren<Transform>(true).Any(t => t.name == nameof(CharacterSlot.Headwear)),
            "the costume is built - no cowl of an outfit instead");
    }

    [Test]
    public void SeedWearing_NothingToFind_MinusOne()
    {
        Assert.AreEqual(-1, CostumeDebugRules.SeedWearing(null, 0, 1));
        Assert.AreEqual(-1, CostumeDebugRules.SeedWearing(m_Catalog, -1, 1));
        Assert.AreEqual(-1, CostumeDebugRules.SeedWearing(m_Catalog, 0, 1, 0), "no tries");
    }
}
