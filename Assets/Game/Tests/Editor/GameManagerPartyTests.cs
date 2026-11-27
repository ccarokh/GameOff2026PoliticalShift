using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

/**
 * The party the player picks in the main menu (#3450). Runs on a bare GameManager in
 * edit mode: Awake does not run there, and no scene is really loaded - the game scene
 * is set to one that does not exist, so StartGame stops with an error after taking the
 * party.
 */
public class GameManagerPartyTests
{
    private GameObject m_Object;
    private GameManager m_Manager;

    [SetUp]
    public void SetUp()
    {
        m_Object = new GameObject("GameManagerPartyTests");
        m_Manager = m_Object.AddComponent<GameManager>();

        var serialized = new SerializedObject(m_Manager);
        serialized.FindProperty("m_GameSceneName").stringValue = "__NoSuchScene__";
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(m_Object);
    }

    [Test]
    public void StartGame_WithParty_SetsPlayerParty()
    {
        m_Manager.PlayerParty = Party.Red;
        LogAssert.Expect(LogType.Error, new Regex("__NoSuchScene__"));

        m_Manager.StartGame(Party.Blue);

        Assert.AreEqual(Party.Blue, m_Manager.PlayerParty);
        Assert.AreEqual(Party.Red, m_Manager.OpponentParty);
    }

    [Test]
    public void StartGame_WithoutParty_KeepsPlayerParty()
    {
        m_Manager.PlayerParty = Party.Blue;
        LogAssert.Expect(LogType.Error, new Regex("__NoSuchScene__"));

        m_Manager.StartGame();

        Assert.AreEqual(Party.Blue, m_Manager.PlayerParty);
    }

    /// <summary>What a restart runs once the level is loaded again: votes start over, the party stays.</summary>
    [Test]
    public void SetUpScene_KeepsPartyButResetsVotes()
    {
        m_Manager.PlayerParty = Party.Blue;
        m_Manager.Votes.Add(Party.Red, 5);

        // No player prefab in the test - the spawn fails, the rest of the set-up runs.
        LogAssert.Expect(LogType.Error, new Regex("no player prefab"));
        MethodInfo setUpScene = typeof(GameManager).GetMethod("SetUpScene", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(setUpScene, "GameManager.SetUpScene(Scene) was renamed - update this test.");
        setUpScene.Invoke(m_Manager, new object[] { SceneManager.GetActiveScene() });

        Assert.AreEqual(Party.Blue, m_Manager.PlayerParty);
        Assert.AreEqual(0, m_Manager.Votes.Get(Party.Red));
    }

    /// <summary>A restart starts the money over too - with the starting money, debts included.</summary>
    [Test]
    public void SetUpScene_ResetsTheWalletToTheStartingMoney()
    {
        m_Manager.Wallet.Add(-5);

        LogAssert.Expect(LogType.Error, new Regex("no player prefab"));
        MethodInfo setUpScene = typeof(GameManager).GetMethod("SetUpScene", BindingFlags.Instance | BindingFlags.NonPublic);
        setUpScene.Invoke(m_Manager, new object[] { SceneManager.GetActiveScene() });

        Assert.AreEqual(m_Manager.StartingMoney, m_Manager.Wallet.Balance);
        Assert.AreEqual(GameSettings.DefaultStartingMoney, m_Manager.StartingMoney, "no settings asset in the test - the default applies");
    }

    /// <summary>A restart forgets what was bought at the upgrade computer.</summary>
    [Test]
    public void SetUpScene_ResetsThePurchases()
    {
        var item = ScriptableObject.CreateInstance<PoliticalShift.Shop.ShopItem>();
        try
        {
            m_Manager.Wallet.Add(10);
            m_Manager.Shop.TryBuy(item, m_Manager.Wallet);
            Assume.That(m_Manager.Shop.CountOf(item), Is.EqualTo(1));

            LogAssert.Expect(LogType.Error, new Regex("no player prefab"));
            MethodInfo setUpScene = typeof(GameManager).GetMethod("SetUpScene", BindingFlags.Instance | BindingFlags.NonPublic);
            setUpScene.Invoke(m_Manager, new object[] { SceneManager.GetActiveScene() });

            Assert.AreEqual(0, m_Manager.Shop.CountOf(item));
        }
        finally
        {
            Object.DestroyImmediate(item);
        }
    }
}
