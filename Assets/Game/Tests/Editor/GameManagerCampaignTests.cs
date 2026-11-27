using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PoliticalShift.EndScreen;
using PoliticalShift.Shop;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

/**
 * The campaign in the GameManager (#3485) and the end of an election (#3481): how a
 * level starts (new campaign, next day, same day again) and what happens when the
 * clock runs out. Runs on a bare GameManager in edit mode like GameManagerPartyTests:
 * the private set-up is called by reflection, no scene is loaded.
 */
public class GameManagerCampaignTests
{
    private GameObject m_Object;
    private GameManager m_Manager;
    private ShopItem m_Item;

    [SetUp]
    public void SetUp()
    {
        m_Object = new GameObject("GameManagerCampaignTests");
        m_Manager = m_Object.AddComponent<GameManager>();
        m_Item = ScriptableObject.CreateInstance<ShopItem>();
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(m_Item);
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

        // No player prefab in the test - the spawn fails, the rest of the set-up runs.
        LogAssert.Expect(LogType.Error, new Regex("no player prefab"));
        MethodInfo setUpScene = typeof(GameManager).GetMethod("SetUpScene", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(setUpScene, "GameManager.SetUpScene(Scene) was renamed - update this test.");
        setUpScene.Invoke(m_Manager, new object[] { SceneManager.GetActiveScene() });
    }

    private void FinishElection()
    {
        MethodInfo finished = typeof(GameManager).GetMethod("OnClockFinished", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(finished, "GameManager.OnClockFinished was renamed - update this test.");
        finished.Invoke(m_Manager, null);
    }

    [Test]
    public void NewCampaign_StartsAtDayOneWithNothing()
    {
        m_Manager.Wallet.Add(20);
        m_Manager.Shop.TryBuy(m_Item, m_Manager.Wallet);

        StartLevel(LevelStart.NewCampaign);

        Assert.AreEqual(1, m_Manager.Campaign.Day);
        Assert.AreEqual(m_Manager.StartingMoney, m_Manager.Wallet.Balance);
        Assert.AreEqual(0, m_Manager.Shop.CountOf(m_Item));
        Assert.IsFalse(m_Manager.IsElectionOver);
    }

    [Test]
    public void NextDay_KeepsMoneyAndPurchases()
    {
        StartLevel(LevelStart.NewCampaign);
        m_Manager.Wallet.Add(20);
        m_Manager.Shop.TryBuy(m_Item, m_Manager.Wallet);
        m_Manager.Votes.Add(Party.Red, 4);
        FinishElection();

        // The election prize is paid before the next day starts (#3520).
        int balance = m_Manager.Wallet.Balance;

        StartLevel(LevelStart.NextDay);

        Assert.AreEqual(2, m_Manager.Campaign.Day);
        Assert.AreEqual(balance, m_Manager.Wallet.Balance);
        Assert.AreEqual(1, m_Manager.Shop.CountOf(m_Item));
        Assert.AreEqual(0, m_Manager.Votes.Get(Party.Red), "the votes start over every day");
        Assert.AreEqual(balance, m_Manager.Stats.StartMoney);
        Assert.IsFalse(m_Manager.IsElectionOver);
    }

    [Test]
    public void RetryDay_GoesBackToTheStartOfTheDay()
    {
        StartLevel(LevelStart.NewCampaign);
        m_Manager.Wallet.Add(20);
        FinishElection();
        StartLevel(LevelStart.NextDay);
        int dayStart = m_Manager.Wallet.Balance;
        m_Manager.Shop.TryBuy(m_Item, m_Manager.Wallet);
        m_Manager.Wallet.Add(-3);

        StartLevel(LevelStart.RetryDay);

        Assert.AreEqual(2, m_Manager.Campaign.Day);
        Assert.AreEqual(dayStart, m_Manager.Wallet.Balance);
        Assert.AreEqual(0, m_Manager.Shop.CountOf(m_Item), "bought during the day that is played again");
    }

    [Test]
    public void ClockFinished_WinPaysThePrizeAndGoesToTheNextElection()
    {
        StartLevel(LevelStart.NewCampaign);
        m_Manager.PlayerParty = Party.Red;
        m_Manager.Votes.Add(Party.Red, 10);
        m_Manager.Votes.Add(Party.Blue, 6);
        m_Manager.Stats.RecordBoothVisit(new PoliticalShift.BallotMiniGame.BallotSessionSummary(10, 0,
            PoliticalShift.BallotMiniGame.BallotSessionResult.Left, new[] { 10, 0 }), Party.Red, 1, 2);
        int before = m_Manager.Wallet.Balance;
        int prize = m_Manager.Stage.Prize;

        FinishElection();

        Assert.IsTrue(m_Manager.IsElectionOver);
        Assert.AreEqual(ElectionOutcome.Won, m_Manager.Result.Value.Outcome);
        Assert.AreEqual(prize, m_Manager.Result.Value.Bonus, "the full prize of the election");
        Assert.AreEqual(before + prize, m_Manager.Wallet.Balance);
        CollectionAssert.AreEqual(new[] { ElectionOutcome.Won }, m_Manager.Campaign.Results);
        Assert.AreEqual(2, m_Manager.Campaign.Election, "the ladder moved on");
        Assert.AreEqual(1, m_Manager.Election, "the day was played for the first election");
    }

    [Test]
    public void ClockFinished_LossPaysHalfThePrize_PlaysTheSameElectionAgain_AndOnlyCountsOnce()
    {
        StartLevel(LevelStart.NewCampaign);
        m_Manager.PlayerParty = Party.Blue;
        m_Manager.Votes.Add(Party.Red, 3);
        int before = m_Manager.Wallet.Balance;
        int half = PoliticalShift.CampaignRules.Prize(m_Manager.Stage.Prize, ElectionOutcome.Lost, false);

        FinishElection();
        FinishElection();

        Assert.AreEqual(ElectionOutcome.Lost, m_Manager.Result.Value.Outcome);
        Assert.AreEqual(half, m_Manager.Result.Value.Bonus);
        Assert.AreEqual(before + half, m_Manager.Wallet.Balance);
        Assert.AreEqual(1, m_Manager.Campaign.Results.Count);
        Assert.AreEqual(1, m_Manager.Campaign.Election, "the same election again");
    }

    [Test]
    public void TheDay_StartsWhenTheElectionsPollingStationOpens()
    {
        StartLevel(LevelStart.NewCampaign);

        PoliticalShift.ElectionStage stage = m_Manager.Stage;
        Assert.AreEqual(new TimeSystem.ClockTime(stage.OpenHour, 0), m_Manager.Clock.TimeOfDay);
        Assert.IsTrue(m_Manager.IsPollingStationOpen);
        Assert.AreEqual(TimeSystem.TimeWindow.FromHours(stage.OpenHour, stage.CloseHour), m_Manager.Schedule.Voting.Window);
        Assert.AreEqual(TimeSystem.TimeWindow.FromHours(stage.CloseHour, stage.CountingEndHour), m_Manager.Schedule.Counting.Window);
    }

    [Test]
    public void AnArrest_KeepsTheElection_AndPaysNothing()
    {
        StartLevel(LevelStart.NewCampaign);
        m_Manager.PlayerParty = Party.Red;
        m_Manager.Votes.Add(Party.Red, 50);
        int before = m_Manager.Wallet.Balance;

        // The suspicion at the maximum ends the day at once (GameClock.SetEnd).
        m_Manager.Arrest();
        FinishElection();

        Assert.IsTrue(m_Manager.Result.Value.Arrested);
        Assert.AreEqual(0, m_Manager.Result.Value.Bonus);
        Assert.AreEqual(before, m_Manager.Wallet.Balance);
        Assert.AreEqual(1, m_Manager.Campaign.Election);
        Assert.AreEqual(0, m_Manager.Campaign.HeadStartAdjustment, "an arrest does not adapt the head start");
    }

    [Test]
    public void TheOpponentsHeadStart_IsTheOneOfTheElection()
    {
        StartLevel(LevelStart.NewCampaign);

        Assert.AreEqual(m_Manager.Ladder.Stage(1).OpponentHeadStart, m_Manager.OpponentHeadStart);
    }

    [Test]
    public void Pause_IsLockedOnceTheElectionIsOver()
    {
        StartLevel(LevelStart.NewCampaign);
        FinishElection();

        m_Manager.PauseGame();

        Assert.IsFalse(m_Manager.IsPaused);
    }
}

public class ShopStateSnapshotTests
{
    [Test]
    public void Restore_OwnsExactlyTheSnapshot()
    {
        var a = ScriptableObject.CreateInstance<ShopItem>();
        var b = ScriptableObject.CreateInstance<ShopItem>();
        try
        {
            var shop = new ShopState();
            var wallet = new Wallet();
            wallet.Add(100);
            shop.TryBuy(a, wallet);
            var snapshot = shop.Snapshot();
            shop.TryBuy(b, wallet);

            bool purchased = false;
            shop.Purchased += (_, _) => purchased = true;
            shop.Restore(snapshot);

            Assert.AreEqual(1, shop.CountOf(a));
            Assert.AreEqual(0, shop.CountOf(b));
            Assert.IsFalse(purchased, "restoring buys nothing");
        }
        finally
        {
            Object.DestroyImmediate(a);
            Object.DestroyImmediate(b);
        }
    }
}
