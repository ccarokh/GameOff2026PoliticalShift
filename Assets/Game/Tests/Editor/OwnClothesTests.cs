using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PoliticalShift.Characters;
using PoliticalShift.EndScreen;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

/**
 * The player's own clothes (#3557): a new random look every day - a new campaign, the next day
 * and a repeated day alike -, the same all day long, and always plain clothes: no costume around
 * the body, no helmet, no outfit. The costumes keep their fixed looks.
 */
public class OwnClothesTests
{
    private const string CatalogPath = "Assets/Components/CharacterGenerator/Data/VoterPartCatalog.asset";

    private GameObject m_Object;
    private GameManager m_Manager;
    private CharacterPartCatalog m_Catalog;

    [SetUp]
    public void SetUp()
    {
        m_Object = new GameObject("OwnClothesTests");
        m_Manager = m_Object.AddComponent<GameManager>();
        m_Catalog = AssetDatabase.LoadAssetAtPath<CharacterPartCatalog>(CatalogPath);
        Assert.IsNotNull(m_Catalog, CatalogPath);
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(m_Object);
        foreach (string name in new[] { "Election HUD", "Election Stats", "End Screen" })
        {
            GameObject leftover;
            while ((leftover = GameObject.Find(name)) != null)
            {
                Object.DestroyImmediate(leftover);
            }
        }
    }

    private void StartLevel(LevelStart start)
    {
        FieldInfo next = typeof(GameManager).GetField("m_NextStart", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(next, "GameManager.m_NextStart was renamed - update this test.");
        next.SetValue(m_Manager, start);
        LogAssert.Expect(LogType.Error, new Regex("no player prefab"));
        MethodInfo setUpScene = typeof(GameManager).GetMethod("SetUpScene", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(setUpScene, "GameManager.SetUpScene(Scene) was renamed - update this test.");
        setUpScene.Invoke(m_Manager, new object[] { SceneManager.GetActiveScene() });
    }

    [Test]
    public void OwnClothes_StayTheSameAllDay()
    {
        StartLevel(LevelStart.NewCampaign);
        int seed = m_Manager.GetOwnClothesSeed(m_Catalog);
        Assert.AreEqual(seed, m_Manager.GetOwnClothesSeed(m_Catalog));
        Assert.AreEqual(seed, m_Manager.GetOwnClothesSeed(m_Catalog), "asked again later the same day");
    }

    [Test]
    public void OwnClothes_ChangeWithEveryDayStart_AlsoARepeatedDay()
    {
        StartLevel(LevelStart.NewCampaign);
        int first = m_Manager.GetOwnClothesSeed(m_Catalog);
        StartLevel(LevelStart.NextDay);
        int second = m_Manager.GetOwnClothesSeed(m_Catalog);
        StartLevel(LevelStart.RetryDay);
        int repeated = m_Manager.GetOwnClothesSeed(m_Catalog);

        Assert.AreNotEqual(first, second, "the next day");
        Assert.AreNotEqual(second, repeated, "the repeated day");
    }

    [Test]
    public void Costumes_KeepTheirFixedLooks()
    {
        StartLevel(LevelStart.NewCampaign);
        int[] before = Enumerable.Range(0, 5).Select(m_Manager.GetOutfitSeed).ToArray();
        StartLevel(LevelStart.NextDay);
        CollectionAssert.AreEqual(before, Enumerable.Range(0, 5).Select(m_Manager.GetOutfitSeed).ToArray());
        Assert.AreEqual(48213, before[0]);
    }

    [Test]
    public void OwnClothes_AreNeverACostume_OverManyDays()
    {
        var random = new System.Random(3557);
        var looks = new HashSet<int>();
        for (int day = 0; day < 1500; day++)
        {
            int seed = OwnClothesLook.PlainSeed(random.Next(int.MinValue, int.MaxValue), m_Catalog);
            looks.Add(seed);
            CharacterGenome genome = CharacterGenome.Generate(m_Catalog, seed);
            Assert.IsTrue(OwnClothesLook.IsPlain(genome, m_Catalog), $"day {day}: seed {seed} is no plain look");

            Assert.AreEqual(Outfit.None, genome.Human.Outfit, $"day {day}: an outfit");
            SlotChoice hat = genome[CharacterSlot.Headwear];
            if (!hat.IsEmpty)
            {
                CharacterPart part = m_Catalog.Headwear.Parts[hat.Part];
                Assert.IsFalse(part.Costume, $"day {day}: {part.Prefab.name}");
                StringAssert.DoesNotContain("Helmet", part.Prefab.name, $"day {day}");
            }
        }

        Assert.Greater(looks.Count, 1450, "different days give different looks");
    }

    [Test]
    public void PlainSeed_IsTheSameForTheSameDay_AndSkipsCostumes()
    {
        Assert.AreEqual(OwnClothesLook.PlainSeed(1207, m_Catalog), OwnClothesLook.PlainSeed(1207, m_Catalog));

        // 1207, the old fixed seed, rolls the melon helmet: it is skipped.
        CharacterGenome old = CharacterGenome.Generate(m_Catalog, 1207);
        Assert.IsFalse(OwnClothesLook.IsPlain(old, m_Catalog), "1207 should be the melon helmet");
        Assert.AreNotEqual(1207, OwnClothesLook.PlainSeed(1207, m_Catalog));
    }
}
