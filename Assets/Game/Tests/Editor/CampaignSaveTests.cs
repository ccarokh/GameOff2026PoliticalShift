using System.Collections.Generic;
using NUnit.Framework;
using PoliticalShift.EndScreen;
using PoliticalShift.Savegame;
using PoliticalShift.Shop;
using Savegames;
using UnityEngine;

/**
 * The campaign savegame (#3487): what goes in comes out again (party, days, money,
 * purchases by asset name), the day it goes on with, and a broken or old savegame is
 * ignored instead of throwing.
 */
public class CampaignSaveTests
{
    private ShopItem m_Speed;
    private ShopItem m_Costume;

    [SetUp]
    public void SetUp()
    {
        m_Speed = ScriptableObject.CreateInstance<ShopItem>();
        m_Speed.name = "Upgrade_Speed";
        m_Costume = ScriptableObject.CreateInstance<ShopItem>();
        m_Costume.name = "Upgrade_Costume";
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(m_Speed);
        Object.DestroyImmediate(m_Costume);
    }

    private string TwoDays()
    {
        var items = new Dictionary<ShopItem, int> { { m_Speed, 1 }, { m_Costume, 2 } };
        CampaignSaveData data = CampaignSave.Create(Party.Blue, new[] { ElectionOutcome.Won, ElectionOutcome.Lost }, 37, items);
        return CampaignSave.ToJson(data);
    }

    [Test]
    public void WhatIsSaved_ComesBack()
    {
        Assert.IsTrue(CampaignSave.TryParse(TwoDays(), out CampaignSaveData data, out Party party, out List<ElectionOutcome> results));

        Assert.AreEqual(Party.Blue, party);
        CollectionAssert.AreEqual(new[] { ElectionOutcome.Won, ElectionOutcome.Lost }, results);
        Assert.AreEqual(37, data.Money);

        Dictionary<ShopItem, int> owned = CampaignSave.ResolveItems(data, new[] { m_Speed, m_Costume });
        Assert.AreEqual(1, owned[m_Speed]);
        Assert.AreEqual(2, owned[m_Costume]);
    }

    [Test]
    public void AfterTwoDays_GoesOnWithDayThree()
    {
        CampaignSave.TryParse(TwoDays(), out CampaignSaveData data, out _, out _);

        Assert.AreEqual(3, data.NextDay);
    }

    [Test]
    public void TheJsonCarriesAVersion()
    {
        StringAssert.Contains("\"Version\":" + CampaignSave.CurrentVersion, TwoDays());
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    [TestCase("not json at all")]
    [TestCase("{\"Version\":1,\"Party\":\"Red\",\"Results\":[\"Won\"")]
    public void BrokenSavegame_IsIgnored(string json)
    {
        Assert.IsFalse(CampaignSave.TryParse(json, out CampaignSaveData data, out _, out _));
        Assert.IsNull(data);
    }

    [Test]
    public void OtherVersion_IsIgnored()
    {
        string json = TwoDays().Replace("\"Version\":1", "\"Version\":99");

        Assert.IsFalse(CampaignSave.TryParse(json, out _, out _, out _));
    }

    [Test]
    public void UnknownPartyOrOutcome_IsIgnored()
    {
        Assert.IsFalse(CampaignSave.TryParse(TwoDays().Replace("\"Blue\"", "\"Green\""), out _, out _, out _));
        Assert.IsFalse(CampaignSave.TryParse(TwoDays().Replace("\"Lost\"", "\"Sort of\""), out _, out _, out _));
        Assert.IsFalse(CampaignSave.TryParse(TwoDays().Replace("\"Blue\"", "\"7\""), out _, out _, out _), "a number that is no party");
    }

    [Test]
    public void WithoutAFinishedDay_ThereIsNothingToContinue()
    {
        string json = CampaignSave.ToJson(CampaignSave.Create(Party.Red, new ElectionOutcome[0], 0, null));

        Assert.IsFalse(CampaignSave.TryParse(json, out _, out _, out _));
    }

    [Test]
    public void ZeroBytesAtTheEnd_AreFine()
    {
        // The encrypted savegame service pads the text with zero bytes.
        Assert.IsTrue(CampaignSave.TryParse(TwoDays() + "\0\0\0\0\0", out _, out _, out _));
    }

    [Test]
    public void ItemsTheCatalogNoLongerHas_AreLeftOut()
    {
        CampaignSave.TryParse(TwoDays(), out CampaignSaveData data, out _, out _);

        Dictionary<ShopItem, int> owned = CampaignSave.ResolveItems(data, new[] { m_Speed });

        Assert.AreEqual(1, owned.Count);
        Assert.IsTrue(owned.ContainsKey(m_Speed));
        Assert.IsEmpty(CampaignSave.ResolveItems(data, null), "no catalog: nothing");
    }

    [Test]
    public void ItemsNotOwned_AreNotSaved()
    {
        var items = new Dictionary<ShopItem, int> { { m_Speed, 0 }, { m_Costume, 1 } };
        CampaignSaveData data = CampaignSave.Create(Party.Red, new[] { ElectionOutcome.Tied }, 5, items);

        Assert.AreEqual(1, data.Items.Length);
        Assert.AreEqual("Upgrade_Costume", data.Items[0].Id);
    }

    [Test]
    public void RestoredCampaign_GoesOnWithTheNextDay()
    {
        var campaign = new CampaignState();
        campaign.Restore(new[] { ElectionOutcome.Won, ElectionOutcome.Lost });

        Assert.AreEqual(2, campaign.Day);
        Assert.IsTrue(campaign.IsDayOver, "the last saved day is over");

        campaign.NextDay();

        Assert.AreEqual(3, campaign.Day);
        Assert.AreEqual(2, campaign.Results.Count);
        Assert.IsFalse(campaign.IsDayOver);
    }

    [Test]
    public void PlayerPrefsService_WritesReadsAndDeletes_AtOnce()
    {
        // In memory, never the real PlayerPrefs: the editor shares that file with the desktop
        // build, and saving it from here threw away the player's settings (#3510).
        var prefs = new MemoryPrefsBackend();
        var service = new PlayerPrefsSavegameService(prefs);

        Assert.IsNull(service.ReadSavegameData(CampaignSave.FileName));

        service.WriteSavegameData(TwoDays(), CampaignSave.FileName);
        Assert.AreEqual(1, prefs.SaveCount, "written at once");
        Assert.IsTrue(prefs.HasKey(PlayerPrefsSavegameService.KeyFor(CampaignSave.FileName)));
        Assert.IsTrue(CampaignSave.TryParse(service.ReadSavegameData(CampaignSave.FileName), out _, out Party party, out _));
        Assert.AreEqual(Party.Blue, party);

        service.DeleteSavegameData(CampaignSave.FileName);
        Assert.AreEqual(2, prefs.SaveCount, "deleted at once");
        Assert.IsNull(service.ReadSavegameData(CampaignSave.FileName));
    }

    [Test]
    public void ACampaignSavedWithTheKeyBefore_IsNoCampaign_AndNoError()
    {
        // The key was renamed (#3655): a campaign of the key before can't be read - the game starts as without one.
        string folder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "CampaignSaveTests-" + System.Guid.NewGuid().ToString("N"));
        try
        {
            var before = new EncryptedSavegameService(folder);
            before.SetPassPhrase("the key before");
            before.WriteSavegameData(TwoDays(), CampaignSave.FileName);

            var now = new EncryptedSavegameService(folder);
            now.SetPassPhrase("the key now");
            Assert.IsNull(now.ReadSavegameData(CampaignSave.FileName));
            Assert.IsFalse(CampaignSave.TryParse(now.ReadSavegameData(CampaignSave.FileName), out _, out _, out _));
            Assert.IsTrue(CampaignSave.TryParse(before.ReadSavegameData(CampaignSave.FileName), out _, out Party party, out _), "with its own key");
            Assert.AreEqual(Party.Blue, party);
            UnityEngine.TestTools.LogAssert.NoUnexpectedReceived();
        }
        finally
        {
            if (System.IO.Directory.Exists(folder))
                System.IO.Directory.Delete(folder, true);
        }
    }

    [Test]
    public void TheEditorsSavegames_AreKeptApartFromTheBuilds()
    {
        Assert.AreEqual("campaign", SavegameManager.SlotFor("campaign", false));
        Assert.AreEqual(SavegameManager.EditorFolder + "/campaign", SavegameManager.SlotFor("campaign", true));
    }
}
