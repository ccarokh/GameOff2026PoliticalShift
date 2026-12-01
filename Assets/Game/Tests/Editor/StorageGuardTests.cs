using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using PoliticalShift.EndScreen;
using PoliticalShift.Savegame;
using Savegames;
using Settings;
using UnityEngine;

/**
 * The tests never touch the user's savegames or settings (#3685): everything they save goes
 * to the temporary folder of TestStorage, and the real folder is as it was.
 */
public class StorageGuardTests
{
    [Test]
    public void Savegames_GoToTheTestsOwnFolder()
    {
        Assert.IsNotNull(TestStorage.Folder);
        Assert.AreEqual(TestStorage.Folder, SavegameManager.Instance.Folder);
        Assert.AreNotEqual(Path.GetFullPath(Application.persistentDataPath), Path.GetFullPath(TestStorage.Folder));

        // What a campaign writes lands there.
        CampaignSave.Write(CampaignSave.Create(Party.Red, new List<ElectionOutcome> { ElectionOutcome.Won }, 100, null));
        string slot = Path.Combine(TestStorage.Folder, SavegameManager.SlotFor(CampaignSave.FileName, Application.isEditor) + ".sav");
        Assert.IsTrue(File.Exists(slot), slot);
        Assert.IsTrue(CampaignSave.TryRead(out _, out Party party, out _));
        Assert.AreEqual(Party.Red, party);
        CampaignSave.Delete();
        Assert.IsFalse(File.Exists(slot));
    }

    [Test]
    public void Settings_GoToTheTestsOwnFolder()
    {
        Assert.AreEqual(TestStorage.Folder, SettingsStore.FolderOverride);
    }

    [Test]
    public void TheRealFolder_IsUntouchedSoFar()
    {
        CollectionAssert.IsEmpty(TestStorage.Changes(TestStorage.RealBefore, TestStorage.Fingerprint(Application.persistentDataPath)));
    }

    [Test]
    public void Changes_FindsWhatWasAddedRemovedOrChanged()
    {
        var before = new Dictionary<string, string> { ["campaign.sav"] = "a", ["settings.json"] = "b", ["Editor/campaign.sav"] = "c" };
        var after = new Dictionary<string, string> { ["campaign.sav"] = "a", ["settings.json"] = "x", ["records.sav"] = "d" };
        CollectionAssert.AreEquivalent(new[] { "settings.json changed", "Editor/campaign.sav deleted", "records.sav created" }, TestStorage.Changes(before, after));
        CollectionAssert.IsEmpty(TestStorage.Changes(before, before));
    }

    /// <summary>
    /// The guard watches the game's files only (#3685): the savegames and the build's settings.
    /// What Unity writes there of its own - another editor open on the project included - does
    /// not fail a test.
    /// </summary>
    [Test]
    public void TheGuard_WatchesTheGamesFiles_NotWhatUnityWritesThere()
    {
        foreach (string file in new[] { "campaign.sav", "records.sav", "seencards.sav", "Editor/campaign.sav", "Editor/seencards.sav", "settings.json" })
        {
            Assert.IsTrue(TestStorage.IsGuarded(file), file);
        }

        foreach (string file in new[] { "prefs", "settings-editor.json", "TestResults.xml", "Player.log", "Unity/crash.dmp" })
        {
            Assert.IsFalse(TestStorage.IsGuarded(file), file);
        }
    }

    /// <summary>
    /// As another Unity on the project would (#3685): it writes its PlayerPrefs and its settings
    /// while the tests run - the fingerprint stays the same. A savegame or the build's settings
    /// written there changes it.
    /// </summary>
    [Test]
    public void AnotherEditorWriting_LeavesTheFingerprint_ASavegameChangesIt()
    {
        string folder = Path.Combine(Path.GetTempPath(), "PoliticalShiftTests-" + System.Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(folder, "Editor"));
        try
        {
            File.WriteAllText(Path.Combine(folder, "campaign.sav"), "game");
            File.WriteAllText(Path.Combine(folder, "settings.json"), "{}");
            File.WriteAllText(Path.Combine(folder, "prefs"), "a");
            Dictionary<string, string> before = TestStorage.Fingerprint(folder);
            Dictionary<string, string> quick = StorageGuardAttribute.QuickPrint(folder);

            File.WriteAllText(Path.Combine(folder, "prefs"), "b");
            File.WriteAllText(Path.Combine(folder, "settings-editor.json"), "{ \"volume\": 1 }");
            File.WriteAllText(Path.Combine(folder, "TestResults.xml"), "<x/>");
            CollectionAssert.IsEmpty(TestStorage.Changes(before, TestStorage.Fingerprint(folder)));
            CollectionAssert.IsEmpty(TestStorage.Changes(quick, StorageGuardAttribute.QuickPrint(folder)));

            File.WriteAllText(Path.Combine(folder, "Editor", "campaign.sav"), "test");
            File.WriteAllText(Path.Combine(folder, "settings.json"), "{ \"volume\": 0 }");
            CollectionAssert.AreEquivalent(new[] { "Editor/campaign.sav created", "settings.json changed" },
                TestStorage.Changes(before, TestStorage.Fingerprint(folder)));
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [Test]
    public void ARedirect_EndsWithItsScope()
    {
        string folder = Path.Combine(Path.GetTempPath(), "PoliticalShiftTests-" + System.Guid.NewGuid().ToString("N"));
        using (SavegameManager.RedirectTo(folder))
        {
            Assert.AreEqual(folder, SavegameManager.Instance.Folder);
        }

        Assert.AreEqual(TestStorage.Folder, SavegameManager.Instance.Folder, "back to the tests' folder");
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, true);
        }
    }
}
